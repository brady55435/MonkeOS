using System;
using System.Collections.Generic;
using System.Text;
using GorillaComputer.RealCI.ViewLib;

namespace GorillaComputer.RealCI.Views
{
    public class MainMenuEntry
    {
        public string EntryName { get; }
        public Action OnSelect { get; }

        public MainMenuEntry(string name, Action onSelect)
        {
            EntryName = name;
            OnSelect = onSelect;
        }
    }

    public class MainMenuView : ComputerView
    {
        private readonly List<MainMenuEntry> _entries = new();
        private readonly UIElementPageHandler<MainMenuEntry> _pageHandler;
        private readonly UISelectionHandler _selectionHandler;

        public MainMenuView()
        {
            _selectionHandler = new UISelectionHandler(EKeyboardKey.Up, EKeyboardKey.Down, EKeyboardKey.Enter);
            _selectionHandler.OnSelected += idx =>
            {
                if (idx >= 0 && idx < _entries.Count)
                {
                    _entries[idx].OnSelect?.Invoke();
                }
            };
            _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");

            _pageHandler = new UIElementPageHandler<MainMenuEntry>(EKeyboardKey.Left, EKeyboardKey.Right)
            {
                Footer = "<color=#ffffff50>{0}{1}        <align=\"right\"><margin-right=2em>page {2}/{3}</margin></align></color>",
                NextMark = "▼",
                PrevMark = "▲",
                EntriesPerPage = 8
            };
        }

        public void SetEntries(IEnumerable<MainMenuEntry> entries)
        {
            _entries.Clear();
            _entries.AddRange(entries);
            _selectionHandler.MaxIdx = _entries.Count - 1;
            _pageHandler.SetElements(_entries.ToArray());
        }

        public override void OnShow(object[] args)
        {
            base.OnShow(args);
            Redraw();
        }

        public void Redraw()
        {
            var sb = new StringBuilder();
            sb.BeginCenter().Append("<size=75%>").MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10");
            sb.AppendClr("MonkeOS", PrimaryColor).Append($" v{Constants.Version}").AppendLine();
            sb.Append("by ").AppendClr("Brady", "9be68a").AppendLine();
            sb.MakeBar('-', SCREEN_WIDTH, 0f, "ffffff10").Append("</size>").EndAlign().AppendLine();

            int lineIdx = _pageHandler.MovePageToIdx(_selectionHandler.CurrentSelectionIndex);
            _pageHandler.EnumarateElements((entry, idx) =>
            {
                sb.Append(_selectionHandler.GetIndicatedText(idx, lineIdx, entry.EntryName));
                sb.AppendLine();
            });
            _pageHandler.AppendFooter(sb);
            sb.AppendLine();

            SetText(sb);
        }

        public override void OnKeyPressed(EKeyboardKey key)
        {
            if (_selectionHandler.HandleKeypress(key) || _pageHandler.HandleKeyPress(key))
            {
                Redraw();
            }
        }
    }
}
