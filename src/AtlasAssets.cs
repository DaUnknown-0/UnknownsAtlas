// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasAssets - laedt die eingebetteten Kartenbilder. Nur eigene Assets werden
// gebuendelt (Projektvorgabe); AU-Prefabs holt der Builder zur Laufzeit.
//
// Ladeschema uebernommen aus UnknownsCollection/UCAssets.cs LoadTexture, inklusive der
// dort im Audit 2026-08-23 (L-19) gelernten Lektion: Stream.Read darf legitim weniger
// Bytes liefern als angefordert. Ein einzelner Read gibt dann ein abgeschnittenes Array
// an ImageConversion.LoadImage weiter, das entweder fehlschlaegt oder ein korruptes Bild
// dekodiert. Deshalb die Leseschleife.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

namespace UnknownsAtlas;

internal static class AtlasAssets
{
    // ------------------------------------------------------------ Relocate-Karten

    private static Sprite _consoleMarker;

    /// <summary>
    /// Speicher: der Prozess ist 32-Bit, und allein das Hut-Pack belegt ~600 MB. Boden und
    /// Objektatlanten werden deshalb nach dem Laden DXT-komprimiert und nicht lesbar gemacht.
    /// Museumstexturen laden MIT Mipmaps und trilinear (User 22.09.: feine Linien flimmerten beim
    /// Laufen), Kosten +33 % Speicher.
    /// Schnelle Kompression (false): die hochwertige brauchte im Hauptthread je Textur ein Mehrfaches und
    /// trug den groessten Teil der 12 s Rundenstart-Pause vom 09.10. (siehe AtlasPreload).
    /// </summary>
    private static void Shrink(Texture2D tex)
    {
        try { tex.Compress(false); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas] texture compress failed: {e.Message}"); }
        tex.Apply(false, true);
    }

    // Relocate-Karten (derzeit das Museum): Ressourcen "<praefix>_floor_{i}.jpg", "<praefix>_props_{k}.png",
    // "<praefix>_consoles_{k}.png", "<praefix>_minimap.png". Cache-Schluessel enthaelt den Praefix.
    private static readonly Dictionary<string, Texture2D> MapTextures = new();
    private static readonly Dictionary<string, Sprite> MapSprites = new();

    /// <summary>
    /// Gibt die Kartenpakete (Boden, Objekte, Konsolen, Minimap) aller ANDEREN Karten frei. Sie
    /// tragen HideAndDontSave und werden nie entladen: Museum, Wald und Park nacheinander in einer
    /// Sitzung hielten zusammen rund 235 MB im 32-Bit-Prozess. Aufgerufen beim Aufbau einer Karte;
    /// der Builder schneidet seine Sprites bei jedem Aufbau neu und haelt keine aus einer frueheren
    /// Runde, eine wieder gewaehlte Karte laedt ihr Paket einfach erneut.
    /// </summary>
    private static string _lastKey;

