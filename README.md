# CSM.ModSyncFix — Real-Time Sync Fixes for 81 Tiles 2 & Network Anarchy

![Cities: Skylines Multiplayer](https://img.shields.io/badge/CSM-v2603.307-34d399?style=flat-square)
![License: MIT](https://img.shields.io/badge/License-MIT-34d399?style=flat-square)
![Target: .NET 3.5](https://img.shields.io/badge/Target-.NET%203.5%20%2F%20Unity%205.6-6366f1?style=flat-square)

![CSM.ModSyncFix Preview](workshop/PreviewImage.png)

A lightweight Harmony patch for **Cities: Skylines Multiplayer (CSM)** that eliminates repetitive `/sync` typing for **81 Tiles 2** and **Network Anarchy**, and adds a runtime guard against circular `UIComponent.m_Parent` `System.StackOverflowException` crashes.

---

## What It Fixes

1. **81 Tiles 2 — Real-Time Area Unlock Sync (No `/sync`):**
   Patches CSM's `UnlockAreaHandler` to convert the hardcoded 5×5 area grid index (`z * 5 + x`) into `z * 9 + x` whenever `81 Tiles 2` (`m_areaGrid.Length == 81`) is active, so tile unlocks synchronize instantly between host and clients.
2. **Network Anarchy — Real-Time Build State Sync (No `/sync`):**
   Broadcasts local `NetworkAnarchy` state (`Anarchy`, `Bending`, `NodeSnapping`, `Collision`, `StraightSlope`, `Mode`, `Elevation`, `MaxSegmentLength`) when changed, temporarily applies the sender's state while replaying remote `NodeCreateHandler` commands, and safely restores local state in a `Finalizer`.
3. **UI `System.StackOverflowException` Crash Guard:**
   Detects and safely breaks circular `UIComponent.m_Parent` references (`m_Parent = null`) at recursion depth 32 across `EnsureLayoutExists` and visibility/enabled getters, and blocks cyclic `AttachUIComponent` calls.

---

## Required Dependencies

- **Harmony 2.2.2-0** — [Steam Workshop #2040656402](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402)
- **Cities: Skylines Multiplayer (CSM)** — [Steam Workshop #1558438291](https://steamcommunity.com/sharedfiles/filedetails/?id=1558438291) / [GitHub Releases](https://github.com/CitiesSkylinesMultiplayer/CSM/releases) *(built & tested against **CSM v2603.307**)*
- **IMPORTANT:** **All players (Host + Clients)** must have `CSM.ModSyncFix` installed and enabled with the same version.

## Recommended Full Multiplayer Sync Stack *(External Projects — Not Bundled)*

- **CSM v2603.307:** [CitiesSkylinesMultiplayer/CSM](https://github.com/CitiesSkylinesMultiplayer/CSM/releases) *(required for version parity with `CSM.TmpeSync` and `CSM.MoveItSync`)*
- **CSM.TmpeSync (TM:PE sync):** Search `CSM.TmpeSync` on GitHub for the matching `v2603.307` release
- **CSM.MoveItSync (Move It! sync):** Search `CSM.MoveItSync` on GitHub
- **Stability Tips:**
  - Always **Exit to Desktop** before rejoining a modded multiplayer session (reconnecting from Main Menu can trigger missing-UI / blue-screen bugs).
  - Disable **Auto-Save** in multiplayer and let the host save manually.

---

## Build from Source (Windows)

Requires the built-in .NET Framework 3.5 compiler (`C:\Windows\Microsoft.NET\Framework64\v3.5\csc.exe`), a local Cities: Skylines 1 install, and installed `CSM` + `Harmony`:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

---

## License

Released under the [MIT License](LICENSE). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for attributions.  
*Cities: Skylines* is a trademark of Paradox Interactive AB / Colossal Order Ltd.
