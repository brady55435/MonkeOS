<img width="814" height="853" alt="Screenshot 2026-12-13 163649" src="https://github.com/user-attachments/assets/5a2ff6b4-6382-425f-8144-c15615171127" />
# MonkeOS

An all-in-one Gorilla Tag PCVR BepInEx 5 mod suite packaged into a **single `.dll`** — combining a modern Gorilla Computer terminal, live MonkeForge in-game mod installer, networked Custom Cosmetics + in-game Wardrobe `CUSTOM` tab, Custom Maps loader, Modded Lobby integration, and WhoIsTalking player nametags & voice indicators.

> Built & tested for **Gorilla Tag (Unity 6)** with **BepInEx 5** and **GorillaLibrary**.

---

## Features

### 1. Modern Gorilla Computer
- Replaces Gorilla Tag's CRT terminal with a sleek modern monitor and custom black keyboard base across maps.
- **Update-proof Stump CRT hider:** Dynamically locates Stump's `EdMeshCombiner` computer/board mesh by `TreeRoom` world bounds (no hardcoded mesh hashes that break on game updates) and adds clean black backing boards behind the MOTD and Code of Conduct text.
- **PC Keyboard Support:** Press **`F8`** on desktop to control the computer with Arrow keys, Enter, Backspace, and F1–F3.

### 2. Modded Lobbies (`Modded` Tab)
- Synced directly with **GorillaLibrary** & **Utilla** (`DEFAULT` queue + `MODDED_Casual`, `MODDED_Infection`, `MODDED_Paintbrawl`, `MODDED_FreezeTag`) so you join populated modded lobbies with other players.
- Includes Quick-Join codes and live room status display.

### 3. MonkeForge In-Game Mod Store (`MonkeForge` Tab)
- Browse mods live from [monkeforge.org](https://monkeforge.org) right inside Gorilla Tag (`NEWEST`, `DOWNLOADS`, `UPDATED` sorting, 12 per page).
- **Download & Apply Immediately:** Downloads BepInEx 5 `.dll` / `.zip` releases into `BepInEx/plugins/MonkeForge/` and hot-loads `BaseUnityPlugin` mods live into the running game without restarting!

### 4. Custom Cosmetics + In-Game Wardrobe `CUSTOM` Tab (`Cosmetics` Tab)
- Drop `.holdable`, `.hat`, `.badge`, `.material`, or `.cmat` files into `BepInEx/plugins/MonkeOS/CustomCosmetics/`.
- Automatically adds a **`CUSTOM`** section (`HOLD`, `HATS`, `BADGE`, `MAT`) to every in-game Gorilla Tag Wardrobe via `GorillaLibrary.Wardrobe`, complete with centered 3D previews on the wardrobe busts.
- Embeds Wryser's `CustomCosmetics.dll` descriptor classes directly inside `MonkeOS.dll` so `.holdable` / `.hat` / `.badge` / `.material` AssetBundles load with zero missing scripts and no extra DLLs.
- **Networked over Photon** (compatible with both MonkeOS and Wryser CustomCosmetics property keys).
- Press **`[3]`** on the `Cosmetics` computer screen to switch Holdable hands (`Both` / `Right` / `Left`).

### 5. Custom Maps (`Maps` Tab)
- Drop `.map` or `.gtmap` files into `BepInEx/plugins/MonkeOS/CustomMaps/`.
- Includes a Stump walk-through portal, spinning Preview Orb, smart spawn detection, and return portal.

### 6. WhoIsTalking (Integrated Nametags & Voice Indicator)
- Floating player-colored nametags with thick black outlines that billboard toward you and auto-scale to each player's size.
- Displays a `(steam)` badge for SteamVR players.
- Displays an always-white outlined speaker icon above a player's head whenever they are talking.

---

## Requirements

- **Gorilla Tag (PCVR / Steam)**
- **BepInEx 5** (Mono)
- **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary)** (`GorillaLibrary.dll` + `GorillaLibrary.Wardrobe.dll`) — also replaces Utilla automatically!

---

## Installation

