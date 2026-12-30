using GorillaComputer.Extension;
using GorillaComputer.Models;
using GorillaComputer.Patches;
using GorillaComputer.Screens;
using GorillaComputer.Tools;
using GorillaComputer.Utilities;
using GorillaExtensions;
using GorillaNetworking;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
// shoutout to claude for the computer finder cause idk how to do math like that 
namespace GorillaComputer.Behaviours
{
    internal class Main : Singleton<Main>
    {
        public static readonly UniqueQueue<GorillaComputerTerminal> TerminalQueue = [];

        private static readonly List<GorillaComputerTerminal> UpgradedTerminals = [];
        private static string _discoveredCrtMeshName;


        private Computer ActiveComputer
        {
            get
            {
                var head = GorillaTagger.Instance?.headCollider?.transform;
                var active = ComputerStack.Where(c => c != null && c.gameObject.activeInHierarchy).ToList();
                if (active.Count > 0)
                {
                    if (head != null)
                    {
                        return active.OrderBy(c => Vector3.SqrMagnitude(c.transform.position - head.position)).First();
                    }
                    return active[0];
                }
                return ComputerStack.TryPeek(out Computer component) ? component : null;
            }
        }

        private readonly Stack<Computer> ComputerStack = [];


        public ComputerScreen ActiveScreen => ActiveScreenIndex.HasValue ? ScreenRegistry[ActiveScreenIndex.Value] : null;

        public int? ActiveScreenIndex;

        public List<ComputerScreen> ScreenRegistry = [];

        public ScreenOverride ScreenOverride = null;

        public bool InStartupMenu = true;

        public Sprite Wallpaper;
        public Sprite DefaultWallpaper;
        public AudioClip KeyClickSmall, KeyClickLarge;
        public AudioClip ClassicClickSound;
        public GameObject ClassicMonitorPrefab;
        public AudioClip RealCIClickSound;
        public GameObject RealCIMonitorPrefab;
        public RealCI.RealCIEngine RealCI { get; private set; }

        public enum MonitorTheme
        {
            MonkeOS = 0,
            ClassicCI = 1,
            RealCI = 2
        }

        public MonitorTheme CurrentTheme { get; private set; }
        public bool IsClassicMode => CurrentTheme == MonitorTheme.ClassicCI;
        public bool IsRealCIMode => CurrentTheme == MonitorTheme.RealCI;
        public bool AutoLockEnabled { get; private set; }
        public int ScreenColorIndex { get; private set; }
        public int KeyThemeIndex { get; private set; }
        private float _lastInputTime;

        private readonly List<ComputerKey> _allKeys = [];
        private readonly List<MeshRenderer> _keyboardBases = [];
        private readonly List<(string Name, Sprite Sprite)> _customWallpapers = [];
        private int _wallpaperIndex = 0;

        private static readonly (string Name, Color Color)[] ScreenColorPresets =
        [
            ("Classic Dark", new Color(0.05f, 0.05f, 0.05f, 1f)),
            ("Pure Black", new Color(0.01f, 0.01f, 0.01f, 1f)),
            ("Midnight Blue", new Color(0.03f, 0.05f, 0.13f, 1f)),
            ("Forest Green", new Color(0.02f, 0.09f, 0.04f, 1f)),
            ("Crimson Dark", new Color(0.11f, 0.02f, 0.03f, 1f)),
            ("Deep Purple", new Color(0.08f, 0.03f, 0.13f, 1f))
        ];

        private static readonly (string Name, string DeleteHex, string ArrowHex)[] KeyThemePresets =
        [
            ("Classic", "#8787e0", "#abdbab"),
            ("Stealth", "#2a2a30", "#3a3a42"),
            ("Neon Cyan", "#00bcd4", "#26c6da"),
            ("Crimson Gold", "#d94646", "#e5b84b")
        ];

        public string CurrentScreenColorName => ScreenColorPresets[ScreenColorIndex % ScreenColorPresets.Length].Name;
        public string CurrentKeyThemeName => KeyThemePresets[KeyThemeIndex % KeyThemePresets.Length].Name;
        public string CurrentWallpaperName => _wallpaperIndex <= 0 || _wallpaperIndex > _customWallpapers.Count
            ? "Default"
            : _customWallpapers[_wallpaperIndex - 1].Name;
        public int CustomWallpaperCount => _customWallpapers.Count;
        public bool HasCustomWallpaper => _wallpaperIndex > 0 && _wallpaperIndex <= _customWallpapers.Count;

        public enum ClassicMenuState
        {
            MainMenu,
            GameSettings,
            ActiveView
        }

        public ClassicMenuState ClassicState { get; private set; } = ClassicMenuState.MainMenu;
        public int ClassicMenuIndex { get; private set; }
        public int ClassicSubMenuIndex { get; private set; }
        private bool _enteredFromGameSettings;

        private static readonly HashSet<Type> GameSettingsScreenTypes =
        [
            typeof(RoomScreen),
            typeof(NameScreen),
            typeof(ColourScreen),
            typeof(TurnScreen),
            typeof(QueueScreen),
            typeof(TroopScreen),
            typeof(GroupScreen),
            typeof(VoiceScreen),
            typeof(AutomodScreen),
            typeof(ItemScreen),
            typeof(RedeemScreen),
            typeof(CredtsScreen),
            typeof(SupportScreen)
        ];

        private static readonly HashSet<Type> TextInputScreenTypes =
        [
            typeof(RoomScreen),
            typeof(NameScreen),
            typeof(TroopScreen),
            typeof(RedeemScreen)
        ];

        protected async override void Initialize()
        {
            base.Initialize();

            enabled = false;

            if (PlayerPrefs.HasKey("MonkeOS_ThemeMode"))
                CurrentTheme = (MonitorTheme)Mathf.Clamp(PlayerPrefs.GetInt("MonkeOS_ThemeMode", 0), 0, 2);
            else
                CurrentTheme = PlayerPrefs.GetInt("MonkeOS_ClassicMode", 0) == 1 ? MonitorTheme.ClassicCI : MonitorTheme.MonkeOS;
            AutoLockEnabled = PlayerPrefs.GetInt("MonkeOS_AutoLock", 0) == 1;
            _lastInputTime = Time.realtimeSinceStartup;
            ScreenColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("MonkeOS_ScreenColor", 0), 0, ScreenColorPresets.Length - 1);
            KeyThemeIndex = Mathf.Clamp(PlayerPrefs.GetInt("MonkeOS_KeyTheme", 0), 0, KeyThemePresets.Length - 1);

            var strayShirtStand = GameObject.Find("ShirtStand");
            if (strayShirtStand != null) strayShirtStand.SetActive(false);

            UpdateChecker.CleanupOldFiles();
            _ = UpdateChecker.CheckForUpdatesAsync();
            _ = UpdateChecker.CheckForGorillaLibUpdatesAsync();

            var wallpaperTexture = await AssetLoader.GetWallpaperTexture();
            DefaultWallpaper = Sprite.Create(wallpaperTexture, new Rect(0, 0, wallpaperTexture.width, wallpaperTexture.height), Vector2.zero);
            Wallpaper = DefaultWallpaper;
            ReloadWallpapers(false);

            KeyClickSmall = await AssetLoader.LoadAsset<AudioClip>("Click");
            KeyClickLarge = await AssetLoader.LoadAsset<AudioClip>("ClickLarge");

            LoadClassicAssets();
            LoadRealCIAssets();
            InitializeRealCIEngine();

