using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ComputerInterface.Interfaces;
using GorillaComputer.Tools;
using GorillaNetworking;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ComputerInterface.Behaviors;

internal class ModernOSDisplay {
    private static readonly FieldInfo RegionDataField = AccessTools.Field(typeof(NetworkSystemPUN), "regionData");
    private static readonly Color AccentColor = new(0.95f, 0.45f, 0.30f, 1f);

    private static readonly HashSet<string> ValidLegacyColors = new(StringComparer.OrdinalIgnoreCase) {
        "aqua", "black", "blue", "brown", "cyan", "darkblue", "fuchsia", "green",
        "grey", "gray", "lightblue", "lime", "magenta", "maroon", "navy", "olive",
        "orange", "purple", "red", "silver", "teal", "white", "yellow"
    };

    private static readonly Regex StripTmpTagsRegex = new(
        @"</?(?:align|margin(?:-(?:left|right))?|voffset|mspace|size|cspace|indent|line-height|line-indent|pos|space|sprite|mark|style|font|alpha|noparse|u|s|sup|sub|uppercase|lowercase|smallcaps|nobr|width|rotate|link)(?:=[^>]*)?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ShorthandHexRegex = new(
        @"<#([0-9a-fA-F]{6})([0-9a-fA-F]{2})?>",
        RegexOptions.Compiled);

    private static readonly Regex QuotedColorRegex = new(
        @"<color\s*=\s*[""']([^""'>]+)[""']\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex EightDigitColorRegex = new(
        @"<color=#([0-9a-fA-F]{6})([0-9a-fA-F]{2})>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SixDigitHexRegex = new(
        @"^#[0-9a-fA-F]{6}$",
        RegexOptions.Compiled);

    private static readonly Regex LongDashBarRegex = new(@"-{20,}", RegexOptions.Compiled);
    private static readonly Regex LongEqualsBarRegex = new(@"={20,}", RegexOptions.Compiled);
    private static readonly Regex BlankLineWhitespaceRegex = new(@"\n[ \t]+\n", RegexOptions.Compiled);
    private static readonly Regex ExcessNewlinesRegex = new(@"\n{3,}", RegexOptions.Compiled);

    public GameObject ScreenRoot { get; private set; }
    private Image _backdrop;
    private GameObject _startupMenu;
    private Text _startupTime;
    private Text _startupDate;
    private Text _startupLabel;

    private GameObject _mainMenu;
    private Text _functionArrows;
    private Text _functionPage;
    private readonly List<Text> _functionLines = [];
    private Text _mainText;
    private Text _summaryText;

    private bool _inStartup = true;
    private float _nextStartupUpdate;
    private const int DefaultPageCapacity = 8;

    public bool InStartup => _inStartup;

