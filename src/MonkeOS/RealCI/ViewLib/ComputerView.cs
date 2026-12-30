using System;
using System.Text;
using UnityEngine;

namespace GorillaComputer.RealCI.ViewLib
{
    public class ComputerView
    {
        public const int SCREEN_WIDTH = 36;
        public const string PrimaryColor = "ed6540";

        public string Text { get; set; } = "";
        public ComputerView CallerView { get; internal set; }

        internal event Action<string> OnTextChanged;
        internal event Action<Type, object[]> OnViewSwitchRequested;
        internal event Action<Color> OnBackgroundColorRequested;

        public virtual void OnShow(object[] args)
        {
        }

        public virtual void OnKeyPressed(EKeyboardKey key)
        {
        }

        public void SetText(string text)
        {
            Text = text ?? "";
            OnTextChanged?.Invoke(Text);
        }

        public void SetText(StringBuilder sb)
        {
            SetText(sb?.ToString() ?? "");
        }

        public void SetText(Action<StringBuilder> builderAction)
        {
            var sb = new StringBuilder();
            builderAction?.Invoke(sb);
            SetText(sb.ToString());
        }

        public void ShowView<T>(params object[] args) where T : ComputerView
        {
            OnViewSwitchRequested?.Invoke(typeof(T), args);
        }

        public void ShowView(Type viewType, params object[] args)
        {
            OnViewSwitchRequested?.Invoke(viewType, args);
        }

        public void ReturnView()
        {
            if (CallerView != null)
            {
                OnViewSwitchRequested?.Invoke(CallerView.GetType(), null);
            }
            else
            {
                ReturnToMainMenu();
            }
        }

        public void ReturnToMainMenu()
        {
            OnViewSwitchRequested?.Invoke(typeof(Views.MainMenuView), null);
        }

        public void SetBackground(Color color)
        {
            OnBackgroundColorRequested?.Invoke(color);
        }
    }
}
