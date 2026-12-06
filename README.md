# CS2 Unlimited Graffiti — by K0di

Linux CounterStrikeSharp plugin with 56 graffiti choices, team logos, saved per-player selections, spray sound, and the same MenuManagerCS2 ButtonMenu provider used by SimpleAdmin.

## Requirements

- Linux CS2 community server with Metamod and CounterStrikeSharp (.NET 8-compatible plugin; compiled against API 1.0.291).
- [MenuManagerCS2](https://github.com/NickFox007/MenuManagerCS2), including its shared MenuManagerApi and required PlayerSettingsCS2 / AnyBaseLibCS2 dependencies.
- A CounterStrikeSharp version compatible with your current CS2 server build.

## Installation

1. Download the ZIP from [Releases](https://github.com/kodrian/CS2-UnlimitedGraffiti/releases).
2. Extract its `addons` directory into `game/csgo/`.
3. Restart the server.

When upgrading, preserve `addons/counterstrikesharp/plugins/UnlimitedGraffiti/data/players/` and back up your configuration before replacing files.

## Usage

- `!graffiti` or `/graffiti`: open **Graffiti by K0di**, including while dead.
- W/S: navigate; E: select; R: close, using MenuManager's default controls.
- Each menu entry shows its position, such as `[2/56]`.
- `!spray`, `/spray`, or `css_spray`: apply your selection while alive and close to a suitable surface.
- Bind T once in your own console:

```text
bind "t" "css_spray"
```

This replaces T's original graffiti-menu binding. The server does not automatically change player keybinds. MenuManager controls the menu appearance and input; keep `MoveWhileOpenMenu` set to `false` to prevent movement while browsing.

Selections are saved by SteamID, with confirmation visible only to the selecting player. These are server-side graffiti, not Steam inventory items.

## Configuration

`addons/counterstrikesharp/configs/plugins/UnlimitedGraffiti/UnlimitedGraffiti.json`

| Setting | Default | Purpose |
| --- | --- | --- |
| Enabled | true | Enable the plugin |
| GraffitiId / TintId | 1653 / 0 | Default graffiti |
| CooldownSeconds | 3 | Delay between sprays |
| MaxActiveSprays | 128 | Active spray limit; new sprays are rejected when full |
| GraffitiLifetimeRounds | 5 | Placement round plus four following rounds |
| Graffiti | 56 entries | Names, graffiti IDs, and tint IDs available in the menu |

Map changes and plugin unloading clear tracked sprays. If a saved model is removed from the catalog, the default is used until the player selects another model. The spray sound is `SprayCan.Paint`, emitted as a world sound.

## Build

1. Install the .NET 8 SDK or newer.
2. Copy the `MenuManagerApi.dll` from your MenuManagerCS2 installation into `lib/MenuManagerApi.dll`. It is a build reference, not bundled here.
3. Run:

```sh
dotnet build UnlimitedGraffiti.csproj -c Release
```

Install the resulting DLL and deps.json in `plugins/UnlimitedGraffiti/`, and copy `gamedata/unlimited-graffiti.json` into CounterStrikeSharp's `gamedata/` directory.

## Compatibility and validation

The release compiles successfully. Persistence was checked for reloads, isolated SteamIDs, changed selections, and corrupt-file handling. End-to-end testing against a live CS2 server is still required, especially after game updates. Native signatures and trace layouts can change; a successful build alone does not establish compatibility with every CS2 update.

## Credits

- K0di / kodrian: plugin project.
- [Ian Lucas's Inventory Simulator](https://github.com/ianlucas/cs2-css-inventory-simulator): adapted spray trace and decal implementation, MIT; see THIRD-PARTY-LICENSE.txt.
- [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp) and [MenuManagerCS2](https://github.com/NickFox007/MenuManagerCS2).
- Graffiti IDs and tint data: [ByMykel CSGO-API](https://github.com/ByMykel/CSGO-API).