1. Install **BepInEx 5** into your Gorilla Tag folder.
2. Install **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` and `GorillaLibrary.Wardrobe.dll`) into `Gorilla Tag/BepInEx/plugins/GorillaLibrary/`.
3. Download **`MonkeOS.dll`** from Releases and place it in `Gorilla Tag/BepInEx/plugins/MonkeOS/MonkeOS.dll`.
4. Launch Gorilla Tag!
   - Optional: Drop custom cosmetics into `BepInEx/plugins/MonkeOS/CustomCosmetics/` and custom maps into `BepInEx/plugins/MonkeOS/CustomMaps/`.

---

## Building from Source

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Gorilla Tag installed on Steam with **BepInEx 5** and **[GorillaLibrary](https://github.com/GorillaTagModdingHub/GorillaLibrary/releases/latest)** (`GorillaLibrary.dll` + `GorillaLibrary.Wardrobe.dll` inside `BepInEx/plugins/GorillaLibrary/`)

### Build Steps
1. Clone this repository:
   ```bash
   git clone https://github.com/brady55435/MonkeOS.git
   cd MonkeOS
   ```
2. Build `MonkeOS.dll` (if your Gorilla Tag is installed at the default `C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag` path):
   ```powershell
   dotnet build src/MonkeOS/MonkeOS.csproj -c Release
   ```
   If your Gorilla Tag is on another drive or folder, pass `-p:GamePath`:
   ```powershell
   dotnet build src/MonkeOS/MonkeOS.csproj -c Release -p:GamePath="D:\SteamLibrary\steamapps\common\Gorilla Tag"
   ```
3. The compiled single-file **`MonkeOS.dll`** (with embedded `CustomCosmetics.dll` descriptors) will be created at:
   - `dist/MonkeOS.dll`
   - `$(GamePath)/BepInEx/plugins/MonkeOS/MonkeOS.dll`

---

## Developer API: Adding a Custom Screen to MonkeOS

Other BepInEx mods can add their own tab directly to the MonkeOS computer:

1. Add a reference to `MonkeOS.dll` in your `.csproj`.
2. Mark your assembly with `[assembly: ComputerScannable]`.
3. Create a class that inherits from `ComputerScreen` with `[ComputerCustomScreen]`:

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

        public override string GetContent()
        {
            return $"My Mod Status: {(_enabled ? "<color=green>ON</color>" : "<color=red>OFF</color>")}";
        }

        public override void ProcessScreen(KeyBinding key)
        {
            if (key == KeyBinding.enter)
            {
                _enabled = !_enabled;
                UpdateScreen();
            }
            else if (key == KeyBinding.option1)
            {
                _enabled = false;
                UpdateScreen();
            }
        }
    }
}
```

MonkeOS automatically discovers every `[ComputerCustomScreen]` class in `[ComputerScannable]` assemblies and adds it to the computer's screen list.

---

## Credits

MonkeOS builds on and integrates ideas, formats, and open-source foundations from the Gorilla Tag modding community:

- **[developer9998 / DecalFree](https://github.com/developer9998/GorillaComputer)** — Original `GorillaComputer` framework & terminal model, plus `GorillaLibrary`.
- **[GorillaTagModdingHub](https://github.com/GorillaTagModdingHub/GorillaLibrary)** — `GorillaLibrary` & `GorillaLibrary.Wardrobe` (modded gamemodes & custom wardrobe API).
- **[legoandmars](https://github.com/legoandmars/Utilla)** & Utilla contributors — Original `Utilla` modded gamemode standard.
- **[wryser](https://github.com/wryser/CustomCosmetics)** — `CustomCosmetics` descriptor format (`HoldableDescriptor`, `HatDescriptor`, `BadgeDescriptor`, `MaterialDescriptor`) & `palm.01.L`/`palm.01.R` attachment conventions.
- **[Shadee-s3](https://github.com/Shadee-s3/ChillinzTagz)** — `ChillinzTagz`, which inspired the `WhoIsTalking` nametag & speaker indicator style.
- **[Vadix88](https://github.com/Vadix88/MonkeMapLoader)** & **[HuskyGT](https://github.com/HuskyGT/Banana-OS)** — Inspiration for `.gtmap` / `.map` custom map loading.
- **[MonkeForge](https://monkeforge.org)** — Public mod catalog & download API powering the in-game MonkeForge browser.

---

## Disclaimer

This mod is intended for **modded / private lobbies** and client-side quality-of-life use. Do not use mods to disrupt public lobbies or violate Gorilla Tag's Code of Conduct.
