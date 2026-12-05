# Atlas-Kartenformat (map.json)

Seit 2026-10-17 kann eine Atlas-Karte eine Datei sein statt C#-Code. Atlas laedt sie zur Laufzeit
(`src/AtlasMapFile.cs`) und baut sie genauso wie Museum, Wald und Park (Relocate-in-Place auf der Skeld).

## Wo Atlas Karten findet

- **Ordner:** `BepInEx/plugins/AtlasMaps/<name>/map.json`, alle Dateien des Kartenpakets direkt daneben
  (keine Unterordner). Gut zum Entwickeln: Datei aendern, Spiel neu starten, fertig.
- **Eingebettet in Atlas:** Ressource `UnknownsAtlas.Maps.<key>.map.json`, das Paket als
  `UnknownsAtlas.Maps.<key>.<datei>`.

Beide erscheinen im Kartenwaehler (Freeplay und Lobby). Der Handshake vergleicht einen SHA-256 ueber
`map.json` und alle Paketdateien; der Host startet erst, wenn alle Spieler dieselbe Fassung haben.

## Kartenpaket (Dateinamen wie bei den eingebauten Karten)

| Datei | Inhalt |
|---|---|
| `<prefix>_floor_<i>.jpg` / `.png` / `.atx` | Bodenkacheln (`floorTiles[].index`); PNG mit Alpha, wenn darunter etwas liegt (`scroll`) |
| `<prefix>_props_<k>.png` / `.atx` | Objekt-Atlanten (`props[].atlas`) |
| `<prefix>_consoles_<k>.png` / `.atx` | Konsolen-Atlanten (`consoleSprites[].atlas`) |
| `<prefix>_minimap.png` | Minimap (oder `minimapFile`) |
| `button_<key>.png` | Freeplay-Logo 1000 x 250 (optional) |
| `icon_<key>.png` | Lobby-Symbol 256 x 256 (optional) |
| `task_*.png` | eigene Minispiel-Grafik, ueber `taskArt` zugeordnet |

`.atx` (vorkomprimiert, `tools/pack_textures.py`) laedt deutlich schneller als `.jpg`/`.png`.

## Felder

Alle Felder von `AtlasMapDef`, Namen in camelCase. Vektoren als `[x, y]` in Metern, Polygone als Liste
von Vektoren, Aufzaehlungen (`SystemTypes`, `TaskTypes`) als Namen.

| Feld | Bedeutung |
|---|---|
| `format` | Formatversion (1) |
| `key`, `displayName`, `resourcePrefix` | Schluessel, Anzeigename, Praefix der Paketdateien |
| `world` | Name einer eingebauten Welt-Mechanik (`AtlasMapFile.Worlds`), optional |
| `minX`..`maxY` | Kartengrenzen |
| `walls`, `shadowWalls`, `opaque`, `glass`, `hallways` | Kollision, Sichtschatten, Glas, Flure |
| `opaqueCastsShadow` | je `opaque`-Polygon: wirft Schatten |
| `rooms[]` | `key`, `name`, `room` (SystemTypes), `area` (Polygon) |
| `floorPixelsPerMeter`, `floorTiles[]` | `index`, `x`, `y`, `w`, `h` |
| `propPixelsPerMeter`, `props[]` | `kind`, `atlas`, `x`, `y`, `w`, `h`, `worldX`, `worldY`, `baseY`, `footX0`, `footX1` |
| `consoleSprites[]` | `key`, `atlas`, `x`, `y`, `w`, `h`, `pivotX`, `pivotY` |
| `noFadeKinds` | Objektarten, die nie ausblenden |
| `consoles` | Konsolen-Schluessel (Skeld-Konsole) -> Lage |
| `foreignTasks[]` | `type`, `ship` (Index in ShipPrefabs, 4 = Airship), `console`, `room` |
| `emergencyButton`, `surveillanceConsole`, `adminTable`, `freeplayLaptop`, `spawn`, `spawnRadius` | Systemkonsolen |
| `dummyRadius` | Halbachsen `[x, y]` der Ellipse, auf der die Freeplay-Dummies um den Spawn stehen (Standard `[3.6, 3.6]`) |
| `stairs[]` | Treppen zwischen Ebenen (`AtlasStairs`): `a`, `b` (Absaetze), `labelA`, `labelB` (Knopftext dort). Der Use-Knopf an `a` bringt einen nach `b` und umgekehrt, mit kurzer Blende |
| `runaway` | Sabotage "Runaway Train" (`AtlasRunaway`, ersetzt den Reaktor-Knopf): `seconds`, `button`, `brake`, `handbrake` |
| `smoke` | Sabotage "Smoke in the Cars" (`AtlasSmoke`, ersetzt den O2-Knopf): `seconds`, `button`, `source`, `hatches[]` |
| `scroll[]` | Bewegte Hintergrund-Ebenen der Welt-Mechanik `train`: `file`, `ppm`, `y0`, `y1`, `width_m`, `parallax` |
| `ticket` | Sabotage "Conductor's Round" (`AtlasTicket`): `seconds`, `button` (Kartenknopf), `stations` (Lochzangen). Fehlt das Feld, hat die Karte die Sabotage nicht |
| `levels[]` | Nur fuer 3D-Werkzeuge, Atlas liest es nicht: `name`, `z` (Bodenhoehe in m), `offset` `[dx, dy]` (so weit liegt die Flaeche im 3D vom Kartenbild entfernt), `areas` (Polygone), optional `ramp` `{axis, from, to, z0, z1}` fuer Stufen/Rampen |
| `vents` (Nr -> Lage), `ventNetworks`, `ventBridges` | Vents |
| `verticalDoors[]`, `horizontalDoors[]` | `label`, `x`, `y`, `length`, `group` (SystemTypes), `seeThrough` |
| `cameras`, `cameraViews` (Nr -> Blickpunkt) | Kameras |
| `mapButtons` (SystemTypes -> Lage), `mapLabels[]` | Minimap |
| `cameraColor` | `[r, g, b]` 0..1 |
| `minLight`, `maxLight` | Sichtweite |
| `treeSpots[]`, `viewSpots` | Sturmholz (Wald), Autotest-Fotos |
| `taskNames`, `customTasks`, `taskArt`, `taskText` | Aufgaben-Namen, Minispiel-Bausteine, Grafik, Texte |
| `taskFx` | sichtbare Tasks: TaskType -> Effekt in der Welt, siehe unten |

