"""Untertitel der Atlas-Vorspanne nach src/AtlasCinematicTexts.g.cs schreiben.

  python tools/gen_cine_texts.py [Ordner der .cine, Standard ../UnknownsAtlas-Assets/files]

Wer den Film noch nicht geladen hat, sieht statt einer schwarzen Flaeche Kartenbild, Namen und diese Untertitel
(AtlasCinematic). Nach jedem neuen Film laufen lassen.
"""
import json
import os
import struct
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
QUELLE = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HIER, "..", "..", "UnknownsAtlas-Assets", "files")
ZIEL = os.path.join(HIER, "..", "src", "AtlasCinematicTexts.g.cs")


def meta(pfad):
    with open(pfad, "rb") as f:
        assert f.read(4) == b"HWP1", pfad
        for _ in range(struct.unpack("<I", f.read(4))[0]):
            name = f.read(struct.unpack("<H", f.read(2))[0]).decode("utf-8")
            off, laenge = struct.unpack("<QI", f.read(12))
            if name == "meta.json":
                f.seek(off)
                return json.loads(f.read(laenge))
    raise SystemExit("keine meta.json in " + pfad)


def cs(text):
    return '"' + (text or "").replace("\\", "\\\\").replace('"', '\\"').replace("\n", "\\n") + '"'


zeilen = ["// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0",
          "// Licensed under GPL-3.0-or-later. See LICENSE for details.",
          "// Erzeugt von tools/gen_cine_texts.py aus den Vorspann-Paketen, nicht von Hand aendern.",
          "", "using System.Collections.Generic;", "", "namespace UnknownsAtlas;", "",
          "internal static class AtlasCinematicTexts", "{",
          "    internal static readonly Dictionary<string, (string Speaker, string SpeakerDe, string En, string De, float SEn, float EEn, float SDe, float EDe)[]> Lines = new()",
          "    {"]
for karte in ("train", "amberhive"):
    zeilen += [f'        ["{karte}"] = new[]', "        {"]
    for s in meta(os.path.join(QUELLE, karte + "_intro.cine"))["subs"]:
        zeiten = ", ".join(f"{s[k]:g}f" for k in ("s_en", "e_en", "s_de", "e_de"))
        zeilen.append(f"            ({cs(s['speaker'])}, {cs(s['speaker_de'])}, {cs(s['en'])}, {cs(s['de'])}, {zeiten}),")
    zeilen.append("        },")
zeilen += ["    };", "}", ""]
with open(ZIEL, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(zeilen))
print("geschrieben:", os.path.normpath(ZIEL))
