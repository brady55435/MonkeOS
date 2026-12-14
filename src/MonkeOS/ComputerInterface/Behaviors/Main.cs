using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Bootstrap;
using ComputerInterface.Enumerations;
using ComputerInterface.Extensions;
using ComputerInterface.Interfaces;
using ComputerInterface.Models;
using ComputerInterface.Tools;
using ComputerInterface.Views;
using ComputerInterface.Views.Warnings;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaExtensions;
using GorillaNetworking;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ComputerInterface.Behaviors;

public class Main : MonoBehaviourTick {
    public static Main Singleton { get; private set; }
    private bool _initialized;

    private GameObject _classicMonitorScreen;
    private GameObject _modernMonitorPrefab;
    private GameObject _toniMonitorPrefab;
    private static Texture2D _ciLogoFallbackTex;
    private AudioClip _clickSound;
    private Sprite _modernWallpaper;

    private readonly HashSet<GorillaComputerTerminal> _initializedTerminals = [];
    private readonly Dictionary<Type, ComputerView> _cachedComputerViews = [];
    internal ComputerView CurrentComputerView { get; private set; }

    private readonly List<ComputerScreenInfo> _computerScreenInfos = [];
    private readonly List<TerminalMonitorRig> _monitorRigs = [];
    private List<CustomKeyboardButton> _keyboardButtons = [];

    private readonly Mesh _cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

    private MainMenuView _mainMenuView;
    private WarningView _warningView;
    private SafetyWarningView _safetyWarningView;

    public event Action<GorillaComputerTerminal> OnCustomTerminalPrepared;

    private CIConfig _ciConfig;

    private bool InternetConnected => Application.internetReachability != NetworkReachability.NotReachable;
    private bool _connectionError;
    private bool _pcKeyboardActive;

    public bool IsClassicMonitorModel => _ciConfig != null && _ciConfig.ClassicMonitorModel.Value;

    private class TerminalMonitorRig {
        public GorillaComputerTerminal Terminal;
        public GameObject ScreenRoot;
        public RectTransform ScreenCanvas;
        public Vector2 OrigCanvasSize;
        public GameObject ModernMonitor;
        public ModernOSDisplay ModernDisplay;
        public RectTransform ModernTargetRect;
        public GameObject ClassicMonitor;
        public RectTransform ClassicTargetRect;
    }

