# The Great Schism

Unofficial offline mod launcher for **Halo: Campaign Evolved** (Steam), by PostFirefight.
It is not made, approved or supported by Microsoft, Halo Studios or Valve.

Download: https://www.nexusmods.com/halocampaignevolved/mods/406

## What it does

A small WPF window with three buttons:

- **Play with mods**: renames `dwmapi.dll.mods-off` to `dwmapi.dll` (UE4SS on), starts
  `HaloCampaignEvolved.exe -noeac`, and renames it back when the game closes.
- **Mods mode**: leaves UE4SS on.
- **EAC mode**: turns UE4SS off so Steam's "Play" works normally.

It finds the game through Steam's `libraryfolders.vdf` and the game's `appmanifest`, and saves its
settings in `%LOCALAPPDATA%\TheGreatSchism\settings.ini`.

If both `dwmapi.dll` and `dwmapi.dll.mods-off` exist it removes the extra copy, or keeps the older one as
`.bak` when they differ. It opens Steam if Steam is closed.

What it does **not** do: no network access, no installer, no administrator rights, no autostart,
no change to Easy Anti-Cheat (it only uses the game's own `-noeac` switch).

The code that touches the system is small and in `src/Core`:

| File | Purpose |
|---|---|
| `SteamLocator.cs` | Finds the game folder (reads Steam's library files) |
| `Ue4ssSwitch.cs` | Renames `dwmapi.dll` <-> `dwmapi.dll.mods-off` |
| `GameLauncher.cs` | Starts the game with `-noeac` and waits for it |
| `Settings.cs` | Reads/writes the settings file |
| `Game.cs` | Constants (app id, paths, process name) |

## Build

Requirements: Windows 10/11 and the .NET SDK 8 or newer (https://dotnet.microsoft.com/download).
The program targets .NET Framework 4.8, which is already part of Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

The result is `dist\TheGreatSchism.exe` and the script prints its SHA-256. The build is deterministic
(no paths or timestamps inside), so the same source and SDK give the same file.

Version 1.0.4 built with .NET SDK 10.0.400:

```
TheGreatSchism.exe  SHA-256: d0184aded7e2b40c8523d546e44521df50249f88e33a9a19844a1e5bcb99496f
```

Halo: Campaign Evolved and its artwork belong to Microsoft. The background image is the game's key art.
