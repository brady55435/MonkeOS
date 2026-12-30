using GorillaComputer.Tools;
using GorillaComputer.Utilities;
using GorillaNetworking;
using GorillaTag;
using HarmonyLib;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GorillaComputer.Behaviours
{
    internal class Computer : MonoBehaviour
    {

        public Action OnPopRequest = null;

        public Image Backdrop;

        public GameObject StartupMenu, MainMenu;

        public List<TextMeshProUGUI> FunctionLineText = [];

        public TextMeshProUGUI Main, Summary, FunctionArrows, FunctionPage, StartupTimeHeader, StartupDateHeader, StartupLabel;
        private Transform _functionArrowsRoot;

        public GameObject ClassicMonitor;
        public TextMeshProUGUI ClassicText;
        private RawImage _classicRawImage;
        public GameObject RealCIMonitor;
        public TextMeshProUGUI RealCIText;
        private RawImage _realCIRawImage;
        private Transform _terminalScreenRef;
        private TextMeshProUGUI _modernOutdatedBadge;
        private TextMeshProUGUI _classicOutdatedBadge;
        private volatile bool _updateStateDirty;
        private GameObject _modernModel;
        private GameObject _modernScreen;
        private static Texture2D _ciLogoTex;
        private static TMP_FontAsset _cachedUtopiumFont;
        private static readonly Color AccentOrange = new(0.929f, 0.396f, 0.251f, 1f);
        private static readonly Color OutdatedRed = new(1f, 0.231f, 0.231f, 1f);

        private bool isSafeAccount;

        private int? _currentSelectionIndex = null;
        private float _textGlowValue = 0;

        private float _lastAutoRefresh;
        private float _fpsTimer;
        private int _fpsFrames;
        private int _currentFps;

        public void Awake()
        {
            isSafeAccount = PlayFabAuthenticator.instance.GetSafety();
            UpdateChecker.OnStateChanged += HandleUpdateStateChanged;
        }

        private void HandleUpdateStateChanged()
        {
            _updateStateDirty = true;
        }

        public void OnEnable()
        {
            if (StartupMenu == null || MainMenu == null || Singleton<Main>.Instance == null) return;
            ApplyLayoutMode(Singleton<Main>.Instance.IsClassicMode);
            RevealStartup(Singleton<Main>.Instance.InStartupMenu);
            RefreshUpdateUI();
            if (!Singleton<Main>.Instance.InStartupMenu)
            {
                UpdateScreen();
                UpdateNavigation();
            }
        }

        public void OnDestroy()
        {
            UpdateChecker.OnStateChanged -= HandleUpdateStateChanged;
            OnPopRequest?.Invoke();
        }

        public void SetTerminalScreenRef(Transform terminalScreenRef)
        {
            _terminalScreenRef = terminalScreenRef;
        }

        public void Initiate(Sprite sprite, bool startup)
        {
            Logging.Info($"Computer {gameObject.scene.name} initializing");
            Initialize(sprite, startup);
            Logging.Info("Initialized");
        }

        private void Initialize(Sprite sprite, bool startup)
        {

            _modernModel = transform.Find("Model")?.gameObject;
            _modernScreen = transform.Find("Screen")?.gameObject;
            if (_modernScreen != null)
            {
                var scaler = _modernScreen.GetComponent<CanvasScaler>() ?? _modernScreen.AddComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 6f;
                _modernScreen.transform.position -= _modernScreen.transform.forward * 0.003f;
            }

            transform.Find("Model/Stand").gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 262;
            transform.Find("Model/Display").gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 262;
            var modelScreen = transform.Find("Model/Screen");
            if (modelScreen != null) modelScreen.gameObject.SetActive(false);

            InitializeClassicMonitor();
            InitializeRealCIMonitor();

            TMP_FontAsset utopiumFont = FindUtopiumFont();

            Backdrop = transform.Find("Screen/Backdrop").GetComponent<Image>();

            StartupMenu = Backdrop.transform.Find("Startup Menu").gameObject;
            StartupMenu.SetActive(false);

            StartupTimeHeader = UpgradeToTMP(StartupMenu.transform.Find("Time").GetComponent<Text>(), utopiumFont);
            StartupDateHeader = UpgradeToTMP(StartupMenu.transform.Find("Day").GetComponent<Text>(), utopiumFont);
            StartupLabel = UpgradeToTMP(StartupMenu.transform.Find("MainText").GetComponent<Text>(), utopiumFont);
            StartupLabel.enableAutoSizing = true;
            StartupLabel.fontSizeMin = 0.05f;
            StartupLabel.fontSizeMax = StartupLabel.fontSize;

            MainMenu = Backdrop.transform.Find("Main Menu").gameObject;
            MainMenu.SetActive(false);

            var navigation = MainMenu.transform.Find("Navigation");

            var legacyArrow = navigation.Find("FunctionArrow").GetComponent<Text>();
            _functionArrowsRoot = legacyArrow.transform;
            FunctionArrows = UpgradeToTMP(legacyArrow, utopiumFont);
            FunctionArrows.color = AccentOrange;
            FunctionPage = UpgradeToTMP(navigation.Find("FunctionPageText").GetComponent<Text>(), utopiumFont);

            FunctionLineText.Capacity = Constants.PageCapacity;

            foreach (Transform child in navigation)
            {
                string name = child.name;
                if (name.StartsWith("Function") && char.IsDigit(name.Last()))
                {
                    var legacyLine = child.GetComponent<Text>();
                    if (legacyLine != null)
                    {
                        var lineTmp = UpgradeToTMP(legacyLine, utopiumFont);
                        lineTmp.enableWordWrapping = false;
                        lineTmp.enableAutoSizing = true;
                        lineTmp.fontSizeMin = 0.05f;
                        lineTmp.fontSizeMax = lineTmp.fontSize * 0.85f;
                        FunctionLineText.Add(lineTmp);
                    }
                }
            }

            var clientArea = MainMenu.transform.Find("Main");

            Main = UpgradeToTMP(clientArea.Find("MainText").GetComponent<Text>(), utopiumFont);
            Summary = UpgradeToTMP(clientArea.Find("SummaryText").GetComponent<Text>(), utopiumFont);
            Summary.enableAutoSizing = true;
            Summary.fontSizeMin = 8f;
            Summary.fontSizeMax = Summary.fontSize;

            // Upgrade remaining UI.Text labels (excluding ClassicMonitor) and rebrand GorillaComputer -> MonkeOS
            foreach (var remaining in transform.GetComponentsInChildren<Text>(true))
            {
                if (remaining == null || !remaining.enabled) continue;
                if (ClassicMonitor != null && remaining.transform.IsChildOf(ClassicMonitor.transform)) continue;
                if (RealCIMonitor != null && remaining.transform.IsChildOf(RealCIMonitor.transform)) continue;

                bool isBezelBrand = !string.IsNullOrEmpty(remaining.text) &&
                    (remaining.text.IndexOf("GorillaComputer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     remaining.text.IndexOf("Gorilla Computer", StringComparison.OrdinalIgnoreCase) >= 0);
                if (isBezelBrand)
                {
                    remaining.text = "MonkeOS";
                }

                var upgraded = UpgradeToTMP(remaining, utopiumFont);
                if (isBezelBrand)
                {
                    upgraded.enableWordWrapping = false;
                    upgraded.overflowMode = TextOverflowModes.Overflow;
                    upgraded.alignment = TextAlignmentOptions.Center;
                }
            }

            foreach (var tmpText in transform.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmpText == null) continue;
                if (ClassicMonitor != null && tmpText.transform.IsChildOf(ClassicMonitor.transform)) continue;
                if (RealCIMonitor != null && tmpText.transform.IsChildOf(RealCIMonitor.transform)) continue;
                if (!string.IsNullOrEmpty(tmpText.text) &&
                    (tmpText.text.IndexOf("GorillaComputer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     tmpText.text.IndexOf("Gorilla Computer", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    tmpText.text = "MonkeOS";
                    tmpText.enableWordWrapping = false;
                    tmpText.overflowMode = TextOverflowModes.Overflow;
                }
            }

            foreach (var meshText in transform.GetComponentsInChildren<TextMesh>(true))
            {
                if (meshText == null) continue;
                if (ClassicMonitor != null && meshText.transform.IsChildOf(ClassicMonitor.transform)) continue;
                if (RealCIMonitor != null && meshText.transform.IsChildOf(RealCIMonitor.transform)) continue;
                if (!string.IsNullOrEmpty(meshText.text) &&
                    (meshText.text.IndexOf("GorillaComputer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     meshText.text.IndexOf("Gorilla Computer", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    meshText.text = "MonkeOS";
                }
            }

            if (_modernScreen != null)
            {
                _modernOutdatedBadge = CreateOutdatedBadge(_modernScreen.transform, utopiumFont, 26f, new Vector2(0.76f, 0.91f), new Vector2(0.98f, 0.98f));
            }

            if (!startup)
            {
                UpdateScreen();
                UpdateNavigation();
            }

            UpdateWallpaper(sprite);

            RevealStartup(startup);
            ApplyLayoutMode(Singleton<Main>.Instance != null ? Singleton<Main>.Instance.CurrentTheme : Behaviours.Main.MonitorTheme.MonkeOS);
            RefreshUpdateUI();

            enabled = true;
        }

        private void InitializeClassicMonitor()
        {
            var main = Singleton<Main>.Instance;
            if (main == null || main.ClassicMonitorPrefab == null) return;

            bool isOverlay = Behaviours.Main.IsOverlayMonitorScene(gameObject.scene.name);

            GameObject classic = Instantiate(main.ClassicMonitorPrefab, transform, false);
            classic.name = "ClassicCIMonitor";
            if (isOverlay)
            {
                classic.transform.localPosition = Vector3.zero;
                classic.transform.localRotation = Quaternion.identity;
                classic.transform.localScale = Vector3.one;
            }
            else
            {
                classic.transform.localPosition = new Vector3(-2.6781f, 0.0756f, -0.4267f);
                classic.transform.localEulerAngles = new Vector3(0f, 90f, 0f);
                classic.transform.localScale = new Vector3(0.767f, 1.167f, 1.167f);
            }

            var jetBlack = new Color(0.015f, 0.015f, 0.018f, 1f);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var opaqueTexShader = Shader.Find("Unlit/Texture") ?? unlitShader;

            MeshRenderer logoRenderer = null;
            foreach (var mr in classic.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (isOverlay)
                {
                    mr.enabled = false;
                    continue;
                }

                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];
                string objName = mr.gameObject.name.ToLowerInvariant();
                for (int i = 0; i < origMats.Length; i++)
                {
                    Material origMat = origMats[i];
                    string matName = origMat != null ? origMat.name.ToLowerInvariant() : "";
                    bool isLogo = matName.Contains("log") || matName.Contains("logo")
                        || objName == "text" || objName.Contains("logo") || objName.Contains("ci_logo");
                    if (isLogo && logoRenderer == null)
                        logoRenderer = mr;

                    var mat = new Material(unlitShader);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", jetBlack);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
                    newMats[i] = mat;
                }
                mr.materials = newMats;
            }

            if (isOverlay)
            {
                foreach (var col in classic.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) col.enabled = false;
                }
            }

            var classicCanvas = classic.GetComponentInChildren<Canvas>(true);
            RectTransform classicCanvasRect = classicCanvas != null ? classicCanvas.GetComponent<RectTransform>() : null;
            if (classicCanvas != null)
            {
                classicCanvas.gameObject.SetActive(true);

                // Ensure full-screen dark RawImage background
                var rawImg = classicCanvas.GetComponentInChildren<RawImage>(true);
                if (rawImg != null)
                {
                    _classicRawImage = rawImg;
                    rawImg.color = new Color(0.05f, 0.05f, 0.05f, 1f);
                    var bgRect = rawImg.rectTransform;
                    bgRect.anchorMin = Vector2.zero;
                    bgRect.anchorMax = Vector2.one;
                    bgRect.pivot = new Vector2(0.5f, 0.5f);
                    bgRect.offsetMin = Vector2.zero;
                    bgRect.offsetMax = Vector2.zero;
                }

                // Configure crisp full-screen TextMeshProUGUI using Gorilla Tag's live Utopium font
                ClassicText = classicCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (ClassicText == null)
                {
                    GameObject textObj = new("ClassicText", typeof(RectTransform));
                    textObj.transform.SetParent(classicCanvas.transform, false);
                    ClassicText = textObj.AddComponent<TextMeshProUGUI>();
                }

                var utopium = FindUtopiumFont();
                if (utopium != null)
                    ClassicText.font = utopium;

                var textRect = ClassicText.rectTransform;
                textRect.anchorMin = new Vector2(0.03f, 0.03f);
                textRect.anchorMax = new Vector2(0.97f, 0.97f);
                textRect.pivot = new Vector2(0.5f, 0.5f);
                textRect.offsetMin = Vector2.zero;
                textRect.offsetMax = Vector2.zero;
                ClassicText.richText = true;
                ClassicText.color = Color.white;
                ClassicText.alignment = TextAlignmentOptions.TopLeft;
                ClassicText.enableWordWrapping = true;
                ClassicText.overflowMode = TextOverflowModes.Truncate;
                if (ClassicText.fontSize <= 0f || ClassicText.fontSize > 60f)
                    ClassicText.fontSize = 24f;

                _classicOutdatedBadge = CreateOutdatedBadge(classicCanvas.transform, utopium, 22f, new Vector2(0.74f, 0.91f), new Vector2(0.97f, 0.97f));

                if (isOverlay && _modernScreen != null && classicCanvasRect != null)
                {
                    RectTransform modernRect = _modernScreen.GetComponent<RectTransform>();
                    if (modernRect != null)
                    {
                        classicCanvasRect.SetParent(classic.transform, false);
                        classicCanvasRect.position = modernRect.position;
                        classicCanvasRect.rotation = modernRect.rotation;

                        Vector3[] modernCorners = new Vector3[4];
                        Vector3[] classicCorners = new Vector3[4];
                        modernRect.GetWorldCorners(modernCorners);
                        classicCanvasRect.GetWorldCorners(classicCorners);

                        float targetW = Vector3.Distance(modernCorners[0], modernCorners[3]);
                        float targetH = Vector3.Distance(modernCorners[0], modernCorners[1]);
                        float curW = Vector3.Distance(classicCorners[0], classicCorners[3]);
                        float curH = Vector3.Distance(classicCorners[0], classicCorners[1]);

                        if (curW > 0.0001f && curH > 0.0001f)
                        {
                            Vector3 ls = classicCanvasRect.localScale;
                            classicCanvasRect.localScale = new Vector3(ls.x * (targetW / curW), ls.y * (targetH / curH), ls.z);
                        }

                        GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        backing.name = $"{gameObject.scene.name}_ClassicBacking";
                        Destroy(backing.GetComponent<Collider>());
                        backing.transform.position = classicCanvasRect.position + classicCanvasRect.forward * 0.002f;
                        backing.transform.rotation = classicCanvasRect.rotation;
                        backing.transform.localScale = new Vector3(targetW, targetH, 1f);
                        backing.transform.SetParent(classic.transform, true);

                        if (unlitShader != null)
                        {
                            var backingMat = new Material(unlitShader);
                            if (backingMat.HasProperty("_MainTex")) backingMat.SetTexture("_MainTex", null);
                            if (backingMat.HasProperty("_BaseMap")) backingMat.SetTexture("_BaseMap", null);
                            if (backingMat.HasProperty("_Color")) backingMat.SetColor("_Color", jetBlack);
                            if (backingMat.HasProperty("_BaseColor")) backingMat.SetColor("_BaseColor", jetBlack);
                            backing.GetComponent<MeshRenderer>().material = backingMat;
                        }
                    }
                }
            }

            // Spawn flat MonkeOS_CILogoQuad with clean 0..1 UVs and centered bold white CI-only badge
            if (!isOverlay && logoRenderer != null && classicCanvasRect != null)
            {
                Bounds b = logoRenderer.bounds;
                Vector3 fwd = classicCanvasRect.forward;
                Vector3 right = classicCanvasRect.right;
                Vector3 up = classicCanvasRect.up;

                float halfDepth = Mathf.Abs(fwd.x) * b.extents.x + Mathf.Abs(fwd.y) * b.extents.y + Mathf.Abs(fwd.z) * b.extents.z;
                float badgeW = 2f * (Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.y) * b.extents.y + Mathf.Abs(right.z) * b.extents.z);
                float badgeH = 2f * (Mathf.Abs(up.x) * b.extents.x + Mathf.Abs(up.y) * b.extents.y + Mathf.Abs(up.z) * b.extents.z);

                const float logoAspect = 128f / 48f;
                float quadW = badgeW * 0.92f;
                float quadH = quadW / logoAspect;
                if (quadH > badgeH * 0.92f)
                {
                    quadH = badgeH * 0.92f;
                    quadW = quadH * logoAspect;
                }
                quadW = Mathf.Max(quadW, 0.04f);
                quadH = Mathf.Max(quadH, 0.015f);

                GameObject logoQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                logoQuad.name = "MonkeOS_CILogoQuad";
                Destroy(logoQuad.GetComponent<Collider>());

                logoQuad.transform.position = b.center - fwd * (halfDepth + 0.002f);
                logoQuad.transform.rotation = classicCanvasRect.rotation;
                logoQuad.transform.localScale = new Vector3(quadW, quadH, 1f);
                logoQuad.transform.SetParent(classic.transform, true);

                Texture2D logoTex = GetOrCreateCILogoTexture(jetBlack);
                var logoMat = new Material(opaqueTexShader);
                if (logoMat.HasProperty("_MainTex")) logoMat.SetTexture("_MainTex", logoTex);
                if (logoMat.HasProperty("_BaseMap")) logoMat.SetTexture("_BaseMap", logoTex);
                if (logoMat.HasProperty("_Color")) logoMat.SetColor("_Color", Color.white);
                if (logoMat.HasProperty("_BaseColor")) logoMat.SetColor("_BaseColor", Color.white);
                logoQuad.GetComponent<MeshRenderer>().material = logoMat;
            }

            ClassicMonitor = classic;
        }

        private void InitializeRealCIMonitor()
        {
            var main = Singleton<Main>.Instance;
            if (main == null || main.RealCIMonitorPrefab == null) return;

            bool isOverlay = Behaviours.Main.IsOverlayMonitorScene(gameObject.scene.name);

            GameObject realCi = Instantiate(main.RealCIMonitorPrefab);
            realCi.name = "RealCIMonitor";

            if (!isOverlay && _terminalScreenRef != null)
            {
                realCi.transform.SetParent(_terminalScreenRef, false);
                realCi.transform.localPosition = new Vector3(-0.0787f, -0.12f, 0.5344f);
                realCi.transform.localEulerAngles = Vector3.right * 90f;
                realCi.transform.SetParent(transform, true);
            }
            else
            {
                realCi.transform.SetParent(transform, false);
                realCi.transform.localPosition = Vector3.zero;
                realCi.transform.localRotation = Quaternion.identity;
                realCi.transform.localScale = Vector3.one;
            }

            var urpLit = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");

            foreach (var mr in realCi.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (isOverlay)
                {
                    mr.enabled = false;
                    continue;
                }

                var mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string sName = m.shader != null ? m.shader.name : "";
                    if (m.shader == null || sName == "Hidden/InternalErrorShader" || sName == "Standard" || sName.StartsWith("Legacy"))
                    {
                        if (urpLit != null)
                        {
                            var upgraded = new Material(urpLit);
                            Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : new Color(0.12f, 0.12f, 0.12f, 1f);
                            if (upgraded.HasProperty("_BaseMap") && tex != null) upgraded.SetTexture("_BaseMap", tex);
                            if (upgraded.HasProperty("_MainTex") && tex != null) upgraded.SetTexture("_MainTex", tex);
                            if (upgraded.HasProperty("_BaseColor")) upgraded.SetColor("_BaseColor", col);
                            if (upgraded.HasProperty("_Color")) upgraded.SetColor("_Color", col);
                            mats[i] = upgraded;
                            changed = true;
                        }
                    }
                }
                if (changed) mr.materials = mats;
            }

            if (isOverlay)
            {
                foreach (var col in realCi.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) col.enabled = false;
                }
            }
            else
            {
                var mainMon = realCi.transform.Find("Main Monitor");
                if (mainMon != null && mainMon.GetComponent<GorillaSurfaceOverride>() == null)
                {
                    mainMon.gameObject.AddComponent<GorillaSurfaceOverride>();
                }
            }

            var canvas = realCi.GetComponentInChildren<Canvas>(true);
            RectTransform canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : null;
            if (canvas != null)
            {
                canvas.gameObject.SetActive(true);
                _realCIRawImage = realCi.transform.Find("Canvas/RawImage")?.GetComponent<RawImage>()
                    ?? canvas.GetComponentInChildren<RawImage>(true);
                if (_realCIRawImage != null)
                {
                    _realCIRawImage.gameObject.SetActive(true);
                    if (main.RealCI != null)
                        _realCIRawImage.color = main.RealCI.BackgroundColor;
                }

                RealCIText = realCi.transform.Find("Canvas/Text (TMP)")?.GetComponent<TextMeshProUGUI>()
                    ?? canvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (RealCIText != null)
                {
                    RealCIText.gameObject.SetActive(true);
                    var utopium = FindUtopiumFont();
                    if (utopium != null) RealCIText.font = utopium;
                    RealCIText.color = Color.white;
                    RealCIText.richText = true;
                    RealCIText.alignment = TextAlignmentOptions.TopLeft;
                    RealCIText.enableWordWrapping = true;
                    RealCIText.overflowMode = TextOverflowModes.Truncate;
                    RealCIText.fontSize = 56f;
                    RealCIText.lineSpacing = 6f;
                    var textRect = RealCIText.rectTransform;
                    textRect.anchorMin = new Vector2(0.03f, 0.03f);
                    textRect.anchorMax = new Vector2(0.97f, 0.97f);
                    textRect.pivot = new Vector2(0.5f, 0.5f);
                    textRect.offsetMin = Vector2.zero;
                    textRect.offsetMax = Vector2.zero;
                    if (main.RealCI != null)
                        RealCIText.text = main.RealCI.CurrentText;
                }

                if (isOverlay && _modernScreen != null && canvasRect != null)
                {
                    RectTransform modernRect = _modernScreen.GetComponent<RectTransform>();
                    if (modernRect != null)
                    {
                        canvasRect.SetParent(realCi.transform, false);
                        canvasRect.position = modernRect.position;
                        canvasRect.rotation = modernRect.rotation;

                        Vector3[] modernCorners = new Vector3[4];
                        Vector3[] realCorners = new Vector3[4];
                        modernRect.GetWorldCorners(modernCorners);
                        canvasRect.GetWorldCorners(realCorners);

                        float targetW = Vector3.Distance(modernCorners[0], modernCorners[3]);
                        float targetH = Vector3.Distance(modernCorners[0], modernCorners[1]);
                        float curW = Vector3.Distance(realCorners[0], realCorners[3]);
                        float curH = Vector3.Distance(realCorners[0], realCorners[1]);

                        if (curW > 0.0001f && curH > 0.0001f)
                        {
                            Vector3 ls = canvasRect.localScale;
                            canvasRect.localScale = new Vector3(ls.x * (targetW / curW), ls.y * (targetH / curH), ls.z);
                        }

                        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                        GameObject backing = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        backing.name = $"{gameObject.scene.name}_RealCIBacking";
                        Destroy(backing.GetComponent<Collider>());
                        backing.transform.position = canvasRect.position + canvasRect.forward * 0.002f;
                        backing.transform.rotation = canvasRect.rotation;
                        backing.transform.localScale = new Vector3(targetW, targetH, 1f);
                        backing.transform.SetParent(realCi.transform, true);

                        if (unlitShader != null)
                        {
                            var jetBlack = new Color(0.015f, 0.015f, 0.018f, 1f);
                            var backingMat = new Material(unlitShader);
                            if (backingMat.HasProperty("_Color")) backingMat.SetColor("_Color", jetBlack);
                            if (backingMat.HasProperty("_BaseColor")) backingMat.SetColor("_BaseColor", jetBlack);
                            backing.GetComponent<MeshRenderer>().material = backingMat;
                        }
                    }
                }
            }

            RealCIMonitor = realCi;
        }

        public void UpdateRealCIScreen(string text, Color? bgColor = null)
        {
            if (text != null && RealCIText != null)
            {
                RealCIText.text = text;
            }
            if (bgColor.HasValue && _realCIRawImage != null)
            {
                _realCIRawImage.color = bgColor.Value;
            }
        }

        private static TMP_FontAsset FindUtopiumFont()
        {
            if (_cachedUtopiumFont != null) return _cachedUtopiumFont;
            foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (f != null && f.name.IndexOf("Utopium", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _cachedUtopiumFont = f;
                    return _cachedUtopiumFont;
                }
            }
            return null;
        }

        private static TextAlignmentOptions MapAlignment(TextAnchor anchor) => anchor switch
        {
            TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
            TextAnchor.UpperCenter => TextAlignmentOptions.Top,
            TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
            TextAnchor.MiddleLeft => TextAlignmentOptions.Left,
            TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
            TextAnchor.MiddleRight => TextAlignmentOptions.Right,
            TextAnchor.LowerLeft => TextAlignmentOptions.BottomLeft,
            TextAnchor.LowerCenter => TextAlignmentOptions.Bottom,
            TextAnchor.LowerRight => TextAlignmentOptions.BottomRight,
            _ => TextAlignmentOptions.TopLeft
        };

        private static TextMeshProUGUI UpgradeToTMP(Text legacyText, TMP_FontAsset font)
        {
            GameObject tmpObj = new($"{legacyText.name}_TMP", typeof(RectTransform));
            tmpObj.transform.SetParent(legacyText.transform, false);

            var rt = tmpObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = tmpObj.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                    tmp.fontSharedMaterial = font.material;
            }
            tmp.text = legacyText.text;
            tmp.fontSize = legacyText.fontSize > 0 ? legacyText.fontSize : 24f;
            tmp.color = legacyText.color;
            tmp.alignment = MapAlignment(legacyText.alignment);
            tmp.richText = true;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;

            legacyText.enabled = false;
            return tmp;
        }

        private static Texture2D GetOrCreateCILogoTexture(Color bg)
        {
            if (_ciLogoTex != null) return _ciLogoTex;

            const int w = 128;
            const int h = 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = bg;

            void FillRect(int x0, int y0, int x1, int y1, Color c)
            {
                for (int y = y0; y <= y1; y++)
                {
                    if (y < 0 || y >= h) continue;
                    int row = y * w;
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x >= 0 && x < w) pixels[row + x] = c;
                    }
                }
            }

            // Centered bold pixel letter 'C' (x: 38..61, y: 10..37)
            FillRect(38, 10, 42, 37, Color.white);
            FillRect(38, 33, 61, 37, Color.white);
            FillRect(38, 10, 61, 14, Color.white);

            // Centered bold pixel letter 'I' (x: 72..89, y: 10..37)
            FillRect(72, 33, 89, 37, Color.white);
            FillRect(78, 10, 83, 37, Color.white);
            FillRect(72, 10, 89, 14, Color.white);

            tex.SetPixels(pixels);
            tex.Apply(false, false);
            _ciLogoTex = tex;
            return _ciLogoTex;
        }

        public void ApplyLayoutMode(bool classic)
        {
            ApplyLayoutMode(classic ? Behaviours.Main.MonitorTheme.ClassicCI : Behaviours.Main.MonitorTheme.MonkeOS);
        }

        public void ApplyLayoutMode(Behaviours.Main.MonitorTheme theme)
        {
            bool useClassic = theme == Behaviours.Main.MonitorTheme.ClassicCI && ClassicMonitor != null;
            bool useRealCI = theme == Behaviours.Main.MonitorTheme.RealCI && RealCIMonitor != null;
            bool useModern = !useClassic && !useRealCI;

            if (_modernModel != null) _modernModel.SetActive(useModern && !Behaviours.Main.IsOverlayMonitorScene(gameObject.scene.name));
            if (_modernScreen != null) _modernScreen.SetActive(useModern);
            if (ClassicMonitor != null) ClassicMonitor.SetActive(useClassic);
            if (RealCIMonitor != null) RealCIMonitor.SetActive(useRealCI);

            if (useClassic)
            {
                RenderClassicScreen();
            }
            else if (useRealCI)
            {
                var main = Singleton<Main>.Instance;
                if (main?.RealCI != null)
                    UpdateRealCIScreen(main.RealCI.CurrentText, main.RealCI.BackgroundColor);
            }
            else if (Singleton<Main>.Instance != null && !Singleton<Main>.Instance.InStartupMenu)
            {
                UpdateScreen();
                UpdateNavigation();
            }
        }

        private static TextMeshProUGUI CreateOutdatedBadge(Transform parent, TMP_FontAsset font, float fontSize, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject badgeObj = new("OutdatedBadge", typeof(RectTransform));
            badgeObj.transform.SetParent(parent, false);
            badgeObj.transform.SetAsLastSibling();

            var rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(1f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = badgeObj.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                    tmp.fontSharedMaterial = font.material;
            }
            tmp.text = "OUTDATED";
            tmp.fontSize = fontSize;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = fontSize;
            tmp.color = OutdatedRed;
            tmp.alignment = TextAlignmentOptions.TopRight;
            tmp.richText = true;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;

            badgeObj.SetActive(UpdateChecker.AnyUpdateAvailable);
            return tmp;
        }

        private static string GetStartupUpdateBanner()
        {
            if (!UpdateChecker.HasAnyUpdateBanner) return string.Empty;

            var sb = new System.Text.StringBuilder();
            if (UpdateChecker.IsOutdated)
            {
                if (UpdateChecker.IsUpdating || UpdateChecker.UpdateCompleted || !string.IsNullOrEmpty(UpdateChecker.StatusMessage))
                    sb.Append($"\n<color=#9be68a>{UpdateChecker.StatusMessage}</color>");
                else
                    sb.Append($"\n<color=#ff4444>UPDATE AVAILABLE: v{UpdateChecker.LatestVersion}</color>\n<color=#ffdd55>Press [OPTION 4] to update  |  Any other key to skip</color>");
            }

            if (UpdateChecker.GorillaLibOutdated || UpdateChecker.GorillaLibMissing)
            {
                if (UpdateChecker.IsUpdatingGorillaLib || UpdateChecker.GorillaLibUpdateCompleted || !string.IsNullOrEmpty(UpdateChecker.GorillaLibStatusMessage))
                    sb.Append($"\n<color=#9be68a>{UpdateChecker.GorillaLibStatusMessage}</color>");
                else if (UpdateChecker.GorillaLibMissing)
                    sb.Append($"\n<color=#ff4444>GORILLALIBRARY IS NOT INSTALLED!</color>\n<color=#ffffff>GorillaLibrary is crucial for MonkeOS.</color>\n<color=#ffdd55>Install v{UpdateChecker.GorillaLibLatestVersion}? [OPTION 3] Yes  |  Any other key to Skip</color>");
                else
                    sb.Append($"\n<color=#ff4444>GORILLALIBRARY UPDATE: v{UpdateChecker.GorillaLibLatestVersion}</color>\n<color=#ffdd55>Press [OPTION 3] to update GorillaLib  |  Any other key to skip</color>");
            }

            return sb.ToString();
        }

        public void RefreshUpdateUI()
        {
            bool showOutdated = UpdateChecker.AnyUpdateAvailable &&
                (Singleton<Main>.Instance == null || Singleton<Main>.Instance.InStartupMenu);
            if (_modernOutdatedBadge != null)
                _modernOutdatedBadge.gameObject.SetActive(showOutdated);
            if (_classicOutdatedBadge != null)
                _classicOutdatedBadge.gameObject.SetActive(showOutdated);

            if (Singleton<Main>.Instance != null && Singleton<Main>.Instance.InStartupMenu)
            {
                UpdateStartupMenu();
            }
        }

        public void Update()
        {
            if (GTAppState.isQuitting) return;

            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _currentFps = Mathf.RoundToInt(_fpsFrames / _fpsTimer);
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }

            if (_updateStateDirty)
            {
                _updateStateDirty = false;
                RefreshUpdateUI();
            }

            if (Singleton<Main>.Instance.InStartupMenu)
            {
                UpdateStartupMenu();
            }
            else
            {
                UpdateMainMenu();
            }
        }

        private void UpdateStartupMenu()
        {
            DateTime now = DateTime.Now;

            StartupTimeHeader.text = now.ToString("hh:mm");
            StartupDateHeader.text = now.ToString("dddd, MMMM d");

            NetworkRegionInfo[] regionData = (NetworkRegionInfo[])AccessTools.Field(typeof(NetworkSystemPUN), "regionData").GetValue(NetworkSystem.Instance);

            int recentUserBans = (int)AccessTools.Field(typeof(GorillaNetworking.GorillaComputer), "usersBanned").GetValue(ComputerUtils.Computer);

            int globalPlayerCount = regionData == null || regionData.Length == 0 ? 0 : regionData.Select(rd => rd.playersInRegion).Sum();

            string pingStr = PhotonNetwork.IsConnected ? $"{PhotonNetwork.GetPing()}ms" : "--";
            string roomStr = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null
                ? $"{PhotonNetwork.CurrentRoom.Name} ({PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers})"
                : "Not in Room";
            string statsLine = $"\n<color=#a8d8ff>FPS: {_currentFps}  |  Ping: {pingStr}  |  Room: {roomStr}</color>";

            StartupLabel.text = $"Players Online: {globalPlayerCount:n0} - Recent Bans: {recentUserBans:n0}{statsLine}{(isSafeAccount ? "\n<color=red>Managed Account: Some settings may be disabled</color>" : "")}{GetStartupUpdateBanner()}";

            if (Singleton<Main>.Instance != null && Singleton<Main>.Instance.IsClassicMode && ClassicText != null)
            {
                RenderClassicScreen();
            }
        }

        private void UpdateMainMenu()
        {
            if (_currentSelectionIndex.HasValue && _textGlowValue > 0)
            {
                var sel = FunctionLineText.ElementAtOrDefault(_currentSelectionIndex.Value % Constants.PageCapacity);
                if (sel != null)
                    sel.color = Color.Lerp(AccentOrange, Color.white, _textGlowValue * 0.35f);
                _textGlowValue = Mathf.MoveTowards(_textGlowValue, 0f, 3f * Time.deltaTime);
            }

            if (Time.realtimeSinceStartup > _lastAutoRefresh + 1f)
            {
                UpdateScreen(null);
            }
        }

        public void RevealStartup(bool startup)
        {
            Logging.Info($"RevealStartup ({startup})");

            Singleton<Main>.Instance.InStartupMenu = startup;
            ActivateMenuObjects(startup);
            RefreshUpdateUI();
        }

        public void UpdateWallpaper(Sprite sprite)
        {
            if (sprite == null)
            {
                Logging.Error("Null wallpaper sprite");
                return;
            }

            Backdrop.sprite = sprite;
        }

        public void ApplyAppearance(Sprite wallpaper, Color screenColor, bool useSolidScreenColor)
        {
            if (_classicRawImage != null)
                _classicRawImage.color = screenColor;

            if (Backdrop != null)
            {
                if (useSolidScreenColor)
                {
                    Backdrop.sprite = null;
                    Backdrop.color = screenColor;
                }
                else
                {
                    if (wallpaper != null) Backdrop.sprite = wallpaper;
                    Backdrop.color = Color.white;
                }
            }
        }

        public void ActivateMenuObjects(bool useStartupMenu)
        {
            StartupMenu.SetActive(useStartupMenu);
            MainMenu.SetActive(!useStartupMenu);
        }

        public void UpdateScreen(string content = null)
        {
            var main = Singleton<Main>.Instance;
            if (main != null && main.IsRealCIMode)
            {
                _lastAutoRefresh = Time.realtimeSinceStartup;
                main.RealCI?.RefreshActiveMonkeOSScreen(content);
                return;
            }
            if (main != null && main.IsClassicMode)
            {
                _lastAutoRefresh = Time.realtimeSinceStartup;
                RenderClassicScreen(content);
                return;
            }

            if (StartupMenu.activeSelf) return;

            _lastAutoRefresh = Time.realtimeSinceStartup;

            var functionOverride = main.ScreenOverride;

            if (functionOverride != null)
            {
                Logging.Info("Database.FunctionOverride");

                Main.text = functionOverride.Content;
                Summary.text = $"{functionOverride.Title} - {functionOverride.Summary}";

                return;
            }

            var function = main.ActiveScreen;
            if (function == null) return;

            Main.text = content ?? function.GetContent();
            Summary.text = $"{function.Title} - {function.Summary}";
        }

        private void RenderClassicScreen(string contentOverride = null)
        {
            if (ClassicText == null) return;
            var main = Singleton<Main>.Instance;
            if (main == null) return;

            string bar = "<color=#ffffff25>" + new string('-', 44) + "</color>";
            var sb = new StringBuilder();

            if (main.ScreenOverride != null)
            {
                sb.AppendLine("<align=\"center\">" + bar);
                sb.AppendLine($"<color=#ed6540>{main.ScreenOverride.Title}</color>");
                sb.AppendLine(bar + "</align>");
                sb.AppendLine(main.ScreenOverride.Summary);
                sb.AppendLine();
                sb.AppendLine(main.ScreenOverride.Content);
                ClassicText.text = sb.ToString();
                return;
            }

            if (main.InStartupMenu)
            {
                sb.AppendLine("<align=\"center\">" + bar);
                sb.AppendLine($"<color=#ed6540>{Constants.Name}</color> - v{Constants.Version}");
                sb.AppendLine("by <color=#9be68a>Brady</color>");
                sb.AppendLine(bar + "</align>");
                sb.AppendLine();
                if (StartupTimeHeader != null && !string.IsNullOrEmpty(StartupTimeHeader.text))
                    sb.AppendLine($"{StartupTimeHeader.text}  -  {StartupDateHeader?.text}");
                if (StartupLabel != null && !string.IsNullOrEmpty(StartupLabel.text))
                    sb.AppendLine(StartupLabel.text);
                else if (UpdateChecker.HasAnyUpdateBanner)
                    sb.AppendLine(GetStartupUpdateBanner().TrimStart('\n'));
                sb.AppendLine();
                if (!UpdateChecker.HasAnyUpdateBanner)
                    sb.AppendLine("<color=#ffffff80>Press any key to continue...</color>");
                ClassicText.text = sb.ToString();
                return;
            }

            if (main.ClassicState == Behaviours.Main.ClassicMenuState.MainMenu)
            {
                var entries = main.GetClassicMainEntries();
                int totalPages = Mathf.Max(1, Mathf.CeilToInt(entries.Count / (float)Constants.PageCapacity));
                int sel = Mathf.Clamp(main.ClassicMenuIndex, 0, Mathf.Max(0, entries.Count - 1));
                int page = sel / Constants.PageCapacity;
                int start = page * Constants.PageCapacity;
                int end = Mathf.Min(entries.Count, start + Constants.PageCapacity);

                sb.AppendLine("<align=\"center\">" + bar);
                sb.AppendLine($"<color=#ed6540>{Constants.Name}</color> - v{Constants.Version}");
                sb.AppendLine("by <color=#9be68a>Brady</color>");
                sb.AppendLine(bar + "</align>");

                for (int i = start; i < end; i++)
                {
                    string prefix = i == sel ? "<color=#ed6540>></color> " : "  ";
                    sb.AppendLine(prefix + entries[i].Label);
                }

                for (int pad = end - start; pad < Constants.PageCapacity; pad++)
                    sb.AppendLine();

                sb.Append($"<color=#ffffff50><align=\"right\"><margin-right=2em>Page {page + 1} / {totalPages}</margin></align></color>");
                ClassicText.text = sb.ToString();
                return;
            }

            if (main.ClassicState == Behaviours.Main.ClassicMenuState.GameSettings)
            {
                var gsScreens = main.GetClassicGameSettingsScreens();
                int totalPages = Mathf.Max(1, Mathf.CeilToInt(gsScreens.Count / (float)Constants.PageCapacity));
                int sel = Mathf.Clamp(main.ClassicSubMenuIndex, 0, Mathf.Max(0, gsScreens.Count - 1));
                int page = sel / Constants.PageCapacity;
                int start = page * Constants.PageCapacity;
                int end = Mathf.Min(gsScreens.Count, start + Constants.PageCapacity);

                sb.AppendLine("<align=\"center\">" + bar);
                sb.AppendLine("<color=#ed6540>Game Settings</color>");
                sb.AppendLine("<color=#ffffff60>[ENTER] Open   [DELETE] Back</color>");
                sb.AppendLine(bar + "</align>");

                for (int i = start; i < end; i++)
                {
                    string prefix = i == sel ? "<color=#ed6540>></color> " : "  ";
                    sb.AppendLine(prefix + gsScreens[i].Title);
                }

                for (int pad = end - start; pad < Constants.PageCapacity; pad++)
                    sb.AppendLine();

                sb.Append($"<color=#ffffff50><align=\"right\"><margin-right=2em>Page {page + 1} / {totalPages}</margin></align></color>");
                ClassicText.text = sb.ToString();
                return;
            }

            // ClassicState == ActiveView
            var active = main.ActiveScreen;
            if (active == null) return;
            sb.AppendLine("<align=\"center\">" + bar);
            sb.AppendLine($"<color=#ed6540>{active.Title}</color>");
            if (!string.IsNullOrEmpty(active.Summary))
                sb.AppendLine($"<color=#ffffff70>{active.Summary}</color>");
            sb.AppendLine(bar + "</align>");
            sb.AppendLine(contentOverride ?? active.GetContent());
            ClassicText.text = sb.ToString();
        }

        public void UpdateNavigation()
        {
            var main = Singleton<Main>.Instance;
            if (main != null && main.IsRealCIMode)
            {
                _lastAutoRefresh = Time.realtimeSinceStartup;
                main.RealCI?.RefreshActiveMonkeOSScreen(null);
                return;
            }
            if (main != null && main.IsClassicMode)
            {
                RenderClassicScreen();
                return;
            }

            if (StartupMenu.activeSelf || main == null || !main.ActiveScreenIndex.HasValue) return;

            if (Singleton<Main>.Instance.ScreenOverride != null)
            {
                FunctionLineText.ForEach(text => text.text = "");

                FunctionPage.text = "";

                FunctionArrows.enabled = false;

                return;
            }

            IEnumerable<string> functionNames = Singleton<Main>.Instance.ScreenRegistry.Select(function => function.Title).Skip(Mathf.FloorToInt(Singleton<Main>.Instance.ActiveScreenIndex.Value / (float)Constants.PageCapacity) * Constants.PageCapacity).Take(Constants.PageCapacity);

            int functionCount = functionNames.Count();

            int currentSelectionIndex = Singleton<Main>.Instance.ActiveScreenIndex.Value % Constants.PageCapacity;

            if (!_currentSelectionIndex.HasValue || _currentSelectionIndex.Value != Singleton<Main>.Instance.ActiveScreenIndex.Value)
            {
                _currentSelectionIndex = Singleton<Main>.Instance.ActiveScreenIndex.Value;
                _textGlowValue = 1f;
            }

            for (int i = 0; i < Constants.PageCapacity; i++)
            {
                TextMeshProUGUI text = FunctionLineText.ElementAtOrDefault(i);

                if (text == null)
                {
                    Logging.Warning($"Function text at position {i} is null");
                    continue;
                }

                if (i >= functionCount)
                {
                    text.text = "";
                    text.color = Color.white;
                    continue;
                }

                text.text = functionNames.ElementAt(i);

                if (text != FunctionLineText[_currentSelectionIndex.Value % Constants.PageCapacity])
                {
                    text.color = Color.white;
                    continue;
                }

                text.color = AccentOrange;

                FunctionArrows.enabled = true;
                if (_functionArrowsRoot != null && text.transform.parent != null)
                {
                    _functionArrowsRoot.localPosition = new Vector3(_functionArrowsRoot.localPosition.x, text.transform.parent.localPosition.y + 0.280f, 0f);
                }
            }

            FunctionPage.text = $"Page {Mathf.FloorToInt(Singleton<Main>.Instance.ActiveScreenIndex.Value / (float)Constants.PageCapacity) + 1}/{Mathf.CeilToInt(Singleton<Main>.Instance.ScreenRegistry.Count / (float)Constants.PageCapacity)}";
        }
    }
}