    private async void Start() {
        if (_initialized || Singleton != null && Singleton != this) {
            Logging.Info("Failed to start initializing Computer Interface");
            return;
        }
        Singleton = this;
        _initialized = true;

        List<IComputerViewEntry> computerViewEntries = [
            new GameSettingsEntry(),
            new ModdedEntry(),
            new MonkeForgeEntry(),
            new CosmeticsEntry(),
            new MapsEntry(),
            new ThemeEntry(),
            new CommandLineEntry(),
            new DetailsEntry(),
            new ModListEntry()
        ];

        IEnumerable<Assembly> assemblies = Chainloader.PluginInfos.Values
            .Where(p => p.Instance != null)
            .Select(pluginInfo => pluginInfo.Instance.GetType().Assembly)
            .Distinct();

        IEnumerable<IComputerViewEntry> foundViewEntries = assemblies.SelectMany(PluginCore.GetLoadableTypes)
            .Where(foundEntry => typeof(IComputerViewEntry).IsAssignableFrom(foundEntry)
                && !foundEntry.IsInterface
                && !foundEntry.IsAbstract
                && foundEntry != typeof(MonkeOSScreenEntry))
            .Select(entryType => {
                try { return (IComputerViewEntry)Activator.CreateInstance(entryType); }
                catch { return null; }
            })
            .Where(viewEntry => viewEntry != null && computerViewEntries.All(existingEntry => existingEntry.GetType() != viewEntry.GetType()));

        computerViewEntries.AddRange(foundViewEntries);

        // Bridge MonkeOS [ComputerScannable] / [ComputerCustomScreen] API mods natively
        try {
            var allAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            foreach (var asm in allAssemblies) {
                if (asm == null || asm == GetType().Assembly) continue;
                if (asm.GetCustomAttribute<ComputerScannableAttribute>() == null) continue;
                foreach (var t in PluginCore.GetLoadableTypes(asm)) {
                    if (t.GetCustomAttribute<ComputerCustomScreenAttribute>() == null) continue;
                    if (!typeof(ComputerScreen).IsAssignableFrom(t) || t.IsAbstract) continue;
                    try {
                        var comp = gameObject.AddComponent(t) as ComputerScreen;
                        if (comp != null) {
                            comp.enabled = false;
                            computerViewEntries.Add(new MonkeOSScreenEntry(comp));
                            Logging.Info($"Bridged MonkeOS custom screen: {comp.Title} ({t.FullName})");
                        }
                    } catch (Exception ex) {
                        Logging.Error($"Failed bridging MonkeOS screen {t.FullName}: {ex.Message}");
                    }
                }
            }
        } catch (Exception ex) {
            Logging.Error($"Error scanning MonkeOS custom screens: {ex.Message}");
        }

        Logging.Info($"Found {computerViewEntries.Count} computer view entries");

        _ciConfig = PluginCore.CIConfig;

        _mainMenuView = new MainMenuView();
        _warningView = new WarningView();
        _safetyWarningView = new SafetyWarningView();

        _cachedComputerViews.Add(typeof(MainMenuView), _mainMenuView);

        if (!GameInterfaceService.Computer.initialized)
            GameInterfaceService.Computer.InvokeMethod("Initialize");
        GameInterfaceService.Computer.enabled = false;

        _classicMonitorScreen = await AssetLoader.LoadAsset<GameObject>("Classic Monitor Screen");
        _clickSound = await AssetLoader.LoadAsset<AudioClip>("ClickSound");

        try {
            _modernMonitorPrefab = await GorillaComputer.Tools.AssetLoader.LoadAsset<GameObject>("Monitor");
            var wallpaperTex = await GorillaComputer.Tools.AssetLoader.GetWallpaperTexture();
            if (wallpaperTex != null)
                _modernWallpaper = Sprite.Create(wallpaperTex, new Rect(0, 0, wallpaperTex.width, wallpaperTex.height), Vector2.zero);
        } catch (Exception ex) {
            Logging.Error($"Failed loading modern Monitor prefab: {ex.Message}");
        }

        try {
            _toniMonitorPrefab = LoadToniMonitorPrefab();
        } catch (Exception ex) {
            Logging.Error($"Failed loading classic CI Monitor prefab: {ex.Message}");
        }

        ComputerView.OnTextUpdated += computerText => {
            foreach (ComputerScreenInfo computerScreenInfo in _computerScreenInfos)
                computerScreenInfo.Text = computerText;
            SyncModernDisplays(computerText);
        };

        Logging.Info($"Found {SceneManager.GetActiveScene().GetComponentsInHierarchy<GorillaComputerTerminal>().Count} Computers in GorillaTag scene.");
        foreach (GorillaComputerTerminal computerTerminal in SceneManager.GetActiveScene().GetComponentsInHierarchy<GorillaComputerTerminal>()) {
            if (computerTerminal.gameObject.GetPath().Contains("MonkeBlocksRoomPersistent")) {
                computerTerminal.transform.parent.gameObject.SetActive(false);
                continue;
            }
            if (computerTerminal.name == "GorillaComputer_Group" || computerTerminal.gameObject.GetPath().Contains("VirtualStump")) {
                continue;
            }

            PrepareCustomTerminal(computerTerminal);
        }

        SceneIndex.MonkeBlocks.AddCallbackOnSceneLoad(() => {
            Scene monkeBlocksScene = SceneManager.GetSceneByBuildIndex((int)SceneIndex.MonkeBlocks);
            GorillaComputerTerminal monkeBlocksTerminal = monkeBlocksScene.GetComponentInHierarchy<GorillaComputerTerminal>();
            if (monkeBlocksTerminal != null && monkeBlocksTerminal.transform.parent != null)
                monkeBlocksTerminal.transform.parent.gameObject.SetActive(true);
        });

        try {
            foreach (PluginInfo pluginInfo in Chainloader.PluginInfos.Values.Where(pluginInfo => _ciConfig.IsModDisabled(pluginInfo.Metadata.GUID)))
                pluginInfo.Instance.enabled = false;

            if (NetworkSystem.Instance.WrongVersion) {
                SwitchComputerView(_warningView, [new WarningView.OutdatedWarning()]);
                return;
            }

            _mainMenuView.ShowViewEntries(computerViewEntries);
            SwitchComputerView(_mainMenuView, null);
        } catch (Exception exception) {
            Logging.Error($"MonkeOS failed to finish initializing: {exception.Message}");
        }

        if (!_ciConfig.AcknowledgedSafetyWarning.Value)
            SwitchComputerView(_safetyWarningView, null);

        // Pre-warm Custom Cosmetics + Wardrobe CUSTOM tab
        try {
            CosmeticsView.EnsureInitialized();
        } catch (Exception ex) {
            Logging.Error($"Cosmetics init error: {ex.Message}");
        }

        Logging.Info("Successfully initialized MonkeOS v2.0.0");
    }

    private GameObject LoadToniMonitorPrefab() {
        using var stream = GetType().Assembly.GetManifestResourceStream("GorillaComputer.Content.ciassets");
        if (stream == null) return null;
        var bundle = AssetBundle.LoadFromStream(stream);
        if (bundle == null) return null;
        return bundle.LoadAsset<GameObject>("Monitor");
    }

    public override void Tick() {
        HandlePCKeyboardInput();

        if (!IsClassicMonitorModel) {
            foreach (var rig in _monitorRigs)
                rig.ModernDisplay?.TickStartup();
        }

        if (CurrentComputerView == null)
            return;

        if (!InternetConnected && !_connectionError) {
            _connectionError = true;
            SwitchComputerView(_warningView, [new WarningView.NoInternetWarning()]);
            GameInterfaceService.Computer.UpdateFailureText("NO WIFI OR LAN CONNECTION DETECTED.", GorillaNetworking.GorillaComputer.FailureScreen.Disconnected);
        }

        if (InternetConnected && _connectionError) {
            _connectionError = false;
            SwitchComputerView(CurrentComputerView == _warningView ? _mainMenuView : CurrentComputerView, null);
            GameInterfaceService.Computer.InvokeMethod("RestoreFromFailureState", null);
        }
    }

    private void OnGUI() {
        if (_pcKeyboardActive) {
            GUI.Box(new Rect(10, 40, 480, 28), "MonkeOS PC Keyboard: ON (F8 toggle | Arrows, Enter, Backspace, Esc=Back, F1-F4)");
        }
    }

