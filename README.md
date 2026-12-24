<img width="1911" height="1021" alt="Screenshot 2026-12-19 140829" src="https://github.com/user-attachments/assets/e8e55142-ef1d-48df-badf-371ca761cdad" />
<img width="1919" height="923" alt="Screenshot 2026-12-19 140748" src="https://github.com/user-attachments/assets/2aa195b5-f519-4127-a54b-140e81bb857a" />

# MonkeOS v2.2.10

A standalone Gorilla Tag PCVR computer upgrade built on **GorillaLibrary**, featuring instant switching between **Classic CI** and **MonkeOS** monitor themes, custom wallpapers & keyboard themes, a lightweight ComputerInterface mod API bridge, modded lobbies, room favorites & player muting, live MonkeForge downloads, custom cosmetics with outfit presets, and customizable floating nametags.

> Built & tested for **Gorilla Tag (Unity 6)** with **BepInEx 5** and **GorillaLibrary**.

---

## Features

### Dual Switchable Monitor, Wallpaper & Keyboard Themes (`Theme` Tab)
Customize your computer anytime from the **Theme** tab (saved automatically):
- **Classic CI Theme:** Toni Macaroni's jet-black CI monitor housing with a crisp centered `CI` badge, full-screen `TextMeshProUGUI` classic menu (`Game Settings` submenu + built-in & custom tabs + clean `Page X / Y` footer), purple `DELETE` & green `UP`/`DOWN` accent keys, and classic click sound.
- **MonkeOS Theme:** Modern flat jet-black monitor with custom wallpaper, live lock screen clock, player count, **FPS, Ping, and Room** stats, and sidebar UI.
- **Custom Wallpapers, Screen Colors & Keyboard Themes:** Pick custom screen/text color accents, keyboard themes, and drop your own `.png`/`.jpg` wallpapers into `BepInEx/plugins/MonkeOS/Wallpapers/`.
- **Auto-Lock Screensaver:** Automatically returns to the lock screen clock after 60 seconds of inactivity (toggleable).
- **Update-proof Stump CRT & COC hider:** Dynamically locates Stump's combined CRT and Code of Conduct meshes by `TreeRoom` world bounds and adds sleek jet-black backing boards behind the MOTD and Code of Conduct text.

### Lightweight ComputerInterface API Bridge + Native MonkeOS API
- **MonkeOS Custom Screens:** Native discovery of `[ComputerScannable]` / `[ComputerCustomScreen]` (`ComputerScreen`) mods.
- **Lightweight CI API Bridge:** Reflection-only bridge (`LegacyCIViewScreen`) that discovers external mods implementing `IComputerModEntry` or `IComputerViewEntry` and exposes them directly as tabs on MonkeOS.

