<img width="1920" height="1080" alt="MonkeOS-v2 0 0-Banner" src="https://github.com/user-attachments/assets/19238e69-bb16-4c39-bae9-c16ea550bfcd" />


# MonkeOS v2.0.0

A modern Gorilla Tag PCVR computer replacement built on **DecalFree's ComputerInterface** and **GorillaLibrary**, featuring instant switching between a **Modern MonkeOS** desktop UI and **Classic ComputerInterface**, dual mod API support, modded lobbies, live MonkeForge downloads, custom cosmetics, custom maps, and floating nametags.

> Built & tested for **Gorilla Tag (Unity 6)** with **BepInEx 5** and **GorillaLibrary**. Licensed under **GPL-3.0**.

---

## What's New in v2.0.0

### Dual Switchable Monitor & UI Systems (`Theme` Menu)
Switch on the fly at any time from the **Theme** view (your choice is saved automatically):
- **Modern MonkeOS:** Flat jet-black monitor housing with custom wallpaper, lock screen with live clock & player count, and a clean sidebar + right-panel UI.
- **Classic ComputerInterface:** Toni Macaroni's iconic jet-black CI monitor housing paired with DecalFree's full-screen ComputerInterface UI, customizable screen background colors, and tactile keyboard (purple `BACK`, green arrow keys, `SPACE`, click sound & haptics).
- **Update-proof Stump CRT hider:** Dynamically locates Stump's combined CRT mesh by `TreeRoom` world bounds and adds sleek black backing boards behind the MOTD and Code of Conduct text.

### Dual Mod API Compatibility
MonkeOS v2.0.0 natively loads third-party computer mods from **both** ecosystems out of the box:
- **ComputerInterface API:** Automatic discovery of `IComputerViewEntry` / `ComputerView` mods and `ICommandRegistrar` console commands.
- **MonkeOS / GorillaComputer API:** Automatic bridging of `[ComputerScannable]` / `[ComputerCustomScreen]` (`ComputerScreen`) mods.

---

## Built-In Features

