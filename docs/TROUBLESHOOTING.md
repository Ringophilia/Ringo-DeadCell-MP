# Troubleshooting

**English** · [简体中文](TROUBLESHOOTING.zh-CN.md) · [Back to the README](../README.md)

## Before anything else

- Every player needs **the same version** of RingoMP. Version 0.5.0 uses a different door protocol from 0.4.0. Install the same ZIP on every PC.
- The newest log is in `Dead Cells\coremod\logs`. Lines from this mod start with `RINGO`. Please attach that file to any [issue](https://github.com/Ringophilia/Ringo-DeadCell-MP/issues) you open.

## The game closes right after starting

- **Steam must be running** before you start `DeadCellsModding.exe`. If the log says `Steam init failed`, start Steam and try again.
- The DCCM folder in the game folder must be called exactly `coremod`.
- Check that DCCM itself starts without RingoMP: move `coremod\mods\RingoMP` out and start again. If it still closes, the problem is in the DCCM install.

## The game closes during a run

1. Record the time, level, player count, your role and the last action before the exit. Keep the timestamped file under `coremod\logs` before starting another game.
2. If the game log ends abruptly, look for `588650` at the same time in `logs\gameprocess_log.txt` under your Steam installation. The exit code can help identify the process. It cannot establish a cause on its own.
3. If the problem repeats, include the steps, mod and DCCM versions, and the relevant excerpts from both players. Redact account identifiers, private paths and addresses before posting.

## There is no Multiplayer entry in the main menu

- The mod is not loaded. The files must be `coremod\mods\RingoMP\RingoMP.dll` and `coremod\mods\RingoMP\modinfo.json`, not one folder deeper.
- Start the game with `coremod\core\host\startup\DeadCellsModding.exe`, not with Steam's Play button, unless you set the launch option shown in the README.
- The log should contain `Loading mod: RingoMP`. If it shows an error right after, open an issue with the log.

## My friend cannot see my room

- New rooms are **friends only** by default. You must be Steam friends. To open a room to everyone, change **New rooms** before creating it, or choose **Manage room** and **Make public** as the host.
- Choose **Refresh the list**, or wait for the 10-second refresh. **Show all rooms** clears the friends filter. **Browse rooms** appears for longer lists.
- Full and locked rooms cannot be selected. Free up a slot or ask the host to choose **Unlock room** in **Manage room**.
- **Invite a friend** opens the Steam overlay. If the action is missing, check whether the room is full or locked. If Steam cannot display the overlay, check the game's Steam properties.

## Why do I still see rooms after a failed refresh?

The last successful list stays visible while a new search is pending or unavailable. A room may have closed since then. Refresh again before joining. **Back** keeps you in your current room. Leaving, removing a player and replacing an existing run require confirmation. **Cancel** restores the previous selection.

## We are in the same room but never connect

- The link uses Steam relays if a direct connection fails. No manual port forwarding is required.
- The game connects to the host before exchanging progress. If the host does not respond, try joining again from the list. Clients only see their round-trip time to the host. No value appears until a measurement is available.
- Check that Steam is online and that the VPN or firewall allows the game to connect.

## I cannot find the start options

- Only the host can start a run from the title screen. A host can start alone. With teammates in the room, wait until everyone connects and exchanges progress.
- **Continue the saved run** is available when a run exists. To keep it, cancel the prompt that appears when starting a new run.
- The pause-menu lobby lets you manage the room and open the guide during play.

## Stuck at a door or unable to rescue a player

- The counter at the top shows how many players are gathered at your door. Press interact again or walk away to cancel. If the other players chose a different exit, agree on one door.
- Stand close to a downed player and hold interact for 1.5 seconds. Releasing, moving away or changing targets resets the progress bar. After 30 seconds the player returns in the next level.
- When several teammates stand together their labels collapse into one row of numbers. Their names reappear as they move apart.

## My friend joined and is walking through levels on their own

- That is expected. What a level holds depends on the way there, so a player joining a run goes through the host's levels one by one, quickly, until they reach the host.
- After the host continues a save, the friend arrives in the host's level, with the mobs the host already killed gone there too. If the levels still differ, the message "You will meet the host in their next level" appears, and you meet at the next door.

## Names show question marks

- A name with letters that the game's font for your language does not have shows them as `?`. The game's own fonts only hold the letters the game needs.

## Uninstalling

- Delete `coremod\mods\RingoMP`. The mod never rewrites what is already in your save, but if anything went wrong, restore the backup you made from `Steam\userdata\<your id>\588650\remote`.
