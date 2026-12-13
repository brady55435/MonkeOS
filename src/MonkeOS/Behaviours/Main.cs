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
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GorillaComputer.Behaviours
{
    internal class Main : Singleton<Main>
    {
        public static readonly UniqueQueue<GorillaComputerTerminal> TerminalQueue = [];

        private static readonly List<GorillaComputerTerminal> UpgradedTerminals = [];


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
        public AudioClip KeyClickSmall, KeyClickLarge;

        protected async override void Initialize()
        {
            base.Initialize();

            enabled = false;


            var wallpaperTexture = await AssetLoader.GetWallpaperTexture();
            Wallpaper = Sprite.Create(wallpaperTexture, new Rect(0, 0, wallpaperTexture.width, wallpaperTexture.height), Vector2.zero);

            KeyClickSmall = await AssetLoader.LoadAsset<AudioClip>("Click");
            KeyClickLarge = await AssetLoader.LoadAsset<AudioClip>("ClickLarge");


            var builtinScreens = new List<Type>()
            {
                typeof(RoomScreen),
                typeof(ModdedScreen),
                typeof(MonkeForgeScreen),
                typeof(MapsScreen),
                typeof(CosmeticsScreen),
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

        private bool _pcKeyboardActive = false;

        public void Update()
        {
            if (TerminalQueue.Count > 0)
            {
                var queuedTerminal = TerminalQueue.Dequeue();
                InitializeComputer(queuedTerminal);
            }

            HandlePCKeyboardInput();
        }

        private void OnGUI()
        {
            if (_pcKeyboardActive)
            {
                GUI.Box(new Rect(10, 40, 460, 28), "GorillaComputer PC Keyboard: ON (F8 toggle | Arrows, Enter, Backspace, F1-F3)");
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

            if (WasKeyPressed(KeyCode.Return, Key.Enter) || WasKeyPressed(KeyCode.KeypadEnter, Key.NumpadEnter)) InitiateBindingAction(KeyBinding.enter);
            else if (WasKeyPressed(KeyCode.Backspace, Key.Backspace)) InitiateBindingAction(KeyBinding.delete);
            else if (WasKeyPressed(KeyCode.UpArrow, Key.UpArrow)) InitiateBindingAction(KeyBinding.up);
            else if (WasKeyPressed(KeyCode.DownArrow, Key.DownArrow)) InitiateBindingAction(KeyBinding.down);
            else if (WasKeyPressed(KeyCode.F1, Key.F1)) InitiateBindingAction(KeyBinding.option1);
            else if (WasKeyPressed(KeyCode.F2, Key.F2)) InitiateBindingAction(KeyBinding.option2);
            else if (WasKeyPressed(KeyCode.F3, Key.F3)) InitiateBindingAction(KeyBinding.option3);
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
                Logging.Warning($"Screen {newScreen.GetType().Name} is already included in GorillaComputer registry");
                return;
            }

            ScreenRegistry.Add(newScreen);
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
            handPlayer.PlayOneShot(key.ClickSound, 0.8f);

            InitiateBindingAction(key.Binding);
        }

        public void InitiateBindingAction(KeyBinding binding)
        {
            if (!TryGetComputer(out var computer)) return;

            if (InStartupMenu)
            {
                InStartupMenu = false;

                SwitchScreen(0);
                computer.RevealStartup(false);
                computer.UpdateScreen();
                computer.UpdateNavigation();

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
            monitor.name = "GorillaComputer";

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
                transform.localScale = Vector3.one * 0.63f;
            }
            transform.SetParent(terminal.transform);

            if (terminal.gameObject.scene.name == "GTFC")
            {
                var modelObj = transform.Find("Model");
                if (modelObj != null) modelObj.gameObject.SetActive(false);
            }

            Transform searchRoot = terminal.transform.parent?.parent;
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
                    bestMatch.SetActive(false);
                    Logging.Info($"Hid Stump CRT mesh dynamically (no hardcoded hash): {bestMatch.name}");
                    CreateStumpBoardBackings(searchRoot, monitor.transform);
                }
            }

            var newKeyboard = computerUI ? computerUI.Find("NewKeyboard") : null;
            if (newKeyboard != null)
            {
                CreateKeyboardBase(newKeyboard, monitor.transform);
            }

            Logging.Info($"Monitor placed at world pos={transform.position}, rot={transform.eulerAngles}, scale={transform.lossyScale}, active={monitor.activeInHierarchy} (ref={computerTerminalScreen.name} pos={computerTerminalScreen.position})");

            Computer component = monitor.AddComponent<Computer>();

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

            terminal.myFunctionText.gameObject.SetActive(false);
            terminal.myScreenText.gameObject.SetActive(false);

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

        private void CreateStumpBoardBackings(Transform treeRoom, Transform monitor)
        {
            if (treeRoom == null) return;

            var displayMat = monitor.Find("Model/Display")?.GetComponent<MeshRenderer>()?.sharedMaterial;

            foreach (var tmp in treeRoom.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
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
                if (displayMat != null)
                {
                    mr.material = new Material(displayMat);
                    mr.material.color = new Color(0.05f, 0.05f, 0.06f);
                }
                else
                {
                    mr.material.color = new Color(0.05f, 0.05f, 0.06f);
                }

                Logging.Info($"Created board backing behind '{tmp.name}' (size={w:F2}x{h:F2})");
            }
        }

        private void CreateKeyboardBase(Transform newKeyboard, Transform monitor)
        {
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
            kbBase.name = "GorillaComputerKeyboardBase";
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

            var displayRenderer = monitor.Find("Model/Display")?.GetComponent<MeshRenderer>();
            var baseRenderer = kbBase.GetComponent<MeshRenderer>();
            if (displayRenderer != null && displayRenderer.sharedMaterial != null)
            {
                baseRenderer.sharedMaterial = displayRenderer.sharedMaterial;
            }
            else
            {
                baseRenderer.material.color = new Color(0.12f, 0.12f, 0.14f);
            }

            Logging.Info($"Created black keyboard base at localPos={kbBase.transform.localPosition}, localScale={kbBase.transform.localScale}");
        }

        private void InitializeKeyboard(Computer computer, Transform buttonParent)
        {
            if (buttonParent == null)
            {
                Logging.Error($"Computer has a null keyboard that cannot be initialized");
                return;
            }

            var keyMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            GorillaKeyboardButton[] keyboardButtons = buttonParent.GetComponentsInChildren<GorillaKeyboardButton>(true);

            if (keyboardButtons == null || keyboardButtons.Length == 0)
            {
                Logging.Error($"Computer has no keys to replace under {buttonParent.name}");
                return;
            }

            Logging.Info($"Replacing {keyboardButtons.Length} keyboard buttons under {buttonParent.name}");

            for (int i = 0; i < keyboardButtons.Length; i++)
            {
                var button = keyboardButtons[i];

                var key = button.AddComponent<ComputerKey>();
                key.Computer = computer;
                key.ClickSound = key.Binding.IsFunctionKey() ? KeyClickLarge : KeyClickSmall;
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