    public static void ReleaseOtherMaps(AtlasMapDef keep)
    {
        try
        {
            // A map pack is "<prefix>_floor_*", "_props_*", "_consoles_*" or "_minimap" (see above);
            // task art and buttons have other names and stay. Maps of other plugins carry their own
            // namespace ("<Plugin>.Resources.<prefix>_floor_0.jpg"), hence the open namespace part. Map files
            // have yet other ones ("UnknownsAtlas.Maps.train.train_floor_0.png", "AtlasMaps.<folder>.<file>"):
            // the old "\.Resources\." pattern missed them and the train's ~67 MB stayed (audit 21.10.), so
            // the pack name is matched as the last dotted segment in ANY namespace.
            // keep == null: back to a vanilla map, every pack goes (AtlasPreload, audit 21.10.)
            string keepPrefix = keep != null ? Res(keep, $"{keep.ResourcePrefix}_") : "|none|";   // no resource name starts like this
            var pack = new System.Text.RegularExpressions.Regex(
                @"(^|\.)[A-Za-z0-9]+_(floor_|props_|consoles_|minimap)");   // sprite keys carry "@ppu..." behind
            // Minispiel- und Weltgrafik (task_*) haengt an der Karte (AtlasMapDef.TaskArt) und lag nach einem
            // Kartenwechsel weiter unkomprimiert im Speicher (Review 09.10.). Beim Wechsel wird sie mit
            // freigegeben und bei Bedarf neu geladen; beim Bau derselben Karte bleibt sie. Kein lebendes Objekt
            // haelt sie hier noch: die alte Runde ist zerstoert, AtlasUse prueft seine Symbole auf null.
            bool switching = _lastKey != null && _lastKey != keep?.Key;
            _lastKey = keep?.Key;
            // everything of ANOTHER map file goes as well (its scroll layers, extra pictures)
            string keepNs = keep != null ? Res(keep, "") : "|none|";   // no resource name starts like this
            bool OtherMapFile(string key) =>
                (key.StartsWith("UnknownsAtlas.Maps.", StringComparison.Ordinal) || key.StartsWith("AtlasMaps.", StringComparison.Ordinal))
                && !key.StartsWith(keepNs, StringComparison.Ordinal);
            bool Other(string key) =>
                (!key.StartsWith(keepPrefix, StringComparison.Ordinal) && pack.IsMatch(key)) ||
                OtherMapFile(key) ||
                (switching && (key.StartsWith("task_", StringComparison.Ordinal) || key.Contains(".task_")));
            int freed = 0;
            foreach (var key in new List<string>(Pending.Keys))
                if (Other(key)) Pending.Remove(key);              // laufende Tasks enden von selbst, das Ergebnis verfaellt
            foreach (var key in new List<string>(MapSprites.Keys))
                if (Other(key)) { var s = MapSprites[key]; if (s != null) UnityEngine.Object.Destroy(s); MapSprites.Remove(key); }
            foreach (var key in new List<string>(MapTextures.Keys))
                if (Other(key)) { var t = MapTextures[key]; if (t != null) { Masks.Remove(t); UnityEngine.Object.Destroy(t); freed++; } MapTextures.Remove(key); }
            if (freed > 0) AtlasPlugin.Logger.LogInfo($"[Atlas] released {freed} texture(s) of other maps.");
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas] releasing other maps failed: {e.Message}"); }
    }

    /// <summary>Voller Ressourcenname einer Datei des Kartenpakets (Atlas oder ein anderes Plugin).</summary>
    internal static string ResName(AtlasMapDef m, string file) => Res(m, file);

    /// <summary>Gecachte Kartentextur verwerfen (ein Bild der Kartenkorrekturen hat sich geaendert).</summary>
    internal static void ForgetTexture(string res)
    {
        // mit den Sprites darauf (Bodenkachel unter demselben Namen, Minikarte als "<res>@<Massstab>"): ein Sprite ohne
        // seine Textur bliebe sonst im Speicher und die Kachel leer
        string scaled = res + "@";
        foreach (var key in new List<string>(MapTextures.Keys))
        {
            if (key != res && !key.StartsWith(scaled, StringComparison.Ordinal)) continue;
            if (MapSprites.Remove(key, out var s) && s != null) UnityEngine.Object.Destroy(s);
            var t = MapTextures[key];
            MapTextures.Remove(key);
            if (t != null) { Masks.Remove(t); UnityEngine.Object.Destroy(t); }
        }
    }

    private static string Res(AtlasMapDef m, string file) =>
        $"{(string.IsNullOrEmpty(m.ResourceNamespace) ? "UnknownsAtlas.Resources" : m.ResourceNamespace)}.{file}";

    // ------------------------------------------------------------ Vorkomprimierte Pakete (.atx)

    /// <summary>Im Hintergrund entpackte .atx, die auf das Hochladen im Hauptthread warten (Schluessel = Ressource).</summary>
    private static readonly Dictionary<string, Task<PackedTexture>> Pending = new();
    private static readonly HashSet<string> NotYetLogged = new();

    /// <summary>Zeitmessung fuer die Rundenstart-Diagnose: Hauptthread-Zeit fuer Kartentexturen seit ResetTiming.</summary>
    internal static int TexturesLoaded, TexturesPacked;
    internal static double TextureMs;

    internal static void ResetTiming() { TexturesLoaded = 0; TexturesPacked = 0; TextureMs = 0; }

    internal static bool IsLoaded(string res) => MapTextures.TryGetValue(res, out var t) && t != null;

