using System;
using System.Collections.Generic;
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using GorillaComputer.RealCI.ViewLib;
using GorillaComputer.RealCI.Views;
using UnityEngine;

namespace GorillaComputer.RealCI
{
    public class RealCIEngine
    {
        public static RealCIEngine Instance { get; private set; }

        public ComputerViewController ViewController { get; }
        public CommandHandler Commands { get; }
        public Color BackgroundColor { get; private set; } = new Color(0.05f, 0.05f, 0.05f, 1f);
        public string CurrentText => ViewController.CurrentText;

        public event Action<string> OnTextChanged;
        public event Action<Color> OnBackgroundChanged;

        private readonly List<MainMenuEntry> _modEntries = new();
        private readonly List<MainMenuEntry> _externalEntries = new();

        public RealCIEngine()
        {
            Instance = this;
            Commands = new CommandHandler();
            ViewController = new ComputerViewController();

            ViewController.OnTextUpdate += text => OnTextChanged?.Invoke(text);
            ViewController.OnBackgroundColorChange += color =>
            {
                BackgroundColor = color;
                OnBackgroundChanged?.Invoke(color);
            };

            RebuildMainMenu();
            ViewController.ReturnToMainMenu();
        }

        internal void SyncRegisteredScreens(Behaviours.Main main)
        {
            if (main == null) return;
            _modEntries.Clear();
            foreach (var entry in main.GetClassicMainEntries())
            {
                if (entry.Screen == null) continue;
                var type = entry.Screen.GetType();
                if (type == typeof(Screens.ThemeScreen) || type == typeof(Screens.ModsScreen)) continue;
                var screen = entry.Screen;
                _modEntries.Add(new MainMenuEntry(entry.Label, () =>
                    ViewController.SetView(ViewController.GetOrCreateView<MonkeOSScreenView>(), new object[] { screen })));
            }
            RebuildMainMenu();
        }

        public void RegisterExternalEntry(string name, Action onSelect)
        {
            if (string.IsNullOrWhiteSpace(name) || onSelect == null) return;
            _externalEntries.Add(new MainMenuEntry(name, onSelect));
            RebuildMainMenu();
        }

        public void RefreshActiveMonkeOSScreen(string contentOverride = null)
        {
            if (ViewController.CurrentComputerView is MonkeOSScreenView screenView)
            {
                screenView.Redraw(contentOverride);
            }
        }

        private void RebuildMainMenu()
        {
            var menu = ViewController.GetOrCreateView<MainMenuView>();
            var list = new List<MainMenuEntry>
            {
                new("Game Settings", () => ViewController.SetView(ViewController.GetOrCreateView<GameSettingsView>())),
                new("Mods", () => ViewController.SetView(ViewController.GetOrCreateView<ModListView>())),
                new("Command Line", () => ViewController.SetView(ViewController.GetOrCreateView<CommandLineView>())),
                new("Details", () => ViewController.SetView(ViewController.GetOrCreateView<DetailsView>())),
                new("Computer Settings", () => ViewController.SetView(ViewController.GetOrCreateView<ComputerSettingsView>())),
                new("Switch Theme", () => ViewController.SetView(ViewController.GetOrCreateView<ThemeSwitchView>()))
            };
            list.AddRange(_modEntries);
            list.AddRange(_externalEntries);
            menu.SetEntries(list);
            if (ViewController.CurrentComputerView == menu)
            {
                menu.Redraw();
            }
        }

        public void ProcessKey(KeyBinding binding)
        {
            if (ViewController.CurrentComputerView is MonkeOSScreenView screenView)
            {
                screenView.ProcessBinding(binding);
                return;
            }
            EKeyboardKey key = KeyExtension.FromKeyBinding(binding);
            ViewController.ProcessKeyEvent(key);
        }
    }
}
