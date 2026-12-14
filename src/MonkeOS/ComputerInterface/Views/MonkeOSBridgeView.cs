using System;
using System.Text;
using ComputerInterface.Behaviors;
using ComputerInterface.Enumerations;
using ComputerInterface.Extensions;
using ComputerInterface.Interfaces;
using ComputerInterface.Models;
using ComputerInterface.Tools;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.Screens;

namespace ComputerInterface.Views;

internal class MonkeOSScreenEntry : IComputerViewEntry {
    public ComputerScreen Screen { get; }
    public string EntryName => Screen?.Title ?? "Custom Screen";
    public Type EntryComputerView => typeof(MonkeOSBridgeView);

    public MonkeOSScreenEntry(ComputerScreen screen) {
        Screen = screen;
    }
}

public class MonkeOSBridgeView : ComputerView {
    private ComputerScreen _screen;
    private string _lastContent = "";
    private bool _subscribed;

    protected virtual Type BuiltInScreenType => null;

    public override void OnViewShown(object[] arguments) {
        _lastContent = "";

        if (arguments != null && arguments.Length > 0 && arguments[0] is ComputerScreen passedScreen) {
            if (_screen != null && _screen != passedScreen && BuiltInScreenType == null)
                _screen.enabled = false;
            _screen = passedScreen;
        } else if (BuiltInScreenType != null && Main.Singleton != null) {
            if (_screen == null) {
                _screen = Main.Singleton.gameObject.GetComponent(BuiltInScreenType) as ComputerScreen
                       ?? Main.Singleton.gameObject.AddComponent(BuiltInScreenType) as ComputerScreen;
            }
        } else if (BuiltInScreenType == null) {
            if (_screen != null) _screen.enabled = false;
            _screen = null;
        }

        if (!_subscribed) {
            ComputerScreen.UpdateScreenAction += OnScreenUpdated;
            _subscribed = true;
        }

        if (_screen != null) {
            try {
                _screen.enabled = true;
                _screen.OnScreenShow();
                _lastContent = _screen.GetContent() ?? "";
            } catch (Exception ex) {
                Logging.Error($"Error showing screen {_screen.GetType().Name}: {ex.Message}");
                _lastContent = $"<color=red>Error loading screen: {ex.Message}</color>";
            }
        }

        UpdateViewScreen();
    }

    private void OnScreenUpdated(ComputerScreen screen, string content) {
        if (screen == null || screen != _screen || Main.Singleton?.CurrentComputerView != this) return;
        try {
            _lastContent = content ?? screen.GetContent() ?? "";
        } catch (Exception ex) {
            Logging.Error($"Error updating screen {screen.GetType().Name}: {ex.Message}");
            _lastContent = $"<color=red>Error: {ex.Message}</color>";
        }
        UpdateViewScreen();
    }

    protected override string GetViewText() {
        var sb = new StringBuilder();
        string title = _screen?.Title ?? "MonkeOS";
        string summary = _screen?.Summary ?? "";

        sb.BeginCenter().MakeBar('-', ScreenWidth - 4, 0, "ffffff10").AppendLine();
        sb.AppendClr(title, PrimaryColor).AppendLine();
        sb.MakeBar('-', ScreenWidth - 4, 0, "ffffff10").EndAlign().AppendLine();

        string body = _lastContent;
        if (string.IsNullOrEmpty(body) && _screen != null) {
            try {
                body = _screen.GetContent() ?? "";
            } catch (Exception ex) {
                Logging.Error($"Error reading content from {_screen.GetType().Name}: {ex.Message}");
                body = $"<color=red>Error: {ex.Message}</color>";
            }
        }

        if (!string.IsNullOrEmpty(body))
            sb.AppendLine(body.TrimEnd('\r', '\n'));

        if (!string.IsNullOrEmpty(summary)) {
            string flatSummary = summary.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", " | ");
            sb.AppendLine();
            sb.BeginColor("ffffff70").AppendSize(flatSummary, 75).EndColor();
        }
        sb.AppendLine();
        sb.BeginColor("ffffff50").AppendSize("[BACK] Return to Main Menu", 75).EndColor();

        return sb.ToString();
    }

    public override void OnButtonPressed(EKeyboardButton pressedButton) {
        if (pressedButton == EKeyboardButton.Back) {
            if (_screen != null && BuiltInScreenType == null)
                _screen.enabled = false;
            _lastContent = "";
            ReturnToMainMenu();
            return;
        }

        if (_screen == null) return;

        if (TryMapKey(pressedButton, out KeyBinding binding)) {
            try {
                _screen.ProcessScreen(binding);
                _lastContent = _screen.GetContent() ?? "";
            } catch (Exception ex) {
                Logging.Error($"Error processing key {binding} in {_screen.GetType().Name}: {ex.Message}");
                _lastContent = $"<color=red>Error: {ex.Message}</color>";
            }
            UpdateViewScreen();
        }
    }