    /// <summary>
    /// Startet das Entpacken einer .atx im Hintergrund (nur reine .NET-Arbeit, kein Unity-Aufruf). false, wenn die
    /// Karte fuer diese Textur kein Paket mitbringt (dann laedt MapTexture wie frueher PNG/JPG).
    /// </summary>
    internal static bool BeginPrepare(string res, Assembly asm)
    {
        asm ??= Assembly.GetExecutingAssembly();
        if (IsLoaded(res) || Pending.ContainsKey(res)) return true;
        if (!AtlasTexturePack.Has(asm, res)) return false;
        Pending[res] = Task.Run(() => AtlasTexturePack.Read(asm, res));
        return true;
    }

    /// <summary>true, wenn die Textur ohne Warten fertig werden kann (geladen, entpackt oder ohne Paket).</summary>
    internal static bool IsReady(string res) =>
        IsLoaded(res) || !Pending.TryGetValue(res, out var task) || task.IsCompleted;

    /// <summary>Bodenkachel i: PNG (mit Alpha, z. B. Zugkarte mit bewegtem Hintergrund darunter) vor JPG.</summary>
    internal static string FloorRes(AtlasMapDef m, int i)
    {
        string png = Res(m, $"{m.ResourcePrefix}_floor_{i}.png");
        return MapResExists(m, png) ? png : Res(m, $"{m.ResourcePrefix}_floor_{i}.jpg");
    }

    private static bool MapResExists(AtlasMapDef m, string res)
    {
        try
        {
            if (AtlasLive.TryImage(res, out _)) return true;
            var asm = m.ResourceAssembly ?? Assembly.GetExecutingAssembly();
            if (asm.GetManifestResourceInfo(res) != null) return true;
            if (AtlasAssetStore.Exists(asm, res) || AtlasTexturePack.Has(asm, res)) return true;
            // ausgelagert, aber noch nicht geladen: die Datei gibt es (der Aufrufer bekommt bis dahin null)
            if (AtlasAssetStore.Owns(asm, res, out _) || AtlasAssetStore.Owns(asm, AtlasTexturePack.PackedName(res), out _)) return true;
        }
        catch { }
        return false;
    }

    /// <summary>Gibt es die Datei im Kartenpaket (Welt-Grafik wie train_scroll_0.png)?</summary>
    public static bool MapFileExists(AtlasMapDef m, string file) => m != null && !string.IsNullOrEmpty(file) && MapResExists(m, Res(m, file));

    /// <summary>Beliebige Textur des Kartenpakets (gecacht, mit dem Paket freigegeben).</summary>
    public static Texture2D MapFileTexture(AtlasMapDef m, string file) => m == null ? null : MapTexture(Res(m, file), m.ResourceAssembly);

    /// <summary>Gibt es eine Minispiel-Grafik (Kartenpaket oder Atlas)?</summary>
    public static bool TaskArtExists(string file)
    {
        var (res, asm) = TaskRes(file);
        try { return (asm ?? Assembly.GetExecutingAssembly()).GetManifestResourceInfo(res) != null || AtlasAssetStore.Exists(asm, res); }
        catch { return false; }
    }
    internal static string PropsRes(AtlasMapDef m, int k) => Res(m, $"{m.ResourcePrefix}_props_{k}.png");
    internal static string ConsolesRes(AtlasMapDef m, int k) => Res(m, $"{m.ResourcePrefix}_consoles_{k}.png");

