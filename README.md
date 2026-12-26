# Ace Combat Reloads

A BepInEx 5 mod for Nuclear Option that gives aircraft in-flight reload reserves (missiles, bombs, rockets, guns, flares and chaff) with timed reloads, Ace Combat style.
Designed to be used alongside my Non Critical Damage mod, for an authentic Ace Combat Experience https://github.com/Dandy-Yak/Non-Critical-Damage-For-Nuclear-Option

## Game version
Built for Nuclear Option 0.35. Version 1.3.0 and older were built for earlier game versions; on 0.35 their in-flight reloads fail, because the game's networking library changed.

## Features
- Per-weapon reserve and reload time, editable in the config (or with Configuration Manager).
- Aircraft with big loads get a bigger reserve: a missile, bomb or rocket has at least two full loads in reserve (`[Missiles, bombs, rockets] MinReserveFullLoads`). 128 missiles on board means 256 in reserve, even if the weapon's own section says 24. Smaller loads keep the number in the weapon's section, and per-weapon overrides are used as they are.
- Guns, flares and chaff reload in chunks, one after another.
- Global multipliers for reload time and reserve size.
- Reserve counts and a reload bar on the HUD.
- A real rearm (airbase, truck, ship) refills the reserves.

## Multiplayer
- Host-authoritative: the host performs the reloads.
- The host and every client must run the mod. The mod adds a tag to the game version, so modded and unmodded players do not see or join each other's games.
- Clients use the host's reload settings while connected (player-hosted lobbies and dedicated servers). HUD settings stay per player.

## Modded weapons
Works with weapon mods such as [Aryx Weaponry Pack](https://github.com/Aryx3D/AryxWeaponryPack) and other Blueprinter weapons.
- **Auto-match** (`[Modded weapons] AutoMatch`, on by default): a missile, bomb or rocket that is not in the weapon table copies the reserve and reload time of the closest stock weapon: same kind (missile or bomb), same targets (aircraft or surface), nuclear or not, nearest weight. Each match is written to `LogOutput.log`, e.g. `modded weapon 'AGM-76 Atlatl' ... uses the values of 'AGM-48'`. Before this, modded weapons used `UnlistedReserveRounds`, which defaults to 0, so they never reloaded.
- **Per-weapon overrides** still win: `[Per-weapon overrides] Overrides = AGM-76 Atlatl=48,6;IRM-S5 Gladius=32,10`. Use `=0,1` to stop a weapon reloading. The reserve can also be in full loads: `LT-324=2x,60` gives an aircraft with 2 torpedoes 4 spares and one with 6 torpedoes 12.
- **Drop tanks** (e.g. Aryx drop tanks) are never reloaded unless `[Modded weapons] ReloadDropTanks` is on, since a reloaded tank comes back full of fuel.
- **External flare pods** (Aryx) add to the flare reserve when attached, in proportion to the flares they add.
- Gun pods use the normal gun rules; jammer pods, laser pods and nuclear weapons (unless `AllowNuclear`) are left alone as before.

## Install
1. Install BepInEx 5 for Nuclear Option.
2. Put `AceCombatReloads.dll` in `BepInEx\plugins`.

## Building
`dotnet build -c Release`. Set `GamePath` if the game is not in the default Steam folder:
`dotnet build -c Release -p:GamePath="D:\Games\Nuclear Option"`
The build copies the DLL into `BepInEx\plugins`; add `-p:CopyToPlugins=false` to skip that (e.g. when a mod manager installs it in a subfolder).

## Credits
Created by Dandy_Yak, with the first version written by Astrogator. Developed with AI assistance.