    private static bool TryMapKey(EKeyboardButton btn, out KeyBinding binding) {
        switch (btn) {
            case EKeyboardButton.NUM0: binding = KeyBinding.zero; return true;
            case EKeyboardButton.NUM1: binding = KeyBinding.one; return true;
            case EKeyboardButton.NUM2: binding = KeyBinding.two; return true;
            case EKeyboardButton.NUM3: binding = KeyBinding.three; return true;
            case EKeyboardButton.NUM4: binding = KeyBinding.four; return true;
            case EKeyboardButton.NUM5: binding = KeyBinding.five; return true;
            case EKeyboardButton.NUM6: binding = KeyBinding.six; return true;
            case EKeyboardButton.NUM7: binding = KeyBinding.seven; return true;
            case EKeyboardButton.NUM8: binding = KeyBinding.eight; return true;
            case EKeyboardButton.NUM9: binding = KeyBinding.nine; return true;
            case EKeyboardButton.Up: binding = KeyBinding.up; return true;
            case EKeyboardButton.Down: binding = KeyBinding.down; return true;
            case EKeyboardButton.Enter: binding = KeyBinding.enter; return true;
            case EKeyboardButton.Delete: binding = KeyBinding.delete; return true;
            case EKeyboardButton.Option1: binding = KeyBinding.option1; return true;
            case EKeyboardButton.Option2: binding = KeyBinding.option2; return true;
            case EKeyboardButton.Option3: binding = KeyBinding.option3; return true;
            case EKeyboardButton.A: binding = KeyBinding.A; return true;
            case EKeyboardButton.B: binding = KeyBinding.B; return true;
            case EKeyboardButton.C: binding = KeyBinding.C; return true;
            case EKeyboardButton.D: binding = KeyBinding.D; return true;
            case EKeyboardButton.E: binding = KeyBinding.E; return true;
            case EKeyboardButton.F: binding = KeyBinding.F; return true;
            case EKeyboardButton.G: binding = KeyBinding.G; return true;
            case EKeyboardButton.H: binding = KeyBinding.H; return true;
            case EKeyboardButton.I: binding = KeyBinding.I; return true;
            case EKeyboardButton.J: binding = KeyBinding.J; return true;
            case EKeyboardButton.K: binding = KeyBinding.K; return true;
            case EKeyboardButton.L: binding = KeyBinding.L; return true;
            case EKeyboardButton.M: binding = KeyBinding.M; return true;
            case EKeyboardButton.N: binding = KeyBinding.N; return true;
            case EKeyboardButton.O: binding = KeyBinding.O; return true;
            case EKeyboardButton.P: binding = KeyBinding.P; return true;
            case EKeyboardButton.Q: binding = KeyBinding.Q; return true;
            case EKeyboardButton.R: binding = KeyBinding.R; return true;
            case EKeyboardButton.S: binding = KeyBinding.S; return true;
            case EKeyboardButton.T: binding = KeyBinding.T; return true;
            case EKeyboardButton.U: binding = KeyBinding.U; return true;
            case EKeyboardButton.V: binding = KeyBinding.V; return true;
            case EKeyboardButton.W: binding = KeyBinding.W; return true;
            case EKeyboardButton.X: binding = KeyBinding.X; return true;
            case EKeyboardButton.Y: binding = KeyBinding.Y; return true;
            case EKeyboardButton.Z: binding = KeyBinding.Z; return true;
            default:
                binding = default;
                return false;
        }
    }
}

internal class ModdedEntry : IComputerViewEntry {
    public string EntryName => "Modded Lobbies";
    public Type EntryComputerView => typeof(ModdedView);
}

internal class ModdedView : MonkeOSBridgeView {
    protected override Type BuiltInScreenType => typeof(ModdedScreen);
}

internal class MonkeForgeEntry : IComputerViewEntry {
    public string EntryName => "MonkeForge";
    public Type EntryComputerView => typeof(MonkeForgeView);
}

internal class MonkeForgeView : MonkeOSBridgeView {
    protected override Type BuiltInScreenType => typeof(MonkeForgeScreen);
}

internal class CosmeticsEntry : IComputerViewEntry {
    public string EntryName => "Cosmetics";
    public Type EntryComputerView => typeof(CosmeticsView);
}

internal class CosmeticsView : MonkeOSBridgeView {
    protected override Type BuiltInScreenType => typeof(CosmeticsScreen);

    public static void EnsureInitialized() {
        if (Main.Singleton == null) return;
        if (Main.Singleton.gameObject.GetComponent<CosmeticsScreen>() == null) {
            var comp = Main.Singleton.gameObject.AddComponent<CosmeticsScreen>();
            comp.enabled = false;
        }
    }
}

internal class MapsEntry : IComputerViewEntry {
    public string EntryName => "Maps";
    public Type EntryComputerView => typeof(MapsView);
}

internal class MapsView : MonkeOSBridgeView {
    protected override Type BuiltInScreenType => typeof(MapsScreen);
}