    private static Texture2D MapTexture(string res, Assembly asm)
    {
        if (MapTextures.TryGetValue(res, out var cached) && cached != null) return cached;
        asm ??= Assembly.GetExecutingAssembly();
        // Bild aus den Kartenkorrekturen (AtlasLive) vor dem Kartenpaket
        if (AtlasLive.TryImage(res, out var live))
        {
            var lt = new Texture2D(2, 2, TextureFormat.ARGB32, true);
            if (ImageConversion.LoadImage(lt, live, false))
            {
                lt.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
                if (res.Contains("_consoles_")) Masks[lt] = AlphaMask.FromPixels(lt);
                Shrink(lt);
                lt.wrapMode = TextureWrapMode.Clamp;
                lt.filterMode = FilterMode.Trilinear;
                MapTextures[res] = lt;
                return lt;
            }
            UnityEngine.Object.Destroy(lt);
            AtlasPlugin.Logger.LogWarning($"[Atlas] live image unreadable, using the map package: {res}");
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Texture2D tex = null;
        bool packed = false;
        // Paket: entpacken (im Vorladen schon im Hintergrund geschehen, sonst hier), dann nur hochladen.
        PackedTexture pt = null;
        if (Pending.TryGetValue(res, out var task)) { Pending.Remove(res); pt = task.Result; }
        else if (AtlasTexturePack.Has(asm, res)) pt = AtlasTexturePack.Read(asm, res);
        if (pt != null)
        {
            try { tex = AtlasTexturePack.Upload(pt); packed = true; }
            catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas] packed texture upload failed ({res}): {e.Message}"); }
        }
        else if (AtlasTexturePack.Has(asm, res))
            AtlasPlugin.Logger.LogWarning($"[Atlas] packed texture unreadable, falling back: {res}");

        if (tex == null)
        {
            // Alter Weg (Karten ohne .atx): dekodieren, Mipmaps, DXT-Kompression, alles im Hauptthread.
            if (AtlasAssetStore.Owns(asm, AtlasTexturePack.PackedName(res), out var file)
                || (AtlasAssetStore.Owns(asm, res, out file) && !AtlasAssetStore.Exists(asm, res)))
            {
                if (NotYetLogged.Add(file)) AtlasPlugin.Logger.LogWarning($"[Atlas] {file} not downloaded yet, filled in when it arrives");
                return null;
            }
            tex = LoadTexture(res, mips: true, asm: asm);
            if (tex == null) { AtlasPlugin.Logger.LogError($"[Atlas] embedded resource missing: {res}"); return null; }
            if (res.Contains("_consoles_")) Masks[tex] = AlphaMask.FromPixels(tex);   // vor Shrink: danach nicht mehr lesbar
            Shrink(tex);
        }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        if (res.Contains("_consoles_") && pt != null) Masks[tex] = AlphaMask.FromPacked(pt);
        MapTextures[res] = tex;
        TexturesLoaded++;
        if (packed) TexturesPacked++;
        TextureMs += sw.Elapsed.TotalMilliseconds;
        return tex;
    }

    /// <summary>Objektatlas k der Karte (Sprites schneidet der Builder aus AtlasMapDef.Props).</summary>
    public static Texture2D MapPropsTexture(AtlasMapDef m, int k) => MapTexture(PropsRes(m, k), m.ResourceAssembly);

    /// <summary>Atlas k der eigenen Task-Bloecke.</summary>
    public static Texture2D MapConsolesTexture(AtlasMapDef m, int k) => MapTexture(ConsolesRes(m, k), m.ResourceAssembly);

    // Deckungsmaske der Konsolen-Atlanten (Kollisionspruefung 26.10.: die Grundflaeche einer Konsole war immer 0,7 x
    // Leinwandbreite mittig am Pivot, die GPT-Konsolen fuellen ihre Leinwand aber oft nur halb oder stehen zur Wand
    // versetzt). Je 4x4-Block die Zahl der deckenden Pixel (Alpha >= 170), Zeilen von unten wie die Textur. Die
    // Texturen selbst sind nach dem Laden nicht mehr lesbar, deshalb beim Laden aus den Rohdaten.
    private static readonly Dictionary<Texture2D, AlphaMask> Masks = new();

    internal static AlphaMask MaskOf(Texture2D t) => t != null && Masks.TryGetValue(t, out var m) ? m : null;

    internal sealed class AlphaMask
    {
        public int BW, BH;
        public byte[] N;                                              // deckende Pixel je Block (0..16)

        public int At(int bx, int by) => bx < 0 || by < 0 || bx >= BW || by >= BH ? 0 : N[by * BW + bx];

