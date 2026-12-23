// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasSfx - Aufnahmen statt Synth-Klang (seit 1.2.1.5): sfx_<name>.ogg aus dem Asset-Repo, nur echte CC0-Aufnahmen
// (Quellen in SOUNDS.md des Asset-Repos). Fehlt eine Datei noch, gibt Clip() null zurueck und der Aufrufer erzeugt wie
// bisher seinen Synth-Klang.
//
// Entschluesselt wird im Hintergrund (Warm); nur das Anlegen des AudioClip laeuft im Hauptthread. Wer Clip() ohne
// Vorlauf ruft, entschluesselt sofort: bei kurzen Klaengen sind das wenige Millisekunden.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace UnknownsAtlas;

internal static class AtlasSfx
{
    private sealed class Pcm { public float[] Data; public int Channels, Rate; }

    private static readonly Dictionary<string, AudioClip> Clips = new();
    private static readonly ConcurrentDictionary<string, Task<Pcm>> Work = new();

    private static string Res(string name) => "UnknownsAtlas.Resources.sfx_" + name + ".ogg";

    /// <summary>Entschluesseln anstossen. true = Clip() antwortet sofort (fertig, oder es gibt keine Aufnahme).</summary>
    internal static bool Warm(string name)
    {
        if (string.IsNullOrEmpty(name) || (Clips.TryGetValue(name, out var c) && c != null)) return true;
        if (Work.TryGetValue(name, out var t)) return t.IsCompleted;
        if (!AtlasAssetStore.Exists(null, Res(name))) return true;
        Work[name] = Task.Run(() => Decode(name));
        return false;
    }

    /// <summary>Die Aufnahme als Clip (einmal angelegt), oder null.</summary>
    internal static AudioClip Clip(string name)
    {
        if (Clips.TryGetValue(name, out var c) && c != null) return c;
        var pcm = Take(name);
        return pcm == null ? null : Clips[name] = Create("atlas_" + name, pcm, 1f);
    }

    /// <summary>Dieselbe Aufnahme in mehreren Tonhoehen (Spieluhr), je Tonhoehe ein eigener Clip.</summary>
    internal static AudioClip[] Pitched(string name, float[] factors)
    {
        var pcm = Take(name);
        if (pcm == null) return null;
        var o = new AudioClip[factors.Length];
        for (int i = 0; i < o.Length; i++) o[i] = Create($"atlas_{name}_{i}", pcm, factors[i]);
        return o;
    }

    private static AudioClip Create(string name, Pcm p, float pitch)
    {
        var c = AudioClip.Create(name, p.Data.Length / p.Channels, p.Channels, Mathf.RoundToInt(p.Rate * pitch), false);
        c.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        ClipFill.SetData(c, p.Data, p.Channels);
        return c;
    }

    private static Pcm Take(string name)
    {
        try
        {
            if (Work.TryRemove(name, out var t)) return t.GetAwaiter().GetResult();
            return AtlasAssetStore.Exists(null, Res(name)) ? Decode(name) : null;
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogWarning($"[Atlas/Sfx] {name}: {e.Message}");
            return null;
        }
    }

    private static Pcm Decode(string name)
    {
        using var stream = AtlasAssetStore.Open(null, Res(name));
        if (stream == null) return null;
        using var v = new NVorbis.VorbisReader(stream, false);
        var data = new float[checked((int)v.TotalSamples * v.Channels)];
        int at = 0;
        while (at < data.Length)
        {
            int n = v.ReadSamples(data, at, data.Length - at);
            if (n <= 0) break;
            at += n;
        }
        return at == 0 ? null : new Pcm { Data = data, Channels = v.Channels, Rate = v.SampleRate };
    }
}
