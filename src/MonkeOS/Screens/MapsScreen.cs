using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GorillaComputer.Screens
{
    internal class MapsScreen : ComputerScreen
    {
        public override string Title => "Maps";
        public override string Summary => "[1/2] Browse | [ENTER] Load | [OPT 1] Unload\n[OPT 2] Refresh | [OPT 3] Teleport to Map";

        private class CustomMapEntry
        {
            public string FilePath;
            public string Name;
            public string Author;
            public string Description;
            public string BundleEntryName;
            public Texture2D PreviewTexture;
        }

        private readonly List<CustomMapEntry> _maps = [];
        private int _selectedIndex = 0;

        private AssetBundle _loadedBundle;
        private GameObject _loadedMapRoot;
        private GameObject _stumpPortal;
        private GameObject _returnPortal;
        private GameObject _previewOrb;
        private string _loadedSceneName;
        private Vector3 _currentMapSpawn = Vector3.zero;
        private bool _hasLoadedMap = false;
        private string _statusMessage = "Drop .map or .gtmap files into CustomMaps/";

        private static string MapsFolder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "CustomMaps");

        public void Awake()
        {
            RefreshMapList();
        }

        private void Update()
        {
            if (_previewOrb != null)
            {
                _previewOrb.transform.Rotate(Vector3.up, 25f * Time.deltaTime, Space.World);
            }
        }

        public void RefreshMapList()
        {
            _maps.Clear();
            Directory.CreateDirectory(MapsFolder);

            var files = Directory.GetFiles(MapsFolder, "*.map")
                .Concat(Directory.GetFiles(MapsFolder, "*.gtmap"))
                .OrderBy(Path.GetFileName);

            foreach (var file in files)
            {
                try
                {
                    using var zip = ZipFile.OpenRead(file);
                    var entry = new CustomMapEntry
                    {
                        FilePath = file,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Author = "Unknown",
                        Description = ""
                    };

                    var manifest = zip.GetEntry("manifest.json") ?? zip.GetEntry("package.json");
                    if (manifest != null)
                    {
                        using var sr = new StreamReader(manifest.Open());
                        string json = sr.ReadToEnd();

                        string parsedName = ExtractJsonString(json, "Name") ?? ExtractJsonString(json, "name");
                        string parsedAuthor = ExtractJsonString(json, "Author") ?? ExtractJsonString(json, "author");
                        string parsedDesc = ExtractJsonString(json, "Description") ?? ExtractJsonString(json, "description");

                        if (!string.IsNullOrEmpty(parsedName)) entry.Name = parsedName;
                        if (!string.IsNullOrEmpty(parsedAuthor)) entry.Author = parsedAuthor;
                        if (!string.IsNullOrEmpty(parsedDesc)) entry.Description = parsedDesc;
                    }

                    var previewEntry = zip.Entries.FirstOrDefault(e =>
                        e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        e.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
                    if (previewEntry != null)
                    {
                        using var ms = new MemoryStream();
                        using var s = previewEntry.Open();
                        s.CopyTo(ms);
                        var tex = new Texture2D(2, 2);
                        if (tex.LoadImage(ms.ToArray())) entry.PreviewTexture = tex;
                    }

                    var bundleEntry = zip.GetEntry("map")
                        ?? zip.Entries.OrderByDescending(e => e.Length).FirstOrDefault(e =>
                            !e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
                            !e.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) &&
                            !e.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));

                    if (bundleEntry != null)
                    {
                        entry.BundleEntryName = bundleEntry.FullName;
                        _maps.Add(entry);
                    }
                }
                catch (Exception ex)
                {
                    Logging.Error($"[MapsScreen] Failed reading {file}: {ex.Message}");
                }
            }

            if (_selectedIndex >= _maps.Count) _selectedIndex = 0;
        }

        private static string ExtractJsonString(string json, string key)
        {
            var m = Regex.Match(json, $"\"{key}\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }

        public void LoadSelectedMap()
        {
            if (_maps.Count == 0)
            {
                _statusMessage = "No .map or .gtmap files found!";
                UpdateScreen();
                return;
            }

            UnloadCurrentMap(false);

            var map = _maps[_selectedIndex];
            try
            {
                byte[] bundleBytes;
                using (var zip = ZipFile.OpenRead(map.FilePath))
                {
                    var bundleEntry = zip.GetEntry(map.BundleEntryName);
                    using var ms = new MemoryStream();
                    using var stream = bundleEntry.Open();
                    stream.CopyTo(ms);
                    bundleBytes = ms.ToArray();
                }

                _loadedBundle = AssetBundle.LoadFromMemory(bundleBytes);
                if (_loadedBundle == null)
                {
                    _statusMessage = $"<color=red>Failed to load bundle for {map.Name}</color>";
                    UpdateScreen();
                    return;
                }

                if (_loadedBundle.isStreamedSceneAssetBundle)
                {
                    string[] scenes = _loadedBundle.GetAllScenePaths();
                    if (scenes.Length > 0)
                    {
                        _loadedSceneName = Path.GetFileNameWithoutExtension(scenes[0]);
                        StartCoroutine(LoadSceneAndCreatePortal(map, _loadedSceneName));
                        _statusMessage = $"<color=yellow>Loading scene: {map.Name}...</color>";
                    }
                }
                else
                {
                    var prefabs = _loadedBundle.LoadAllAssets<GameObject>();
                    if (prefabs != null && prefabs.Length > 0)
                    {
                        _loadedMapRoot = Instantiate(prefabs[0]);
                        _loadedMapRoot.name = $"CustomMap_{map.Name}";
                        _loadedMapRoot.transform.position = new Vector3(0f, 150f, 0f);

                        _currentMapSpawn = ComputeBestSpawn([_loadedMapRoot], _loadedMapRoot.transform.position + Vector3.up * 2f);
                        _hasLoadedMap = true;
                        SpawnPortalsAndOrb(map, _currentMapSpawn);

                        _statusMessage = $"<color=green>Loaded: {map.Name} (Walk through portal!)</color>";
                    }
                    else
                    {
                        _statusMessage = $"<color=red>No GameObject found in {map.Name}</color>";
                    }
                }
            }
            catch (Exception ex)
            {
                Logging.Error($"[MapsScreen] Error loading {map.Name}: {ex}");
                _statusMessage = $"<color=red>Error: {ex.Message}</color>";
            }

            UpdateScreen();
        }

        private IEnumerator LoadSceneAndCreatePortal(CustomMapEntry map, string sceneName)
        {
            var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            while (op != null && !op.isDone) yield return null;

            Scene loadedScene = SceneManager.GetSceneByName(sceneName);
            Vector3 spawnPos = Vector3.up * 2f;

            if (loadedScene.IsValid())
            {
                spawnPos = ComputeBestSpawn(loadedScene.GetRootGameObjects(), spawnPos);
            }

            _currentMapSpawn = spawnPos;
            _hasLoadedMap = true;
            SpawnPortalsAndOrb(map, spawnPos);
            _statusMessage = $"<color=green>Loaded: {map.Name} (Walk through portal!)</color>";
            Logging.Info($"[MapsScreen] Scene {sceneName} ready, spawn={spawnPos}");
            UpdateScreen();
        }

        private static Vector3 ComputeBestSpawn(GameObject[] roots, Vector3 fallback)
        {
            string[] spawnKeywords = ["spawnpoint", "mapspawn", "playerspawn", "spawn", "startpos"];
            foreach (string kw in spawnKeywords)
            {
                foreach (var root in roots)
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return t.position + Vector3.up * 0.75f;
                        }
                    }
                }
            }

            Collider bestCol = null;
            float bestArea = 0f;
            foreach (var root in roots)
            {
                foreach (var col in root.GetComponentsInChildren<Collider>(true))
                {
                    if (col.isTrigger) continue;
                    float area = col.bounds.size.x * col.bounds.size.z;
                    if (area > bestArea)
                    {
                        bestArea = area;
                        bestCol = col;
                    }
                }
            }

            if (bestCol != null)
            {
                return new Vector3(bestCol.bounds.center.x, bestCol.bounds.max.y + 1.2f, bestCol.bounds.center.z);
            }

            return fallback;
        }

        private void SpawnPortalsAndOrb(CustomMapEntry map, Vector3 mapSpawn)
        {
            if (_stumpPortal != null) Destroy(_stumpPortal);
            if (_returnPortal != null) Destroy(_returnPortal);
            if (_previewOrb != null) Destroy(_previewOrb);

            Vector3 stumpPos = new Vector3(-66.5f, 12.2f, -82.5f);
            Vector3 portalPos = new Vector3(-66.2f, 12.1f, -80.4f);

            _stumpPortal = CreatePortalObject($"Portal_To_{map.Name}", portalPos, new Color(0f, 0.85f, 1f, 0.55f), $"ENTER:\n{map.Name}", mapSpawn);

            _previewOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _previewOrb.name = $"PreviewOrb_{map.Name}";
            Destroy(_previewOrb.GetComponent<Collider>());
            _previewOrb.transform.position = portalPos + new Vector3(1.1f, 0.2f, 0f);
            _previewOrb.transform.localScale = Vector3.one * 0.55f;
            var orbMr = _previewOrb.GetComponent<MeshRenderer>();
            orbMr.material = new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Standard"));
            if (map.PreviewTexture != null)
            {
                orbMr.material.mainTexture = map.PreviewTexture;
            }
            else
            {
                orbMr.material.color = new Color(0.2f, 0.8f, 1f, 1f);
            }

            _returnPortal = CreatePortalObject("Portal_ReturnToStump", mapSpawn + new Vector3(0f, 0.5f, -3f), new Color(1f, 0.55f, 0f, 0.55f), "RETURN TO\nSTUMP", stumpPos);
        }

        private GameObject CreatePortalObject(string objName, Vector3 pos, Color color, string labelText, Vector3 destination)
        {
            GameObject portal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            portal.name = objName;
            portal.transform.position = pos;
            portal.transform.localScale = new Vector3(1.6f, 2.4f, 0.25f);

            var col = portal.GetComponent<BoxCollider>();
            col.isTrigger = true;

            var mr = portal.GetComponent<MeshRenderer>();
            mr.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
            mr.material.color = color;

            var trigger = portal.AddComponent<MapPortalTrigger>();
            trigger.Destination = destination;

            var textObj = new GameObject("PortalLabel");
            textObj.transform.SetParent(portal.transform, false);
            textObj.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            textObj.transform.localScale = new Vector3(0.25f / 1.6f, 0.25f / 2.4f, 1f);
            var tmp = textObj.AddComponent<TextMeshPro>();
            tmp.text = labelText;
            tmp.fontSize = 3f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            return portal;
        }

        public void UnloadCurrentMap(bool teleportToStump = true)
        {
            if (_stumpPortal != null) { Destroy(_stumpPortal); _stumpPortal = null; }
            if (_returnPortal != null) { Destroy(_returnPortal); _returnPortal = null; }
            if (_previewOrb != null) { Destroy(_previewOrb); _previewOrb = null; }
            _hasLoadedMap = false;

            if (_loadedMapRoot != null)
            {
                Destroy(_loadedMapRoot);
                _loadedMapRoot = null;
            }

            if (!string.IsNullOrEmpty(_loadedSceneName))
            {
                try { SceneManager.UnloadSceneAsync(_loadedSceneName); } catch { }
                _loadedSceneName = null;
            }

            if (_loadedBundle != null)
            {
                _loadedBundle.Unload(true);
                _loadedBundle = null;
            }

            if (teleportToStump)
            {
                TeleportPlayer(new Vector3(-66.5f, 12.2f, -82.5f));
                _statusMessage = "Unloaded map & returned to Stump.";
                UpdateScreen();
            }
        }

        private static void TeleportPlayer(Vector3 pos)
        {
            var player = GorillaLocomotion.GTPlayer.Instance;
            if (player != null)
            {
                player.TeleportTo(pos, player.transform.rotation);
            }
        }

        public override string GetContent()
        {
            StringBuilder str = new();

            str.AppendLine($"Map Browser ({_maps.Count} maps) - {_statusMessage}").AppendLine();

            if (_maps.Count == 0)
            {
                str.AppendLine("No maps in CustomMaps/ folder.");
                return str.ToString();
            }

            int start = Mathf.Max(0, _selectedIndex - 2);
            int end = Mathf.Min(_maps.Count, start + 5);
            for (int i = start; i < end; i++)
            {
                string prefix = i == _selectedIndex ? "> " : "  ";
                str.AppendLine($"{prefix}{_maps[i].Name} <color=#AAAAAA>by {_maps[i].Author}</color>");
            }

            var current = _maps[_selectedIndex];
            if (!string.IsNullOrEmpty(current.Description))
            {
                str.AppendLine().AppendLine($"Info: {current.Description}");
            }

            return str.ToString();
        }

        public override void ProcessScreen(KeyBinding key)
        {
            switch (key)
            {
                case KeyBinding.one:
                    if (_maps.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex - 1 + _maps.Count) % _maps.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.two:
                    if (_maps.Count > 0)
                    {
                        _selectedIndex = (_selectedIndex + 1) % _maps.Count;
                        UpdateScreen();
                    }
                    break;

                case KeyBinding.enter:
                    LoadSelectedMap();
                    break;

                case KeyBinding.option1:
                    UnloadCurrentMap(true);
                    break;

                case KeyBinding.option2:
                    RefreshMapList();
                    _statusMessage = $"Refreshed ({_maps.Count} maps)";
                    UpdateScreen();
                    break;

                case KeyBinding.option3:
                    if (_hasLoadedMap)
                    {
                        TeleportPlayer(_currentMapSpawn);
                        _statusMessage = "<color=green>Teleported to map!</color>";
                        UpdateScreen();
                    }
                    break;
            }
        }
    }

    internal class MapPortalTrigger : MonoBehaviour
    {
        public Vector3 Destination;
        private float _cooldown;

        private void OnTriggerEnter(Collider other)
        {
            if (Time.realtimeSinceStartup < _cooldown) return;
            var player = GorillaLocomotion.GTPlayer.Instance;
            if (player == null) return;

            if (other.transform.IsChildOf(player.transform) || other.GetComponentInParent<GorillaLocomotion.GTPlayer>() != null)
            {
                _cooldown = Time.realtimeSinceStartup + 2f;
                player.TeleportTo(Destination, player.transform.rotation);
            }
        }
    }
}
