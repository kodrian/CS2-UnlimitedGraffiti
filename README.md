# Graffiti by K0di

CS2 graffiti plugin for Linux. 56 designs, saved player selections, spray sound and a configurable 5-round lifetime.

## Install

Requires Metamod, CounterStrikeSharp and [MenuManagerCS2](https://github.com/NickFox007/MenuManagerCS2) with its dependencies.

Download the ZIP from [Releases](https://github.com/kodrian/CS2-UnlimitedGraffiti/releases), extract into `game/csgo/` and restart the server. Keep `plugins/UnlimitedGraffiti/data/players/` when updating.

## Commands

- `!graffiti` or `/graffiti` — choose a graffiti, even while dead.
- W/S to move, E to select, R to close.
- `!spray` or `/spray` — spray while alive.

For T, run once in your console:

```text
bind "t" "css_spray"
```

Config: `addons/counterstrikesharp/configs/plugins/UnlimitedGraffiti/UnlimitedGraffiti.json`

In MenuManager, set `MoveWhileOpenMenu` to `false` to block movement while browsing.

## Build

Use .NET 8 or newer. Put `MenuManagerApi.dll` in `lib/`, then run:

```sh
dotnet build -c Release
```

Built successfully; live-server testing is still needed after CS2 updates.

## Credits

Spray code adapted from [Ian Lucas](https://github.com/ianlucas/cs2-css-inventory-simulator), under MIT (see THIRD-PARTY-LICENSE.txt). Graffiti data from [ByMykel](https://github.com/ByMykel/CSGO-API).
