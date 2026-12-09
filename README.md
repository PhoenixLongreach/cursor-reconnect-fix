# Cursor Reconnect Fix

A Windows client-side mod for Risk of Rain 2. It restores cursor confinement and hides the Windows pointer after a mouse disconnect, reconnect, or KVM switch.

The mod follows the game’s cursor mode while Risk of Rain 2 is in the foreground. It preserves the in-game menu cursor, CursorFreedom2’s free cursor movement, and normal alt-tabbing.

## Multiplayer

Install it on the client with the cursor issue. The mod leaves Risk of Rain 2’s network compatibility hash alone, so compatible modded and unmodded players and servers can still connect. Other mods can have their own multiplayer requirements.

## Install

Install through Thunderstore or place `CursorReconnectFix.dll` in the profile’s `BepInEx/plugins` folder. The mod requires BepInEx 5.

## Build

Run from the project directory in PowerShell with an installed copy of Risk of Rain 2 and a BepInEx 5 profile. The script uses the Windows .NET Framework C# compiler and the assemblies from those installations.

```powershell
.\build.ps1 -GameDirectory '<Risk of Rain 2 folder>' -BepInExDirectory '<profile BepInEx folder>'
```

The plugin is written to `build/CursorReconnectFix.dll`. Run `./package.ps1` after building to create the Thunderstore ZIP.