    public bool Initialize(GameObject modernMonitor, Sprite wallpaper) {
        if (modernMonitor == null) return false;
        Transform screen = modernMonitor.transform.Find("Screen");
        if (screen == null) return false;
        ScreenRoot = screen.gameObject;

        _backdrop = screen.Find("Backdrop")?.GetComponent<Image>();
        if (_backdrop == null) return false;

        if (wallpaper != null) {
            _backdrop.sprite = wallpaper;
            _backdrop.color = Color.white;
        }

        _startupMenu = _backdrop.transform.Find("Startup Menu")?.gameObject;
        if (_startupMenu != null) {
            _startupTime = _startupMenu.transform.Find("Time")?.GetComponent<Text>();
            _startupDate = _startupMenu.transform.Find("Day")?.GetComponent<Text>();
            _startupLabel = _startupMenu.transform.Find("MainText")?.GetComponent<Text>();
            ConfigureTextForPanel(_startupLabel, 0.7f, 10);
        }

        _functionLines.Clear();
        _mainMenu = _backdrop.transform.Find("Main Menu")?.gameObject;
        if (_mainMenu != null) {
            Transform nav = _mainMenu.transform.Find("Navigation");
            if (nav != null) {
                _functionArrows = nav.Find("FunctionArrow")?.GetComponent<Text>();
                _functionPage = nav.Find("FunctionPageText")?.GetComponent<Text>();
                var numberedLines = new List<(int Order, Text Text)>();
                foreach (Transform child in nav) {
                    if (child.name.StartsWith("Function", StringComparison.Ordinal) && char.IsDigit(child.name.Last())) {
                        var t = child.GetComponent<Text>();
                        if (t != null) {
                            string digits = new(child.name.SkipWhile(c => !char.IsDigit(c)).ToArray());
                            int order = int.TryParse(digits, out int parsed) ? parsed : numberedLines.Count;
                            numberedLines.Add((order, t));
                        }
                    }
                }
                numberedLines.Sort((a, b) => a.Order.CompareTo(b.Order));
                foreach (var item in numberedLines)
                    _functionLines.Add(item.Text);
            }

            Transform clientArea = _mainMenu.transform.Find("Main");
            if (clientArea != null) {
                _mainText = clientArea.Find("MainText")?.GetComponent<Text>();
                _summaryText = clientArea.Find("SummaryText")?.GetComponent<Text>();
                ConfigureTextForPanel(_mainText, 0.55f, 10);
                ConfigureTextForPanel(_summaryText, 0.65f, 8);
            }
        }

        SetStartup(true);
        return true;
    }

    private static void ConfigureTextForPanel(Text textComp, float minScaleRatio, int minFloor) {
        if (textComp == null) return;
        textComp.supportRichText = true;
        textComp.horizontalOverflow = HorizontalWrapMode.Wrap;
        textComp.verticalOverflow = VerticalWrapMode.Truncate;
        if (textComp.fontSize > 0) {
            textComp.resizeTextForBestFit = true;
            textComp.resizeTextMaxSize = textComp.fontSize;
            textComp.resizeTextMinSize = Mathf.Clamp(Mathf.RoundToInt(textComp.fontSize * minScaleRatio), minFloor, textComp.fontSize);
        }
    }

    public void SetVisible(bool visible) {
        if (ScreenRoot != null) ScreenRoot.SetActive(visible);
        if (visible && _inStartup) {
            _nextStartupUpdate = 0f;
            TickStartup();
        }
    }

    public void SetStartup(bool startup) {
        _inStartup = startup;
        if (_startupMenu != null) _startupMenu.SetActive(startup);
        if (_mainMenu != null) _mainMenu.SetActive(!startup);
        if (startup) {
            _nextStartupUpdate = 0f;
            TickStartup();
        }
    }

    public void TickStartup() {
        if (!_inStartup || _startupMenu == null || !_startupMenu.activeInHierarchy) return;

        float nowTime = Time.realtimeSinceStartup;
        if (nowTime < _nextStartupUpdate) return;
        _nextStartupUpdate = nowTime + 0.5f;

        DateTime now = DateTime.Now;
        if (_startupTime != null) _startupTime.text = now.ToString("hh:mm");
        if (_startupDate != null) _startupDate.text = now.ToString("dddd, MMMM d");

        if (_startupLabel != null) {
            int online = 0;
            try {
                if (NetworkSystem.Instance is NetworkSystemPUN pun && RegionDataField != null) {
                    var regionData = RegionDataField.GetValue(pun) as NetworkRegionInfo[];
                    if (regionData != null) {
                        foreach (var r in regionData) {
                            if (r != null) online += r.playersInRegion;
                        }
                    }
                }
            } catch { }
            _startupLabel.text = $"MonkeOS v{Constants.Version}  |  Players Online: {online:n0}\nPress any key to unlock";
        }
    }

