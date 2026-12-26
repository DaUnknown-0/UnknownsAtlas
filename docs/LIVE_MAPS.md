# Live map corrections

Since Atlas 1.2.1 a map can be corrected without a new DLL. The corrections live in the asset repository of the
plugin that owns the map, on the branch `main`:

```
live/<map key>.json          the corrections
live/files/<map key>/<file>  optional images (png/jpg) that replace or extend files of the map package
```

Atlas' own maps (`museum`, `wald`, `park`, `amberhive`, `train`) read from `DaUnknown-0/UnknownsAtlas-Assets`. Maps of
other plugins read from the repository the plugin names with `AtlasMaps.SetLiveSource(key, "DaUnknown-0/<repo>")`.

## How it reaches the players

1. The host looks up the newest commit of the branch (Git reference list of GitHub, the API only as a fallback) when the lobby opens, when a map is chosen and every 90 s while
   the lobby is open. Nothing changes during the start countdown or a round.
2. The host downloads `live/<key>.json` of exactly that commit and sends commit and SHA-256 in the Atlas hello.
3. Guests check that the commit really belongs to the official branch (GitHub also serves commits of foreign copies under
   the address of the original repository), download it and report their SHA-256 back. A guest who finds the same file on
   `main` needs no further request; otherwise the tip, the last 20 commits and finally the API decide. A commit that is
   not on the branch is refused, and the start button names the player.
4. Before the start the handshake compares: the host's start button stays blocked ("still loading the map
   corrections") until everybody has the host's state. During the round everybody plays the same map.

A push therefore reaches every lobby within about 90 seconds, at the latest with the next lobby. No game restart and no
mod update are needed. Without a connection the host keeps the state he has. If he has none yet, he uses the last good
state from `BepInEx/cache/UnknownsAtlas/live/<key>/`, and without that the built-in map. He gets a note in the lobby in
both cases, and everybody else plays the same as he does.

## Format (format 1)

All sections are optional. Keys are those of `map.json` (see `MAP_FORMAT.md`).

```json
{
  "format": 1,
  "note": "what and why (free text, ignored)",
  "set":    { "spawn": [1.5, -3.0], "spawnRadius": 1.2 },
  "add":    { "walls": [ [[x, y], [x, y], [x, y]] ], "vents": { "12": [3.0, 4.5] } },
  "remove": { "glass": [ [[-8.54, 7.5], [-9.6, 7.5], [-9.6, 7.85], [-8.54, 7.85]] ], "consoles": ["Room/Name/1"] },
  "files":  { "museum_props_9.png": "<sha256 of the file>" }
}
```

- `set` replaces a field completely.
- `add` appends to lists, or adds/overwrites entries of objects (consoles, vents, camera views ...).
- `remove` removes list entries that are equal to the given ones (numbers compared to 0.01), or object entries by name.
- `files` lists images from `live/files/<key>/`; each must match its SHA-256, at most 32 files of 8 MB each. The name is
  the file name inside the map package, for example `<prefix>_props_<k>.png`, `<prefix>_floor_<i>.png` or
  `<prefix>_consoles_<k>.png`. A new props atlas index needs its sprites in `props` as well.
- Grouped keys: `ticket`, `runaway` and `smoke` replace their whole group; `opaque` also takes `opaqueCastsShadow`.
- `key`, `world` and `resourcePrefix` cannot be changed. World mechanics are code and stay as they are.
- On Museum, Forest and Carnival the signature tasks set some consoles after the build; corrections of those consoles
  may be overwritten there.

## Getting the current data

Set `[LiveMaps] ExportFolder` in `com.daunknown0.atlas.cfg` to a folder. Every map build then writes
`<key>.base.json`: the map as built, before corrections. Take coordinates and list entries for `remove` from there.

## Testing before the push

- Freeplay: set `[LiveMaps] LocalFolder` to a folder that contains `live/<key>.json` (and `live/files/<key>/`). The
  corrections are read at every map build, no repository involved.
- Online: push to a separate branch and set `[LiveMaps] Branch` to it on the host AND on every guest. Since the check of
  the origin a guest only accepts commits of `main` and of the branch in his own config.

The log shows each step with the prefix `[Atlas/Live]`: `corrections <hash> loaded (commit ...)`,
`corrections <hash> applied (n field(s), m file(s))`, or why they could not be applied (the map then stays as built).
