using System;
using System.Collections.Generic;
using System.Text;
using GorillaComputer.RealCI.ViewLib;

namespace GorillaComputer.RealCI.Views
{
    public class GameSettingsView : ComputerView
    {
        private readonly List<(string Name, Type ViewType)> _pages = new()
        {
            ("Room", typeof(RoomView)),
            ("Name", typeof(NameSettingView)),
            ("Color", typeof(ColorSettingView)),
            ("Turn", typeof(TurnSettingView)),
            ("Mic", typeof(MicSettingView)),
            ("Queue", typeof(QueueView)),
            ("Group", typeof(GroupView)),
            ("Voice", typeof(VoiceView)),
            ("Items", typeof(ItemSettingsView))
        };

        private readonly UISelectionHandler _selectionHandler;
        private readonly UIElementPageHandler<(string Name, Type ViewType)> _pageHandler;

        public GameSettingsView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down, EKeyboardKey.Enter);
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
            _selectionHandler.MaxIdx = _pages.Count - 1;
            _selectionHandler.OnSelected += idx =>
            {
                if (idx >= 0 && idx < _pages.Count)
                    ShowView(_pages[idx].ViewType);
            };

            _pageHandler = new UIElementPageHandler<(string Name, Type ViewType)>(EKeyboardKey.Left, EKeyboardKey.Right)
            {
                Footer = "<color=#ffffff50>{0}{1}        <align=\"right\"><margin-right=2em>page {2}/{3}</margin></align></color>",
                EntriesPerPage = 8
            };
            _pageHandler.SetElements(_pages.ToArray());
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
            sb.AppendClr("Game Settings", PrimaryColor).AppendLine();
            sb.Append("<color=#ffffff60>[ENTER] Open   [OPT 1/2] Page</color>").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").EndAlign().AppendLine();

            int lineIdx = _pageHandler.MovePageToIdx(_selectionHandler.CurrentSelectionIndex);
            _pageHandler.EnumarateElements((item, idx) =>
            {
                sb.AppendLine(_selectionHandler.GetIndicatedText(idx, lineIdx, item.Name));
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
            if (_selectionHandler.HandleKeypress(key) || _pageHandler.HandleKeyPress(key))
            {
                Redraw();
            }
        }
    }
}
