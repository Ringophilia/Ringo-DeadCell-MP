# RingoMP checks

[English README](../README.md) · [中文说明](../docs/README.zh-CN.md)

## Offline

Run from the repository root with the .NET 10 SDK.

```powershell
dotnet run --project tests\RingoMP.Checks -c Release
```

The console project compiles the lobby state, room directory, translation table, door votes, rescue timing and packet code directly from the mod. It needs no game, Steam login or test packages. A failed check exits with an error. The count includes per-language text checks and individual truncated packet lengths.

To build a ZIP without changing the game directory, set `DCCM_MDK_ROOT` and run `.\tools\package.ps1`. This repeats the offline checks and builds Release. When Python and the game's `res.pak` are available it also checks the letters used by the 13 translation columns against every installed bitmap font size.

## In the game

Install the build you want to test and have Steam running. The launcher reads `DEADCELLS_DIR` or infers it from `DCCM_MDK_ROOT`. Back up your save. The tests intercept the game save call and mute each test instance. The game can still create its usual daily backup. Use the same checkout for the scripts and DLL so the runner can find the unique identifier for each process.

| Run in PowerShell | Instances | What to check |
|---|---:|---|
| `.\tools\lobby.ps1` | 1 | Real friends-only room, pointer events, list and roster fixtures, confirmations, immediate recreation |
| `.\tools\pause.ps1` | 1 | Pause, open the lobby, return to the original pause menu |
| `.\tools\net.ps1 240 net` | 2 | Hits, animation playback, mob death and player movement |
| `.\tools\net.ps1 240 gather` | 2 | Mismatched doors, cancellation and consecutive levels |
| `.\tools\net.ps1 240 rooms` | 2 | Round trips through side rooms, persistent mobs and gear |
| `.\tools\net.ps1 240 team` | 2 | Same-cell weapon swaps, rescue near an item, timeout, revival and wipe |
| `.\tools\net.ps1 240 link` | 2 | Reconnect, latency samples, catch-up, control after losing a partner |
| `.\tools\net.ps1 240 modes` | 2 | Daily challenge, Boss Rush and training via launch events |
| `.\tools\net.ps1 240 progress` | 2 | Different unlocks and boss-cell counts simulated from one save |
| `.\tools\net.ps1 240 handoff` | 3 | The owner leaves. One guest becomes host and both remaining players continue. |
| `.\tools\crowd.ps1 4` | 4 | Per-player visibility, all-party exit and scaling after a guest leaves |
| `.\tools\join.ps1` | 2 at a time | Mid-run join, one intentional process crash, then gear restoration in a fresh process |

The private lobby test makes a room visible to Steam friends and sends no invites. The separate `-PublicListing` option advertises a public room. Multiplayer scenarios use Steam sockets on loopback and give the test players distinct identities. The handoff test supplies the replacement owner locally. To verify actual Steam matchmaking, invites, relays or owner election, use separate Steam accounts.

For a standalone boss encounter, use `.\tools\bosses.ps1 -Levels Bridge -Subject walk` to let both heroes walk into the arena. Use `-Subject retarget` to make the original target unavailable after entering, then check that the boss selects and hits the other player. The `remote` and `main` controls place a hero near the boss. Teleporting can skip an entrance trigger, leaving AI locked even if the script forces the boss ready. The report in `build\boss-results.txt` distinguishes natural and forced entry and counts hit events on the remote hero.

## Capture and diagnose

The lobby and pause scripts write screenshots under `build` or the directory passed with `-Pictures`. For network screenshots, set `RINGO_SNAPSHOT` to an existing directory. For example, run the following in a fresh PowerShell session.

```powershell
$env:RINGO_SNAPSHOT = (New-Item -ItemType Directory -Force build\team-check).FullName
$env:RINGO_LOSS = '5'
$env:RINGO_LAG = '80'
$env:RINGO_LATE = '1'
.\tools\net.ps1 240 team
```

Loss is a percentage and lag is the simulated delay in milliseconds per send. Late start attaches networking at the title and additionally exercises starting a new run after a wipe. Close the test shell afterwards to discard these settings.

The runner prints the log name for each instance under `coremod\logs`. It checks the full log even though only the tail is printed. Missing completion, unexpected exits, scenario errors and failed assertions fail the command. When changing the UI, inspect the captured images as well. In particular check long labels, no focus behind the heading, no item prompt covering the rescue bar and no stale hero while reconnecting.

If a process exits without an exception in its game log, run the scenario directly with diagnostic capture. This preserves the exit code and combines standard output and error into one file per hidden instance. Some game hosts redirect output internally, so also check the timestamped game logs.

```powershell
.\tools\game-test.ps1 -Scenario gather -Seconds 240 -ConsoleDirectory build\diagnostics -FullOutput
```