        public static AlphaMask FromPacked(PackedTexture p)
        {
            if (p == null || (p.Format != TextureFormat.DXT5 && p.Format != TextureFormat.DXT1)) return null;
            int bw = (p.Width + 3) / 4, bh = (p.Height + 3) / 4, size = p.Format == TextureFormat.DXT5 ? 16 : 8;
            if (p.Data == null || p.Data.Length < bw * bh * size) return null;
            var m = new AlphaMask { BW = bw, BH = bh, N = new byte[bw * bh] };
            var a = new int[8];
            for (int i = 0; i < bw * bh; i++)
            {
                int o = i * size, n = 0;
                if (size == 16)
                {
                    int a0 = p.Data[o], a1 = p.Data[o + 1];
                    a[0] = a0; a[1] = a1;
                    if (a0 > a1) for (int k = 2; k < 8; k++) a[k] = ((8 - k) * a0 + (k - 1) * a1) / 7;
                    else { for (int k = 2; k < 6; k++) a[k] = ((6 - k) * a0 + (k - 1) * a1) / 5; a[6] = 0; a[7] = 255; }
                    ulong bits = 0;
                    for (int k = 0; k < 6; k++) bits |= (ulong)p.Data[o + 2 + k] << (8 * k);
                    for (int k = 0; k < 16; k++) if (a[(int)(bits >> (3 * k)) & 7] >= 170) n++;
                }
                else
                {
                    int c0 = p.Data[o] | p.Data[o + 1] << 8, c1 = p.Data[o + 2] | p.Data[o + 3] << 8;
                    uint idx = (uint)(p.Data[o + 4] | p.Data[o + 5] << 8 | p.Data[o + 6] << 16 | p.Data[o + 7] << 24);
                    for (int k = 0; k < 16; k++) if (!(c0 <= c1 && ((idx >> (2 * k)) & 3) == 3)) n++;
                }
                m.N[i] = (byte)n;
            }
            return m;
        }

