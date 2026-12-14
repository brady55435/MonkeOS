using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using ComputerInterface.Behaviors;
using ComputerInterface.Behaviors.UI;
using ComputerInterface.Enumerations;
using ComputerInterface.Extensions;
using ComputerInterface.Interfaces;
using ComputerInterface.Models;
using UnityEngine;

namespace ComputerInterface.Views;

public class MainMenuView : ComputerView {
    private List<IComputerViewEntry> _viewEntries = [];
    private readonly List<IComputerViewEntry> _shownEntries = [];
    private readonly Dictionary<IComputerViewEntry, PluginInfo> _plugins = [];

    internal IReadOnlyList<IComputerViewEntry> ShownEntries => _shownEntries;
    internal int SelectedIndex => _selectionHandler.CurrentSelectionIndex;

    private readonly UIElementPageHandler<IComputerViewEntry> _pageHandler = new(EKeyboardButton.Left, EKeyboardButton.Right) {
        Footer = "<color=#ffffff50>{0}{1}        <align=\"right\"><margin-right=2em>Page {2}/{3}</margin></align></color>",
        NextMark = "▼",
        PreviousMark = "▲",
        EntriesPerPage = 8
    };
    private readonly UISelectionHandler _selectionHandler = new(EKeyboardButton.Up, EKeyboardButton.Down, EKeyboardButton.Enter);

    public MainMenuView() {
        _selectionHandler.OnSelected += ShowComputerView;
        _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
    }

    private void ShowComputerView(int index) {
        if (index < 0 || index >= _shownEntries.Count)
            return;

        IComputerViewEntry entry = _shownEntries[index];
        if (entry is MonkeOSScreenEntry mosEntry) {
            ShowView<MonkeOSBridgeView>(mosEntry.Screen);
            return;
        }
        ShowView(entry.EntryComputerView);
    }

    public void ShowViewEntries(List<IComputerViewEntry> viewEntries) {
        _viewEntries = viewEntries ?? [];

        _plugins.Clear();
        foreach (IComputerViewEntry viewEntry in _viewEntries) {
            if (viewEntry == null)
                continue;

            Assembly assembly = viewEntry.GetType().Assembly;
            PluginInfo plugin = Chainloader.PluginInfos.Values.FirstOrDefault(x => x.Instance != null && x.Instance.GetType().Assembly == assembly);
            if (plugin != null)
                _plugins[viewEntry] = plugin;
        }

        FilterViewEntries();
    }

    private void FilterViewEntries() {
        _shownEntries.Clear();
        List<IComputerViewEntry> customEntries = [];
        foreach (IComputerViewEntry viewEntry in _viewEntries) {
            if (viewEntry == null)
                continue;

            if (viewEntry is MonkeOSScreenEntry) {
                customEntries.Add(viewEntry);
                continue;
            }
            if (!_plugins.TryGetValue(viewEntry, out PluginInfo info) || info.Instance == null)
                continue;

            if (info.Instance.GetType().Assembly == GetType().Assembly) {
                _shownEntries.Add(viewEntry);
            } else {
                customEntries.Add(viewEntry);
            }
        }
        _shownEntries.AddRange(customEntries);
        _selectionHandler.MaximumIndex = Mathf.Max(0, _shownEntries.Count - 1);
        _selectionHandler.CurrentSelectionIndex = Mathf.Clamp(_selectionHandler.CurrentSelectionIndex, 0, _selectionHandler.MaximumIndex);
        _pageHandler.SetElements([.. _shownEntries]);
    }

    public override void OnViewShown(object[] arguments) {
        if (_viewEntries == null)
            return;

        FilterViewEntries();
    }

    protected override string GetViewText() {
        StringBuilder stringBuilder = new();

        stringBuilder.BeginCenter().MakeBar('-', ScreenWidth - 4, 0, "ffffff10").AppendLine();
        stringBuilder.AppendClr(Constants.Name, PrimaryColor).Append(" - v").Append(Constants.Version).AppendLine();

        stringBuilder.Append("Computer Interface by ").AppendClr("Toni Macaroni", "9be68a").AppendLine();

        stringBuilder.MakeBar('-', ScreenWidth - 4, 0, "ffffff10").EndAlign().AppendLine();

        if (_shownEntries.Count > 0) {
            int clampedIndex = Mathf.Clamp(_selectionHandler.CurrentSelectionIndex, 0, _shownEntries.Count - 1);
            int lineIndex = _pageHandler.MovePageToIndex(clampedIndex);

            _pageHandler.EnumerateElements((entry, index) => {
                stringBuilder.Append(_selectionHandler.GetIndicatedText(index, lineIndex, entry.EntryName));
                stringBuilder.AppendLine();
            });
        }

        _pageHandler.AppendFooter(stringBuilder);
        stringBuilder.AppendLine();

        return stringBuilder.ToString();
    }

    public override void OnButtonPressed(EKeyboardButton pressedButton) {
        switch (pressedButton) {
            case EKeyboardButton.Option1:
                if (NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom)
                    GameInterfaceService.ReturnToSinglePlayer();
                break;
            default:
                if (_pageHandler.HandleButtonPress(pressedButton)) {
                    if (_shownEntries.Count > 0) {
                        _selectionHandler.CurrentSelectionIndex = Mathf.Clamp(_pageHandler.GetAbsoluteIndex(0), 0, _selectionHandler.MaximumIndex);
                    }
                    UpdateViewScreen();
                    break;
                }
                if (_selectionHandler.HandleButtonPress(pressedButton)) {
                    if (Main.Singleton == null || Main.Singleton.CurrentComputerView == this)
                        UpdateViewScreen();
                }
                break;
        }
    }
}
