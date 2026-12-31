using System.Text;
using ComputerInterface.Enumerations;
using UnityEngine;
//so many things I gotta fix 
namespace ComputerInterface.Behaviors.UI
{
    public class UIPageHandler
    {
        public int CurrentPage { get; protected set; }

        public int MaximumPage { get; protected set; }

        public int MaxPage { get => MaximumPage; protected set => MaximumPage = value; }

        public int EntriesPerPage { get; set; }

        public int ItemsOnScreen { get; protected set; }

        public string Footer = "{0} {2}/{3} {1}";

        public string PreviousMark = "<";
        public string NextMark = ">";

        private readonly bool _useButtons;
        private readonly EKeyboardButton _previousButton;
        private readonly EKeyboardButton _nextButton;

        protected UIPageHandler(EKeyboardButton previousButton, EKeyboardButton nextButton)
        {
            _previousButton = previousButton;
            _nextButton = nextButton;
            _useButtons = true;
        }

        protected UIPageHandler() { }

        public bool HandleButtonPress(EKeyboardButton keyboardButton)
        {
            if (!_useButtons)
                return false;

            if (keyboardButton == _previousButton)
            {
                PreviousPage();
                return true;
            }

            if (keyboardButton == _nextButton)
            {
                NextPage();
                return true;
            }

            return false;
        }

        public void NextPage()
        {
            if (CurrentPage < MaximumPage)
                CurrentPage++;
        }

        public void PreviousPage()
        {
            if (CurrentPage > 0)
                CurrentPage--;
        }

        public int MovePageToIndex(int index)
        {
            int page = Mathf.FloorToInt((float)index / EntriesPerPage);
            CurrentPage = page;
            return index % EntriesPerPage;
        }

        public int GetAbsoluteIndex(int page, int itemIndex) => page * EntriesPerPage + itemIndex;

        public int GetAbsoluteIndex(int itemIndex) => GetAbsoluteIndex(CurrentPage, itemIndex);

        public void AppendFooter(StringBuilder stringBuilder)
        {
            for (int i = 0; i < EntriesPerPage - ItemsOnScreen; i++)
                stringBuilder.AppendLine();

            stringBuilder.Append(GetFooter());
        }

        private string GetFooter() => string.Format(Footer, CurrentPage > 0 ? PreviousMark : " ", CurrentPage < MaximumPage ? NextMark : " ", CurrentPage + 1, MaximumPage + 1);
    }
}
