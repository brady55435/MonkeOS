using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using GorillaComputer.RealCI.ViewLib;

namespace GorillaComputer.RealCI.Views
{
    public class ModListView : ComputerView
    {
        private readonly List<PluginInfo> _plugins = new();
        private readonly UISelectionHandler _selectionHandler;
        private readonly UIElementPageHandler<PluginInfo> _pageHandler;

        public ModListView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down, EKeyboardKey.Option1);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.OnSelected += idx =>
            {
                if (idx >= 0 && idx < _plugins.Count)
                {
                    var p = _plugins[idx];
                    if (p.Instance != null)
                    {
                        p.Instance.enabled = !p.Instance.enabled;
                        Redraw();
                    }
                }
            };

            _pageHandler = new UIElementPageHandler<PluginInfo>(EKeyboardKey.Left, EKeyboardKey.Right)
            {
                Footer = "<color=#ffffff50>{0}{1}        <align=\"right\"><margin-right=2em>page {2}/{3}</margin></align></color>",
                EntriesPerPage = 8
            };
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _plugins.Clear();
            _plugins.AddRange(Chainloader.PluginInfos.Values
                .Where(p => p?.Instance != null)
                .OrderBy(p => p.Metadata.Name));
            _selectionHandler.MaxIdx = _plugins.Count - 1;
            _pageHandler.SetElements(_plugins.ToArray());
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Installed Mods", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[OPT 1] Toggle Enabled  [OPT 2] Page</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            int lineIdx = _pageHandler.MovePageToIdx(_selectionHandler.CurrentSelectionIndex);
            _pageHandler.EnumarateElements((plugin, idx) =>
            {
                string state = plugin.Instance.enabled ? "<color=#9be68a>[ON]</color>" : "<color=#ff5555>[OFF]</color>";
                string label = $"{state} {plugin.Metadata.Name} {plugin.Metadata.Version}";
                sb.AppendLine(_selectionHandler.GetIndicatedText(idx, lineIdx, label));
            });
            _pageHandler.AppendFooter(sb);
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Delete)
            {
                ReturnView();
                return;
            }
            if (key == EKeyboardKey.Option2)
            {
                _pageHandler.NextPage();
                Redraw();
                return;
            }
            if (_selectionHandler.HandleKeypress(key) || _pageHandler.HandleKeyPress(key))
            {
                Redraw();
            }
        }
    }

    public class DetailsView : ComputerView
    {
        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Details", PrimaryColor).AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            string room = BaseGameInterface.GetRoomCode() ?? "Not in room";
            int inRoom = BaseGameInterface.GetPlayersInRoom();
            int online = BaseGameInterface.GetGlobalPlayersOnline();
            int ping = Photon.Pun.PhotonNetwork.IsConnected ? Photon.Pun.PhotonNetwork.GetPing() : 0;

            sb.Append("Name:   ").AppendClr(BaseGameInterface.GetName() ?? "Unknown", "9be68a").AppendLine();
            sb.Append("Room:   ").AppendClr(room, PrimaryColor).AppendLine();
            sb.Append("Lobby:  ").AppendLine(inRoom > 0 ? $"{inRoom} players" : "-");
            sb.Append("Online: ").AppendLine($"{online:n0}");
            sb.Append("Ping:   ").AppendLine($"{ping}ms");
            sb.Append("Queue:  ").AppendLine(BaseGameInterface.GetQueue());
            sb.Append("Host:   ").AppendLine($"MonkeOS v{Constants.Version} (CI)");
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Delete)
            {
                ReturnView();
                return;
            }
            if (key == EKeyboardKey.Enter || key == EKeyboardKey.Option1)
            {
                Redraw();
            }
        }
    }

    public class CommandLineView : ComputerView
    {
        private readonly UITextInputHandler _input = new();
        private string _output = "Type 'help' and press ENTER.";

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Command Line", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[ENTER] Run  [OPT 1] Space</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.Append("> ").AppendClr(_input.Text + "_", PrimaryColor).AppendLine().AppendLine();
            sb.AppendLine(_output);
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Enter)
            {
                var engine = RealCIEngine.Instance;
                if (engine != null)
                {
                    engine.Commands.Execute(_input.Text, out _output);
                }
                _input.Text = "";
                Redraw();
                return;
            }
            if (key == EKeyboardKey.Option1)
            {
                _input.TypeChar(" ");
                Redraw();
                return;
            }
            if (_input.HandleKey(key))
            {
                Redraw();
            }
        }
    }

    public class ComputerSettingsView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;
        private int _r = 13, _g = 13, _b = 13;

        public ComputerSettingsView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 2;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            var engine = RealCIEngine.Instance;
            if (engine != null)
            {
                UnityEngine.Color32 c = engine.BackgroundColor;
                _r = UnityEngine.Mathf.RoundToInt(c.r / 255f * 9f);
                _g = UnityEngine.Mathf.RoundToInt(c.g / 255f * 9f);
                _b = UnityEngine.Mathf.RoundToInt(c.b / 255f * 9f);
            }
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Computer Settings", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>BG Color [UP/DOWN] Select  [0-9] Set</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"Red:   {_r}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Green: {_g}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"Blue:  {_b}"));
            sb.AppendLine().Append("<color=#ffffff60>Press OPT 1 to reset default</color>");
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Delete)
            {
                ReturnView();
                return;
            }
            if (_selectionHandler.HandleKeypress(key))
            {
                Redraw();
                return;
            }
            if (key == EKeyboardKey.Option1)
            {
                var def = new UnityEngine.Color(0.05f, 0.05f, 0.05f, 1f);
                _r = _g = _b = 1;
                SetBackground(def);
                Redraw();
                return;
            }
            if (key.TryParseNumber(out int num))
            {
                switch (_selectionHandler.CurrentSelectionIndex)
                {
                    case 0: _r = num; break;
                    case 1: _g = num; break;
                    case 2: _b = num; break;
                }
                SetBackground(new UnityEngine.Color(_r / 9f * 0.4f, _g / 9f * 0.4f, _b / 9f * 0.4f, 1f));
                Redraw();
            }
        }
    }

    public class ThemeSwitchView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public ThemeSwitchView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down, EKeyboardKey.Enter);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 2;
            _selectionHandler.OnSelected += idx =>
            {
                var main = Behaviours.Singleton<Behaviours.Main>.Instance;
                if (main == null) return;
                switch (idx)
                {
                    case 0: main.SetTheme(Behaviours.Main.MonitorTheme.MonkeOS); break;
                    case 1: main.SetTheme(Behaviours.Main.MonitorTheme.ClassicCI); break;
                    case 2: main.SetTheme(Behaviours.Main.MonitorTheme.RealCI); break;
                }
                Redraw();
            };
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            var main = Behaviours.Singleton<Behaviours.Main>.Instance;
            _selectionHandler.CurrentSelectionIndex = main != null ? (int)main.CurrentTheme : 2;
            Redraw();
        }

        private void Redraw()
        {
            var main = Behaviours.Singleton<Behaviours.Main>.Instance;
            var cur = main != null ? main.CurrentTheme : Behaviours.Main.MonitorTheme.RealCI;

            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Switch Monitor Theme", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[ENTER] Select  [DELETE] Back</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"MonkeOS   {(cur == Behaviours.Main.MonitorTheme.MonkeOS ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Legacy CI {(cur == Behaviours.Main.MonitorTheme.ClassicCI ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"CI        {(cur == Behaviours.Main.MonitorTheme.RealCI ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Delete)
            {
                ReturnView();
                return;
            }
            if (_selectionHandler.HandleKeypress(key))
            {
                Redraw();
            }
        }
    }

    public class MonkeOSScreenView : ComputerView
    {
        public Behaviours.ComputerScreen ActiveScreen { get; private set; }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            ActiveScreen = args != null && args.Length > 0 ? args[0] as Behaviours.ComputerScreen : null;
            var main = Behaviours.Singleton<Behaviours.Main>.Instance;
            if (ActiveScreen != null && main != null)
            {
                int idx = main.ScreenRegistry.IndexOf(ActiveScreen);
                if (idx >= 0)
                {
                    main.SwitchScreen(idx);
                }
                else
                {
                    ActiveScreen.enabled = true;
                    ActiveScreen.OnScreenShow();
                }
            }
            Redraw();
        }

        public void Redraw(string contentOverride = null)
        {
            if (ActiveScreen == null)
            {
                SetText("No screen selected.");
                return;
            }

            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr(ActiveScreen.Title, PrimaryColor).AppendLine();
            if (!string.IsNullOrEmpty(ActiveScreen.Summary))
            {
                sb.Append("<color=#ffffff70>").Append(ActiveScreen.Summary).Append("</color>").AppendLine();
            }
            sb.Append("<color=#ffffff50>[OPT 4] CI Home Menu</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();
            sb.Append(contentOverride ?? ActiveScreen.GetContent() ?? "");
            SetText(sb);
        }

        public void ProcessBinding(Models.KeyBinding binding)
        {
            if (binding == Models.KeyBinding.option4)
            {
                if (ActiveScreen != null) ActiveScreen.enabled = false;
                ReturnToMainMenu();
                return;
            }
            if (ActiveScreen != null)
            {
                ActiveScreen.ProcessScreen(binding);
                Redraw();
            }
        }
    }
}