    private static readonly (Key Key, EKeyboardButton Button)[] PcLetterMap = [
        (Key.A, EKeyboardButton.A), (Key.B, EKeyboardButton.B), (Key.C, EKeyboardButton.C),
        (Key.D, EKeyboardButton.D), (Key.E, EKeyboardButton.E), (Key.F, EKeyboardButton.F),
        (Key.G, EKeyboardButton.G), (Key.H, EKeyboardButton.H), (Key.I, EKeyboardButton.I),
        (Key.J, EKeyboardButton.J), (Key.K, EKeyboardButton.K), (Key.L, EKeyboardButton.L),
        (Key.M, EKeyboardButton.M), (Key.N, EKeyboardButton.N), (Key.O, EKeyboardButton.O),
        (Key.P, EKeyboardButton.P), (Key.Q, EKeyboardButton.Q), (Key.R, EKeyboardButton.R),
        (Key.S, EKeyboardButton.S), (Key.T, EKeyboardButton.T), (Key.U, EKeyboardButton.U),
        (Key.V, EKeyboardButton.V), (Key.W, EKeyboardButton.W), (Key.X, EKeyboardButton.X),
        (Key.Y, EKeyboardButton.Y), (Key.Z, EKeyboardButton.Z)
    ];

    private void HandlePCKeyboardInput() {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb[Key.F8].wasPressedThisFrame) {
            _pcKeyboardActive = !_pcKeyboardActive;
            Logging.Info($"PC Keyboard mode: {(_pcKeyboardActive ? "ON" : "OFF")}");
            return;
        }

        if (!_pcKeyboardActive) return;