### Built-In Screens & Modules
- **Room Favorites & Lobby Players (`Room` / `Players`):** Save favorite room codes for 1-click joining and view/mute players in your current lobby directly from the computer.
- **Modded Lobbies (`Modded`):** Synced with **GorillaLibrary** (`DEFAULT` queue + `MODDED_Casual`, `MODDED_Infection`, `MODDED_Paintbrawl`, `MODDED_FreezeTag`), Quick-Join codes, and live room status.
- **MonkeForge Live Mod Store (`MonkeForge`):** Browse [monkeforge.org](https://monkeforge.org) in-game (`NEWEST`, `DOWNLOADS`, `UPDATED`, `INSTALLED`), see **`[INSTALLED]`** and **`[UPD]`** update badges, safely update or uninstall BepInEx 5 `.dll` / `.zip` releases in `BepInEx/plugins/MonkeForge/`, and hot-load `BaseUnityPlugin` mods live without restarting.
- **Custom Cosmetics + Wardrobe `CUSTOM` Tab + Gorilla Shirts + Outfit Presets (`Cosmetics`):** Drop `.holdable`, `.hat`, `.badge`, `.material`, or `.cmat` files into `BepInEx/plugins/MonkeOS/CustomCosmetics/` and `.gshirt` / `.shirt` files into `BepInEx/plugins/MonkeOS/Shirts/` (live refresh supported without restarting). Adds a **`CUSTOM`** section (`HOLD`, `HATS`, `BADGE`, `MAT`, `SHIRT`) with upright 3D previews to every in-game Wardrobe via `GorillaLibrary.Wardrobe`, networked safely via **GorillaLibrary NetChannels**, with **5 Outfit Presets** and automatic save/restore on startup.
- **WhoIsTalking & `Nametags` Tab:** Floating player-colored nametags with black outlines, white **`{fps}Hz`** refresh-rate display, `(steam)` badges, hat-aware height adjustment, per-camera billboarding (faces VR + third-person cameras cleanly), and an always-white outlined speaker icon when players are talking — with a dedicated **`Nametags`** tab to toggle every option.
- **MonkeForge & GorillaLibrary Prompt (`OPTION 4` / `OPTION 3`):** Checks MonkeForge (`monkeforge.org`) and GorillaLibrary (`GitHub`) on startup. If GorillaLibrary is missing or outdated, MonkeOS prompts you on the startup screen and lets you choose **`[OPTION 3]` (`F3`)** to install/update it or any other key to skip. MonkeOS updates install via `OPTION 4` (`F4`).
- **PC Keyboard Support (`F8`):** Press **`F8`** on desktop to control the computer with Arrow keys, `Enter`, `Backspace`, `Esc`, `F1`–`F4`, `0`–`9`, and `A`–`Z`.

---

## Requirements

- **Gorilla Tag (PCVR / Steam)**
- **BepInEx 5** (Mono)
- **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` + `GorillaLibrary.Wardrobe.dll`)

---

## Installation

1. Install **BepInEx 5** into your Gorilla Tag directory.
2. Install **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` and `GorillaLibrary.Wardrobe.dll`) into `Gorilla Tag/BepInEx/plugins/GorillaLibrary/` *(or launch Gorilla Tag and MonkeOS will offer to install it for you with `OPTION 3`)*.
3. Download **`MonkeOS-v2.2.10.zip`** from [Releases](https://github.com/brady55435/MonkeOS/releases) (contains **only** `MonkeOS.dll` and MonkeOS's own `CustomCosmetics.dll` descriptor library — no bundled third-party mods) and extract it into `Gorilla Tag/BepInEx/plugins/MonkeOS/`.
4. Launch Gorilla Tag!
   - Optional: Drop custom cosmetics into `BepInEx/plugins/MonkeOS/CustomCosmetics/`, custom shirts into `BepInEx/plugins/MonkeOS/Shirts/`, and custom wallpapers into `BepInEx/plugins/MonkeOS/Wallpapers/`.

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

MonkeOS v2.2.10 is licensed under the **[GNU General Public License v3.0 (GPL-3.0)](LICENSE)** (see [THIRD_PARTY_LICENSES.md](THIRD_PARTY_LICENSES.md) for upstream notices).

Thanks to the Gorilla Tag modding community projects that inspired and support MonkeOS:

- **[developer9998 (dev)](https://github.com/developer9998/GorillaComputer)** — Original `GorillaComputer` base codebase & `terminalbundle` assets (MIT License, Copyright (c) 2024 dev), plus inspiration from [GorillaShirts](https://github.com/developer9998/GorillaShirts).
- **[Toni Macaroni](https://github.com/ToniMacaroni/ComputerInterface)** — Original `ComputerInterface` Monitor AssetBundle (GPL-3.0) & classic CI theme inspiration.
- **[GorillaTagModdingHub](https://github.com/GorillaTagModdingHub/GorillaLibrary)** — `GorillaLibrary` & `GorillaLibrary.Wardrobe` (modded gamemode sync & custom wardrobe API).
- **[wryser](https://github.com/wryser/CustomCosmetics)** — `CustomCosmetics` descriptor format (`HoldableDescriptor`, `HatDescriptor`, `BadgeDescriptor`, `MaterialDescriptor`) and bone attachment conventions.
- **[Shadee-s3](https://github.com/Shadee-s3/ChillinzTagz)** — `ChillinzTagz`, inspiring the `WhoIsTalking` nametag and voice indicator style.
- **[MonkeForge](https://monkeforge.org)** — Public mod catalog & download API powering the in-game MonkeForge browser.

---

## Disclaimer

This product is not affiliated with Gorilla Tag or Another Axiom LLC and is not endorsed or otherwise sponsored by Another Axiom LLC. Portions of the materials contained herein are property of Another Axiom LLC. © 2026 Another Axiom LLC.
