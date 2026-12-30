<img width="1911" height="1021" alt="Screenshot 2026-12-19 140829" src="https://github.com/user-attachments/assets/e8e55142-ef1d-48df-badf-371ca761cdad" />
<img width="1919" height="923" alt="Screenshot 2026-12-19 140748" src="https://github.com/user-attachments/assets/2aa195b5-f519-4127-a54b-140e81bb857a" />

# MonkeOS v2.2.10

A Gorilla Tag PCVR computer mod built on [GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary). Lets you switch between the modern MonkeOS screen and Classic CI, browse MonkeForge in-game, use custom cosmetics and shirts, and customize nametags.

## Features

- **MonkeOS & Classic CI Themes:** Switch between the flat MonkeOS monitor and Classic CI anytime from the `Theme` tab. Supports custom `.png`/`.jpg` wallpapers (`BepInEx/plugins/MonkeOS/Wallpapers/`), screen colors, and keyboard themes.
- **Modded Lobbies:** Works with GorillaLibrary (`MODDED_Casual`, `MODDED_Infection`, `MODDED_Paintbrawl`, `MODDED_FreezeTag`), plus quick-join codes, favorite rooms, and lobby player muting.
- **MonkeForge Browser:** Browse, install, update, and uninstall BepInEx 5 mods from [monkeforge.org](https://monkeforge.org) directly on the computer.
- **Custom Cosmetics & Shirts:** Drop `.holdable`, `.hat`, `.badge`, `.material`/`.cmat` files into `BepInEx/plugins/MonkeOS/CustomCosmetics/` and `.gshirt`/`.shirt` files into `BepInEx/plugins/MonkeOS/Shirts/`. Adds a `CUSTOM` tab to the in-game Wardrobe with 5 outfit presets, synced over GorillaLibrary NetChannels.
- **Floating Nametags:** Toggleable player-colored nametags with FPS (`{fps}Hz`), `(steam)` tags, and a talking speaker icon.
- **Mod API & CI Bridge:** Loads `[ComputerScannable]` / `[ComputerCustomScreen]` screens and bridges external `IComputerModEntry` / `IComputerViewEntry` mods as tabs.
- **PC Keyboard Controls:** Press `F8` on desktop to control the computer with your keyboard (arrows, Enter, Backspace, Esc, F1-F4, A-Z, 0-9).

## Requirements

- Gorilla Tag (Steam / PCVR)
- BepInEx 5
- [GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest) (`GorillaLibrary.dll` and `GorillaLibrary.Wardrobe.dll`)

## Install

1. Install BepInEx 5 into your Gorilla Tag folder.
2. Install [GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest) into `BepInEx/plugins/GorillaLibrary/` (or launch the game and MonkeOS can download it for you with `OPTION 3`).
3. Download `MonkeOS-v2.2.10.zip` from [Releases](https://github.com/brady55435/MonkeOS/releases) and extract it into `BepInEx/plugins/MonkeOS/`.

## Building

Requires .NET 8 SDK and a local Gorilla Tag install with BepInEx 5 + GorillaLibrary.

```powershell
git clone https://github.com/brady55435/MonkeOS.git
cd MonkeOS
dotnet build src/MonkeOS/MonkeOS.csproj -c Release -p:GamePath="C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag"
```

## Adding a Custom Screen

**I've created a [template](https://github.com/brady55435/WhoisTalking) showing how to properly create a page but if ur lazy heres a quick run down**

## For Developers

For more advanced examples, check out the [built-in MonkeOS screens](https://github.com/brady55435/MonkeOS/tree/main/src/MonkeOS/Screens).

To add your own commands (when using the **CI** theme), check out [Toni Macaroni's ComputerInterface guide](https://github.com/ToniMacaroni/ComputerInterface#adding-your-own-commands).

### Adding Screens

MonkeOS works with **Screens**, which are classes that inherit from `ComputerScreen` (a `MonoBehaviour`). Discovery, instantiation, and menu registration are all handled automatically by MonkeOS. 

Screens define their sidebar/menu name with `Title`, their footer text with `Summary`, and their display text by overriding `GetContent()`. You can handle key presses by overriding `ProcessScreen(KeyBinding key)`, and refresh the monitor anytime by calling `UpdateScreen()`.

An example screen may look like this:

```csharp
using GorillaComputer.Behaviours;
using GorillaComputer.Models;
using System.Text;

namespace MonkeMod
{
    [ComputerCustomScreen]
    public class MyModScreen : ComputerScreen
    {
        private bool _enabled = true;

        // Shown in the MonkeOS sidebar and CI menu
        public override string Title => "MonkeMod";

        // Shown in the footer/summary bar when your screen is open
        public override string Summary => "[1] Toggle Feature";

        // Returns the rich-text content rendered on the monitor
        public override string GetContent()
        {
            StringBuilder sb = new();
            string status = _enabled ? "<color=#9be68a>[ON]</color>" : "<color=#FF4444>[OFF]</color>";

            sb.AppendLine("<color=#ed6540>MonkeMod Settings</color>").AppendLine();
            sb.AppendLine($"  [1] Feature: {status}");
            return sb.ToString();
        }

        // Called whenever the user opens your screen
        public override void OnScreenShow()
        {
            UpdateScreen();
        }

        // Called whenever the user presses a key while your screen is active
        public override void ProcessScreen(KeyBinding key)
        {
            if (key == KeyBinding.one)
            {
                _enabled = !_enabled;
                // Call UpdateScreen() to re-render GetContent() on the monitor
                UpdateScreen();
            }
        }
    }
}
```

### Get MonkeOS to scan for Your Mod

To tell MonkeOS to scan your mod for `[ComputerCustomScreen]` classes, add `[assembly: ComputerScannable]` to your `Plugin.cs` and reference `MonkeOS.dll` in your `.csproj`:

```csharp
using BepInEx;
using GorillaComputer.Models;

// Tells MonkeOS to scan this assembly for [ComputerCustomScreen] classes
[assembly: ComputerScannable]

namespace MonkeMod
{
    [BepInPlugin("com.Brady.MonkeMod", "MonkeMod", "1.0.0")]
    [BepInDependency("com.brady.monkeos", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            // Your mod initialization here
        }
    }
}
```

## Credits & License

Licensed under [GPL-3.0](LICENSE). See [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) 

- [developer9998 (dev)](https://github.com/developer9998/GorillaComputer) (GorillaComputer base & asset, GorillaShirts inspiration)
- [Toni Macaroni](https://github.com/ToniMacaroni/ComputerInterface) (ComputerInterface monitor asset & Classic CI base)
- [GorillaTagModdingHub](https://github.com/GorillaTagModdingHub/GorillaLibrary) (GorillaLibrary & Wardrobe API)
- [wryser](https://github.com/wryser/CustomCosmetics) (CustomCosmetics descriptor format)
- [MonkeForge](https://monkeforge.org) (mod catalog API)

---

This product is not affiliated with Gorilla Tag or Another Axiom LLC and is not endorsed or otherwise sponsored by Another Axiom LLC. Portions of the materials contained herein are property of Another Axiom LLC. (c) 2026 Another Axiom LLC.