        public static AlphaMask FromPixels(Texture2D t)
        {
            try
            {
                Color32[] px = t.GetPixels32();                      // verwaltete Kopie: je Pixel kein Interop-Zugriff
                int w = t.width, h = t.height, bw = (w + 3) / 4, bh = (h + 3) / 4;
                var m = new AlphaMask { BW = bw, BH = bh, N = new byte[bw * bh] };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[y * w + x].a >= 170) m.N[(y / 4) * bw + x / 4]++;
                return m;
            }
            catch { return null; }
        }
    }

    /// <summary>Bodenkachel i, Pivot links unten, Massstab AtlasMapDef.FloorPixelsPerMeter.</summary>
    public static Sprite MapFloorTile(AtlasMapDef m, int i)
    {
        string res = FloorRes(m, i);
        if (MapSprites.TryGetValue(res, out var cached) && cached != null) return cached;
        var tex = MapTexture(res, m.ResourceAssembly);
        if (tex == null) return null;
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero,
            m.FloorPixelsPerMeter, 0, SpriteMeshType.FullRect);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        MapSprites[res] = sprite;
        return sprite;
    }

    /// <summary>Logo-Knopf (Freeplay-Menue) in der Breite widthUnits (Lokalraum des Vanilla-Knopfs).
    /// asm/ns: Herkunft bei Karten anderer Plugins (null = Atlas).</summary>
    public static Sprite ButtonSprite(string file, float widthUnits, Assembly asm = null, string ns = null)
    {
        string res = $"{(string.IsNullOrEmpty(ns) ? "UnknownsAtlas.Resources" : ns)}.{file}";
        string key = $"{res}@{widthUnits:F3}";
        if (MapSprites.TryGetValue(key, out var cached) && cached != null) return cached;
        // Dasselbe Bild in mehreren Breiten (Menue, Banner, Kartenwaehler): eine Textur, mehrere Sprites
        if (!OwnTextures.TryGetValue(res, out var tex) || tex == null)
        {
            tex = LoadTexture(res, mips: true, asm: asm);
            if (tex == null) { AtlasPlugin.Logger.LogError($"[Atlas] embedded resource missing: {res}"); return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.Apply(false, true);                                   // nicht lesbar: kein CPU-Abbild
            OwnTextures[res] = tex;
        }
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
            tex.width / Mathf.Max(0.01f, widthUnits), 0, SpriteMeshType.FullRect);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        MapSprites[key] = sprite;
        return sprite;
    }

    /// <summary>Ressource und Assembly einer Minispiel-Grafik: erst das Paket der angemeldeten Karte (seit 15.10.,
    /// damit Karten anderer Plugins ihre Minispiel-Bilder selbst mitbringen), sonst die eigenen Ressourcen.</summary>
    private static (string Res, Assembly Asm) TaskRes(string file)
    {
        file = AtlasTaskKit.Art(file);                                // Kartengrafik (AtlasMapDef.TaskArt)
        // nur bei gebauter (oder gerade im Bau befindlicher) Atlas-Karte: D zeigt sonst auf die zuletzt gebaute Karte
        // (Vanilla-Krisen holten Zuggrafik). Waehrend Build() ist Active noch false; ohne Building suchten die
        // Sabotage-Knoepfe der Minikarte (AddMapButtons, im Bau) task_ticket_button.png unter UnknownsAtlas.Resources
        // statt im Paket der Zugkarte ("embedded resource missing").
        var m = AtlasMuseumBuilder.Active || AtlasMuseumBuilder.Building ? AtlasMuseumBuilder.D : null;
        if (m != null && m.ResourceAssembly != null && !string.IsNullOrEmpty(m.ResourceNamespace))
        {
            string own = $"{m.ResourceNamespace}.{file}";
            try
            {
                if (m.ResourceAssembly.GetManifestResourceInfo(own) != null || AtlasAssetStore.Owns(m.ResourceAssembly, own, out _))
                    return (own, m.ResourceAssembly);
            }
            catch { }
        }
        return ($"UnknownsAtlas.Resources.{file}", null);
    }

    /// <summary>Grafik eines eigenen Minispiels (assets/task_*.png), gecacht.</summary>
    public static Sprite TaskSprite(string file, float ppu, Vector2 pivot)
    {
        var (res, asm) = TaskRes(file);
        string key = $"{res}@{ppu:F1}@{pivot.x:F3},{pivot.y:F3}";
        if (MapSprites.TryGetValue(key, out var cached) && cached != null) return cached;
        if (!MapTextures.TryGetValue(res, out var tex) || tex == null)
        {
            tex = LoadTexture(res, asm: asm);
            if (tex == null) { Missing(res, asm); return null; }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, true);                                   // nicht lesbar: kein CPU-Abbild
            MapTextures[res] = tex;
        }
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        MapSprites[key] = sprite;
        return sprite;
    }

    private static readonly Dictionary<string, Texture2D> OwnTextures = new();

    /// <summary>Eigene eingebettete Grafik (UnknownsAtlas.Resources, z. B. Kartenknoepfe und Effekte der Vanilla-Krisen),
    /// gecacht und unabhaengig von Kartenpaketen (ReleaseOtherMaps gibt sie nicht frei). Nicht lesbar; HideAndDontSave
    /// (aus LoadTexture) schliesst DontUnloadUnusedAsset ein. compress: DXT (Seiten durch 4 teilbar), fuer Symbole.</summary>
    public static Texture2D OwnTexture(string file, bool mips, TextureWrapMode wrap, bool compress = false, bool whiteRgb = false)
    {
        if (OwnTextures.TryGetValue(file, out var have) && have != null) return have;
        var tex = LoadTexture($"UnknownsAtlas.Resources.{file}", mips: mips);
        if (tex == null) { Missing($"UnknownsAtlas.Resources.{file}", null); return null; }
        tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        tex.wrapMode = wrap;
        tex.filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear;
        if (whiteRgb)
        {
            // Schnee: durchsichtige Pixel sind schwarz gespeichert, Bilinear-Filter zieht sonst graue Raender um die
            // Flocken. Farbe ueberall weiss, nur Alpha zaehlt.
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i] = Fast.C32(255, 255, 255, px[i].a);
            Fast.Pixels(tex, px);
        }
        if (compress) Shrink(tex); else tex.Apply(false, true);
        OwnTextures[file] = tex;
        return tex;
    }

    /// <summary>Sprite aus OwnTexture: Breite widthUnits, Mitte als Pivot, FullRect (fuer Kacheln).</summary>
    public static Sprite OwnSprite(string file, float widthUnits, bool mips, TextureWrapMode wrap, bool compress = false, bool whiteRgb = false)
    {
        string key = $"own:{file}@{widthUnits:F3}";
        if (MapSprites.TryGetValue(key, out var cached) && cached != null) return cached;
        var tex = OwnTexture(file, mips, wrap, compress, whiteRgb);
        if (tex == null) return null;
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f),
            tex.width / Mathf.Max(0.01f, widthUnits), 0, SpriteMeshType.FullRect);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        MapSprites[key] = sprite;
        return sprite;
    }

    /// <summary>Frische, LESBARE Kopie einer Minispiel-Textur (z. B. die Staubschicht, die man wegwischt).</summary>
    public static Texture2D TaskTextureCopy(string file)
    {
        var (res, asm) = TaskRes(file);
        return LoadTexture(res, asm: asm);
    }

    /// <summary>Minimap der Karte in Kartenraum-Einheiten (Weltmeter / MapScale).</summary>
    public static Sprite MapMinimapSprite(AtlasMapDef m, float mapScale)
    {
        string res = Res(m, string.IsNullOrEmpty(m.MinimapFile) ? $"{m.ResourcePrefix}_minimap.png" : m.MinimapFile);
        string key = $"{res}@{mapScale:F3}";
        if (MapSprites.TryGetValue(key, out var cached) && cached != null) return cached;
        Texture2D tex = null;
        if (AtlasLive.TryImage(res, out var live))                    // Bild aus den Kartenkorrekturen
        {
            tex = new Texture2D(2, 2, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            if (!ImageConversion.LoadImage(tex, live, false)) { UnityEngine.Object.Destroy(tex); tex = null; }
        }
        if (tex == null) tex = LoadTexture(res, asm: m.ResourceAssembly);
        if (tex == null) { AtlasPlugin.Logger.LogError($"[Atlas] embedded resource missing: {res}"); return null; }
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        float ppu = tex.width / ((m.MaxX - m.MinX) / mapScale);
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu);
        sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        MapSprites[key] = sprite;
        // The texture is kept with the map's other textures, so ReleaseOtherMaps frees it with the
        // sprite (audit 04.10.: destroying the sprite left its 4-5 MB texture behind on every map
        // change). No CPU copy is needed once it is on the GPU.
        try { tex.Apply(false, true); } catch { }
        MapTextures[key] = tex;
        return sprite;
    }

    /// <summary>
    /// Graybox-Konsole (0,6 x 0,6 m): dunkles Gehaeuse, bernsteinfarbener Schirm, schwarzer
    /// Umriss wie bei Among-Us-Objekten. Prozedural, damit keine Datei noetig ist.
    /// </summary>
    public static Sprite ConsoleMarkerSprite()
    {
        if (_consoleMarker != null) return _consoleMarker;
        const int n = 48;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        var outline = Fast.C32(13, 15, 18, 255);
        var body = Fast.C32(74, 82, 94, 255);
        var screen = Fast.C32(207, 144, 54, 255);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            bool inBody = x >= 4 && x < n - 4 && y >= 4 && y < n - 10;
            bool inOutline = x >= 1 && x < n - 1 && y >= 1 && y < n - 7;
            bool inScreen = x >= 11 && x < n - 11 && y >= 16 && y < n - 17;
            px[y * n + x] = inScreen ? screen : inBody ? body : inOutline ? outline : Fast.C32(0, 0, 0, 0);
        }
        Fast.Pixels(tex, px);
        tex.filterMode = FilterMode.Point;
        tex.Apply(false, true);
        tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        _consoleMarker = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.3f), n / 0.6f);
        _consoleMarker.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
        return _consoleMarker;
    }

    /// <summary>Grafik nicht ladbar: noch im Download (eine Warnzeile je Datei, Aufrufer zeigen Ersatz) oder wirklich
    /// fehlend (Fehler, ebenfalls nur einmal je Datei; frueher bei jedem Aufruf).</summary>
    private static void Missing(string res, Assembly asm)
    {
        if (!NotYetLogged.Add(res)) return;
        if (AtlasAssetStore.Waiting(asm, res))
            AtlasPlugin.Logger.LogWarning($"[Atlas] {res} not downloaded yet, shown when it arrives");
        else if (AtlasAssetStore.Owns(asm, res, out _))
            AtlasPlugin.Logger.LogWarning($"[Atlas] {res} not available (download failed), a substitute is shown");
        else AtlasPlugin.Logger.LogError($"[Atlas] embedded resource missing: {res}");
    }

    private static Texture2D LoadTexture(string path, bool mips = false, Assembly asm = null)
    {
        try
        {
            asm ??= Assembly.GetExecutingAssembly();
            using Stream stream = AtlasAssetStore.Open(asm, path);
            if (stream == null) return null;

            var data = new byte[stream.Length];
            int read = 0;
            while (read < data.Length)
            {
                int n = stream.Read(data, read, data.Length - read);
                if (n <= 0) break;
                read += n;
            }
            if (read != data.Length) return null;

            var tex = new Texture2D(2, 2, TextureFormat.ARGB32, mips);
            if (!ImageConversion.LoadImage(tex, data, false)) { UnityEngine.Object.Destroy(tex); return null; }
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontSaveInEditor;
            return tex;
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"[Atlas] texture load failed ({path}): {e.Message}");
            return null;
        }
    }
}
