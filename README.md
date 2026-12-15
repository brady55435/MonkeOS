<img width="1920" height="1080" alt="MonkeOS-v2 0 0-Banner" src="https://github.com/user-attachments/assets/19238e69-bb16-4c39-bae9-c16ea550bfcd" />


# MonkeOS v2.1.0

A standalone **MIT-licensed** Gorilla Tag PCVR computer upgrade built on **GorillaLibrary**, featuring instant switching between **Classic CI** and **MonkeOS** monitor themes, a lightweight ComputerInterface mod API bridge, modded lobbies, live MonkeForge downloads, custom cosmetics, custom maps, and floating nametags.

> Built & tested for **Gorilla Tag (Unity 6)** with **BepInEx 5** and **GorillaLibrary**. 100% standalone MIT codebase.

---

## Features

### Dual Switchable Monitor & UI Themes (`Theme` Tab)
Switch anytime from the **Theme** tab (saved automatically via `PlayerPrefs`):
- **Classic CI Theme:** Toni Macaroni's MIT jet-black CI monitor housing with a crisp centered `CI` badge, full-screen `TextMeshProUGUI` classic menu (`Game Settings` submenu + built-in & custom tabs + clean `Page X / Y` footer), purple `DELETE` & green `UP`/`DOWN` accent keys, and classic click sound.
- **MonkeOS Theme:** Modern flat jet-black monitor with custom wallpaper, live lock screen clock & player count, and sidebar UI.
- **Update-proof Stump CRT hider:** Dynamically locates Stump's combined CRT mesh by `TreeRoom` world bounds and adds sleek jet-black backing boards behind the MOTD and Code of Conduct text.

### Lightweight ComputerInterface API Bridge + Native MonkeOS API
- **MonkeOS Custom Screens:** Native discovery of `[ComputerScannable]` / `[ComputerCustomScreen]` (`ComputerScreen`) mods.
- **Lightweight CI API Bridge:** Reflection-only bridge (`LegacyCIViewScreen`) that discovers external mods implementing `IComputerModEntry` or `IComputerViewEntry` and exposes them directly as tabs on MonkeOS.

### Built-In Screens & Modules
- **Modded Lobbies (`Modded`):** Synced with **GorillaLibrary** (`DEFAULT` queue + `MODDED_Casual`, `MODDED_Infection`, `MODDED_Paintbrawl`, `MODDED_FreezeTag`), Quick-Join codes, and live room status.
- **MonkeForge Live Mod Store (`MonkeForge`):** Browse [monkeforge.org](https://monkeforge.org) in-game (`NEWEST`, `DOWNLOADS`, `UPDATED`), download BepInEx 5 `.dll` / `.zip` releases into `BepInEx/plugins/MonkeForge/`, and hot-load `BaseUnityPlugin` mods live without restarting.
- **Custom Cosmetics + Wardrobe `CUSTOM` Tab (`Cosmetics`):** Drop `.holdable`, `.hat`, `.badge`, `.material`, or `.cmat` files into `BepInEx/plugins/MonkeOS/CustomCosmetics/`. Adds a **`CUSTOM`** section (`HOLD`, `HATS`, `BADGE`, `MAT`) with 3D previews to every in-game Wardrobe via `GorillaLibrary.Wardrobe`, networked over Photon and shipping `CustomCosmetics.dll` side-by-side.
- **Custom Maps + Stump Portal (`Maps`):** Drop `.map` or `.gtmap` files into `BepInEx/plugins/MonkeOS/CustomMaps/` for walk-through Stump portals, spinning Preview Orb, smart spawn detection, and return portals.
- **WhoIsTalking (Nametags & Voice Indicators):** Floating player-colored nametags with black outlines, `(steam)` badges, and an always-white outlined speaker icon when players are talking.
- **MonkeForge Auto-Updater (`OPTION 4`):** Checks MonkeForge (`monkeforge.org`) on startup, displays a top-right red **`OUTDATED`** badge and startup update prompt when a newer reviewed release is available, verifies the SHA-256 checksum, and installs cleanly on `OPTION 4` (`F4`).
- **PC Keyboard Support (`F8`):** Press **`F8`** on desktop to control the computer with Arrow keys, `Enter`, `Backspace`, `Esc`, `F1`–`F4`, `0`–`9`, and `A`–`Z`.

---

## Requirements

- **Gorilla Tag (PCVR / Steam)**
- **BepInEx 5** (Mono)
- **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` + `GorillaLibrary.Wardrobe.dll`)

---

## Installation

1. Install **BepInEx 5** into your Gorilla Tag directory.
2. Install **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` and `GorillaLibrary.Wardrobe.dll`) into `Gorilla Tag/BepInEx/plugins/GorillaLibrary/`.
3. Download **`MonkeOS-v2.1.0.zip`** from [Releases](https://github.com/brady55435/MonkeOS/releases) and extract **`MonkeOS.dll`** and **`CustomCosmetics.dll`** into:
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

## Developer API: Adding a Custom Screen to MonkeOS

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

External BepInEx mods targeting `IComputerModEntry` or `IComputerViewEntry` are also automatically discovered and bridged via `LegacyCIViewScreen`.

---

## Credits & License

MonkeOS v2.1.0 is licensed under the **[MIT License](LICENSE)**.

Thanks to the Gorilla Tag modding community projects that inspired and support MonkeOS:

- **[Toni Macaroni](https://github.com/ToniMacaroni/ComputerInterface)** — Original `ComputerInterface` Monitor AssetBundle (MIT) & classic CI theme inspiration.
- **[GorillaTagModdingHub](https://github.com/GorillaTagModdingHub/GorillaLibrary)** — `GorillaLibrary` & `GorillaLibrary.Wardrobe` (modded gamemode sync & custom wardrobe API).
- **[wryser](https://github.com/wryser/CustomCosmetics)** — `CustomCosmetics` descriptor format (`HoldableDescriptor`, `HatDescriptor`, `BadgeDescriptor`, `MaterialDescriptor`) and bone attachment conventions.
- **[Shadee-s3](https://github.com/Shadee-s3/ChillinzTagz)** — `ChillinzTagz`, inspiring the `WhoIsTalking` nametag and voice indicator style.
- **[Vadix88](https://github.com/Vadix88/MonkeMapLoader)** & **[HuskyGT](https://github.com/HuskyGT/Banana-OS)** — Inspiration for `.gtmap` / `.map` custom map loading.
- **[MonkeForge](https://monkeforge.org)** — Public mod catalog & download API powering the in-game MonkeForge browser.

---

## Disclaimer

This mod is intended for **modded / private lobbies** and client-side quality-of-life use. Do not use mods to disrupt public lobbies or violate Gorilla Tag's Code of Conduct.