    public void UpdateSidebar(IReadOnlyList<IComputerViewEntry> entries, int selectedIndex) {
        if (_functionLines.Count == 0) return;

        int pageCapacity = _functionLines.Count > 0 ? _functionLines.Count : DefaultPageCapacity;
        int count = entries?.Count ?? 0;

        if (count == 0) {
            for (int i = 0; i < _functionLines.Count; i++)
                _functionLines[i].text = "";
            if (_functionPage != null) _functionPage.text = "Page 1/1";
            if (_functionArrows != null) _functionArrows.text = "";
            return;
        }

        int clamped = Mathf.Clamp(selectedIndex, 0, count - 1);
        int page = clamped / pageCapacity;
        int totalPages = Mathf.Max(1, Mathf.CeilToInt(count / (float)pageCapacity));
        int start = page * pageCapacity;
        int rowOnPage = clamped % pageCapacity;

        for (int i = 0; i < _functionLines.Count; i++) {
            int idx = start + i;
            if (idx < count) {
                bool isSel = idx == clamped;
                string label = ShortSidebarName(entries[idx]?.EntryName);
                _functionLines[i].text = label;
                _functionLines[i].color = isSel ? AccentColor : Color.white;
            } else {
                _functionLines[i].text = "";
            }
        }

        if (_functionPage != null) _functionPage.text = $"Page {page + 1}/{totalPages}";
        if (_functionArrows != null && rowOnPage >= 0 && rowOnPage < _functionLines.Count) {
            _functionArrows.text = ">";
            _functionArrows.color = AccentColor;
            RectTransform arrowRt = _functionArrows.rectTransform;
            RectTransform targetRt = _functionLines[rowOnPage].rectTransform;
            if (arrowRt != null && targetRt != null && arrowRt.parent == targetRt.parent) {
                Vector3 localPos = arrowRt.localPosition;
                localPos.y = targetRt.localPosition.y;
                arrowRt.localPosition = localPos;
            } else {
                Vector3 localPos = _functionArrows.transform.localPosition;
                localPos.y = _functionLines[rowOnPage].transform.localPosition.y;
                _functionArrows.transform.localPosition = localPos;
            }
        }
    }

    private static string ShortSidebarName(string name) {
        if (string.IsNullOrEmpty(name)) return "";
        switch (name) {
            case "Game Settings": return "Settings";
            case "Modded Lobbies": return "Modded";
            case "Command Line": return "Commands";
            case "Mod Status": return "Mods";
            default:
                return name.Length > 10 ? name[..10] : name;
        }
    }

    public void UpdateContent(string rawTmpText, bool isMainMenu, string selectedEntryName) {
        if (_mainText == null) return;

        if (isMainMenu) {
            string safeSelected = string.IsNullOrEmpty(selectedEntryName) ? "None" : selectedEntryName;
            _mainText.text = $"<b>MonkeOS v{Constants.Version}</b>\n\nSelected: <color=#9be68a>{safeSelected}</color>\n\nPress <b>[ENTER]</b> to open.\nUse <b>[UP/DOWN]</b> to navigate.\n\nSwitch to Classic ComputerInterface anytime in <b>Theme</b>.";
            if (_summaryText != null) _summaryText.text = "[UP/DOWN] Browse   |   [ENTER] Open   |   [OPT1] Disconnect";
            return;
        }

        string clean = ConvertTmpToLegacyRichText(rawTmpText ?? "");
        _mainText.text = clean;
        if (_summaryText != null) _summaryText.text = "[BACK] Return to Main Menu";
    }

