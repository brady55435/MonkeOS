using System;
using ComputerInterface.Enumerations;
using UnityEngine;

namespace ComputerInterface.Behaviors.UI
{
    public class UITextPageHandler : UIPageHandler
    {
        private string[] _lines;

        public UITextPageHandler(EKeyboardButton previousButton, EKeyboardButton nextButton) : base(previousButton, nextButton) { }

        public UITextPageHandler() { }

        public void SetText(string text) => SetLines(text.Split('\n'));

        public void SetLines(string[] lines)
        {
            _lines = lines;
            MaximumPage = Mathf.CeilToInt((float)lines.Length / EntriesPerPage) - 1;
            CurrentPage = 0;
            ItemsOnScreen = Math.Min(EntriesPerPage, _lines.Length);
        }

        public string[] GetLinesForPage(int page)
        {
            if (_lines == null)
            {
                Debug.LogError("[ComputerInterface] Lines are not set yet. Please set the lines first.");
                return Array.Empty<string>();
            }

            int startIndex = EntriesPerPage * page;
            ItemsOnScreen = Math.Min(EntriesPerPage, _lines.Length - startIndex);
            string[] pageLines = new string[ItemsOnScreen];
            for (int i = 0; i < ItemsOnScreen; i++)
                pageLines[i] = _lines[startIndex + i];

            return pageLines;
        }

        public string[] GetLinesForCurrentPage() => GetLinesForPage(CurrentPage);

        public string GetTextForPage(int page) => string.Join("\n", GetLinesForPage(page));

        public string GetTextForCurrentPage() => GetTextForPage(CurrentPage);
    }
}
