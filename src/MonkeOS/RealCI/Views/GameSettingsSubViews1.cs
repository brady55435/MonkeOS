using System.Text;
using GorillaComputer.RealCI.ViewLib;

namespace GorillaComputer.RealCI.Views
{
    public class RoomView : ComputerView
    {
        private readonly UITextInputHandler _textInput = new();

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Room", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>Press ENTER to join or OPT 1 to leave</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            string currentRoom = BaseGameInterface.GetRoomCode();
            if (!string.IsNullOrEmpty(currentRoom))
            {
                sb.Append("Current Room: ").AppendClr(currentRoom, "9be68a")
                    .Append($" ({BaseGameInterface.GetPlayersInRoom()}/10)").AppendLine().AppendLine();
            }
            else
            {
                sb.AppendLine("Current Room: <color=#ffffff60>Not in room</color>").AppendLine();
            }

            sb.Append("Join Room: ").AppendClr(_textInput.Text + "_", PrimaryColor).AppendLine();
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Enter)
            {
                if (!string.IsNullOrEmpty(_textInput.Text))
                {
                    BaseGameInterface.JoinRoom(_textInput.Text);
                    _textInput.Text = "";
                }
                Redraw();
                return;
            }

            if (key == EKeyboardKey.Option1)
            {
                BaseGameInterface.Disconnect();
                Redraw();
                return;
            }

            if (_textInput.Text.Length < 10 || key == EKeyboardKey.Delete)
            {
                if (_textInput.HandleKey(key))
                {
                    Redraw();
                }
            }
        }
    }

    public class NameSettingView : ComputerView
    {
        private readonly UITextInputHandler _textInput = new();
        private string _status = "";

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            _textInput.Text = BaseGameInterface.GetName() ?? "";
            _status = "";
            Redraw();
        }

        private void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Name", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>Press ENTER to save</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.Append("Current Name: ").AppendClr(BaseGameInterface.GetName() ?? "", "9be68a").AppendLine().AppendLine();
            sb.Append("New Name: ").AppendClr(_textInput.Text + "_", PrimaryColor).AppendLine();
            if (!string.IsNullOrEmpty(_status))
            {
                sb.AppendLine().AppendLine(_status);
            }
            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (key == EKeyboardKey.Enter)
            {
                _status = BaseGameInterface.SetName(_textInput.Text)
                    ? "<color=#9be68a>Name updated!</color>"
                    : "<color=#ff5555>Invalid or blocked name.</color>";
                Redraw();
                return;
            }

            if (_textInput.Text.Length < 12 || key == EKeyboardKey.Delete)
            {
                if (_textInput.HandleKey(key))
                {
                    _status = "";
                    Redraw();
                }
            }
        }
    }

    public class ColorSettingView : ComputerView
    {
        private readonly UISelectionHandler _selectionHandler;

        public ColorSettingView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = 2;
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        private void Redraw()
        {
            var c = BaseGameInterface.GetColor();
            int r = UnityEngine.Mathf.RoundToInt(c.r * 9f);
            int g = UnityEngine.Mathf.RoundToInt(c.g * 9f);
            int b = UnityEngine.Mathf.RoundToInt(c.b * 9f);

            var sb = new StringBuilder();
            sb.BeginCenter().MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("Color", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[UP/DOWN] Select  [0-9] Set</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            sb.AppendLine(_selectionHandler.GetIndicatedText(0, $"Red:   {r}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(1, $"Green: {g}"));
            sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"Blue:  {b}"));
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

            if (key.TryParseNumber(out int num))
            {
                var c = BaseGameInterface.GetColor();
                float v = num / 9f;
                switch (_selectionHandler.CurrentSelectionIndex)
                {
                    case 0: BaseGameInterface.SetColor(v, c.g, c.b); break;
                    case 1: BaseGameInterface.SetColor(c.r, v, c.b); break;
                    case 2: BaseGameInterface.SetColor(c.r, c.g, v); break;
                }
                Redraw();
            }
        }
    }
}
