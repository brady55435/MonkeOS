using System;

namespace GorillaComputer.RealCI.ViewLib
{
    public class UISelectionHandler
    {
        public int CurrentSelectionIndex { get; set; }
        public int MaxIdx { get; set; }
        public EKeyboardKey UpKey { get; }
        public EKeyboardKey DownKey { get; }
        public EKeyboardKey SelectKey { get; }
        public string SelectedPrefix { get; private set; } = "> ";
        public string SelectedSuffix { get; private set; } = "";
        public string UnselectedPrefix { get; private set; } = "  ";
        public string UnselectedSuffix { get; private set; } = "";

        public event Action<int> OnSelected;

        public UISelectionHandler(EKeyboardKey upKey, EKeyboardKey downKey, EKeyboardKey selectKey)
        {
            UpKey = upKey;
            DownKey = downKey;
            SelectKey = selectKey;
        }

        public UISelectionHandler(EKeyboardKey upKey, EKeyboardKey downKey)
        {
            UpKey = upKey;
            DownKey = downKey;
            SelectKey = EKeyboardKey.Enter;
        }

        public void ConfigureSelectionIndicator(string selectedPrefix, string selectedSuffix, string unselectedPrefix, string unselectedSuffix)
        {
            SelectedPrefix = selectedPrefix;
            SelectedSuffix = selectedSuffix;
            UnselectedPrefix = unselectedPrefix;
            UnselectedSuffix = unselectedSuffix;
        }

        public bool HandleKeypress(EKeyboardKey key)
        {
            if (key == UpKey)
            {
                MoveSelectionUp();
                return true;
            }
            if (key == DownKey)
            {
                MoveSelectionDown();
                return true;
            }
            if (key == SelectKey)
            {
                OnSelected?.Invoke(CurrentSelectionIndex);
                return true;
            }
            return false;
        }

        public void MoveSelectionUp()
        {
            if (MaxIdx < 0) return;
            CurrentSelectionIndex = CurrentSelectionIndex > 0 ? CurrentSelectionIndex - 1 : MaxIdx;
        }

        public void MoveSelectionDown()
        {
            if (MaxIdx < 0) return;
            CurrentSelectionIndex = CurrentSelectionIndex >= MaxIdx ? 0 : CurrentSelectionIndex + 1;
        }

        public string GetIndicatedText(int idx, string text)
        {
            return idx == CurrentSelectionIndex
                ? SelectedPrefix + text + SelectedSuffix
                : UnselectedPrefix + text + UnselectedSuffix;
        }

        public string GetIndicatedText(int idx, int selectedIdx, string text)
        {
            return idx == selectedIdx
                ? SelectedPrefix + text + SelectedSuffix
                : UnselectedPrefix + text + UnselectedSuffix;
        }
    }
}
