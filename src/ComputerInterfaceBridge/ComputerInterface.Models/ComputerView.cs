using System;
using System.ComponentModel;
using ComputerInterface.Enumerations;
using ComputerInterface.ViewLib;

namespace ComputerInterface.Models
{
    public abstract class ComputerView : INotifyPropertyChanged
    {
        public static event Action<string> OnTextUpdated;

        public static int ScreenWidth = 52;
        public static int ScreenHeight = 12;

        public string PrimaryColor = "ed6540";

        public string Text { get; private set; } = string.Empty;

        public Type CallerComputerView { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;
        public event ComputerViewSwitchEventHandler OnViewSwitchRequest;

        protected ComputerView() { }

        public virtual void OnViewShown(object[] arguments) { }

        protected abstract string GetViewText();

        public virtual void OnButtonPressed(EKeyboardButton pressedButton) { }

        public void ShowView<T>(params object[] arguments) => ShowView(typeof(T), arguments);

        public void ShowView(Type computerView, params object[] arguments)
        {
            OnViewSwitchRequest?.Invoke(new ComputerViewSwitchEventArgs(GetType(), computerView, arguments ?? Array.Empty<object>()));
        }

        public void ReturnToPreviousView() => ShowView(CallerComputerView);

        public void ReturnToMainMenu() => ShowView(typeof(ComputerInterface.Views.MainMenuView));

        public void UpdateViewScreen()
        {
            Text = GetViewText() ?? string.Empty;
            OnTextUpdated?.Invoke(Text);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        }
    }
}
