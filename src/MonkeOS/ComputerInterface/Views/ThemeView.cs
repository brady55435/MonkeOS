using System;
using System.Text;
using ComputerInterface.Behaviors;
using ComputerInterface.Behaviors.UI;
using ComputerInterface.Enumerations;
using ComputerInterface.Extensions;
using ComputerInterface.Interfaces;
using ComputerInterface.Models;
using UnityEngine;

namespace ComputerInterface.Views;

internal class ThemeEntry : IComputerViewEntry {
    public string EntryName => "Theme";
    public Type EntryComputerView => typeof(ThemeView);
}

internal class ThemeView : ComputerView {
    private readonly UISelectionHandler _selectionHandler = new(EKeyboardButton.Up, EKeyboardButton.Down, EKeyboardButton.Enter);

    private static readonly (string Name, Color Color)[] ScreenColors = [
        ("Classic Dark", new Color(0.05f, 0.05f, 0.05f)),
        ("Pure Black", new Color(0.01f, 0.01f, 0.01f)),
        ("Midnight Blue", new Color(0.03f, 0.05f, 0.12f)),
        ("Forest Green", new Color(0.02f, 0.08f, 0.04f)),
        ("Crimson Dark", new Color(0.10f, 0.02f, 0.03f))
    ];

    private int _colorIndex;

    public ThemeView() {
        _selectionHandler.ConfigureSelectionIndicator("<color=#ed6540>></color> ", "", "  ", "");
        _selectionHandler.MaximumIndex = 2;
        _selectionHandler.OnSelected += OnSelect;
    }

    public override void OnViewShown(object[] arguments) {
        SyncColorIndexFromConfig();
    }

    private void SyncColorIndexFromConfig() {
        if (Main.Singleton == null) return;
        Color current = Main.Singleton.GetBackgroundColor();
        int bestIdx = 0;
        float bestDist = float.MaxValue;
        for (int i = 0; i < ScreenColors.Length; i++) {
            Color c = ScreenColors[i].Color;
            float dist = Mathf.Abs(c.r - current.r) + Mathf.Abs(c.g - current.g) + Mathf.Abs(c.b - current.b);
            if (dist < bestDist) {
                bestDist = dist;
                bestIdx = i;
            }
        }
        if (bestDist < 0.05f)
            _colorIndex = bestIdx;
    }

    private void CycleScreenColor(int delta) {
        if (Main.Singleton == null) return;
        _colorIndex = (_colorIndex + delta + ScreenColors.Length) % ScreenColors.Length;
        Main.Singleton.SetBackgroundColor(ScreenColors[_colorIndex].Color);
    }

    private void OnSelect(int idx) {
        if (Main.Singleton == null) return;

        switch (idx) {
            case 0:
                Main.Singleton.SetClassicMonitorModel(false);
                break;
            case 1:
                Main.Singleton.SetClassicMonitorModel(true);
                break;
            case 2:
                CycleScreenColor(1);
                break;
        }
        UpdateViewScreen();
    }

    protected override string GetViewText() {
        bool isClassic = Main.Singleton != null && Main.Singleton.IsClassicMonitorModel;
        var sb = new StringBuilder();

        sb.BeginCenter().MakeBar('-', ScreenWidth - 4, 0, "ffffff10").AppendLine();
        sb.AppendClr("Monitor Theme", PrimaryColor).AppendLine();
        sb.MakeBar('-', ScreenWidth - 4, 0, "ffffff10").EndAlign().AppendLine();

        sb.Append("Active Mode: ").AppendClr(isClassic ? "Classic CI" : "Modern MonkeOS", "9be68a").AppendLine();
        sb.AppendLine();

        sb.AppendLine(_selectionHandler.GetIndicatedText(0, isClassic ? "Modern MonkeOS" : "Modern MonkeOS <color=#9be68a>[ACTIVE]</color>"));
        sb.AppendLine(_selectionHandler.GetIndicatedText(1, isClassic ? "Classic CI <color=#9be68a>[ACTIVE]</color>" : "Classic CI"));
        sb.AppendLine(_selectionHandler.GetIndicatedText(2, $"CI Screen Color: <color=#9be68a>{ScreenColors[_colorIndex].Name}</color>"));

        sb.AppendLine();
        sb.BeginColor("ffffff50").AppendSize("[UP/DOWN] Select | [ENTER] Apply | [BACK] Menu", 75).EndColor();

        return sb.ToString();
    }

    public override void OnButtonPressed(EKeyboardButton pressedButton) {
        if (pressedButton == EKeyboardButton.Back) {
            ReturnToMainMenu();
            return;
        }

        if (_selectionHandler.CurrentSelectionIndex == 2) {
            if (pressedButton == EKeyboardButton.Left) {
                CycleScreenColor(-1);
                UpdateViewScreen();
                return;
            }
            if (pressedButton == EKeyboardButton.Right) {
                CycleScreenColor(1);
                UpdateViewScreen();
                return;
            }
        }

        if (_selectionHandler.HandleButtonPress(pressedButton))
            UpdateViewScreen();
    }
}
