<div align="center">

# Ringo Dead Cells Multiplayer

**Online co-op for up to four players in Dead Cells: clear biomes together, fight bosses together, take the door together.**

An open-source co-op mod written from scratch on top of [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core).

**English** · [简体中文](docs/README.zh-CN.md) · [繁體中文](docs/README.zh-TW.md) · [日本語](docs/README.ja.md) · [Русский](docs/README.ru.md) · [Español](docs/README.es.md)

[![Release](https://img.shields.io/github/v/release/Ringophilia/Ringo-DeadCell-MP?include_prereleases&label=release)](https://github.com/Ringophilia/Ringo-DeadCell-MP/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Game](https://img.shields.io/badge/Dead%20Cells-v35-c0392b)
![Players](https://img.shields.io/badge/players-2--4-27ae60)
![Status](https://img.shields.io/badge/status-early%20preview-orange)

[Features](#features) · [Install](#install) · [How to play](#how-to-play) · [Co-op rules](#co-op-rules) · [Status](#status) · [How it works](#how-it-works) · [Building](#building-from-source) · [Troubleshooting](docs/TROUBLESHOOTING.md)

</div>

> [!WARNING]
> **Early preview.** Local tests run up to four game instances on one PC. **Two separate Steam accounts and a full playthrough are still unverified.** Back up your save first and expect possible crashes, failed connections or desyncs. See [Status](#status).

> [!IMPORTANT]
> **Everyone needs the same build.** The 0.5.0 source uses a new door protocol. Rooms from 0.4.0 are filtered out. To try this branch, [build a ZIP](#building-from-source) and share that same package with your group.

## Features

| | |
|---|---|
| 🎮 **One shared world** | Each player controls their own hero in the same run; mobs, deaths and drops stay in sync |
| 🏠 **Room lobby** | Pick **Multiplayer** in the main menu to browse friends' and public rooms, then create, join or manage one |
| 👑 **Host controls** | See who is in the room, invite friends, remove a player, lock the room, switch between public and friends only |
| 🚪 **Door gathering** | The counter shows who is ready. Cancel while waiting or gather everyone at one exit. |
| 🛟 **Downed and rescue** | Running out of life puts you down first, and the others have 30 seconds to get you up; the camera follows one of them meanwhile |
| 🏷️ **See each other** | Names switch to compact player numbers when teammates overlap. Outfits use the skins unlocked in your game. |
| ⚖️ **Balanced for the team** | Mobs get more life for every extra player, also when someone joins or leaves mid-level; gear on the ground is shared, scrolls, cells and gold are personal |
| 📈 **Progress-safe** | Runs use the lowest progress among the players, existing unlocks in your save are never rewritten, and new ones are saved as usual |
| 🗓️ **Daily challenge and Boss Rush** | The host starts the daily challenge from the lobby, or Boss Rush from its door in the game, and everyone goes along; a run played together sends no score to the leaderboard |
| 🔌 **Join any time, reconnect** | The host can start alone and friends join mid-run; dropped links reconnect; after a crash you return to your level with your gear, and if the host leaves, another player takes the room over |
| 🌐 **13 languages** | The lobby and every message follow the game's language |

## Install

**Every player needs:**

1. Dead Cells for PC on Steam, tested on v35.
2. [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core) (DCCM), tested on 35.14.2.
3. The same `RingoMP-v*.zip` from [Releases](https://github.com/Ringophilia/Ringo-DeadCell-MP/releases) or a local build.
4. Unzip it and put the `RingoMP` folder into `coremod\mods\` inside the game folder:

```text
Dead Cells\
└─ coremod\
   └─ mods\
      └─ RingoMP\
         ├─ RingoMP.dll
         ├─ modinfo.json
         └─ LICENSE
```

5. Back up your save: `Steam\userdata\<your id>\588650\remote`.
6. Start the game with `coremod\core\host\startup\DeadCellsModding.exe`.

> [!TIP]
> To accept invites **while the game is closed**, set this as the game's launch option in Steam (with your own path). This has not been tested yet:
>
> ```text
> "D:\your path\Dead Cells\coremod\core\host\startup\DeadCellsModding.exe" %command%
> ```

Something not working? See [Troubleshooting](docs/TROUBLESHOOTING.md).

## How to play

1. Open **Multiplayer** from the title or pause menu. Use a mouse, keyboard or gamepad as in the game's options. **Co-op guide** explains the main rules in-game.
2. **Host** — choose **Create a room**, then **Invite a friend**. Rooms start as friends only. **Manage room** lets the owner change visibility, lock or unlock the room and remove individual players.
3. **Join** — select an open room. **Browse rooms** appears for longer lists. Friends come first, and **Show friends only** narrows the results. The list refreshes every 10 seconds. Full or locked rooms cannot be selected.
4. **Start** — the host can start alone or wait for everyone to sync. A saved run can be continued. Starting a new run over an existing one requires confirmation. Boss Rush starts from its door in the game.

The roster shows available slots, the host and measured round-trip latency in milliseconds for direct connections. Each guest connects only to the host. **Back** keeps you in the room. To leave, select **Leave the room** and confirm. Picking **Single player** while in a room also asks before disconnecting. Cancelling returns to your previous choice.

## Co-op rules

**Leaving a level**

- Pressing a door makes you wait there. Press again or walk 3 cells away to cancel, so a mistaken press costs nothing.
- The top of the screen shows how many players are at your door. Players who are down count as there. The host waits for every player to acknowledge the same exit before anyone moves.
- Ways out without a door, like falls and hidden passages, take one player first and the others follow automatically.
- Doors into side rooms (challenge rooms, the bank and the like) work the same way: you go in together and come back out together.

**Dying**

- When you go down, a 30-second countdown appears and the camera follows a teammate. Stand next to a downed player and hold interact for 1.5 seconds to get them up with half their life. Releasing or changing targets resets the rescue bar. While the rescue prompt is active, helping the player takes priority over picking up or recycling gear. Release interact before using it again.
- If nobody gets you up within 30 seconds, you come back in the next level.
- The run only ends when everyone is down.

**Resources**

| Resource | Rule |
|---|---|
| Scrolls, cells, gold | One each, everyone picks up their own |
| Weapons, skills and amulets on the ground | Shared. Swapped gear retains its level and affixes. Two identical weapons dropped at the same spot can be picked up separately. |
| Starting armory | Each player picks their own |
| Mob drops | One each |

**Mob strength** (starting values, to be tuned after real play): each player after the first adds the same again. Damage is unchanged.

| Kind | 2 players | 3 players | 4 players |
|---|---|---|---|
| Regular | ×1.5 | ×2.0 | ×2.5 |
| Elite | ×1.7 | ×2.4 | ×3.1 |
| Boss | ×1.8 | ×2.6 | ×3.4 |

**Progress**

- A run uses the lowest progress among the players: the unlocks everyone has, and the fewest boss cells. That is what lets every game build the same levels.
- This only affects what is loaded. Unlocks already in your save are never rewritten, and what you unlock during the run is saved by the game as usual, into each player's own save.

## Status

**Passing automated tests** (two to four games on one machine, some with 5% packet loss and 80 ms lag)

- [x] Heroes, mobs, animations and hits in sync
- [x] Walking into the Bridge arena and switching the boss to an available teammate (standalone two-hero test)
- [x] Door gathering, cancelling, different doors, several levels in a row
- [x] Going down, rescue, coming back after the window, a new run after a wipe
- [x] Two matching weapons in one cell, including active and inactive affixes and repeated drop messages
- [x] The same levels at the lower progress (simulated on one save)
- [x] Reconnecting after a dropped link, going on alone after the others leave
- [x] Joining mid-run, coming back after a crash with your gear and its affixes
- [x] Going into a side room together and back out, in sync on both sides
- [x] Three and four players: everyone sees everyone, one door for all, a player leaving mid-run
- [x] The daily challenge with the same seed for everyone, then following the host into Boss Rush and training
- [x] Three local games switching to a scripted replacement host and continuing through the next door
- [x] Creating, locking and immediately reopening a Steam friends-only room
- [x] Title and pause lobbies, including simulated pointer events, confirmations and a long sample room list
- [x] All menu text in 13 languages fits the game's fonts

**Not verified yet**

- [ ] P2P connections and invites between two real Steam accounts
- [ ] A full run played by people
- [ ] The lobby with a real mouse and gamepad
- [ ] The bank and every kind of side room (tested with the first level's rooms)
- [ ] Writing and reading back a real save in co-op
- [ ] Normal boss fights against the Giant, the Queen, Dooku and the Collector
- [ ] The host taking a room back after a crash, and meeting in the level of a continued save (written, not tested yet)
- [ ] The others' outfits on screen
- [ ] Training from its door, and a daily score kept off the leaderboard (written, not tested yet)
- [ ] Steam electing a replacement host across separate accounts

**Known limits**

- Four players at most.
- No custom mode.

Issues are welcome on [GitHub](https://github.com/Ringophilia/Ringo-DeadCell-MP/issues). Please attach the newest log from `coremod\logs`.

## How it works

Dead Cells makes about 15,600 random calls without a seed, and its levels also depend on what is in the save, so lockstep is out. In this mod **the host owns the world, and each player owns their hero**:

```mermaid
flowchart LR
    subgraph Host["Host"]
        HW["World: mob AI, life, deaths"]
        HH["Own hero"]
        HR["RemoteHero per client<br/>replays its input"]
    end
    subgraph Client["Client"]
        CW["Puppet mobs: display only"]
        CH["Own hero"]
        CR["RemoteHero per other player<br/>shows their hero"]
    end
    HW -- "mob state 15 Hz, animations, deaths, hits" --> CW
    HH -- "input and state 30 Hz" --> CR
    CH -- "input and state 30 Hz" --> HR
```

- **The same levels:** every game builds each level from the same seed, and a signature over its mobs and items proves they match.
- **The second hero:** `RemoteHero` extends the game's own `Beheaded` and is driven by a virtual gamepad, so weapons and skills run the original code.
- **Mob targets:** mob code reads `game.hero` in about 500 places. `HeroFocus` swaps in the nearest player while a mob runs.
- **Joining mid-run:** what a level holds depends on the way there, so a new player walks the host's route level by level, then gets the mobs already dead and the items already moved. A continued save gives its route from the save itself, and the level the host left is trimmed to match.
- **More players:** everyone links to the host, which passes on what each player says about their own hero to the others.
- **Network:** Steam's `ISteamNetworkingSockets`, with Steam's relays when P2P fails. Rooms are Steam lobbies.

| Path | Contents |
|---|---|
| [`mod/RingoMP`](mod/RingoMP) | The mod: heroes, lobby, main menu, translations |
| [`mod/RingoMP/Net`](mod/RingoMP/Net) | Networking: sync, gathering, rescue, items, progress, transport |
| [`mod/RingoMP/Dev`](mod/RingoMP/Dev) | Automated test scenarios |
| [`tools`](tools) | Test scripts and bytecode tools |
| [`crates`](crates) | An early Rust loader prototype, not used by the current version |

## Building from source

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download) and an installed DCCM.

```powershell
$env:DCCM_MDK_ROOT = "D:\your path\Dead Cells\coremod\core\mdk"
dotnet build mod\RingoMP\RingoMP.csproj --source "$env:DCCM_MDK_ROOT\packages"
```

The default build installs the mod into `coremod\mods`. Open [RingoMP.slnx](RingoMP.slnx) to work on the mod and its offline checks together. To build in isolation or produce a distributable ZIP, use the commands below. The checks need only .NET 10. Packaging also needs the MDK and checks the game's bitmap fonts when Python and the game files are available.

```powershell
dotnet build RingoMP.slnx -c Release -p:AutoInstallMod=false --source "$env:DCCM_MDK_ROOT\packages"
dotnet run --project tests\RingoMP.Checks -c Release
tools\package.ps1                    # build\RingoMP-v0.5.0.zip
```

In-game tests need Steam and the mod installed. They start one to four muted instances on a hidden Windows desktop. The test hook disables run saves. The game may still create its normal daily backup. A failed check, early exit or timeout fails the script.

```powershell
$env:DEADCELLS_DIR = "D:\your path\Dead Cells"
tools\net.ps1 240 gather   # door gathering and several levels in a row
tools\net.ps1 240 team     # going down, rescue, shared items
tools\net.ps1 240 link     # reconnect and recover control after losing the host
tools\net.ps1 240 progress # different unlocks on the same save
tools\net.ps1 240 rooms    # going into a side room together and back out
tools\net.ps1 240 modes    # daily challenge, Boss Rush and training
tools\net.ps1 240 handoff  # three local games with a scripted change of host
tools\bosses.ps1 -Levels Bridge -Subject retarget   # boss switches to the standing partner
tools\crowd.ps1 4          # four players: everyone together, one door for all, one leaving
tools\join.ps1             # joining mid-run and coming back after a crash
tools\lobby.ps1            # private room plus local list samples, pictures in build\
tools\pause.ps1            # the lobby from the pause menu, with pictures
python -I tools\fontcheck.py "$env:DEADCELLS_DIR\res.pak" mod\RingoMP\Translations.cs
```

For packet loss and delay tests, set `RINGO_LOSS` (percent) and `RINGO_LAG` (milliseconds per send) before launching a network scenario. `tools\lobby.ps1 -PublicListing` is a separate test that advertises a real public Steam room. The default lobby test sends no invitations. See [test instructions](tests/README.md) for scope, screenshots and results.

**Translations** live in [`Translations.cs`](mod/RingoMP/Translations.cs), one column per game language. `tools\fontcheck.py` checks each one against that language's game font, since a letter the font lacks would simply not show. Corrections from native speakers are very welcome.

## Credits

- [Dead Cells Core Modding](https://github.com/dead-cells-core-modding/core): the modding framework that makes this possible
- [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET): Steam bindings
- [Motion Twin](https://motion-twin.com/) and [Evil Empire](https://evilempire.games/), for such a great game

This project was written from scratch and uses no code from other multiplayer mods.

## Disclaimer

This is an unofficial fan project, not affiliated with Motion Twin, Evil Empire or Playdigious. The repository contains no game code or assets, and you need your own copy of the game. The mod is provided as is; back up your save before use. See [LICENSE](LICENSE).
