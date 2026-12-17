using BepInEx;
using BepInEx.Bootstrap;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GorillaComputer.Screens
{
    internal class MonkeForgeScreen : ComputerScreen
    {
        public override string Title => "MonkeForge";
        public override string Summary => "[1/2] Mod | [3/4] Page | [ENTER] Download & Apply\n[OPT 1] Sort | [OPT 2] Refresh | [OPT 3] Uninstall";

        private class ForgeMod
        {
            public string Guid;
            public string Name;
            public string Author;
            public string Version;
            public int Downloads;
            public bool Gated;
            public int PriceCents;
            public string ShortDesc;
        }

        private static readonly string[] SortModes = ["newest", "downloads", "updated", "installed"];
        private int _sortIndex = 0;
        private int _page = 1;
        private int _selectedIndex = 0;

        private readonly List<ForgeMod> _mods = [];
        private readonly HashSet<string> _loadedInSession = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> _sessionVersions = new(StringComparer.OrdinalIgnoreCase);

        private bool _isLoadingList = false;
        private bool _isDownloading = false;
        private string _statusMessage = "Loading MonkeForge catalog...";

        private static string PluginsRoot => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), ".."));
        private static string MonkeForgeRoot => Path.Combine(PluginsRoot, "MonkeForge");

        public void Start()
        {
            Directory.CreateDirectory(MonkeForgeRoot);
            StartCoroutine(FetchModList());
        }

        private static string SanitizeFolderName(string guid)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) guid = guid.Replace(c, '_');
            return guid;
        }

        private bool IsInstalled(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return false;
            if (Chainloader.PluginInfos.ContainsKey(guid) || _loadedInSession.Contains(guid)) return true;
            string dir = Path.Combine(MonkeForgeRoot, SanitizeFolderName(guid));
            return Directory.Exists(dir) && Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories).Length > 0;
        }

        private string GetInstalledVersion(string guid)
        {
            if (string.IsNullOrEmpty(guid)) return null;
            if (_sessionVersions.TryGetValue(guid, out string sv)) return sv;
            if (Chainloader.PluginInfos.TryGetValue(guid, out var info) && info?.Metadata?.Version != null)
                return info.Metadata.Version.ToString();
            return null;
        }

        private bool IsUpdateAvailable(ForgeMod mod)
        {
            if (mod == null) return false;
            string localStr = GetInstalledVersion(mod.Guid);
            if (string.IsNullOrEmpty(localStr) || string.IsNullOrEmpty(mod.Version)) return false;
            if (Version.TryParse(localStr.Trim().TrimStart('v', 'V'), out var localVer) &&
                Version.TryParse(mod.Version.Trim().TrimStart('v', 'V'), out var remoteVer))
            {
                return remoteVer > localVer;
            }
            return false;
        }

        private static string FormatShortDesc(string rawDesc)
        {
            if (string.IsNullOrEmpty(rawDesc)) return string.Empty;
            string clean = rawDesc.Replace("\r", " ").Replace("\n", " ").Replace("#", "").Replace("*", "").Trim();
            return clean.Length > 70 ? clean.Substring(0, 70) + "..." : clean;
        }

        private IEnumerator FetchInstalledMods()
        {
            _statusMessage = "Checking installed mods on MonkeForge...";
            UpdateScreen();

            var candidateGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string guid in Chainloader.PluginInfos.Keys)
                candidateGuids.Add(guid);
            foreach (string guid in _loadedInSession)
                candidateGuids.Add(guid);
            if (Directory.Exists(MonkeForgeRoot))
            {
                foreach (string dir in Directory.GetDirectories(MonkeForgeRoot))
                    candidateGuids.Add(Path.GetFileName(dir));
            }

            _mods.Clear();
            int checkedCount = 0;

            foreach (string guid in candidateGuids)
            {
                if (checkedCount >= 15) break;
                if (string.IsNullOrWhiteSpace(guid)) continue;
                checkedCount++;

                string detailUrl = $"https://monkeforge.org/api/v1/mods/{Uri.EscapeDataString(guid)}";
                using var req = UnityWebRequest.Get(detailUrl);
                req.timeout = 8;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success) continue;

                try
                {
                    var item = JObject.Parse(req.downloadHandler.text);
                    _mods.Add(new ForgeMod
                    {
                        Guid = item["guid"]?.ToString() ?? guid,
                        Name = item["name"]?.ToString() ?? guid,
                        Author = item["author"]?["name"]?.ToString() ?? "Unknown",
                        Version = item["current_version"]?.ToString() ?? "?",
                        Downloads = item["downloads"]?.Value<int>() ?? 0,
                        Gated = item["gated"]?.Value<bool>() ?? false,
                        PriceCents = item["price_cents"]?.Value<int>() ?? 0,
                        ShortDesc = FormatShortDesc(item["description"]?.ToString())
                    });
                }
                catch { }
            }

            _selectedIndex = 0;
            _statusMessage = _mods.Count > 0
                ? $"<color=green>Found {_mods.Count} installed MonkeForge mod(s)</color>"
                : "No installed MonkeForge mods found.";
            _isLoadingList = false;
            UpdateScreen();
        }

        private IEnumerator FetchModList()
        {
            if (_isLoadingList) yield break;
            _isLoadingList = true;
            string sort = SortModes[_sortIndex];

            if (sort == "installed")
            {
                yield return FetchInstalledMods();
                yield break;
            }

            _statusMessage = $"Loading page {_page} ({sort})...";
            UpdateScreen();

            string url = $"https://monkeforge.org/api/v1/mods?sort={sort}&page={_page}&limit=12";
            using var req = UnityWebRequest.Get(url);
            req.timeout = 15;
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                _statusMessage = $"<color=red>Failed to fetch: {req.error}</color>";
                _isLoadingList = false;
                UpdateScreen();
                yield break;
            }

            try
            {
                var root = JObject.Parse(req.downloadHandler.text);
                var items = root["items"] as JArray;
                _mods.Clear();

                if (items != null)
                {
                    foreach (var item in items)
                    {
                        string rawDesc = item["description"]?.ToString() ?? "";
                        rawDesc = rawDesc.Replace("\r", " ").Replace("\n", " ").Replace("#", "").Replace("*", "").Trim();
                        if (rawDesc.Length > 70) rawDesc = rawDesc.Substring(0, 70) + "...";

                        _mods.Add(new ForgeMod
                        {
                            Guid = item["guid"]?.ToString() ?? "",
                            Name = item["name"]?.ToString() ?? "Unknown",
                            Author = item["author"]?["name"]?.ToString() ?? "Unknown",
                            Version = item["current_version"]?.ToString() ?? "?",
                            Downloads = item["downloads"]?.Value<int>() ?? 0,
                            Gated = item["gated"]?.Value<bool>() ?? false,
                            PriceCents = item["price_cents"]?.Value<int>() ?? 0,
                            ShortDesc = rawDesc
                        });
                    }
                }

                _selectedIndex = 0;
                _statusMessage = _mods.Count > 0
                    ? $"<color=green>Loaded {_mods.Count} mods (Page {_page})</color>"
                    : "No mods found on this page.";
            }
            catch (Exception ex)
            {
                Logging.Error($"[MonkeForge] Parse error: {ex}");
                _statusMessage = $"<color=red>Parse error: {ex.Message}</color>";
            }

            _isLoadingList = false;
            UpdateScreen();
        }

        private IEnumerator DownloadAndApplyMod(ForgeMod mod)
        {
            if (_isDownloading || mod == null) yield break;

            if (mod.Gated || mod.PriceCents > 0)
            {
                _statusMessage = "<color=yellow>Paid/gated mod - download on monkeforge.org</color>";
                UpdateScreen();
                yield break;
            }

            _isDownloading = true;
            _statusMessage = $"Fetching release for {mod.Name}...";
            UpdateScreen();

            string detailUrl = $"https://monkeforge.org/api/v1/mods/{Uri.EscapeDataString(mod.Guid)}";
            using var detailReq = UnityWebRequest.Get(detailUrl);
            detailReq.timeout = 15;
            yield return detailReq.SendWebRequest();

            if (detailReq.result != UnityWebRequest.Result.Success)
            {
                _statusMessage = $"<color=red>Detail fetch failed: {detailReq.error}</color>";
                _isDownloading = false;
                UpdateScreen();
                yield break;
            }

            string downloadUrl = null;
            string filename = null;
            string kind = null;

            try
            {
                var detail = JObject.Parse(detailReq.downloadHandler.text);
                var releases = detail["releases"] as JArray;
                var latest = releases?.FirstOrDefault();
                var dlList = latest?["downloads_by_loader"]?["bepinex5"] as JArray
                          ?? latest?["downloads"] as JArray;

                var chosen = dlList?.FirstOrDefault(d =>
                    string.Equals(d["loader"]?.ToString(), "bepinex5", StringComparison.OrdinalIgnoreCase))
                    ?? dlList?.FirstOrDefault();

                if (chosen != null)
                {
                    downloadUrl = chosen["url"]?.ToString();
                    filename = chosen["filename"]?.ToString();
                    kind = chosen["kind"]?.ToString();
                }
            }
            catch (Exception ex)
            {
                _statusMessage = $"<color=red>Release parse error: {ex.Message}</color>";
                _isDownloading = false;
                UpdateScreen();
                yield break;
            }

            if (string.IsNullOrEmpty(downloadUrl))
            {
                _statusMessage = "<color=red>No BepInEx 5 download found</color>";
                _isDownloading = false;
                UpdateScreen();
                yield break;
            }

            if (string.IsNullOrEmpty(filename))
            {
                filename = SanitizeFolderName(mod.Guid) + (string.Equals(kind, "zip", StringComparison.OrdinalIgnoreCase) ? ".zip" : ".dll");
            }

            _statusMessage = $"Downloading {filename}...";
            UpdateScreen();

            using var dlReq = UnityWebRequest.Get(downloadUrl);
            dlReq.timeout = 30;
            yield return dlReq.SendWebRequest();

            if (dlReq.result != UnityWebRequest.Result.Success)
            {
                _statusMessage = $"<color=red>Download failed: {dlReq.error}</color>";
                _isDownloading = false;
                UpdateScreen();
                yield break;
            }

            try
            {
                string modDir = Path.Combine(MonkeForgeRoot, SanitizeFolderName(mod.Guid));
                Directory.CreateDirectory(modDir);

                byte[] bytes = dlReq.downloadHandler.data;
                List<string> dllPaths = [];

                if (filename.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "zip", StringComparison.OrdinalIgnoreCase))
                {
                    string tempZip = Path.Combine(modDir, "_download.zip");
                    File.WriteAllBytes(tempZip, bytes);
                    using (var archive = ZipFile.OpenRead(tempZip))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name)) continue;
                            string destPath = Path.GetFullPath(Path.Combine(modDir, entry.FullName));
                            if (!destPath.StartsWith(Path.GetFullPath(modDir), StringComparison.OrdinalIgnoreCase)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                            BackupLockedFile(destPath);
                            entry.ExtractToFile(destPath, true);
                        }
                    }
                    File.Delete(tempZip);
                    dllPaths.AddRange(Directory.GetFiles(modDir, "*.dll", SearchOption.AllDirectories));
                }
                else
                {
                    string dllPath = Path.Combine(modDir, filename);
                    BackupLockedFile(dllPath);
                    File.WriteAllBytes(dllPath, bytes);
                    dllPaths.Add(dllPath);
                }

                int loadedCount = 0;
                int alreadyLoaded = 0;

                foreach (string dllPath in dllPaths)
                {
                    int res = HotLoadPluginDll(dllPath, mod.Guid);
                    if (res > 0) loadedCount += res;
                    else if (res == -1) alreadyLoaded++;
                }

                _loadedInSession.Add(mod.Guid);
                if (!string.IsNullOrEmpty(mod.Version))
                    _sessionVersions[mod.Guid] = mod.Version;

                if (loadedCount > 0)
                {
                    _statusMessage = $"<color=green>Installed & APPLIED LIVE: {mod.Name}!</color>";
                }
                else if (alreadyLoaded > 0)
                {
                    _statusMessage = $"<color=yellow>Updated {mod.Name} (already loaded; restart for update)</color>";
                }
                else
                {
                    _statusMessage = $"<color=green>Installed {mod.Name} (library / restart to activate)</color>";
                }
            }
            catch (Exception ex)
            {
                Logging.Error($"[MonkeForge] Install/load error for {mod.Name}: {ex}");
                _statusMessage = $"<color=red>Error: {ex.Message}</color>";
            }

            _isDownloading = false;
            UpdateScreen();
        }

        private static void BackupLockedFile(string filePath)
        {
            if (!File.Exists(filePath)) return;
            string oldPath = filePath + ".old";
            try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
            try { File.Move(filePath, oldPath); } catch { }
        }

        private int HotLoadPluginDll(string dllPath, string fallbackGuid)
        {
            if (Chainloader.PluginInfos.ContainsKey(fallbackGuid)) return -1;

            Assembly asm = Assembly.LoadFrom(dllPath);
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException rtle) { types = rtle.Types.Where(t => t != null).ToArray(); }

            int started = 0;
            foreach (Type type in types)
            {
                if (type.IsAbstract || !typeof(BaseUnityPlugin).IsAssignableFrom(type)) continue;

                var attr = type.GetCustomAttribute<BepInPlugin>();
                if (attr == null) continue;

                if (Chainloader.PluginInfos.ContainsKey(attr.GUID)) return -1;

                GameObject manager = Chainloader.ManagerObject;
                if (manager == null)
                {
                    manager = new GameObject("MonkeForge_HotLoadedPlugins");
                    DontDestroyOnLoad(manager);
                }

                Component comp = manager.AddComponent(type);
                if (comp != null)
                {
                    started++;
                    Logging.Info($"[MonkeForge] Hot-loaded live plugin: {attr.Name} ({attr.GUID}) v{attr.Version}");
                }
            }

            return started;
        }

        private void UninstallSelected()
        {
            if (_mods.Count == 0) return;
            var mod = _mods[_selectedIndex];
            string modDir = Path.Combine(MonkeForgeRoot, SanitizeFolderName(mod.Guid));
            if (Directory.Exists(modDir))
            {
                try
                {
                    Directory.Delete(modDir, true);
                    _loadedInSession.Remove(mod.Guid);
                    _statusMessage = $"<color=yellow>Removed {mod.Name} (restart to unload)</color>";
                }
                catch (Exception ex)
                {
                    _statusMessage = $"<color=red>In use - close game to delete: {ex.Message}</color>";
                }
            }
            else
            {
                _statusMessage = $"{mod.Name} is not in MonkeForge folder.";
            }
            UpdateScreen();
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            str.AppendLine($"MonkeForge | Page {_page} | Sort: {SortModes[_sortIndex].ToUpper()}");
            str.AppendLine(_statusMessage);
            str.AppendLine();

            if (_mods.Count == 0)
            {
                str.AppendLine(_isLoadingList ? "Fetching mods from monkeforge.org..." : "No mods loaded. Press [OPT 2] to refresh.");
                return str.ToString();
            }

            var sel = _mods[_selectedIndex];
            bool inst = IsInstalled(sel.Guid);
            string instVer = GetInstalledVersion(sel.Guid);
            bool upd = inst && IsUpdateAvailable(sel);
            string tag = upd
                ? $" <color=#ffdd55>[UPDATE v{instVer} -> v{sel.Version}]</color>"
                : inst
                    ? $" <color=green>[INSTALLED{(instVer != null ? $" v{instVer}" : "")}]</color>"
                    : (sel.Gated || sel.PriceCents > 0 ? " <color=yellow>[PAID]</color>" : "");

            str.AppendLine($"Selected [{_selectedIndex + 1}/{_mods.Count}]: {sel.Name}{tag}");
            str.AppendLine($"By: {sel.Author} | v{sel.Version} | {sel.Downloads:n0} DLs");
            if (!string.IsNullOrEmpty(sel.ShortDesc)) str.AppendLine(sel.ShortDesc);
            str.AppendLine();

            int start = Math.Max(0, Math.Min(_selectedIndex - 2, _mods.Count - 5));
            int end = Math.Min(_mods.Count, start + 5);
            for (int i = start; i < end; i++)
            {
                var m = _mods[i];
                string prefix = i == _selectedIndex ? "> " : "  ";
                bool mInst = IsInstalled(m.Guid);
                string mark = mInst && IsUpdateAvailable(m)
                    ? " <color=#ffdd55>[UPD]</color>"
                    : (mInst ? " <color=green>[ON]</color>" : "");
                str.AppendLine($"{prefix}{m.Name} (v{m.Version}){mark}");
            }

            return str.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            switch (key)
            {
                case KeyBinding.one:
                    if (_mods.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex - 1 + _mods.Count) % _mods.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.two:
                    if (_mods.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex + 1) % _mods.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.three:
                    if (_page > 1 && !_isLoadingList)
                    {
                        _page--;
                        StartCoroutine(FetchModList());
                    }
                    break;

                case KeyBinding.four:
                    if (!_isLoadingList)
                    {
                        _page++;
                        StartCoroutine(FetchModList());
                    }
                    break;

                case KeyBinding.enter:
                    if (_mods.Count > 0 && !_isDownloading)
                    {
                        StartCoroutine(DownloadAndApplyMod(_mods[_selectedIndex]));
                    }
                    break;

                case KeyBinding.option1:
                    if (!_isLoadingList)
                    {
                        _sortIndex = (_sortIndex + 1) % SortModes.Length;
                        _page = 1;
                        StartCoroutine(FetchModList());
                    }
                    break;

                case KeyBinding.option2:
                    if (!_isLoadingList) StartCoroutine(FetchModList());
                    break;

                case KeyBinding.option3:
                    UninstallSelected();
                    break;
            }
        }
    }
}
