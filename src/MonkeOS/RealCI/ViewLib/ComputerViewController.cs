using System;
using System.Collections.Generic;
using UnityEngine;

namespace GorillaComputer.RealCI.ViewLib
{
    public class ComputerViewController
    {
        public ComputerView CurrentComputerView { get; private set; }
        public string CurrentText => CurrentComputerView?.Text ?? "";

        private readonly Dictionary<Type, ComputerView> _viewCache = new();

        public event Action<string> OnTextUpdate;
        public event Action<Color> OnBackgroundColorChange;

        public void RegisterView(ComputerView view)
        {
            if (view == null) return;
            _viewCache[view.GetType()] = view;
        }

        public T GetOrCreateView<T>() where T : ComputerView
        {
            return (T)GetOrCreateView(typeof(T));
        }

        public ComputerView GetOrCreateView(Type viewType)
        {
            if (viewType == null) return null;
            if (_viewCache.TryGetValue(viewType, out var existing))
            {
                return existing;
            }
            var created = (ComputerView)Activator.CreateInstance(viewType);
            _viewCache[viewType] = created;
            return created;
        }

        public void SetView(ComputerView view, object[] args = null)
        {
            if (view == null) return;

            if (CurrentComputerView != null)
            {
                CurrentComputerView.OnTextChanged -= HandleViewTextChanged;
                CurrentComputerView.OnViewSwitchRequested -= HandleViewSwitchRequested;
                CurrentComputerView.OnBackgroundColorRequested -= HandleBackgroundColorRequested;
            }

            if (view != CurrentComputerView && !(view is Views.MainMenuView))
            {
                view.CallerView = CurrentComputerView;
            }
            else if (view is Views.MainMenuView)
            {
                view.CallerView = null;
            }

            CurrentComputerView = view;
            CurrentComputerView.OnTextChanged += HandleViewTextChanged;
            CurrentComputerView.OnViewSwitchRequested += HandleViewSwitchRequested;
            CurrentComputerView.OnBackgroundColorRequested += HandleBackgroundColorRequested;

            CurrentComputerView.OnShow(args);
            OnTextUpdate?.Invoke(CurrentComputerView.Text);
        }

        public void ProcessKeyEvent(EKeyboardKey key)
        {
            if (CurrentComputerView == null) return;

            if (key == EKeyboardKey.Back)
            {
                ReturnToMainMenu();
                return;
            }

            CurrentComputerView.OnKeyPressed(key);
        }

        public void ReturnToMainMenu()
        {
            SetView(GetOrCreateView<Views.MainMenuView>());
        }

        private void HandleViewTextChanged(string text)
        {
            OnTextUpdate?.Invoke(text);
        }

        private void HandleViewSwitchRequested(Type targetType, object[] args)
        {
            var next = GetOrCreateView(targetType);
            if (next != null)
            {
                SetView(next, args);
            }
        }

        private void HandleBackgroundColorRequested(Color color)
        {
            OnBackgroundColorChange?.Invoke(color);
        }
    }
}