- **Game Settings, Details, Mod Status & Command Line:** Full ComputerInterface settings suite (Room/Session, Name, Color, Turn, Mic, Queue, Group, Voice, Auto-Mute, Troop, Support, Credits), live player/room stats, toggleable BepInEx mod manager, and interactive command line.
- **Modded Lobbies (`Modded Lobbies`):** Synced directly with **GorillaLibrary** (`DEFAULT` queue + `MODDED_Casual`, `MODDED_Infection`, `MODDED_Paintbrawl`, `MODDED_FreezeTag`), Quick-Join codes, and live room status.
- **MonkeForge Live Mod Installer (`MonkeForge`):** Browse [monkeforge.org](https://monkeforge.org) in-game (`NEWEST`, `DOWNLOADS`, `UPDATED`), download BepInEx 5 `.dll` / `.zip` releases into `BepInEx/plugins/MonkeForge/`, and hot-load `BaseUnityPlugin` mods live without restarting.
- **Custom Cosmetics + Wardrobe `CUSTOM` Tab (`Cosmetics`):** Drop `.holdable`, `.hat`, `.badge`, `.material`, or `.cmat` files into `BepInEx/plugins/MonkeOS/CustomCosmetics/`. Automatically adds a **`CUSTOM`** section (`HOLD`, `HATS`, `BADGE`, `MAT`) with 3D previews to every in-game Wardrobe via `GorillaLibrary.Wardrobe`, networked over Photon and shipping `CustomCosmetics.dll` for zero missing scripts.
- **Custom Maps + Stump Portal (`Maps`):** Drop `.map` or `.gtmap` files into `BepInEx/plugins/MonkeOS/CustomMaps/` to load custom maps with a walk-through Stump portal, spinning Preview Orb, smart spawn detection, and return portal.
- **WhoIsTalking (Nametags & Voice Indicators):** Floating player-colored nametags with black outlines, `(steam)` badges, and an always-white outlined speaker icon when players are talking.
- **PC Keyboard Support (`F8`):** Press **`F8`** on desktop to type and navigate the computer directly with your physical keyboard (Arrow keys, `Enter`, `Backspace`, `Esc` = Back, `Space`, `F1`–`F4` = Option 1–4, `0`–`9`, `A`–`Z`).

---

## Requirements

- **Gorilla Tag (PCVR / Steam)**
- **BepInEx 5** (Mono)
- **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` + `GorillaLibrary.Wardrobe.dll`)

---

## Installation

1. Install **BepInEx 5** into your Gorilla Tag directory.
2. Install **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` and `GorillaLibrary.Wardrobe.dll`) into `Gorilla Tag/BepInEx/plugins/GorillaLibrary/`.
3. Download **`MonkeOS-v2.0.0.zip`** from [Releases](https://github.com/brady55435/MonkeOS/releases) and extract **`MonkeOS.dll`** and **`CustomCosmetics.dll`** into:
   ```
   Gorilla Tag/BepInEx/plugins/MonkeOS/
   ```
4. Launch Gorilla Tag!
   - Optional: Drop custom cosmetics into `BepInEx/plugins/MonkeOS/CustomCosmetics/` and custom maps into `BepInEx/plugins/MonkeOS/CustomMaps/`.

---

## Building from Source

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Gorilla Tag (Steam) with **BepInEx 5** and **GorillaLibrary** installed

### Build Steps
```powershell
git clone https://github.com/brady55435/MonkeOS.git
cd MonkeOS

# Default Steam install path (C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag):
dotnet build src/MonkeOS/MonkeOS.csproj -c Release

# Custom Gorilla Tag install path:
dotnet build src/MonkeOS/MonkeOS.csproj -c Release -p:GamePath="D:\SteamLibrary\steamapps\common\Gorilla Tag"
```

Compiled **`MonkeOS.dll`** and **`CustomCosmetics.dll`** are copied automatically to `dist/` and `$(GamePath)/BepInEx/plugins/MonkeOS/`.

---

## Developer API

MonkeOS v2.0.0 supports **both** computer mod APIs:

### Option A: ComputerInterface API (`IComputerViewEntry` / `ComputerView`)
Implement `ComputerInterface.Interfaces.IComputerViewEntry` and subclass `ComputerInterface.Models.ComputerView` (compatible with DecalFree's ComputerInterface). MonkeOS discovers your entry automatically from your BepInEx plugin assembly.

### Option B: MonkeOS Custom Screen API (`[ComputerScannable]` / `[ComputerCustomScreen]`)
```csharp
using GorillaComputer.Behaviours;
using GorillaComputer.Models;

[assembly: ComputerScannable]

namespace MyMod
{
    [ComputerCustomScreen]
    public class MyCustomScreen : ComputerScreen
    {
        public override string Title => "My Mod";
        public override string Summary => "[ENTER] Toggle | [OPT 1] Reset";

        private bool _enabled;

        public override string GetContent() =>
            $"My Mod Status: {(_enabled ? "<color=green>ON</color>" : "<color=red>OFF</color>")}";

        public override void ProcessScreen(KeyBinding key)
        {
            if (key == KeyBinding.enter) { _enabled = !_enabled; UpdateScreen(); }
            else if (key == KeyBinding.option1) { _enabled = false; UpdateScreen(); }
        }
    }
}
```

---

## Credits & License

MonkeOS v2.0.0 is licensed under the **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)** in compliance with upstream GPL-3.0 components.

Huge thanks to the Gorilla Tag modding community projects that make MonkeOS possible:

- **[DecalFree](https://github.com/DecalFree/ComputerInterface)** — `DecalFree/ComputerInterface` (GPL-3.0), powering the ComputerInterface UI framework, views, and keyboard system, plus the original `GorillaComputer` terminal model.
- **[Toni Macaroni](https://github.com/ToniMacaroni/ComputerInterface)** — Original `ComputerInterface` design and classic CI Monitor housing.
- **[GorillaTagModdingHub](https://github.com/GorillaTagModdingHub/GorillaLibrary)** — `GorillaLibrary` & `GorillaLibrary.Wardrobe` (modded gamemode sync & custom wardrobe API).
- **[wryser](https://github.com/wryser/CustomCosmetics)** — `CustomCosmetics` descriptor format (`HoldableDescriptor`, `HatDescriptor`, `BadgeDescriptor`, `MaterialDescriptor`) and bone attachment conventions.
- **[Shadee-s3](https://github.com/Shadee-s3/ChillinzTagz)** — `ChillinzTagz`, inspiring the `WhoIsTalking` nametag and voice indicator style.
- **[Vadix88](https://github.com/Vadix88/MonkeMapLoader)** & **[HuskyGT](https://github.com/HuskyGT/Banana-OS)** — Inspiration for `.gtmap` / `.map` custom map loading.
- **[MonkeForge](https://monkeforge.org)** — Public mod catalog & download API powering the in-game MonkeForge browser.

---

## Disclaimer

This mod is intended for **modded / private lobbies** and client-side quality-of-life use. Do not use mods to disrupt public lobbies or violate Gorilla Tag's Code of Conduct.
