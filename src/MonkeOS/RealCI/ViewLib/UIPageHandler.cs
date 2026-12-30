using System;
using System.Text;
using UnityEngine;

namespace GorillaComputer.RealCI.ViewLib
{
    public class UIElementPageHandler<T>
    {
        public int EntriesPerPage { get; set; } = 8;
        public int CurrentPage { get; set; }
        public int MaxPage { get; private set; }
        public string PrevMark { get; set; } = "▲";
        public string NextMark { get; set; } = "▼";
        public string Footer { get; set; } = "{0}{1}        page {2}/{3}";

        private T[] _elements = Array.Empty<T>();
        private readonly EKeyboardKey _prevKey;
        private readonly EKeyboardKey _nextKey;

        public UIElementPageHandler(EKeyboardKey prevKey = EKeyboardKey.Left, EKeyboardKey nextKey = EKeyboardKey.Right)
        {
            _prevKey = prevKey;
            _nextKey = nextKey;
        }

        public void SetElements(T[] elements)
        {
            _elements = elements ?? Array.Empty<T>();
            MaxPage = Mathf.Max(1, Mathf.CeilToInt(_elements.Length / (float)EntriesPerPage)) - 1;
            CurrentPage = Mathf.Clamp(CurrentPage, 0, MaxPage);
        }

        public bool HandleKeyPress(EKeyboardKey key)
        {
            if (key == _prevKey || key == EKeyboardKey.Option1)
            {
                PreviousPage();
                return true;
            }
            if (key == _nextKey || key == EKeyboardKey.Option2)
            {
                NextPage();
                return true;
            }
            return false;
        }

        public void NextPage()
        {
            if (CurrentPage < MaxPage) CurrentPage++;
        }

        public void PreviousPage()
        {
            if (CurrentPage > 0) CurrentPage--;
        }

        public int MovePageToIdx(int idx)
        {
            if (_elements.Length == 0) return 0;
            CurrentPage = Mathf.Clamp(idx / EntriesPerPage, 0, MaxPage);
            return idx - CurrentPage * EntriesPerPage;
        }

        public void EnumarateElements(Action<T, int> callback)
        {
            if (_elements.Length == 0) return;
            int start = CurrentPage * EntriesPerPage;
            int end = Mathf.Min(_elements.Length, start + EntriesPerPage);
            for (int i = start; i < end; i++)
            {
                callback(_elements[i], i - start);
            }
        }

        public void AppendFooter(StringBuilder sb)
        {
            int count = _elements.Length;
            int shownOnPage = Mathf.Clamp(count - CurrentPage * EntriesPerPage, 0, EntriesPerPage);
            for (int i = shownOnPage; i < EntriesPerPage; i++)
            {
                sb.AppendLine();
            }

            string prev = CurrentPage > 0 ? PrevMark : " ";
            string next = CurrentPage < MaxPage ? NextMark : " ";
            sb.AppendFormat(Footer, prev, next, CurrentPage + 1, MaxPage + 1);
        }
    }
}
