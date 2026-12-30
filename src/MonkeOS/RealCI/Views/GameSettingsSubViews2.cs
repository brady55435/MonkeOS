using System.Text;
using GorillaComputer.RealCI.ViewLib;

namespace GorillaComputer.RealCI.Views
{
    public class TurnSettingView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public TurnSettingView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 2;
            _selectionHandler.OnSelected += idx =>
            {
                BaseGameInterface.SetTurnMode((BaseGameInterface.ETurnMode)idx);
                Redraw();
            };
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _selectionHandler.CurrentSelectionIndex = (int)BaseGameInterface.GetTurnMode();
            Redraw();
        }

        private void Redraw()
        {
            var mode = BaseGameInterface.GetTurnMode();
            int speed = BaseGameInterface.GetTurnValue();

            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Turn", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[UP/DOWN] Mode  [1-9] Speed</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"Snap   {(mode == BaseGameInterface.ETurnMode.Snap ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Smooth {(mode == BaseGameInterface.ETurnMode.Smooth ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"None   {(mode == BaseGameInterface.ETurnMode.None ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine().Append("Turn Speed: ").AppendClr(speed.ToString(), PrimaryColor);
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
                BaseGameInterface.SetTurnMode((BaseGameInterface.ETurnMode)_selectionHandler.CurrentSelectionIndex);
                Redraw();
                return;
            }
            if (key.TryParseNumber(out int num) && num >= 1)
            {
                BaseGameInterface.SetTurnValue(num);
                Redraw();
            }
        }
    }

    public class MicSettingView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public MicSettingView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 2;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _selectionHandler.CurrentSelectionIndex = (int)BaseGameInterface.GetPttMode();
            Redraw();
        }

        private void Redraw()
        {
            var mode = BaseGameInterface.GetPttMode();
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Mic", PrimaryColor).AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"All Chat     {(mode == BaseGameInterface.EPTTMode.AllChat ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Push to Talk {(mode == BaseGameInterface.EPTTMode.PushToTalk ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"Push to Mute {(mode == BaseGameInterface.EPTTMode.PushToMute ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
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
                BaseGameInterface.SetPttMode((BaseGameInterface.EPTTMode)_selectionHandler.CurrentSelectionIndex);
                Redraw();
            }
        }
    }

    public class QueueView : ComputerView
    {
        private static readonly string[] Queues = { "DEFAULT", "MINIGAMES", "COMPETITIVE", "MODDED" };
        private readonly UISelectionHandler _selectionHandler;

        public QueueView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = Queues.Length - 1;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            string cur = BaseGameInterface.GetQueue();
            int idx = System.Array.IndexOf(Queues, cur);
            _selectionHandler.CurrentSelectionIndex = idx >= 0 ? idx : 0;
            Redraw();
        }

        private void Redraw()
        {
            string cur = BaseGameInterface.GetQueue();
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Queue", PrimaryColor).AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            for (int i = 0; i < Queues.Length; i++)
            {
                string active = cur == Queues[i] ? "<color=#9be68a>[ACTIVE]</color>" : "";
                sb.AppendLine(_selectionHandler.GetIndicatedText(i, $"{Queues[i]} {active}"));
            }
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
                BaseGameInterface.SetQueue(Queues[_selectionHandler.CurrentSelectionIndex]);
                Redraw();
            }
        }
    }

    public class GroupView : ComputerView
    {
        private static readonly string[] Maps = { "Forest", "Canyon", "City", "Mountains", "Clouds" };
        private readonly UISelectionHandler _selectionHandler;

        public GroupView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down, EKeyboardKey.Enter);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = Maps.Length - 1;
            _selectionHandler.OnSelected += idx =>
            {
                BaseGameInterface.JoinGroupMap(idx);
                Redraw();
            };
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Group", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>Press ENTER to join map with party</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            for (int i = 0; i < Maps.Length; i++)
            {
                sb.AppendLine(_selectionHandler.GetIndicatedText(i, Maps[i]));
            }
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

    public class VoiceView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public VoiceView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 1;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _selectionHandler.CurrentSelectionIndex = BaseGameInterface.GetVoiceMode() ? 0 : 1;
            Redraw();
        }

        private void Redraw()
        {
            bool on = BaseGameInterface.GetVoiceMode();
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Voice", PrimaryColor).AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"Enabled  {(on ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Disabled {(!on ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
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
                BaseGameInterface.SetVoiceMode(_selectionHandler.CurrentSelectionIndex == 0);
                Redraw();
            }
        }
    }

    public class ItemSettingsView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public ItemSettingsView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 1;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _selectionHandler.CurrentSelectionIndex = BaseGameInterface.GetItemMode() ? 0 : 1;
            Redraw();
        }

        private void Redraw()
        {
            bool on = BaseGameInterface.GetItemMode();
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Item Particles", PrimaryColor).AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"Enabled  {(on ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Disabled {(!on ? "<color=#9be68a>[ACTIVE]</color>" : "")}"));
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
                BaseGameInterface.SetItemMode(_selectionHandler.CurrentSelectionIndex == 0);
                Redraw();
            }
        }
    }
}