        if (kb[Key.Enter].wasPressedThisFrame || kb[Key.NumpadEnter].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Enter);
        else if (kb[Key.Backspace].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Delete);
        else if (kb[Key.Escape].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Back);
        else if (kb[Key.Space].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Space);
        else if (kb[Key.UpArrow].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Up);
        else if (kb[Key.DownArrow].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Down);
        else if (kb[Key.LeftArrow].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Left);
        else if (kb[Key.RightArrow].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Right);
        else if (kb[Key.F1].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Option1);
        else if (kb[Key.F2].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Option2);
        else if (kb[Key.F3].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Option3);
        else if (kb[Key.F4].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.Option4);
        else if (kb[Key.Digit0].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM0);
        else if (kb[Key.Digit1].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM1);
        else if (kb[Key.Digit2].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM2);
        else if (kb[Key.Digit3].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM3);
        else if (kb[Key.Digit4].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM4);
        else if (kb[Key.Digit5].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM5);
        else if (kb[Key.Digit6].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM6);
        else if (kb[Key.Digit7].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM7);
        else if (kb[Key.Digit8].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM8);
        else if (kb[Key.Digit9].wasPressedThisFrame) PressVirtualButton(EKeyboardButton.NUM9);
        else {
            foreach (var (key, button) in PcLetterMap) {
                if (kb[key].wasPressedThisFrame) {
                    PressVirtualButton(button);
                    break;
                }
            }
        }
    }

    private bool UnlockModernStartupIfNeeded() {
        if (IsClassicMonitorModel) return false;
        bool unlockedAny = false;
        foreach (var rig in _monitorRigs) {
            if (rig.ModernDisplay != null && rig.ModernDisplay.InStartup) {
                rig.ModernDisplay.SetStartup(false);
                unlockedAny = true;
            }
        }
        if (unlockedAny && CurrentComputerView != null) {
            SyncModernDisplays(CurrentComputerView.Text);
        }
        return unlockedAny;
    }

    private void PressVirtualButton(EKeyboardButton btn) {
        try {
            if (_clickSound != null && GorillaTagger.Instance?.offlineVRRig?.rightHandPlayer != null)
                GorillaTagger.Instance.offlineVRRig.rightHandPlayer.PlayOneShot(_clickSound, 0.5f);
            if (UnlockModernStartupIfNeeded()) return;
            CurrentComputerView?.OnButtonPressed(btn);
        } catch (Exception ex) {
            Logging.Error($"Error in virtual button {btn}: {ex.Message}");
        }
    }

    public void SetClassicMonitorModel(bool classic) {
        if (_ciConfig != null)
            _ciConfig.ClassicMonitorModel.Value = classic;

        foreach (var rig in _monitorRigs) {
            ApplyMonitorModel(rig, classic);
        }
    }

    private void SyncModernDisplays(string computerText) {
        if (_mainMenuView == null) return;
        bool isMain = CurrentComputerView == _mainMenuView;
        var entries = _mainMenuView.ShownEntries;
        int selIdx = _mainMenuView.SelectedIndex;
        string selName = (entries != null && selIdx >= 0 && selIdx < entries.Count) ? entries[selIdx].EntryName : "";

        foreach (var rig in _monitorRigs) {
            if (rig.ModernDisplay == null) continue;
            rig.ModernDisplay.UpdateSidebar(entries, selIdx);
            rig.ModernDisplay.UpdateContent(computerText, isMain, selName);
        }
    }

    private void ApplyMonitorModel(TerminalMonitorRig rig, bool classic) {
        if (rig == null) return;

        bool useClassic = classic && rig.ClassicMonitor != null;

        if (rig.ModernMonitor != null)
            rig.ModernMonitor.SetActive(!useClassic);
        if (rig.ModernDisplay != null)
            rig.ModernDisplay.SetVisible(!useClassic);
        if (rig.ClassicMonitor != null)
            rig.ClassicMonitor.SetActive(useClassic);

        if (rig.ScreenCanvas != null) {
            rig.ScreenCanvas.gameObject.SetActive(useClassic);
            if (useClassic && rig.ClassicTargetRect != null) {
                AlignCanvasToTarget(rig);
            }
        }

        if (!useClassic && CurrentComputerView != null) {
            SyncModernDisplays(CurrentComputerView.Text);
        }
    }

    private void AlignCanvasToTarget(TerminalMonitorRig rig) {
        RectTransform canvasRect = rig.ScreenCanvas;
        RectTransform targetRect = rig.ClassicTargetRect;
        if (canvasRect == null || targetRect == null) return;

        Vector3[] corners = new Vector3[4];
        targetRect.GetWorldCorners(corners);
        Vector3 center = (corners[0] + corners[2]) * 0.5f;
        float targetW = Vector3.Distance(corners[0], corners[3]);
        float targetH = Vector3.Distance(corners[0], corners[1]);
        if (targetW <= 0.01f || targetH <= 0.01f) return;

        float origW = rig.OrigCanvasSize.x > 0.001f ? rig.OrigCanvasSize.x : canvasRect.rect.width;
        float origH = rig.OrigCanvasSize.y > 0.001f ? rig.OrigCanvasSize.y : canvasRect.rect.height;
        if (origW <= 0.001f || origH <= 0.001f) return;

        // Match targetRect's exact aspect ratio while never shrinking below authored canvas dimensions
        float targetAspect = targetW / targetH;
        float origAspect = origW / origH;
        float newW, newH;
        if (targetAspect >= origAspect) {
            newH = origH;
            newW = origH * targetAspect;
        } else {
            newW = origW;
            newH = origW / targetAspect;
        }

        canvasRect.SetParent(null, true);
        canvasRect.anchorMin = new Vector2(0.5f, 0.5f);
        canvasRect.anchorMax = new Vector2(0.5f, 0.5f);
        canvasRect.pivot = new Vector2(0.5f, 0.5f);
        canvasRect.sizeDelta = new Vector2(newW, newH);

        // Stretch background RawImage edge-to-edge across the full Classic CI screen opening
        Transform bgTransform = canvasRect.Find("RawImage");
        if (bgTransform != null && bgTransform.TryGetComponent(out RectTransform bgRect)) {
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
        }

        // Stretch Text (TMP) cleanly inside the canvas with slight symmetric inset (keeping fontSize & TMP margins intact)
        Transform textTransform = canvasRect.Find("Text (TMP)");
        if (textTransform != null && textTransform.TryGetComponent(out RectTransform textRect)) {
            textRect.anchorMin = new Vector2(0.03f, 0.03f);
            textRect.anchorMax = new Vector2(0.97f, 0.97f);
            textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
        }

        float worldScale = targetW / newW;
        canvasRect.position = center - targetRect.forward * 0.004f;
        canvasRect.rotation = targetRect.rotation;
        canvasRect.localScale = new Vector3(worldScale, worldScale, worldScale);

        // Parent under uniformly-scaled terminal root to avoid non-uniform scale distortion from ClassicMonitor
        canvasRect.SetParent(rig.Terminal != null ? rig.Terminal.transform : targetRect.parent, true);
    }

    public void PrepareCustomTerminal(GorillaComputerTerminal computerTerminal) {
        if (!_initializedTerminals.Add(computerTerminal))
            return;

        if (computerTerminal.name == "GorillaComputer_Group" || computerTerminal.gameObject.GetPath().Contains("VirtualStump"))
            return;

        Transform computerUI = computerTerminal.transform.Find("ComputerUI");
        Transform computerTerminalScreen = computerUI ? (computerUI.Find("monitor") ?? computerTerminal.monitorMesh?.transform) : computerTerminal.monitorMesh?.transform;
        if (computerTerminalScreen == null)
            computerTerminalScreen = computerTerminal.transform;

        // 1. Instantiate DecalFree's Classic Monitor Screen (for its exact Canvas/TMP/RawImage)
        GameObject monitorAsset = Instantiate(_classicMonitorScreen, computerTerminalScreen, true);
        monitorAsset.name = $"MonkeOS Screen (Scene - {computerTerminal.gameObject.scene.name})";
        monitorAsset.transform.localPosition = new Vector3(-0.0787f + 0.082f, -0.12f - 0.2f, 0.5344f - 0.02f + 0.003f);
        monitorAsset.transform.localEulerAngles = Vector3.right * 85f;
        monitorAsset.transform.SetParent(computerTerminal.transform);

        // Hide DecalFree's built-in bezel mesh — we use our Modern / Classic CI monitor housings!
        Transform decalBezel = monitorAsset.transform.Find("Classic Monitor Prefab");
        if (decalBezel != null) decalBezel.gameObject.SetActive(false);

        RectTransform screenCanvas = monitorAsset.transform.Find("Canvas")?.GetComponent<RectTransform>();
        ComputerScreenInfo computerScreenInfo = new() {
            ComputerText = monitorAsset.transform.Find("Canvas/Text (TMP)").GetComponent<TextMeshProUGUI>(),
            ComputerBackground = monitorAsset.transform.Find("Canvas/RawImage").GetComponent<RawImage>(),
            Color = new Color(0.05f, 0.05f, 0.05f),
            Text = CurrentComputerView != null ? CurrentComputerView.Text : Constants.NullViewText
        };
        computerScreenInfo.Color = _ciConfig.ScreenBackgroundColor.Value;
        computerScreenInfo.BackgroundTexture = _ciConfig.BackgroundTexture;
        _computerScreenInfos.Add(computerScreenInfo);

        var rig = new TerminalMonitorRig {
            Terminal = computerTerminal,
            ScreenRoot = monitorAsset,
            ScreenCanvas = screenCanvas,
            OrigCanvasSize = screenCanvas != null ? screenCanvas.rect.size : new Vector2(1000f, 600f)
        };

        // 2. Spawn Modern MonkeOS flat black monitor (from terminalbundle)
        if (_modernMonitorPrefab != null) {
            GameObject modern = Instantiate(_modernMonitorPrefab);
            modern.name = "MonkeOS_ModernMonitor";
            modern.transform.SetParent(computerTerminalScreen);
            modern.transform.localPosition = new Vector3(-0.0345f, -0.109f, 0.205f);
            modern.transform.localEulerAngles = new Vector3(270f, 180f, 0f);
            modern.transform.localScale = Vector3.one * 0.63f;
            modern.transform.SetParent(computerTerminal.transform);

            var stand = modern.transform.Find("Model/Stand");
            if (stand != null) stand.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 262;
            var display = modern.transform.Find("Model/Display");
            if (display != null) display.gameObject.AddComponent<GorillaSurfaceOverride>().overrideIndex = 262;
            var modelScreen = modern.transform.Find("Model/Screen");
            if (modelScreen != null) modelScreen.gameObject.SetActive(false);

            // Make modern bezel jet-black in URP Linear color space
            var jetBlack = new Color(0.008f, 0.008f, 0.01f, 1f);
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
            if (litShader != null) {
                foreach (var mr in modern.GetComponentsInChildren<MeshRenderer>(true)) {
                    var mat = new Material(litShader);
                    mat.mainTexture = null;
                    mat.color = jetBlack;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
                    mr.material = mat;
                }
            }

            // Initialize Modern MonkeOS wallpaper + sidebar UI on Monitor/Screen
            var modernScreen = modern.transform.Find("Screen");
            if (modernScreen != null) {
                rig.ModernTargetRect = modernScreen.GetComponent<RectTransform>();
                var osDisplay = new ModernOSDisplay();
                if (osDisplay.Initialize(modern, _modernWallpaper)) {
                    rig.ModernDisplay = osDisplay;
                }
            }

            if (computerTerminal.gameObject.scene.name == "GTFC") {
                var modelObj = modern.transform.Find("Model");
                if (modelObj != null) modelObj.gameObject.SetActive(false);
            }

            rig.ModernMonitor = modern;
        }

        // 3. Spawn Classic Toni Macaroni CI monitor (from ciassets) under an always-active anchor matching MonkeOS_ModernMonitor's exact transform
        if (_toniMonitorPrefab != null) {
            GameObject classicAnchor = new("MonkeOS_ClassicAnchor");
            classicAnchor.transform.SetParent(computerTerminalScreen);
            classicAnchor.transform.localPosition = new Vector3(-0.0345f, -0.109f, 0.205f);
            classicAnchor.transform.localEulerAngles = new Vector3(270f, 180f, 0f);
            classicAnchor.transform.localScale = Vector3.one * 0.63f;
            classicAnchor.transform.SetParent(computerTerminal.transform);

            GameObject classic = Instantiate(_toniMonitorPrefab, classicAnchor.transform, false);
            classic.name = "MonkeOS_ClassicCIMonitor";
            classic.transform.localPosition = new Vector3(-2.6781f, 0.0756f, -0.4267f);
            classic.transform.localEulerAngles = new Vector3(0f, 90f, 0f);
            classic.transform.localScale = new Vector3(0.767f, 1.167f, 1.167f);

            var jetBlack = new Color(0.015f, 0.015f, 0.018f, 1f);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var opaqueTexShader = Shader.Find("Unlit/Texture") ?? unlitShader;

            MeshRenderer logoRenderer = null;
            foreach (var mr in classic.GetComponentsInChildren<MeshRenderer>(true)) {
                var origMats = mr.sharedMaterials;
                var newMats = new Material[origMats.Length];
                string objName = mr.gameObject.name.ToLowerInvariant();
                for (int i = 0; i < origMats.Length; i++) {
                    Material origMat = origMats[i];
                    string matName = origMat != null ? origMat.name.ToLowerInvariant() : "";
                    bool isLogo = matName.Contains("log") || matName.Contains("logo")
                        || objName == "text" || objName.Contains("logo") || objName.Contains("ci_logo");
                    if (isLogo && logoRenderer == null)
                        logoRenderer = mr;

                    // Paint bezel and original 3D logo mesh pure jet-black so non-standard 3D UVs never scramble
                    var mat = new Material(unlitShader);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", jetBlack);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
                    newMats[i] = mat;
                }
                mr.materials = newMats;
            }

            var classicCanvas = classic.GetComponentInChildren<Canvas>(true);
            if (classicCanvas != null) {
                rig.ClassicTargetRect = classicCanvas.GetComponent<RectTransform>();
                classicCanvas.gameObject.SetActive(false);
            }

            // Spawn a clean flat Quad with guaranteed 0..1 UVs on the front face of the CI badge
            if (logoRenderer != null && rig.ClassicTargetRect != null) {
                Bounds b = logoRenderer.bounds;
                Vector3 fwd = rig.ClassicTargetRect.forward;
                Vector3 right = rig.ClassicTargetRect.right;
                Vector3 up = rig.ClassicTargetRect.up;

                float halfDepth = Mathf.Abs(fwd.x) * b.extents.x + Mathf.Abs(fwd.y) * b.extents.y + Mathf.Abs(fwd.z) * b.extents.z;
                float badgeW = 2f * (Mathf.Abs(right.x) * b.extents.x + Mathf.Abs(right.y) * b.extents.y + Mathf.Abs(right.z) * b.extents.z);
                float badgeH = 2f * (Mathf.Abs(up.x) * b.extents.x + Mathf.Abs(up.y) * b.extents.y + Mathf.Abs(up.z) * b.extents.z);

                const float logoAspect = 128f / 48f;
                float quadW = badgeW * 0.92f;
                float quadH = quadW / logoAspect;
                if (quadH > badgeH * 0.92f) {
                    quadH = badgeH * 0.92f;
                    quadW = quadH * logoAspect;
                }
                quadW = Mathf.Max(quadW, 0.04f);
                quadH = Mathf.Max(quadH, 0.015f);

                GameObject logoQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                logoQuad.name = "MonkeOS_CILogoQuad";
                Destroy(logoQuad.GetComponent<Collider>());

                // Unity Quad front face is -quad.forward (same as Unity UI Canvas RectTransform)
                logoQuad.transform.position = b.center - fwd * (halfDepth + 0.002f);
                logoQuad.transform.rotation = rig.ClassicTargetRect.rotation;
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

            rig.ClassicMonitor = classic;
        }

        _monitorRigs.Add(rig);
        ApplyMonitorModel(rig, IsClassicMonitorModel);

        // 4. Update-proof Stump CRT mesh bounds hider + Black MOTD/Code of Conduct backing boards
        HideStumpCrtAndAddBackings(computerTerminal, computerTerminalScreen);

        // 5. Sleek black keyboard base
        var newKeyboard = computerUI ? computerUI.Find("NewKeyboard") : null;
        if (newKeyboard != null) {
            CreateKeyboardBase(newKeyboard);
        }

        // 6. Hide vanilla monitor & text
        computerTerminal.monitorMesh?.gameObject.SetActive(false);
        computerTerminal.myFunctionText?.gameObject.SetActive(false);
        computerTerminal.myScreenText?.gameObject.SetActive(false);
        if (computerTerminalScreen != null && computerTerminalScreen != computerTerminal.transform) {
            computerTerminalScreen.gameObject.SetActive(false);
            foreach (var r in computerTerminalScreen.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
        }

        // 7. DecalFree's real keyboard (purple BACK, green arrows, SPACE, ClickSound, haptics)
        InitializeKeyboard(computerTerminal);
        OnCustomTerminalPrepared?.Invoke(computerTerminal);
    }

    private static Texture2D GetOrCreateCILogoTexture(Color bg) {
        if (_ciLogoFallbackTex != null) return _ciLogoFallbackTex;

        const int w = 128;
        const int h = 48;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = bg;

        void FillRect(int x0, int y0, int x1, int y1, Color c) {
            for (int y = y0; y <= y1; y++) {
                if (y < 0 || y >= h) continue;
                int row = y * w;
                for (int x = x0; x <= x1; x++) {
                    if (x >= 0 && x < w) pixels[row + x] = c;
                }
            }
        }

        // Small square monitor icon on the left (x: 24..50, y: 10..37)
        FillRect(24, 16, 50, 36, Color.white);
        FillRect(27, 19, 47, 33, bg);
        FillRect(35, 12, 39, 16, Color.white);
        FillRect(30, 10, 44, 12, Color.white);

        // Bold pixel letter 'C' (x: 60..82, y: 10..37)
        FillRect(60, 10, 64, 37, Color.white);
        FillRect(60, 33, 82, 37, Color.white);
        FillRect(60, 10, 82, 14, Color.white);

        // Bold pixel letter 'I' (x: 90..104, y: 10..37)
        FillRect(90, 33, 104, 37, Color.white);
        FillRect(95, 10, 99, 37, Color.white);
        FillRect(90, 10, 104, 14, Color.white);

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        _ciLogoFallbackTex = tex;
        return _ciLogoFallbackTex;
    }

    private void HideStumpCrtAndAddBackings(GorillaComputerTerminal terminal, Transform computerTerminalScreen) {
        Transform searchRoot = terminal.transform.parent?.parent;
        if (searchRoot == null || searchRoot.name != "TreeRoom") return;

        Vector3 monitorWorldPos = computerTerminalScreen.position;
        Transform motdTransform = searchRoot.Find("TreeRoomInteractables/StaticUnlit/motdscreen");
        Vector3 motdWorldPos = motdTransform != null ? motdTransform.position : monitorWorldPos;

        GameObject bestMatch = null;
        float bestVolume = float.MaxValue;

        foreach (Transform child in searchRoot) {
            if (!child.name.StartsWith("UnityTempFile-")) continue;
            var mr = child.GetComponent<MeshRenderer>();
            if (mr == null) continue;

            Bounds b = mr.bounds;
            if (b.size.magnitude > 9f) continue;

            Bounds padded = b;
            padded.Expand(0.4f);

            if (padded.Contains(monitorWorldPos) && padded.Contains(motdWorldPos)) {
                float vol = b.size.x * b.size.y * b.size.z;
                if (vol < bestVolume) {
                    bestVolume = vol;
                    bestMatch = child.gameObject;
                }
            }
        }

        if (bestMatch != null) {
            bestMatch.SetActive(false);
            Logging.Info($"Hid Stump CRT mesh dynamically: {bestMatch.name}");
            CreateStumpBoardBackings(searchRoot);
        }
    }

    private void CreateStumpBoardBackings(Transform treeRoom) {
        if (treeRoom == null) return;
        var jetBlack = new Color(0.008f, 0.008f, 0.01f, 1f);
        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");

        foreach (var tmp in treeRoom.GetComponentsInChildren<TMP_Text>(true)) {
            if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;
            string upper = tmp.text.ToUpperInvariant();
            bool isMotd = upper.Contains("MESSAGE OF THE DAY");
            bool isCoc = upper.Contains("CODE OF CONDUCT") || upper.Contains("WELCOME TO GORILLA TAG");
            if (!isMotd && !isCoc) continue;

            if (tmp.transform.Find("BoardBacking") != null) continue;

            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "BoardBacking";
            Destroy(board.GetComponent<Collider>());

            board.transform.SetParent(tmp.transform, false);
            Vector2 rectSize = tmp.rectTransform != null ? tmp.rectTransform.rect.size : new Vector2(2f, 1.5f);
            float w = Mathf.Max(rectSize.x * 1.08f, 1f);
            float h = Mathf.Max(rectSize.y * 1.08f, 1f);
            board.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            board.transform.localRotation = Quaternion.identity;
            board.transform.localScale = new Vector3(w, h, 0.04f);

            var mr = board.GetComponent<MeshRenderer>();
            var mat = new Material(litShader);
            mat.mainTexture = null;
            mat.color = jetBlack;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
            mr.material = mat;
        }
    }

    private void CreateKeyboardBase(Transform newKeyboard) {
        if (newKeyboard.Find("GorillaComputerKeyboardBase") != null) return;

        var keys = newKeyboard.GetComponentsInChildren<GorillaKeyboardButton>(true);
        if (keys == null || keys.Length == 0) return;

        Vector3 min = new(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 max = new(float.MinValue, float.MinValue, float.MinValue);

        foreach (var k in keys) {
            Vector3 localPos = newKeyboard.InverseTransformPoint(k.transform.position);
            min = Vector3.Min(min, localPos);
            max = Vector3.Max(max, localPos);
        }

        Vector3 center = (min + max) * 0.5f;
        Vector3 size = max - min;

        GameObject kbBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
        kbBase.name = "GorillaComputerKeyboardBase";
        Destroy(kbBase.GetComponent<Collider>());

        kbBase.transform.SetParent(newKeyboard, false);
        kbBase.transform.localRotation = Quaternion.identity;
        if (size.z < size.y) {
            float downSign = Vector3.Dot(newKeyboard.forward, Vector3.up) >= 0f ? -1f : 1f;
            kbBase.transform.localPosition = new Vector3(center.x, center.y, center.z + downSign * 0.025f);
            kbBase.transform.localScale = new Vector3(size.x + 0.08f, size.y + 0.08f, 0.04f);
        } else {
            float downSign = Vector3.Dot(newKeyboard.up, Vector3.up) >= 0f ? -1f : 1f;
            kbBase.transform.localPosition = new Vector3(center.x, center.y + downSign * 0.025f, center.z);
            kbBase.transform.localScale = new Vector3(size.x + 0.08f, 0.04f, size.z + 0.08f);
        }

        var jetBlack = new Color(0.008f, 0.008f, 0.01f, 1f);
        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        var baseMat = new Material(litShader);
        baseMat.mainTexture = null;
        baseMat.color = jetBlack;
        if (baseMat.HasProperty("_BaseColor")) baseMat.SetColor("_BaseColor", jetBlack);
        kbBase.GetComponent<MeshRenderer>().material = baseMat;
    }

    private void InitializeKeyboard(GorillaComputerTerminal computerTerminal) {
        _keyboardButtons = [];

        Dictionary<string, EKeyboardButton> nameToEnum = [];

        foreach (string enumString in Enum.GetNames(typeof(EKeyboardButton))) {
            string button = enumString.Replace("NUM", "").ToLowerInvariant();
            nameToEnum.Add(button, Enum.Parse<EKeyboardButton>(enumString));
        }

        GorillaKeyboardButton[] buttonArray = computerTerminal.GetComponentsInChildren<GorillaKeyboardButton>(true);

        foreach (GorillaKeyboardButton button in buttonArray) {
            switch (button.characterString.ToLowerInvariant()) {
                case "up" or "down" or "":
                    DestroyImmediate(button.gameObject);
                    continue;
                case "delete" or "enter":
                    button.transform.localPosition += new Vector3(-0.04f, 0f, 0f);
                    break;
            }

            if (!nameToEnum.TryGetValue(button.characterString.ToLowerInvariant(), out EKeyboardButton keyboardButton))
                continue;

            if (FindText(button.gameObject) is not { } buttonTextMesh)
                continue;

            CustomKeyboardButton customButton = button.gameObject.AddComponent<CustomKeyboardButton>();
            customButton.transform.localScale = new Vector3(0.95f, 0.95f, 1f);

            button.transform.GetChild(0).GetComponent<MeshFilter>().mesh = _cubeMesh;
            DestroyImmediate(button);

            customButton.InitializeCustomButton(keyboardButton, buttonTextMesh);
            _keyboardButtons.Add(customButton);
        }

        CustomKeyboardButton optionFourKey = _keyboardButtons.LastOrDefault(x => x.KeyboardButton == EKeyboardButton.Option4);
        CustomKeyboardButton deleteKey = _keyboardButtons.LastOrDefault(x => x.KeyboardButton == EKeyboardButton.Delete);
        CustomKeyboardButton lKey = _keyboardButtons.LastOrDefault(x => x.KeyboardButton == EKeyboardButton.L);

        if (optionFourKey != null && deleteKey != null && lKey != null) {
            CreateKeyboardButton(optionFourKey.gameObject, "Space", new Vector3(0.7f, 0f, 0f), EKeyboardButton.Space, "SPACE", parent: deleteKey.transform.parent);
            CreateKeyboardButton(deleteKey.gameObject, "Back", new Vector3(0.625f, 0f, 0f), EKeyboardButton.Back, "BACK", ColorUtility.TryParseHtmlString("#8787e0", out Color backButtonColor) ? backButtonColor : Color.white);

            bool arrowColorExists = ColorUtility.TryParseHtmlString("#abdbab", out Color arrowKeyButtonColor);

            CustomKeyboardButton upKey = CreateKeyboardButton(lKey.gameObject, "Up", new Vector3(-0.05f, 0f, 0f), EKeyboardButton.Up, ">", arrowColorExists ? arrowKeyButtonColor : Color.white);
            CustomKeyboardButton downKey = CreateKeyboardButton(upKey.gameObject, "Down", new Vector3(0f, 0f, 0.05f), EKeyboardButton.Down, ">", arrowColorExists ? arrowKeyButtonColor : Color.white);
            CreateKeyboardButton(downKey.gameObject, "Left", new Vector3(0.05f, 0f, 0f), EKeyboardButton.Left, "<", arrowColorExists ? arrowKeyButtonColor : Color.white, deleteKey.transform.parent?.parent?.parent?.Find("Arrows"));
            CreateKeyboardButton(downKey.gameObject, "Right", new Vector3(-0.05f, 0f, 0f), EKeyboardButton.Right, ">", arrowColorExists ? arrowKeyButtonColor : Color.white, deleteKey.transform.parent?.parent?.parent?.Find("Arrows"));

            Transform upKeyText = FindText(upKey.gameObject).transform;
            upKeyText.localEulerAngles += new Vector3(0f, 0f, 90f);

            Transform downKeyText = FindText(downKey.gameObject).transform;
            downKeyText.localEulerAngles += new Vector3(0f, 0f, -90f);
        }
    }

    private TextMeshPro FindText(GameObject button) {
        if (button.GetComponent<TextMeshPro>() is { } text)
            return text;

        Transform keyTextTransform = button.transform.Find("Text (TMP)");
        return keyTextTransform?.GetComponent<TextMeshPro>();
    }

    private CustomKeyboardButton CreateKeyboardButton(GameObject prefab, string objectName, Vector3 offset, EKeyboardButton keyboardButton, string label = null, Color? color = null, Transform parent = null) {
        GameObject newKey = Instantiate(prefab.gameObject, parent ?? prefab.transform.parent, true);
        newKey.name = objectName;
        newKey.transform.localPosition += offset;
        newKey.transform.Find("Cube").GetComponent<MeshFilter>().mesh = _cubeMesh;
        newKey.GetComponent<Collider>().enabled = true;

        TextMeshPro keyTextMesh = FindText(newKey);
        CustomKeyboardButton customKeyboardButton = newKey.GetComponent<CustomKeyboardButton>();

        if (label.IsNullOrWhiteSpace()) {
            customKeyboardButton.InitializeCustomButton(keyboardButton);
        } else if (color.HasValue) {
            customKeyboardButton.InitializeCustomButton(keyboardButton, keyTextMesh, label, color.Value);
        } else {
            customKeyboardButton.InitializeCustomButton(keyboardButton, keyTextMesh, label);
        }

        _keyboardButtons.Add(customKeyboardButton);
        return customKeyboardButton;
    }

    internal async void SwitchComputerView(Type sourceView, Type destinationView, object[] arguments) {
        if (sourceView == destinationView || destinationView == null)
            return;

        ComputerView newDestinationView = GetOrCreateComputerView(destinationView);
        newDestinationView.CallerComputerView = sourceView;

        CurrentComputerView = newDestinationView;
        try {
            CurrentComputerView.OnViewShown(arguments);
            await Task.Yield();
            CurrentComputerView.UpdateViewScreen();
        } catch (Exception exception) {
            Logging.Error($"Error while showing {CurrentComputerView.GetType().Name}: {exception.Message}");
        }
    }

    internal void SwitchComputerView(ComputerView computerView, object[] arguments) => SwitchComputerView(null, computerView.GetType(), arguments);

    internal ComputerView GetOrCreateComputerView(Type type) {
        if (_cachedComputerViews.TryGetValue(type, out ComputerView computerView))
            return computerView;

        ComputerView newComputerView = Activator.CreateInstance(type) as ComputerView;
        _cachedComputerViews.Add(type, newComputerView);
        return newComputerView;
    }

    internal void PressKeyboardButton(CustomKeyboardButton keyboardButton, bool isLeftHand = false) {
        AudioSource audioSource = isLeftHand ? GorillaTagger.Instance.offlineVRRig.leftHandPlayer : GorillaTagger.Instance.offlineVRRig.rightHandPlayer;
        if (_clickSound != null) audioSource.PlayOneShot(_clickSound, 0.8f);

        if (UnlockModernStartupIfNeeded())
            return;

        try {
            CurrentComputerView?.OnButtonPressed(keyboardButton.KeyboardButton);
        } catch (Exception exception) {
            Logging.Error($"Error in OnButtonPressed for {keyboardButton.KeyboardButton} Button in {CurrentComputerView?.GetType().Name}: {exception.Message}");
        }
    }

    public void SetBackgroundColor(float r, float g, float b) => SetBackgroundColor(new Color(r, g, b));

    public void SetBackgroundColor(Color color) {
        foreach (ComputerScreenInfo computerScreenInfo in _computerScreenInfos) {
            computerScreenInfo.Color = color;
            _ciConfig.ScreenBackgroundColor.Value = computerScreenInfo.Color;
        }
    }

    public Color GetBackgroundColor() => _ciConfig.ScreenBackgroundColor.Value;

    public void SetBackgroundImage(Texture texture, Color? imageColor = null) {
        foreach (ComputerScreenInfo computerScreenInfo in _computerScreenInfos) {
            if (texture == null && imageColor == null) {
                computerScreenInfo.BackgroundTexture = _ciConfig.BackgroundTexture;
                computerScreenInfo.Color = _ciConfig.ScreenBackgroundColor.Value;
                continue;
            }

            if (texture == null) {
                _ciConfig.BackgroundTexture = null;
                computerScreenInfo.BackgroundTexture = _ciConfig.BackgroundTexture;
                computerScreenInfo.Color = _ciConfig.ScreenBackgroundColor.Value;
            } else {
                _ciConfig.BackgroundTexture = texture;
                computerScreenInfo.Color = imageColor ?? _ciConfig.ScreenBackgroundColor.Value;
                computerScreenInfo.BackgroundTexture = texture;
            }
        }
    }

    public string GetScreenBackgroundPath() => _ciConfig.ScreenBackgroundPath.Value;

    public Texture GetTexture(string path) => _ciConfig.GetTexture(path);
}