    private static string ConvertTmpToLegacyRichText(string input) {
        if (string.IsNullOrEmpty(input)) return "";

        string s = input.Replace("\r\n", "\n").Replace("\r", "\n");

        // Strip TMP-only tags that Unity legacy UI.Text does not support
        s = StripTmpTagsRegex.Replace(s, "");

        // Convert TMP shorthand hex tags <#RRGGBB> / <#RRGGBBAA> to <color=#...>
        s = ShorthandHexRegex.Replace(s, m => {
            string rgb = m.Groups[1].Value;
            string alpha = m.Groups[2].Success ? m.Groups[2].Value : null;
            return $"<color={NormalizeHexColor(rgb, alpha)}>";
        });

        // Strip quotes inside <color="..."> for legacy UI.Text compatibility
        s = QuotedColorRegex.Replace(s, "<color=$1>");

        // Convert 8-digit hex colors (e.g. #ffffff10, #ffffff50) to readable 6-digit hex
        s = EightDigitColorRegex.Replace(s, m => $"<color={NormalizeHexColor(m.Groups[1].Value, m.Groups[2].Value)}>");

        // Shorten long divider bars so they fit on one line without wrapping
        s = LongDashBarRegex.Replace(s, "----------------------------");
        s = LongEqualsBarRegex.Replace(s, "============================");

        // Clean whitespace-only lines and collapse excessive blank lines
        s = BlankLineWhitespaceRegex.Replace(s, "\n\n");
        s = ExcessNewlinesRegex.Replace(s, "\n\n");

        // Balance <color>, <b>, <i> tags and drop invalid color tags so legacy UI.Text never prints raw tags
        s = BalanceRichTextTags(s);

        return s.Trim();
    }

    private static string NormalizeHexColor(string rgbHex, string alphaHex) {
        if (string.IsNullOrEmpty(alphaHex))
            return "#" + rgbHex;

        if (int.TryParse(alphaHex, System.Globalization.NumberStyles.HexNumber, null, out int alpha)) {
            if (rgbHex.Equals("ffffff", StringComparison.OrdinalIgnoreCase)) {
                if (alpha < 0x30) return "#7a7a7a";
                if (alpha < 0xA0) return "#b8b8b8";
            }
        }
        return "#" + rgbHex;
    }

    private static bool IsValidLegacyColorValue(string value) {
        if (string.IsNullOrEmpty(value)) return false;
        if (SixDigitHexRegex.IsMatch(value)) return true;
        return ValidLegacyColors.Contains(value);
    }

    private static string BalanceRichTextTags(string input) {
        var sb = new StringBuilder(input.Length);
        var openTags = new Stack<string>();
        int i = 0;

        while (i < input.Length) {
            if (input[i] == '<') {
                int close = input.IndexOf('>', i);
                if (close > i) {
                    string tag = input.Substring(i, close - i + 1);

                    if (tag.StartsWith("<color=", StringComparison.OrdinalIgnoreCase)) {
                        string val = tag.Substring(7, tag.Length - 8).Trim();
                        if (IsValidLegacyColorValue(val)) {
                            openTags.Push("color");
                            sb.Append("<color=").Append(val).Append('>');
                        }
                        i = close + 1;
                        continue;
                    }

                    if (tag.Equals("</color>", StringComparison.OrdinalIgnoreCase)) {
                        if (openTags.Count > 0 && openTags.Peek() == "color") {
                            openTags.Pop();
                            sb.Append("</color>");
                        }
                        i = close + 1;
                        continue;
                    }

                    if (tag.Equals("<b>", StringComparison.OrdinalIgnoreCase)) {
                        openTags.Push("b");
                        sb.Append("<b>");
                        i = close + 1;
                        continue;
                    }

                    if (tag.Equals("</b>", StringComparison.OrdinalIgnoreCase)) {
                        if (openTags.Count > 0 && openTags.Peek() == "b") {
                            openTags.Pop();
                            sb.Append("</b>");
                        }
                        i = close + 1;
                        continue;
                    }

                    if (tag.Equals("<i>", StringComparison.OrdinalIgnoreCase)) {
                        openTags.Push("i");
                        sb.Append("<i>");
                        i = close + 1;
                        continue;
                    }

                    if (tag.Equals("</i>", StringComparison.OrdinalIgnoreCase)) {
                        if (openTags.Count > 0 && openTags.Peek() == "i") {
                            openTags.Pop();
                            sb.Append("</i>");
                        }
                        i = close + 1;
                        continue;
                    }
                }
            }

            sb.Append(input[i]);
            i++;
        }

        while (openTags.Count > 0) {
            sb.Append("</").Append(openTags.Pop()).Append('>');
        }

        return sb.ToString();
    }
}