            var builtinScreens = new List<Type>()
            {
                typeof(RoomScreen),
                typeof(ModdedScreen),
                typeof(MonkeForgeScreen),
                typeof(ThemeScreen),
                typeof(NametagsScreen),
                typeof(NameScreen),
                typeof(ColourScreen),
                typeof(TurnScreen),
                typeof(QueueScreen),
                typeof(TroopScreen),
                typeof(GroupScreen),
                typeof(VoiceScreen),

                typeof(AutomodScreen),
                typeof(ItemScreen),
                typeof(RedeemScreen),
                typeof(CredtsScreen),
                typeof(SupportScreen),
                typeof(ModsScreen)
            };

            if (UpdateChecker.IsGorillaLibInstalled)
            {
                AddCosmeticsScreen(builtinScreens);
            }

            builtinScreens.ForEach(RegisterScreen);

            try
            {
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();

                assemblies.Where(assembly => assembly != null && assembly.GetCustomAttribute<ComputerScannableAttribute>() != null).ForEach(assembly =>
                {
                    try
                    {
                        Logging.Info($"Searching assembly {assembly.GetName().Name}");

                        var types = assembly.GetTypes();
                        types.Where(page => page.GetCustomAttribute<ComputerCustomScreenAttribute>() != null).ForEach(RegisterScreen);
                    }
                    catch (Exception ex)
                    {
                        Logging.Fatal($"Exception thrown when searching assembly {assembly.GetName().Name}");
                        Logging.Error(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Logging.Fatal("Exception thrown when performing initial assembly check");
                Logging.Error(ex);
            }

            RegisterLegacyComputerInterfaceMods();
            RealCI?.SyncRegisteredScreens(this);

            ComputerScreen.UpdateScreenAction += delegate (ComputerScreen screen, string content)
            {
                if (!screen.enabled || !TryGetComputer(out var computer)) return;

                if (ActiveScreen == screen)
                {
                    computer.UpdateScreen(content);
                }
            };


            FailureMessagePatch.CurrentFailureMessage.AddCallback(OnFailureRecieved);
            OnFailureRecieved(FailureMessagePatch.CurrentFailureMessage.value);


            SceneIndex.MonkeBlocks.AddCallbackOnSceneLoad(() => CheckScene(SceneManager.GetSceneByBuildIndex((int)SceneIndex.MonkeBlocks), null));

            ComputerKey.OnKeyClicked = PressButton;

            enabled = true;
            Logging.Info($"Computer init: {ComputerUtils.Computer.initialized}");

            foreach (var existingTerminal in FindObjectsByType<GorillaComputerTerminal>(FindObjectsSortMode.None))
            {
                QueueTerminal(existingTerminal);
            }
        }

        private void LoadClassicAssets()
        {
            try
            {
                using var stream = GetType().Assembly.GetManifestResourceStream("GorillaComputer.Content.ciassets");
                if (stream == null) return;
                var bundle = AssetBundle.LoadFromStream(stream);
                if (bundle == null) return;
                ClassicMonitorPrefab = bundle.LoadAsset<GameObject>("Monitor");
                ClassicClickSound = bundle.LoadAsset<AudioClip>("ClickSound");
                bundle.Unload(false);
            }
            catch (Exception ex)
            {
                Logging.Error($"Failed loading classic ciassets bundle: {ex.Message}");
            }
        }

        private void RegisterLegacyComputerInterfaceMods()
        {
            try
            {
                LegacyCIViewScreen.DiscoverAndRegister(this);
            }
            catch (Exception ex)
            {
                Logging.Error($"Failed bridging legacy ComputerInterface mods: {ex.Message}");
            }
        }

        private void LoadRealCIAssets()
        {
            try
            {
                using var stream = GetType().Assembly.GetManifestResourceStream("GorillaComputer.Content.cibundle");
                if (stream == null) return;
                using var ms = new System.IO.MemoryStream();
                stream.CopyTo(ms);
                var bundle = AssetBundle.LoadFromMemory(ms.ToArray());
                if (bundle == null) return;
                RealCIMonitorPrefab = bundle.LoadAsset<GameObject>("Classic Monitor");
                RealCIClickSound = bundle.LoadAsset<AudioClip>("ClickSound");
                bundle.Unload(false);
                Logging.Info($"Loaded CI bundle: prefab={RealCIMonitorPrefab != null}, click={RealCIClickSound != null}");
            }
            catch (Exception ex)
            {
                Logging.Error($"Failed loading CI cibundle: {ex.Message}");
            }
        }

        private void InitializeRealCIEngine()
        {
            try
            {
                RealCI = new RealCI.RealCIEngine();
                RealCI.OnTextChanged += text =>
                {
                    foreach (var comp in ComputerStack)
                    {
                        if (comp != null) comp.UpdateRealCIScreen(text, null);
                    }
                };
                RealCI.OnBackgroundChanged += color =>
                {
                    foreach (var comp in ComputerStack)
                    {
                        if (comp != null) comp.UpdateRealCIScreen(null, color);
                    }
                };
            }
            catch (Exception ex)
            {
                Logging.Error($"Failed initializing RealCIEngine: {ex.Message}");
            }
        }

        public void SetClassicMode(bool classic)
        {
            SetTheme(classic ? MonitorTheme.ClassicCI : MonitorTheme.MonkeOS);
        }

        public void SetTheme(MonitorTheme theme)
        {
            if (theme == MonitorTheme.RealCI && RealCIMonitorPrefab == null)
            {
                Logging.Warning("Cannot switch to CI theme because RealCIMonitorPrefab is null.");
                return;
            }

            CurrentTheme = theme;
            PlayerPrefs.SetInt("MonkeOS_ThemeMode", (int)theme);
            PlayerPrefs.SetInt("MonkeOS_ClassicMode", theme == MonitorTheme.ClassicCI ? 1 : 0);
            PlayerPrefs.Save();

            if (theme == MonitorTheme.ClassicCI && ActiveScreen != null)
            {
                ClassicState = ClassicMenuState.ActiveView;
            }
            ApplyLayoutMode();
        }

        public void ApplyLayoutMode()
        {
            var presetColor = ScreenColorPresets[ScreenColorIndex % ScreenColorPresets.Length].Color;
            bool useSolidModernColor = !HasCustomWallpaper && ScreenColorIndex != 0;
            foreach (var comp in ComputerStack)
            {
                if (comp != null)
                {
                    comp.ApplyLayoutMode(CurrentTheme);
                    comp.ApplyAppearance(Wallpaper, presetColor, useSolidModernColor);
                }
            }
            ApplyKeyThemeToAll();
        }

        public void ToggleAutoLock()
        {
            AutoLockEnabled = !AutoLockEnabled;
            PlayerPrefs.SetInt("MonkeOS_AutoLock", AutoLockEnabled ? 1 : 0);
            PlayerPrefs.Save();
            _lastInputTime = Time.realtimeSinceStartup;
        }

        public void CycleScreenColor()
        {
            ScreenColorIndex = (ScreenColorIndex + 1) % ScreenColorPresets.Length;
            PlayerPrefs.SetInt("MonkeOS_ScreenColor", ScreenColorIndex);
            PlayerPrefs.Save();
            ApplyLayoutMode();
        }

        public void CycleKeyTheme()
        {
            KeyThemeIndex = (KeyThemeIndex + 1) % KeyThemePresets.Length;
            PlayerPrefs.SetInt("MonkeOS_KeyTheme", KeyThemeIndex);
            PlayerPrefs.Save();
            ApplyKeyThemeToAll();
        }

        private void ApplyKeyThemeToAll()
        {
            bool ciTheme = IsRealCIMode;
            Color baseColor = ciTheme ? new Color(0.11f, 0.11f, 0.13f, 1f) : new Color(0.015f, 0.015f, 0.018f, 1f);
            for (int i = _keyboardBases.Count - 1; i >= 0; i--)
            {
                var mr = _keyboardBases[i];
                if (mr == null)
                {
                    _keyboardBases.RemoveAt(i);
                    continue;
                }
                var mat = mr.material;
                if (mat != null)
                {
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
                }
            }

            Color delColor;
            Color arrColor;
            if (ciTheme)
            {
                delColor = new Color(0.529f, 0.529f, 0.878f, 1f);
                arrColor = new Color(0.671f, 0.859f, 0.671f, 1f);
            }
            else
            {
                var preset = KeyThemePresets[KeyThemeIndex % KeyThemePresets.Length];
                delColor = ColorUtility.TryParseHtmlString(preset.DeleteHex, out var d) ? d : new Color(0.529f, 0.529f, 0.878f, 1f);
                arrColor = ColorUtility.TryParseHtmlString(preset.ArrowHex, out var a) ? a : new Color(0.671f, 0.859f, 0.671f, 1f);
            }

            for (int i = _allKeys.Count - 1; i >= 0; i--)
            {
                var k = _allKeys[i];
                if (k == null)
                {
                    _allKeys.RemoveAt(i);
                    continue;
                }
                if (k.Binding == KeyBinding.delete) k.SetKeyColor(delColor);
                else if (k.Binding == KeyBinding.up || k.Binding == KeyBinding.down) k.SetKeyColor(arrColor);
                else if (k.Binding == KeyBinding.option3 || k.Binding == KeyBinding.option4)
                {
                    if (ciTheme) k.SetKeyColor(delColor);
                    else k.ResetKeyColor();
                }
                else if (k.Binding == KeyBinding.option1 || k.Binding == KeyBinding.option2)
                {
                    if (ciTheme) k.SetKeyColor(arrColor);
                    else k.ResetKeyColor();
                }
            }
        }

        public void ReloadWallpapers(bool applyNow = true)
        {
            _customWallpapers.Clear();
            string dir = Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location), "Wallpapers");
            Directory.CreateDirectory(dir);

            string[] exts = [".png", ".jpg", ".jpeg"];
            var files = Directory.GetFiles(dir, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(Path.GetFileName);

            foreach (var file in files)
            {
                try
                {
                    var tex = new Texture2D(2, 2);
                    if (tex.LoadImage(File.ReadAllBytes(file)))
                    {
                        var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero);
                        _customWallpapers.Add((Path.GetFileNameWithoutExtension(file), sp));
                    }
                }
                catch (Exception ex)
                {
                    Logging.Warning($"Failed to load wallpaper '{file}': {ex.Message}");
                }
            }

            string savedName = PlayerPrefs.GetString("MonkeOS_Wallpaper", "Default");
            int foundIdx = _customWallpapers.FindIndex(w => string.Equals(w.Name, savedName, StringComparison.OrdinalIgnoreCase));
            _wallpaperIndex = foundIdx >= 0 ? foundIdx + 1 : 0;
            Wallpaper = _wallpaperIndex > 0 ? _customWallpapers[_wallpaperIndex - 1].Sprite : DefaultWallpaper;

            if (applyNow) ApplyLayoutMode();
        }

        public void CycleWallpaper()
        {
            int total = _customWallpapers.Count + 1;
            _wallpaperIndex = (_wallpaperIndex + 1) % total;
            Wallpaper = _wallpaperIndex > 0 ? _customWallpapers[_wallpaperIndex - 1].Sprite : DefaultWallpaper;
            PlayerPrefs.SetString("MonkeOS_Wallpaper", CurrentWallpaperName);
            PlayerPrefs.Save();
            ApplyLayoutMode();
        }

        public List<(string Label, ComputerScreen Screen)> GetClassicMainEntries()
        {
            var list = new List<(string Label, ComputerScreen Screen)>
            {
                ("Game Settings", null)
            };

            foreach (var screen in ScreenRegistry)
            {
                if (screen == null) continue;
                if (GameSettingsScreenTypes.Contains(screen.GetType())) continue;
                list.Add((screen.Title, screen));
            }
            return list;
        }

        public List<ComputerScreen> GetClassicGameSettingsScreens()
        {
            var list = new List<ComputerScreen>();
            foreach (var screen in ScreenRegistry)
            {
                if (screen != null && GameSettingsScreenTypes.Contains(screen.GetType()))
                    list.Add(screen);
            }
            return list;
        }

        private bool _pcKeyboardActive = false;

        public void Update()
        {
            if (TerminalQueue.Count > 0)
            {
                var queuedTerminal = TerminalQueue.Dequeue();
                InitializeComputer(queuedTerminal);
            }

            HandlePCKeyboardInput();
            if (UpdateChecker.IsGorillaLibInstalled)
            {
                TickCosmeticsBackground();
            }

            if (AutoLockEnabled && !InStartupMenu && Time.realtimeSinceStartup - _lastInputTime >= 60f)
            {
                InStartupMenu = true;
                foreach (var comp in ComputerStack)
                {
                    if (comp != null) comp.RevealStartup(true);
                }
            }
        }

        private void OnGUI()
        {
            if (_pcKeyboardActive)
            {
                GUI.Box(new Rect(10, 40, 490, 28), "MonkeOS PC Keyboard: ON (F8 toggle | Arrows, Enter, Backspace, Esc=Back, F1-F4)");
            }
        }

        private bool WasKeyPressed(KeyCode legacyKey, Key newKey)
        {
            var kb = Keyboard.current;
            return kb != null && kb[newKey].wasPressedThisFrame;
        }

        private void HandlePCKeyboardInput()
        {
            if (WasKeyPressed(KeyCode.F8, Key.F8))
            {
                _pcKeyboardActive = !_pcKeyboardActive;
                Logging.Info($"PC Keyboard mode: {(_pcKeyboardActive ? "ON" : "OFF")}");
                return;
            }

            if (!_pcKeyboardActive) return;

            if (WasKeyPressed(KeyCode.Escape, Key.Escape))
            {
                if (IsClassicMode) HandleClassicBack();
                else if (IsRealCIMode) RealCI?.ViewController?.ReturnToMainMenu();
                return;
            }
            if (WasKeyPressed(KeyCode.Return, Key.Enter) || WasKeyPressed(KeyCode.KeypadEnter, Key.NumpadEnter)) InitiateBindingAction(KeyBinding.enter);
            else if (WasKeyPressed(KeyCode.Backspace, Key.Backspace)) InitiateBindingAction(KeyBinding.delete);
            else if (WasKeyPressed(KeyCode.UpArrow, Key.UpArrow)) InitiateBindingAction(KeyBinding.up);
            else if (WasKeyPressed(KeyCode.DownArrow, Key.DownArrow)) InitiateBindingAction(KeyBinding.down);
            else if (WasKeyPressed(KeyCode.F1, Key.F1)) InitiateBindingAction(KeyBinding.option1);
            else if (WasKeyPressed(KeyCode.F2, Key.F2)) InitiateBindingAction(KeyBinding.option2);
            else if (WasKeyPressed(KeyCode.F3, Key.F3)) InitiateBindingAction(KeyBinding.option3);
            else if (WasKeyPressed(KeyCode.F4, Key.F4)) InitiateBindingAction(KeyBinding.option4);
            else if (WasKeyPressed(KeyCode.Alpha0, Key.Digit0)) InitiateBindingAction(KeyBinding.zero);
            else if (WasKeyPressed(KeyCode.Alpha1, Key.Digit1)) InitiateBindingAction(KeyBinding.one);
            else if (WasKeyPressed(KeyCode.Alpha2, Key.Digit2)) InitiateBindingAction(KeyBinding.two);
            else if (WasKeyPressed(KeyCode.Alpha3, Key.Digit3)) InitiateBindingAction(KeyBinding.three);
            else if (WasKeyPressed(KeyCode.Alpha4, Key.Digit4)) InitiateBindingAction(KeyBinding.four);
            else if (WasKeyPressed(KeyCode.Alpha5, Key.Digit5)) InitiateBindingAction(KeyBinding.five);
            else if (WasKeyPressed(KeyCode.Alpha6, Key.Digit6)) InitiateBindingAction(KeyBinding.six);
            else if (WasKeyPressed(KeyCode.Alpha7, Key.Digit7)) InitiateBindingAction(KeyBinding.seven);
            else if (WasKeyPressed(KeyCode.Alpha8, Key.Digit8)) InitiateBindingAction(KeyBinding.eight);
            else if (WasKeyPressed(KeyCode.Alpha9, Key.Digit9)) InitiateBindingAction(KeyBinding.nine);
            else
            {
                for (int i = 0; i < 26; i++)
                {
                    if (WasKeyPressed((KeyCode)((int)KeyCode.A + i), (Key)((int)Key.A + i)))
                    {
                        InitiateBindingAction((KeyBinding)((int)KeyBinding.A + i));
                        break;
                    }
                }
            }
        }

        public void RegisterScreen(Type type)
        {
            try
            {
                ComputerScreen screen = gameObject.AddComponent(type) as ComputerScreen;
                screen.enabled = false;
                RegisterScreen(screen);
            }
            catch (Exception ex)
            {
                Logging.Fatal($"Exception thrown when registering screen from type {type.FullName}");
                Logging.Error(ex);
            }
        }

        public void RegisterScreen(ComputerScreen newScreen)
        {
            if (newScreen.IsParentalLocked && PlayFabAuthenticator.instance.GetSafety())
            {
                Logging.Warning($"Screen {newScreen.GetType().Name} cannot be registered with parental lock");
                return;
            }

            if (ScreenRegistry.Contains(newScreen))
            {
                Logging.Warning($"Screen {newScreen.GetType().Name} is already included in MonkeOS registry");
                return;
            }

            ScreenRegistry.Add(newScreen);
            RealCI?.SyncRegisteredScreens(this);
        }

        public void SwitchScreen(int index)
        {
            ComputerScreen screen = ScreenRegistry.ElementAtOrDefault(index);

            try
            {
                var lastScreen = ActiveScreen;
                if (lastScreen) lastScreen.enabled = false; // Disable our old screen - if one exists

                ActiveScreenIndex = index;

                var newScreen = ActiveScreen;
                newScreen.enabled = true; // Enable our new screen

                Logging.Info($"Current screen is set to {ActiveScreen.Title} of type {ActiveScreen.GetType().Name}");

                screen.OnScreenShow();
            }
            catch (Exception ex)
            {
                Logging.Fatal($"Exception thrown when showing screen #{index}");
                Logging.Error(ex);
            }
        }

        public void PressButton(ComputerKey key, bool isLeftHand)
        {
            var handPlayer = isLeftHand ? GorillaTagger.Instance.offlineVRRig.leftHandPlayer : GorillaTagger.Instance.offlineVRRig.rightHandPlayer;
            AudioClip clip = IsRealCIMode && RealCIClickSound != null
                ? RealCIClickSound
                : (IsClassicMode && ClassicClickSound != null ? ClassicClickSound : key.ClickSound);
            if (clip != null) handPlayer.PlayOneShot(clip, 0.8f);

            InitiateBindingAction(key.Binding);
        }

        private void HandleClassicBack()
        {
            if (!TryGetComputer(out var computer)) return;
            if (ClassicState == ClassicMenuState.ActiveView)
            {
                ClassicState = _enteredFromGameSettings ? ClassicMenuState.GameSettings : ClassicMenuState.MainMenu;
            }
            else if (ClassicState == ClassicMenuState.GameSettings)
            {
                ClassicState = ClassicMenuState.MainMenu;
            }
            computer.UpdateScreen();
            computer.UpdateNavigation();
        }

        public void InitiateBindingAction(KeyBinding binding)
        {
            _lastInputTime = Time.realtimeSinceStartup;
            if (!TryGetComputer(out var computer)) return;

            if (InStartupMenu)
            {
                if (binding == KeyBinding.option4 && UpdateChecker.IsOutdated && !UpdateChecker.IsUpdating && !UpdateChecker.UpdateCompleted)
                {
                    _ = UpdateChecker.DownloadAndInstallUpdateAsync();
                    computer.RefreshUpdateUI();
                    return;
                }

                if (binding == KeyBinding.option3 && (UpdateChecker.GorillaLibOutdated || UpdateChecker.GorillaLibMissing) && !UpdateChecker.IsUpdatingGorillaLib && !UpdateChecker.GorillaLibUpdateCompleted)
                {
                    _ = UpdateChecker.DownloadAndInstallGorillaLibUpdateAsync();
                    computer.RefreshUpdateUI();
                    return;
                }

                if (UpdateChecker.IsUpdating || UpdateChecker.IsUpdatingGorillaLib)
                {
                    return;
                }

                InStartupMenu = false;

                SwitchScreen(0);
                ClassicState = ClassicMenuState.MainMenu;
                computer.RevealStartup(false);
                computer.UpdateScreen();
                computer.UpdateNavigation();

                return;
            }

            if (IsRealCIMode && RealCI != null)
            {
                RealCI.ProcessKey(binding);
                return;
            }

            if (IsClassicMode)
            {
                if (ClassicState == ClassicMenuState.MainMenu)
                {
                    var entries = GetClassicMainEntries();
                    if (entries.Count == 0) return;

                    if (binding == KeyBinding.up)
                    {
                        ClassicMenuIndex = ClassicMenuIndex > 0 ? ClassicMenuIndex - 1 : entries.Count - 1;
                    }
                    else if (binding == KeyBinding.down)
                    {
                        ClassicMenuIndex = ClassicMenuIndex >= entries.Count - 1 ? 0 : ClassicMenuIndex + 1;
                    }
                    else if (binding == KeyBinding.option1 && entries.Count > Constants.PageCapacity)
                    {
                        int page = Mathf.FloorToInt(ClassicMenuIndex / (float)Constants.PageCapacity);
                        int pageCount = Mathf.CeilToInt(entries.Count / (float)Constants.PageCapacity);
                        page = page > 0 ? page - 1 : pageCount - 1;
                        ClassicMenuIndex = page * Constants.PageCapacity;
                    }
                    else if (binding == KeyBinding.option2 && entries.Count > Constants.PageCapacity)
                    {
                        int page = Mathf.FloorToInt(ClassicMenuIndex / (float)Constants.PageCapacity);
                        int pageCount = Mathf.CeilToInt(entries.Count / (float)Constants.PageCapacity);
                        page = (page + 1) % pageCount;
                        ClassicMenuIndex = page * Constants.PageCapacity;
                    }
                    else if (binding == KeyBinding.enter)
                    {
                        ClassicMenuIndex = Mathf.Clamp(ClassicMenuIndex, 0, entries.Count - 1);
                        var selected = entries[ClassicMenuIndex];
                        if (selected.Screen == null)
                        {
                            ClassicSubMenuIndex = 0;
                            ClassicState = ClassicMenuState.GameSettings;
                        }
                        else
                        {
                            int idx = ScreenRegistry.IndexOf(selected.Screen);
                            if (idx >= 0) SwitchScreen(idx);
                            _enteredFromGameSettings = false;
                            ClassicState = ClassicMenuState.ActiveView;
                        }
                    }

                    computer.UpdateScreen();
                    computer.UpdateNavigation();
                    return;
                }

                if (ClassicState == ClassicMenuState.GameSettings)
                {
                    var gsScreens = GetClassicGameSettingsScreens();
                    if (gsScreens.Count == 0)
                    {
                        ClassicState = ClassicMenuState.MainMenu;
                        computer.UpdateScreen();
                        return;
                    }

                    if (binding == KeyBinding.up)
                    {
                        ClassicSubMenuIndex = ClassicSubMenuIndex > 0 ? ClassicSubMenuIndex - 1 : gsScreens.Count - 1;
                    }
                    else if (binding == KeyBinding.down)
                    {
                        ClassicSubMenuIndex = ClassicSubMenuIndex >= gsScreens.Count - 1 ? 0 : ClassicSubMenuIndex + 1;
                    }
                    else if (binding == KeyBinding.delete || binding == KeyBinding.option3)
                    {
                        ClassicState = ClassicMenuState.MainMenu;
                    }
                    else if (binding == KeyBinding.enter)
                    {
                        ClassicSubMenuIndex = Mathf.Clamp(ClassicSubMenuIndex, 0, gsScreens.Count - 1);
                        int idx = ScreenRegistry.IndexOf(gsScreens[ClassicSubMenuIndex]);
                        if (idx >= 0) SwitchScreen(idx);
                        _enteredFromGameSettings = true;
                        ClassicState = ClassicMenuState.ActiveView;
                    }

                    computer.UpdateScreen();
                    computer.UpdateNavigation();
                    return;
                }

                // ClassicState == ActiveView
                bool isTextScreen = ActiveScreen != null && TextInputScreenTypes.Contains(ActiveScreen.GetType());
                bool isLegacyBridge = ActiveScreen != null && ActiveScreen is LegacyCIViewScreen;
                if ((binding == KeyBinding.delete && !isTextScreen) || (binding == KeyBinding.up && !isLegacyBridge))
                {
                    HandleClassicBack();
                    return;
                }

                ActiveScreen?.ProcessScreen(binding);
                computer.UpdateScreen();
                return;
            }

            if (binding == KeyBinding.up)
            {
                SwitchScreen(ActiveScreenIndex.Value > 0 ? ActiveScreenIndex.Value - 1 : ScreenRegistry.Count - 1);
                computer.UpdateScreen();
                computer.UpdateNavigation();

                return;
            }

            if (binding == KeyBinding.down)
            {
                SwitchScreen(ActiveScreenIndex.Value >= ScreenRegistry.Count - 1 ? 0 : ActiveScreenIndex.Value + 1);
                computer.UpdateScreen();
                computer.UpdateNavigation();

                return;
            }

            ActiveScreen.ProcessScreen(binding);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AddCosmeticsScreen(List<Type> screens) => screens.Insert(3, typeof(CosmeticsScreen));

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void TickCosmeticsBackground() => Screens.CosmeticsScreen.Instance?.TickBackground();

        public async void InitializeComputer(GorillaComputerTerminal terminal)
        {
            try
            {
            if (terminal.name == "GorillaComputer_Group" || terminal.gameObject.GetPath().Contains("VirtualStump"))
            {
                Logging.Info($"Skipping Virtual Stump map selector terminal: {terminal.name}");
                return;
            }
            Logging.Info($"InitializeComputer called for {terminal.name} in scene {terminal.gameObject.scene.name}");
            Transform computerUI = terminal.transform.Find("ComputerUI");
            Transform computerTerminalScreen = computerUI ? (computerUI.Find("monitor") ?? terminal.monitorMesh.transform) : terminal.monitorMesh.transform;

            var existingComputer = ComputerStack.FirstOrDefault(c => c != null && Vector3.Distance(c.transform.position, computerTerminalScreen.position) < 0.75f);
            if (existingComputer != null)
            {
                Logging.Info($"Reusing existing monitor at {computerTerminalScreen.position} for {terminal.name}");
                InitializeKeyboard(existingComputer, terminal.transform);
                return;
            }

            GameObject monitor = Instantiate(await AssetLoader.LoadAsset<GameObject>("Monitor"));
            monitor.name = "MonkeOS";

            Transform transform = monitor.transform;
            transform.SetParent(computerTerminalScreen);
            if (terminal.name == "GorillaComputer_Group" || terminal.gameObject.GetPath().Contains("VirtualStump"))
            {
                transform.localPosition = new Vector3(-0.05f, -0.08f, 0.38f);
                transform.localEulerAngles = new Vector3(270f, 180f, 0f);
                transform.localScale = Vector3.one * 0.58f;
            }
            else
            {
                transform.localPosition = new Vector3(-0.0345f, -0.109f, 0.205f);
                transform.localEulerAngles = new Vector3(270f, 180f, 0f);
                transform.localScale = IsOverlayMonitorScene(terminal.gameObject.scene.name)
                    ? Vector3.one * 0.57f
                    : Vector3.one * 0.63f;
            }
            transform.SetParent(terminal.transform);

            if (IsOverlayMonitorScene(terminal.gameObject.scene.name))
            {
                var modelObj = transform.Find("Model");
                if (modelObj != null) modelObj.gameObject.SetActive(false);
                var standObj = transform.Find("Model/Stand");
                if (standObj != null) standObj.gameObject.SetActive(false);
                var displayObj = transform.Find("Model/Display");
                if (displayObj != null) displayObj.gameObject.SetActive(false);

                var screenObj = transform.Find("Screen");
                if (screenObj != null)
                {
                    Transform refText = terminal.myScreenText != null
                        ? terminal.myScreenText.transform
                        : computerTerminalScreen;

                    // Match exact tilt and orientation of Gorilla Tag's original monitor text
                    Quaternion deltaRot = refText.rotation * Quaternion.Inverse(screenObj.rotation);
                    transform.rotation = deltaRot * transform.rotation;

                    // Project the vanilla monitor screen center onto the exact plane of the original text
                    Vector3 meshCenter = terminal.monitorMesh != null
                        ? terminal.monitorMesh.bounds.center
                        : refText.position;
                    Plane textPlane = new Plane(refText.forward, refText.position);
                    Vector3 targetPos = textPlane.ClosestPointOnPlane(meshCenter) - refText.forward * 0.005f;

                    transform.position += (targetPos - screenObj.position);
                    Logging.Info($"Aligned {terminal.gameObject.scene.name} Screen to vanilla text plane: pos={targetPos}, rot={refText.eulerAngles}");
                }
            }

            // Make Modern monitor bezel sleek jet-black URP/Unlit
            var modernModel = transform.Find("Model");
            if (modernModel != null)
            {
                var jetBlack = new Color(0.015f, 0.015f, 0.018f, 1f);
                var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                if (unlitShader != null)
                {
                    foreach (var mr in modernModel.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mat = new Material(unlitShader);
                        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
                        if (mat.HasProperty("_Color")) mat.SetColor("_Color", jetBlack);
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
                        mr.material = mat;
                    }
                }
            }

            Transform searchRoot = terminal.transform.parent?.parent; //wish I was claude and knew how to do dis
            if (searchRoot != null && searchRoot.name == "TreeRoom")
            {
                Vector3 monitorWorldPos = computerTerminalScreen.position;
                Transform motdTransform = searchRoot.Find("TreeRoomInteractables/StaticUnlit/motdscreen");
                Vector3 motdWorldPos = motdTransform != null ? motdTransform.position : monitorWorldPos;

                GameObject bestMatch = null;
                float bestVolume = float.MaxValue;

                foreach (Transform child in searchRoot)
                {
                    if (!child.name.StartsWith("UnityTempFile-")) continue;
                    var mr = child.GetComponent<MeshRenderer>();
                    if (mr == null) continue;

                    Bounds b = mr.bounds;
                    if (b.size.magnitude > 9f) continue; // Never touch Stump walls/floor

                    Bounds padded = b;
                    padded.Expand(0.4f);

                    if (padded.Contains(monitorWorldPos) && padded.Contains(motdWorldPos))
                    {
                        float vol = b.size.x * b.size.y * b.size.z;
                        if (vol < bestVolume)
                        {
                            bestVolume = vol;
                            bestMatch = child.gameObject;
                        }
                    }
                }

                if (bestMatch != null)
                {
                    _discoveredCrtMeshName = bestMatch.name;
                    bestMatch.SetActive(false);
                    Logging.Info($"Hid Stump CRT mesh dynamically (no hardcoded hash): {bestMatch.name}");
                    CreateStumpBoardBackings(searchRoot, monitor.transform);
                }
            }
            else if (terminal.gameObject.scene.IsValid() && terminal.gameObject.scene.name != "GorillaTag" && !IsOverlayMonitorScene(terminal.gameObject.scene.name))
            {
                Vector3 monitorWorldPos = computerTerminalScreen.position;
                GameObject bestNamedMatch = null;
                float bestNamedVolume = float.MaxValue;
                GameObject bestFallbackMatch = null;
                float bestFallbackVolume = float.MaxValue;
                var rewindNamedMatches = new List<GameObject>();

                foreach (var rootGo in terminal.gameObject.scene.GetRootGameObjects())
                {
                    if (rootGo == null) continue;
                    foreach (var mr in rootGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr == null || !mr.gameObject.activeInHierarchy || !mr.enabled || !mr.gameObject.name.StartsWith("UnityTempFile-")) continue;

                        Bounds b = mr.bounds;
                        Bounds padded = b;
                        padded.Expand(0.6f);
                        if (!padded.Contains(monitorWorldPos)) continue;

                        float vol = b.size.x * b.size.y * b.size.z;

                        if (!string.IsNullOrEmpty(_discoveredCrtMeshName) &&
                            string.Equals(mr.gameObject.name, _discoveredCrtMeshName, StringComparison.Ordinal))
                        {
                            rewindNamedMatches.Add(mr.gameObject);
                            if (vol < bestNamedVolume)
                            {
                                bestNamedVolume = vol;
                                bestNamedMatch = mr.gameObject;
                            }
                            continue;
                        }

                        if (b.size.magnitude > 45f) continue;

                        if (vol < bestFallbackVolume)
                        {
                            bestFallbackVolume = vol;
                            bestFallbackMatch = mr.gameObject;
                        }
                    }
                }

                GameObject chosen = bestNamedMatch ?? bestFallbackMatch;
                if (chosen != null)
                {
                    if (TryStripCrtTriangles(chosen, monitorWorldPos, out int removedTriangles))
                    {
                        Logging.Info($"Stripped {removedTriangles} CRT triangles from {terminal.gameObject.scene.name} mesh: {chosen.transform.parent?.name}/{chosen.name}");
                    }
                    else if (terminal.gameObject.scene.name == "GTFC")
                    {
                        Logging.Warning($"Skipped hiding {chosen.name} in GTFC because triangle stripping failed (avoiding floor removal).");
                    }
                    else if (terminal.gameObject.scene.name.StartsWith("Rewind", StringComparison.OrdinalIgnoreCase) &&
                             rewindNamedMatches.Count > 0)
                    {
                        foreach (var go in rewindNamedMatches)
                        {
                            if (go == null) continue;
                            go.SetActive(false);
                            Logging.Info($"Hid {terminal.gameObject.scene.name} CRT mesh dynamically (rewind): {go.transform.parent?.name}/{go.name}");
                        }
                        foreach (var rootGo in terminal.gameObject.scene.GetRootGameObjects())
                        {
                            if (rootGo != null)
                            {
                                CreateStumpBoardBackings(rootGo.transform, monitor.transform);
                            }
                        }
                    }
                    else
                    {
                        chosen.SetActive(false);
                        Logging.Info($"Hid {terminal.gameObject.scene.name} CRT mesh dynamically (fallback): {chosen.transform.parent?.name}/{chosen.name}");
                    }
                }
            }

            var newKeyboard = computerUI ? computerUI.Find("NewKeyboard") : null;
            if (newKeyboard != null)
            {
                CreateKeyboardBase(newKeyboard, monitor.transform);
            }

            Logging.Info($"Monitor placed at world pos={transform.position}, rot={transform.eulerAngles}, scale={transform.lossyScale}, active={monitor.activeInHierarchy} (ref={computerTerminalScreen.name} pos={computerTerminalScreen.position})");

            Computer component = monitor.AddComponent<Computer>();
            component.SetTerminalScreenRef(computerTerminalScreen);

            ComputerStack.Push(component); // PUSH!

            component.OnPopRequest = () =>
            {
                TryGetComputer(out var computer);

                if (computer == component)
                {
                    ComputerStack.Pop(); // POP!

                    TryGetComputer(out computer);

                    computer.enabled = true;

                    computer.UpdateWallpaper(Wallpaper);

                    computer.UpdateScreen();

                    computer.UpdateNavigation();

                    computer.RevealStartup(InStartupMenu);
                }
            };

            component.Initiate(Wallpaper, InStartupMenu);
            var presetColor = ScreenColorPresets[ScreenColorIndex % ScreenColorPresets.Length].Color;
            component.ApplyAppearance(Wallpaper, presetColor, !HasCustomWallpaper && ScreenColorIndex != 0);

            terminal.myFunctionText.gameObject.SetActive(false);
            terminal.myScreenText.gameObject.SetActive(false);

            foreach (var t in terminal.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                if (t == null || t.transform.IsChildOf(monitor.transform)) continue;
                if (t.gameObject.GetPath().IndexOf("keyboard", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                t.enabled = false;
                t.gameObject.SetActive(false);
            }
            foreach (var t in terminal.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (t == null || t.transform.IsChildOf(monitor.transform)) continue;
                if (t.gameObject.GetPath().IndexOf("keyboard", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                t.enabled = false;
                t.gameObject.SetActive(false);
            }

            if (computerTerminalScreen != null && computerTerminalScreen != terminal.transform)
            {
                computerTerminalScreen.gameObject.SetActive(false);
                foreach (var r in computerTerminalScreen.GetComponentsInChildren<Renderer>(true))
                {
                    r.enabled = false;
                }
            }
            if (terminal.monitorMesh != null)
            {
                terminal.monitorMesh.enabled = false;
                terminal.monitorMesh.gameObject.SetActive(false);
            }

            foreach (Transform t in terminal.transform)
            {
                if (t == monitor.transform) continue;
                if (t.name.IndexOf("monitor", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    t.gameObject.SetActive(false);
                }
            }

            if (monitor.activeInHierarchy)
            {
                Logging.Info($"[Hierarchy] terminal={terminal.name}, parent={terminal.transform.parent?.name}");
                foreach (Transform c in terminal.transform)
                {
                    Logging.Info($"[Hierarchy]   child: {c.name} (active={c.gameObject.activeSelf})");
                }
                if (computerUI)
                {
                    foreach (Transform c in computerUI)
                    {
                        Logging.Info($"[Hierarchy]   computerUI child: {c.name} (active={c.gameObject.activeSelf})");
                    }
                }
            }

            if (computerUI)
            {
                InitializeKeyboard(component, terminal.transform);
                return;
            }

            bool keyboardInitialized = false;
            foreach (Transform t in terminal.transform)
            {
                if (t.name.StartsWith("monitor"))
                {
                    t.gameObject.SetActive(false);
                }

                if (t.name.StartsWith("keyboard"))
                {
                    var keys = t.Find("Buttons/Keys") ?? t;
                    InitializeKeyboard(component, keys);
                    keyboardInitialized = true;
                }
            }

            if (!keyboardInitialized)
            {
                InitializeKeyboard(component, terminal.transform);
            }
            }
            catch (Exception ex)
            {
                Logging.Fatal($"InitializeComputer failed for {terminal?.name}");
                Logging.Error(ex);
            }
        }

        private static bool TryStripCrtTriangles(GameObject target, Vector3 monitorWorldPos, out int removedTriangles)
        {
            removedTriangles = 0;
            MeshFilter mf = target.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;

            Mesh src = mf.sharedMesh;
            if (!src.isReadable)
            {
                Logging.Warning($"Mesh {target.name} is not readable (isReadable=false); cannot strip CRT triangles.");
                return false;
            }

            Vector3[] verts = src.vertices;
            Transform t = target.transform;
            Bounds crtBox = new Bounds(monitorWorldPos, new Vector3(1.7f, 1.3f, 1.7f));
            bool[] inBox = new bool[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                inBox[i] = crtBox.Contains(t.TransformPoint(verts[i]));
            }

            Mesh copy = Instantiate(src);
            copy.name = src.name + " (NoCRT)";

            for (int sub = 0; sub < src.subMeshCount; sub++)
            {
                int[] tris = src.GetTriangles(sub);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    if (inBox[tris[i]] && inBox[tris[i + 1]] && inBox[tris[i + 2]])
                    {
                        removedTriangles++;
                    }
                    else
                    {
                        kept.Add(tris[i]);
                        kept.Add(tris[i + 1]);
                        kept.Add(tris[i + 2]);
                    }
                }
                copy.SetTriangles(kept, sub);
            }

            if (removedTriangles > 0)
            {
                copy.RecalculateBounds();
                mf.sharedMesh = copy;
                return true;
            }

            Destroy(copy);
            return false;
        }

        private void CreateStumpBoardBackings(Transform treeRoom, Transform monitor)
        {
            if (treeRoom == null) return;

            var jetBlack = new Color(0.015f, 0.015f, 0.018f, 1f);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");

            foreach (var tmp in treeRoom.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                if (tmp == null) continue;
                TryCreateBoardBacking(tmp, tmp.rectTransform, tmp.text, treeRoom, monitor, jetBlack, unlitShader);
            }

            foreach (var uiText in treeRoom.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                if (uiText == null) continue;
                TryCreateBoardBacking(uiText, uiText.rectTransform, uiText.text, treeRoom, monitor, jetBlack, unlitShader);
            }
        }

        private void TryCreateBoardBacking(Component comp, RectTransform rectTransform, string text, Transform treeRoom, Transform monitor, Color jetBlack, Shader unlitShader)
        {
            if (comp == null || string.IsNullOrEmpty(text)) return;
            if (monitor != null && comp.transform.IsChildOf(monitor)) return;
            if (!comp.gameObject.activeInHierarchy) return;
            if (comp.GetComponentInParent<GorillaComputerTerminal>() != null) return;
            if (comp.name.IndexOf("debug", StringComparison.OrdinalIgnoreCase) >= 0) return;

            string upper = text.ToUpperInvariant();
            bool isMotd = upper.Contains("MESSAGE OF THE DAY");
            bool isCoc = upper.Contains("CODE OF CONDUCT") || upper.Contains("WELCOME TO GORILLA TAG");
            bool isRewindHeading = upper.Contains("WELCOME VOLCANOLOGISTS");
            if (!isMotd && !isCoc && !isRewindHeading) return;

            if (isCoc)
            {
                Vector3 cocWorldPos = comp.transform.position;
                foreach (var cocMr in treeRoom.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (cocMr == null || !cocMr.gameObject.name.StartsWith("UnityTempFile-")) continue;
                    Bounds padded = cocMr.bounds;
                    padded.Expand(0.35f);
                    if (padded.Contains(cocWorldPos) && cocMr.bounds.size.magnitude < 8f)
                    {
                        cocMr.gameObject.SetActive(false);
                        Logging.Info($"Hid Stump COC board mesh dynamically: {cocMr.gameObject.name}");
                    }
                }
            }

            if (comp.transform.Find("BoardBacking") != null) return;

            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "BoardBacking";
            Destroy(board.GetComponent<Collider>());

            board.transform.SetParent(comp.transform, false);
            Vector2 rectSize = rectTransform != null ? rectTransform.rect.size : new Vector2(2f, 1.5f);
            float w = Mathf.Max(rectSize.x * (isCoc ? 1.12f : 1.08f), 1f);
            float h = Mathf.Max(rectSize.y * (isCoc ? 1.28f : 1.08f), 1f);
            float yOffset = isCoc ? -rectSize.y * 0.04f : 0f;
            float zOffset = isCoc ? 0.02f : 0.04f;
            float zScale = isCoc ? 0.02f : 0.04f;
            board.transform.localPosition = new Vector3(0f, yOffset, zOffset);
            board.transform.localRotation = Quaternion.identity;
            board.transform.localScale = new Vector3(w, h, zScale);

            var mr = board.GetComponent<MeshRenderer>();
            var mat = new Material(unlitShader);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", null);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", null);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", jetBlack);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", jetBlack);
            mr.material = mat;

            Logging.Info($"Created board backing behind '{comp.name}' (size={w:F2}x{h:F2})");
            if (isCoc && comp is TMPro.TMP_Text tmp)
            {
                StartCoroutine(FitGorillaLibCocText(treeRoom, tmp, w));
            }
        }

        private System.Collections.IEnumerator FitGorillaLibCocText(Transform treeRoom, TMPro.TMP_Text cocTmp, float cocBoardLocalWidth)
        {
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForSeconds(0.5f);
                if (treeRoom == null || cocTmp == null) yield break;

                float maxWorldWidth = cocBoardLocalWidth * Mathf.Abs(cocTmp.transform.lossyScale.x) * 0.76f;
                foreach (var glTmp in treeRoom.GetComponentsInChildren<TMPro.TMP_Text>(true))
                {
                    if (glTmp == null || glTmp == cocTmp || string.IsNullOrEmpty(glTmp.text)) continue;
                    if (glTmp.text.IndexOf("GORILLALIBRARY", StringComparison.OrdinalIgnoreCase) < 0) continue;

                    int lastIdx = glTmp.text.LastIndexOf("GORILLALIBRARY", StringComparison.OrdinalIgnoreCase);
                    if (lastIdx > 0)
                    {
                        glTmp.text = glTmp.text.Substring(lastIdx);
                    }

                    glTmp.ForceMeshUpdate();
                    float textWorldWidth = glTmp.preferredWidth * Mathf.Abs(glTmp.transform.lossyScale.x);
                    if (textWorldWidth > maxWorldWidth && textWorldWidth > 0.001f)
                    {
                        glTmp.fontSize *= (maxWorldWidth / textWorldWidth);
                        glTmp.ForceMeshUpdate();
                    }
                }
            }
        }

        private void CreateKeyboardBase(Transform newKeyboard, Transform monitor)
        {
            if (newKeyboard.Find("MonkeOS_KeyboardBase") != null) return;

            var keys = newKeyboard.GetComponentsInChildren<GorillaKeyboardButton>(true);
            if (keys == null || keys.Length == 0) return;

            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            foreach (var k in keys)
            {
                Vector3 localPos = newKeyboard.InverseTransformPoint(k.transform.position);
                min = Vector3.Min(min, localPos);
                max = Vector3.Max(max, localPos);
            }

            Vector3 center = (min + max) * 0.5f;
            Vector3 size = max - min;

            GameObject kbBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kbBase.name = "MonkeOS_KeyboardBase";
            Destroy(kbBase.GetComponent<Collider>());

            kbBase.transform.SetParent(newKeyboard, false);
            kbBase.transform.localRotation = Quaternion.identity;
            if (size.z < size.y)
            {
                float downSign = Vector3.Dot(newKeyboard.forward, Vector3.up) >= 0f ? -1f : 1f;
                kbBase.transform.localPosition = new Vector3(center.x, center.y, center.z + downSign * 0.025f);
                kbBase.transform.localScale = new Vector3(size.x + 0.08f, size.y + 0.08f, 0.04f);
            }
            else
            {
                float downSign = Vector3.Dot(newKeyboard.up, Vector3.up) >= 0f ? -1f : 1f;
                kbBase.transform.localPosition = new Vector3(center.x, center.y + downSign * 0.025f, center.z);
                kbBase.transform.localScale = new Vector3(size.x + 0.08f, 0.04f, size.z + 0.08f);
            }

            var baseColor = IsRealCIMode ? new Color(0.11f, 0.11f, 0.13f, 1f) : new Color(0.015f, 0.015f, 0.018f, 1f);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            var baseMat = new Material(unlitShader);
            if (baseMat.HasProperty("_MainTex")) baseMat.SetTexture("_MainTex", null);
            if (baseMat.HasProperty("_BaseMap")) baseMat.SetTexture("_BaseMap", null);
            if (baseMat.HasProperty("_Color")) baseMat.SetColor("_Color", baseColor);
            if (baseMat.HasProperty("_BaseColor")) baseMat.SetColor("_BaseColor", baseColor);
            var baseMr = kbBase.GetComponent<MeshRenderer>();
            baseMr.material = baseMat;
            _keyboardBases.Add(baseMr);

            Logging.Info($"Created black keyboard base at localPos={kbBase.transform.localPosition}, localScale={kbBase.transform.localScale}");
        }

        private void InitializeKeyboard(Computer computer, Transform buttonParent)
        {
            if (buttonParent == null)
            {
                Logging.Error($"Computer has a null keyboard that cannot be initialized");
                return;
            }

            GorillaKeyboardButton[] keyboardButtons = buttonParent.GetComponentsInChildren<GorillaKeyboardButton>(true);

            if (keyboardButtons == null || keyboardButtons.Length == 0)
            {
                Logging.Error($"Computer has no keys to replace under {buttonParent.name}");
                return;
            }

            Logging.Info($"Replacing {keyboardButtons.Length} keyboard buttons under {buttonParent.name}");

            var preset = KeyThemePresets[KeyThemeIndex % KeyThemePresets.Length];
            Color purpleDelete = ColorUtility.TryParseHtmlString(preset.DeleteHex, out Color p) ? p : new Color(0.529f, 0.529f, 0.878f, 1f);
            Color greenArrow = ColorUtility.TryParseHtmlString(preset.ArrowHex, out Color g) ? g : new Color(0.671f, 0.859f, 0.671f, 1f);

            for (int i = 0; i < keyboardButtons.Length; i++)
            {
                var button = keyboardButtons[i];

                var key = button.AddComponent<ComputerKey>();
                key.Computer = computer;
                key.ClickSound = key.Binding.IsFunctionKey() ? KeyClickLarge : KeyClickSmall;
                _allKeys.Add(key);

                if (key.Binding == KeyBinding.delete)
                {
                    key.SetKeyColor(purpleDelete);
                }
                else if (key.Binding == KeyBinding.up || key.Binding == KeyBinding.down)
                {
                    key.SetKeyColor(greenArrow);
                }
                else if (IsRealCIMode && (key.Binding == KeyBinding.option3 || key.Binding == KeyBinding.option4))
                {
                    key.SetKeyColor(purpleDelete);
                }
                else if (IsRealCIMode && (key.Binding == KeyBinding.option1 || key.Binding == KeyBinding.option2))
                {
                    key.SetKeyColor(greenArrow);
                }
            }
        }

        public void OnFailureRecieved(string failMessage)
        {
            if (failMessage == null || failMessage == "") return;

            failMessage = failMessage.ToSentenceCase().Replace("steam", "Steam").Replace("gorilla tag", "Gorilla Tag");

            Logging.Warning($"howdy: {failMessage}");

            ScreenOverride = new ScreenOverride()
            {
                Title = "Warning",
                Summary = "Please read the entirety of the following message:",
                Content = failMessage
            };

            if (TryGetComputer(out var computer))
            {
                computer.UpdateScreen();
                computer.UpdateNavigation();
            }
        }

        public bool TryGetComputer(out Computer computer)
        {
            computer = ActiveComputer;
            return computer;
        }

        public static bool IsOverlayMonitorScene(string sceneName)
        {
            return string.Equals(sceneName, "GTFC", StringComparison.OrdinalIgnoreCase)
                || string.Equals(sceneName, "Cave", StringComparison.OrdinalIgnoreCase);
        }

        public static void QueueTerminal(GorillaComputerTerminal terminal)
        {
            if (UpgradedTerminals.Contains(terminal)) return;
            UpgradedTerminals.Add(terminal);

            if (CheckScene(terminal.gameObject.scene, terminal))
            {
                TerminalQueue.Enqueue(terminal);
            }
        }

        public static bool CheckScene(Scene scene, GorillaComputerTerminal terminal)
        {
            int buildIndex = scene.buildIndex;

            if (!Enum.IsDefined(typeof(SceneIndex), buildIndex))
            {
                Logging.Info("Valid custom terminal");
                return true;
            }

            var sceneIndex = (SceneIndex)buildIndex;

            if (sceneIndex == SceneIndex.MonkeBlocks && !terminal)
            {
                terminal = scene.GetComponentInHierarchy<GorillaComputerTerminal>(true);
                if (terminal)
                {
                    terminal.transform.parent.gameObject.SetActive(true);
                    Logging.Info("Valid 'MonkeBlocks' terminal");
                    return true;
                }
                return false;
            }

            var path = terminal.gameObject.GetPath();

            if (sceneIndex == SceneIndex.GT && path.Contains("MonkeBlocksRoomPersistent"))
            {
                terminal.transform.parent.gameObject.SetActive(false);
                Logging.Info("Invalid duplicate terminal");
                return false;
            }

            Logging.Info($"Valid '{sceneIndex}' terminal {terminal.name}");
            return true;
        }
    }
}