## Sichtbare Tasks (taskFx)

Die drei Tasks, die im Original ein Beweis sind (`PrimeShields`, `ClearAsteroids`, `EmptyGarbage`), zeigen an ihrer
Konsole einen kleinen Effekt, den alle sehen (`AtlasWorldFx`, ausgeloest ueber `PlayerControl.PlayAnimation`). Die
Karte legt je TaskType fest, was erscheint. Gibt es mehrere Konsolen des Tasks, gilt die naechste beim Spieler.

```json
"taskFx": {
  "PrimeShields":   { "kind": "lamps", "art": "task_fx_flame.png", "count": 3, "scale": 0.35, "time": 6, "spread": 0.45, "dy": 1.0 },
  "ClearAsteroids": { "kind": "burst", "art": "task_fx_snow.png", "count": 5, "scale": 0.6, "time": 1.0, "spread": 1.3, "dy": 0.6 },
  "EmptyGarbage":   { "kind": "puff",  "art": "task_fx_dust.png", "count": 2, "scale": 0.8, "time": 1.4, "color": "#D8D2C4" }
}
```

| Schluessel | Standard | Bedeutung |
|---|---|---|
| `kind` | `flash` | `flash` (blitzt kurz auf), `puff` (steigt auf und verblasst), `burst` (fliegt als Faecher nach oben und aussen weg), `lamps` (Reihe, bleibt eine Weile an) |
| `art` | Pflicht | Bilddatei aus dem Kartenpaket oder den Atlas-Ressourcen; `burst`-Bilder schauen nach rechts (nach links wird gespiegelt) |
| `count` | 1 | Anzahl der Bilder (1..32) |
| `scale` | 1 | Groesse, 100 px des Bildes = 1 Meter bei `scale` 1 |
| `time` | 1.2 | Dauer in Sekunden |
| `spread` | 1 | Abstand der Bilder (`lamps`) oder Streuung in Metern |
| `dx`, `dy` | 0, 0.8 | Versatz zur Konsole in Metern |
| `color` | weiss | Farbton als `#RRGGBB`, fuer helle Bilder zum Einfaerben |

Fuer alle Karten liegen bereit: `task_fx_flame.png`, `task_fx_signal.png`, `task_fx_dust.png`, `task_fx_snow.png`,
`task_fx_leaf.png`, `task_fx_paper.png`, `task_fx_rubble.png` (`tools/gen_task_fx.py`). Ein ungueltiger Eintrag wird
einmal im Log gemeldet und uebersprungen. Ohne `taskFx` hat die Karte keinen Effekt (Museum, Wald und Park bringen
ihre eigenen mit).

## Mehrere Ebenen

Eine Karte von oben kann zwei Ebenen nicht uebereinander zeigen. Jede Ebene ist deshalb ein eigener Grundriss
auf der Karte (Polaris Express: Oberdecks suedlich der Wagen). Verbunden sind sie nur ueber `stairs`; ein Weg
durch die Flaeche zwischen zwei Ebenen waere im 3D-Nachbau ein Gang ins Nichts. `levels` sagt dem 3D-Nachbau,
auf welcher Hoehe und an welcher Stelle jede Flaeche wirklich liegt, damit er die Ebenen wieder stapeln kann.

## Pruefen

`Diagnostics.MapFileTest = true` (Atlas-Config) exportiert Museum, Wald und Park nach
`<Spiel>/AtlasShots/maps/<key>.map.json`, prueft den Rundlauf (schreiben, lesen, schreiben = gleich)
und meldet das Museum zusaetzlich aus seiner Datei als `museum_file` an. Erster Test 2026-10-17: alle drei
Rundlaeufe identisch, `museum_file` im Freeplay gebaut wie das Museum.
