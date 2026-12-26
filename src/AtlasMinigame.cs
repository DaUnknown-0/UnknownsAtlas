// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// AtlasMinigame - die eigenen Minispiele der Atlas-Karten (docs/TASK_KONZEPT.md, Stufe B).
//
// Eine per ClassInjector eingeschleuste Unterklasse von Minigame. Sie ueberschreibt NICHTS:
// Console.Use instanziiert das Prefab unter der Kamera und ruft das vanilla Minigame.Begin
// (setzt Instance, MyTask, MyNormTask, Oeffnungsanimation). Die eigene Logik laeuft in Unitys
// Start/Update. Abschluss wie ein vanilla Minispiel: MyNormTask.NextStep(), dann CoStartClose.
//
// Welcher Baustein drinsteckt, steht im GameObject-Namen ("AtlasTask_dust"): verwaltete Felder
// einer eingeschleusten Klasse werden beim Instantiate NICHT mitkopiert.
//
// Jede Mechanik bekommt pro Frame nur (Mausposition im Lokalraum, Taste gehalten, gerade
// gedrueckt) und kann sich selbst spielen (Simulate) - fuer den Autotest und spaeter AutoPilot.

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Attributes;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnknownsAtlas;

public class AtlasMinigame : Minigame
{
    public AtlasMinigame(IntPtr ptr) : base(ptr) { }

    /// <summary>Autotest: die Mechanik spielt sich selbst (Diagnostics.TaskTest).</summary>
    internal static bool DiagAuto;
    internal static float DiagProgress;
    /// <summary>Autotest ohne passenden Task: nichts abhaken (sonst traefe es einen fremden Task).</summary>
    internal static bool DiagNoComplete;
    /// <summary>Autotest: diesen Schritt zeigen statt des echten (Diagnostics.TaskTest "fuse@1").</summary>
    internal static int DiagStep = -1;
    /// <summary>Autotest "art>Raum": Zielraum der Aufgabe vorgeben (Stecktafel), default = der der Aufgabe.</summary>
    internal static SystemTypes DiagTarget;
    /// <summary>Wie das zuletzt geoeffnete Minispiel endete ("done ...", "left ..."), fuer den Zwei-Client-Test (AtlasTasks.DiagOpenSabotage).</summary>
    internal static string DiagLastEnd;

    private IAtlasMechanic _mech;
    private string _kind;
    private SpriteRenderer _close;
    private bool _done;
    private float _opened;
    private bool _wasDown;

    public void Awake()
    {
        // Das Il2Cpp-Konstruktor-Initialisierungsfeld laeuft fuer eingeschleuste Klassen nicht;
        // Minigame.Begin loggt aber ueber logger.
        try { if (logger == null) logger = new Logger("AtlasMinigame", (Logger.Level)1, (Logger.Category)0); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] logger: {e.Message}"); }
        // Pin right here, where the logger is made: Start comes a frame later at the earliest, and
        // the logger is held by nothing but the native base field in between. Start pins again as a
        // fallback (PinLogger does nothing once it holds a handle).
        PinLogger();
    }

    // ---- Logger-Pin (Absturz 24.09.) ----
    // Vanilla Minigame.Close() loggt ueber das private Feld Minigame.logger. Bei diesem
    // eingeschleusten Minispiel war der Logger beim Schliessen schon eingesammelt und sein Speicher
    // neu belegt: Close -> Logger.Info -> FormatMessageForConsole -> string.IsNullOrEmpty(Muell) ->
    // Zugriffsverletzung (4 Abstuerze, immer "step 0 -> 1 of 2", Dumps: GameAssembly+0x10AC24E,
    // Aufrufer Minigame.Close+0x2B8). Der il2cpp-GC verfolgt das Basisklassen-Feld in der
    // eingeschleusten Klasse offenbar nicht; ein GC-Handle haelt den Logger fest, solange das
    // Minispiel lebt. Feld per Name und Laufzeit-Offset, nicht fest verdrahtet.
    private nint _loggerHandle;
    private static IntPtr _loggerField;
    /// <summary>Autotest-Kontrolle (TaskTest "stepmgnopin:"): Logger NICHT festhalten.</summary>
    internal static bool DiagNoPin;

    private void PinLogger()
    {
        try
        {
            if (_loggerField == IntPtr.Zero)
                _loggerField = Il2CppInterop.Runtime.IL2CPP.il2cpp_class_get_field_from_name(
                    Il2CppInterop.Runtime.Il2CppClassPointerStore<Minigame>.NativeClassPtr, "logger");
            if (_loggerField == IntPtr.Zero || _loggerHandle != 0 || DiagNoPin) return;
            uint off = Il2CppInterop.Runtime.IL2CPP.il2cpp_field_get_offset(_loggerField);
            IntPtr logger = System.Runtime.InteropServices.Marshal.ReadIntPtr(Pointer + (int)off);
            if (logger != IntPtr.Zero) _loggerHandle = Il2CppInterop.Runtime.IL2CPP.il2cpp_gchandle_new(logger, false);
        }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] logger pin failed: {e.Message}"); }
    }

    public void Start()
    {
        PinLogger();
        MatchKit.VisualSent = false;                                    // Welt-Effekt dieses Minispiels (AtlasWorldFx)
        try
        {
            string kind = name.Replace("(Clone)", "").Replace("AtlasTask_", "");
            _kind = kind;
            // Fuel-Stationen: der Baustein folgt dem Stationszaehler Data[1] (Kanister gerade, Motor ungerade), nicht taskStep
            bool fuel = IsFuelStation(kind, MyNormTask);
            var ctx = new AtlasTaskCtx
            {
                Task = MyNormTask,
                Step = DiagStep >= 0 ? DiagStep : fuel ? MyNormTask.Data[1] : (MyNormTask != null ? MyNormTask.taskStep : 0),
                Map = AtlasMuseumBuilder.D.Key,
            };
            ctx.AnyTask = MyTask;
            try { ctx.ConsoleId = Console != null ? Console.ConsoleId : 0; } catch { ctx.ConsoleId = 0; }
            try { ctx.FromConsole = Console != null; } catch { ctx.FromConsole = false; }
            var divert = MyTask != null ? MyTask.TryCast<DivertPowerTask>() : null;
            if (divert != null) ctx.Target = divert.TargetSystem;
            if (DiagTarget != default && AtlasMapShot.AutotestRun) ctx.Target = DiagTarget;
            AtlasTaskKit.Kind = kind;                                   // fuer "art:datei" in TaskArt/TaskText
            _mech = Create(kind, ctx.Step);
            if (_mech == null) { AtlasPlugin.Logger.LogError($"[Atlas/Task] unknown kind '{kind}'"); Close(); return; }
            gameObject.layer = 5;
            _mech.Build(transform, ctx);
            _close = AtlasTaskKit.Sprite(transform, "task_close.png", 100f, new Vector2(-3.3f, 2.3f), 20);
            // Gemeinsame Rueckmeldung (Schild, Punkte, Leiste, Stempel); ein Fehler darin darf das Minispiel nicht kosten
            try { _ui = AtlasTaskUi.Build(transform, kind, MyTask, MyNormTask, ctx.Step); }
            catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] ui build failed: {e.Message}"); _ui = null; }
            _opened = Time.realtimeSinceStartup;
            _diagErr = 0;
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] {kind} opened (step {(MyNormTask != null ? MyNormTask.taskStep : -1)}{(fuel ? $", station {MyNormTask.Data[1]}" : "")})");
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"[Atlas/Task] start failed: {e}");
            // A half-built minigame has no close button and would keep the player stuck in it.
            _done = true;
            try { StartCoroutine(CoStartClose(0.3f)); } catch { }
        }
    }

    /// <summary>Baustein je Task-Art und Schritt (mehrstufige Tasks zeigen je Schritt ein anderes Minispiel).</summary>
    private static IAtlasMechanic Create(string kind, int step) => kind switch
    {
        "dust" => new DustMechanic(),
        "pump" => new PumpMechanic(),
        "till" => new TillMechanic(),
        "bins" => step == 0 ? new SortMechanic(false) : new HoldLeverMechanic(false),
        "compost" => step == 0 ? new SortMechanic(true) : new HoldLeverMechanic(true),
        "fuse" => step == 0 ? new FuseMechanic() : new SwitchMechanic(false),
        "route" => step == 0 ? new RouteMechanic() : new SwitchMechanic(true),
        "light" => new LightMechanic(),
        "tomb" => new TombMechanic(),
        "projector" => new ProjectorMechanic(),
        "hiero" => new HieroMechanic(),
        "vault" => new VaultMechanic(),
        "valves" => new ValvesMechanic(),
        "splice" => new SpliceMechanic(),
        "binoculars" => new BinocularsMechanic(),
        "climate" => new ClimateMechanic(),
        "flywheel" => new AlignMechanic("task_steel_panel.png", "task_flywheel.png", "FLYWHEEL"),
        "saw" => step == 0 ? new AlignMechanic("task_wald_panel.png", "task_sawblade.png", "SAW BLADE")
                           : new AlignMechanic("task_wald_panel.png", "task_propeller.png", "OUTBOARD"),
        "generator" => new GeneratorMechanic(),
        "steam" => new FillMechanic(step % 2 == 1, false),
        "refuel" => new FillMechanic(step % 2 == 1, true),
        "constellation" => new ConstellationMechanic(),
        "patrol" => new PatrolMechanic(),
        "moths" => new TargetsMechanic(false),
        "census" => new TargetsMechanic(true),
        "pigment" => new SampleMechanic(false),
        "water" => new SampleMechanic(true),
        "audio" => new TransferMechanic(false),
        "trailcam" => new TransferMechanic(true),
        "timecard" => new TimecardMechanic(),
        "lanterns" => new LanternsMechanic(),
        "grate" => new SortMechanic(true, grate: true),
        "alarm" => new HoldTrackMechanic(false),
        "fire" => new HoldTrackMechanic(true),
        "climatefail" => new KeypadMechanic(),
        "waterworks" => new ValvePlanMechanic(),
        "fusebox" => new SwitchesMechanic(false),
        "breakers" => new SwitchesMechanic(true),
        "cctv" => new TuneMechanic(false),
        "antenna" => new TuneMechanic(true),
        "sawlog" => new SawMechanic(),
        "spirit" => new SpiritMechanic(),
        "rexmusic" => new MusicBoxMechanic(),
        "rexlight" => new NightLightMechanic(),
        "ticketpunch" => new TicketPunchMechanic(),
        "brakelever" => new BrakeLeverMechanic(),
        "handbrake" => new HandbrakeMechanic(),
        "hatchcrank" => new HatchCrankMechanic(),
        // Krisen auf Vanilla-Karten (AtlasMechanicsCrisis)
        "vcturret" => new VcTurretMechanic(),
        "vcshield" => new VcShieldMechanic(),
        "vcfuses" => new VcFusesMechanic(),
        "vcspark" => new VcSparkMechanic(),
        "vcleaks" => new VcLeaksMechanic(),
        "vcvane" => new VcVaneMechanic(),
        "vcheater" => new VcHeaterMechanic(),
        "vcvalves" => new VcValvesMechanic(),
        "vchose" => new VcHoseMechanic(),
        "vclevel" => new VcLevelMechanic(),
        "vcrope" => new VcRopeMechanic(),
        "vcwave" => new VcWaveMechanic(),
        // Moonlight Carnival: bekannte Bausteine, eigene Grafik und Texte ueber AtlasMapDef.TaskArt/TaskText
        "lightstring" => new SpliceMechanic(),
        "motors" => new ClimateMechanic(),
        "parade" => new PatrolMechanic(),
        "candy" => new DustMechanic(),
        "ridepower" => step == 0 ? new RouteMechanic() : new SwitchMechanic(false),
        "spotlights" => new VaultMechanic(),
        "balloon" => new BinocularsMechanic(),
        "ridekeys" => new HieroMechanic(),
        "photos" => new TransferMechanic(true),
        "ridemotors" => step == 0 ? new AlignMechanic("task_park_panel.png", "task_park_gear.png", "CAROUSEL")
                                  : new AlignMechanic("task_park_panel.png", "task_park_bumper.png", "BUMPER CARS"),
        "gallery" => new TargetsMechanic(true),
        "popcorn" => step == 0 ? new SortMechanic(false, park: true) : new HoldLeverMechanic(false),
        "ridefuel" => new FillMechanic(step % 2 == 1, true),
        "allergen" => new SampleMechanic(false),
        "brakes" => new PumpMechanic(),
        "brakefail" => new HoldTrackMechanic(false),
        "ammonia" => new ValvePlanMechanic(),
        "blackout" => new SwitchesMechanic(false),
        "feedback" => new TuneMechanic(true),
        // 28.10.: fuer Karten anderer Plugins (Grafik/Texte ueber TaskArt/TaskText)
        "watering" => new HoldTargetsMechanic("watering"),
        "roast" => new HoldTargetsMechanic("roast"),
        "feed" => new HoldTargetsMechanic("feed"),
        "lunch" => step == 0 ? new SortMechanic(false) : new HoldLeverMechanic(false),
        "bake" => new BakeMechanic(),                                   // 09.12.: ausstechen und backen (AtlasMechanicsBake)
        _ => WinterMechanics.Create(kind, step),                        // 10.12.: eigene Minispiele der Winterkarten (AtlasMechanicsWinter)
    };

    /// <summary>Kennt dieses Atlas die Baustein-Art? Fuer Karten anderer Plugins (per Reflection): sie schalten eine Art nur
    /// ein, wenn das installierte Atlas sie schon hat, und bleiben sonst bei ihrem bisherigen Minispiel.</summary>
    public static bool Knows(string kind)
    {
        try { return !string.IsNullOrEmpty(kind) && Create(kind, 0) != null; }
        catch { return false; }
    }

    private Vector2 _lastMouse;

    // ---- Autotest "fumble:<art>" ----
    // Der Selbstspieler macht von sich aus nie einen Fehler; die Fehlwege der Mechaniken (falsche Buchse, zu frueh, daneben)
    // liefen deshalb in keinem Test. Hier stochert er zuerst FumbleSecs lang daneben: schnelle Klicks und kurze Zuege an
    // zufaelligen Stellen der Spielflaeche (fester Zufall je Baustein, also wiederholbar), nie am Schliessen-Knopf. Danach
    // uebernimmt Simulate und muss das Minispiel trotzdem zu Ende bringen. Das Protokoll nennt die gezaehlten Fehler.
    internal static bool DiagFumble;
    /// <summary>Autotest "mirror:<art>": statt Zufall die Eingabe des Selbstspielers, an der Mitte gespiegelt (x -> -x). Er
    /// greift also im richtigen Takt nach dem falschen Ding: das Gegenstueck auf der anderen Seite, die falsche Buchse.</summary>
    internal static bool DiagMirror;
    /// <summary>Das Stochern ist gerade zu Ende (AtlasTasks macht dann ein Foto und setzt es zurueck).</summary>
    internal static bool DiagFumbleEnded;
    private const float FumbleSecs = 5f;
    private float _fumbleT, _fumbleLeft, _fumbleHold, _fumbleLen;
    private bool _fumbleDown, _fumbleLogged;
    private int _fumbleN;
    private Vector2 _fumbleFrom, _fumbleTo;
    private System.Random _fumbleRnd;

    private void Fumble(float dt, out Vector2 mouse, out bool down)
    {
        if (_fumbleRnd == null)
        {
            int seed = 17;
            foreach (char ch in _kind ?? "") seed = seed * 31 + ch;
            _fumbleRnd = new System.Random(seed);
        }
        _fumbleT += dt;
        _fumbleLeft -= dt;
        if (_fumbleLeft <= 0f && _fumbleT < FumbleSecs)
        {
            bool drag = _fumbleRnd.Next(3) == 0;
            _fumbleFrom = FumblePoint();
            _fumbleTo = drag ? FumblePoint() : _fumbleFrom;
            _fumbleHold = drag ? 0.3f : 0.08f;
            _fumbleLen = _fumbleHold + 0.07f;
            _fumbleLeft = _fumbleLen;
            _fumbleN++;
        }
        float t = _fumbleLen - _fumbleLeft;
        down = _fumbleLeft > 0f && t < _fumbleHold;
        mouse = _fumbleHold > 0f ? Vector2.Lerp(_fumbleFrom, _fumbleTo, Mathf.Clamp01(t / _fumbleHold)) : _fumbleFrom;
        _fumbleDown = down;
        if (!down && _fumbleT >= FumbleSecs && !_fumbleLogged)
        {
            _fumbleLogged = true;
            DiagFumbleEnded = true;
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] diag fumble {_kind}: {_fumbleN} wrong gestures, errors {_mech.Errors}, progress {_mech.Progress:F2}, done {_mech.Done}");
        }
    }

    private void Mirror(float dt, out Vector2 mouse, out bool down)
    {
        _mech.Simulate(dt, out mouse, out down);
        mouse = Fast.V2(-mouse.x, mouse.y);
        if (_close != null && Fast.Dist(mouse, _close.transform.localPosition) < 0.5f) down = false;
        // Ein Selbstspieler, der auf den Zustand schaut (boilers: haelt das Rad, bis der Druck faellt), liesse am gespiegelten
        // Ort nie los: nach zwei Sekunden Zugabe die Maus hochnehmen, sonst endet die Spiegelphase nicht.
        if (_fumbleT >= FumbleSecs + 2f) down = false;
        if (down && !_fumbleDown) _fumbleN++;
        _fumbleT += dt;
        _fumbleDown = down;
        if (!down && _fumbleT >= FumbleSecs && !_fumbleLogged)
        {
            _fumbleLogged = true;
            DiagFumbleEnded = true;
            int reset = ResetSelfPlayer();
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] diag fumble {_kind}: {_fumbleN} mirrored gestures, errors {_mech.Errors}, progress {_mech.Progress:F2}, done {_mech.Done}, self-player restarted ({reset} script(s))");
        }
    }

    // Die meisten Selbstspieler fahren ein festes Eingabeskript ab (InputScript). Im Spiegelmodus ist es nach den fuenf
    // Sekunden schon ein Stueck abgelaufen, die gespiegelten Eingaben haben aber nichts davon erledigt: ohne Neustart
    // spielt der Selbstspieler am Zustand vorbei und der Baustein sieht haengen geblieben aus (Lauf mirror_villa, 12.12.:
    // sack, bulbs, signature, wallsafe "no progress"). Deshalb hier alle Skripte verwerfen, der Selbstspieler setzt neu
    // an, so wie ein Spieler nach einem Fehlgriff von vorn beginnt. Bleibt der Baustein danach stehen, ist es ein Befund.
    private int ResetSelfPlayer()
    {
        int n = 0;
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        for (var t = _mech.GetType(); t != null && t != typeof(object); t = t.BaseType)
            foreach (var f in t.GetFields(all | System.Reflection.BindingFlags.DeclaredOnly))
                if (f.FieldType == typeof(InputScript) && !f.IsInitOnly && f.GetValue(_mech) != null) { f.SetValue(_mech, null); n++; }
        return n;
    }

    private Vector2 FumblePoint() =>
        new((float)(_fumbleRnd.NextDouble() * 2.0 - 1.0) * 2.9f, (float)(_fumbleRnd.NextDouble() * 2.0 - 1.0) * 1.9f);

    public void Update()
    {
        if (_mech == null) return;
        if (_done)
        {
            // Nach "fertig" bis zum Schliessen weiterlaufen lassen, ohne Eingabe: sonst froren
            // laufende Schlussanimationen ein (User 24.09.: "die letzte Animation wird nicht
            // abgespielt", z. B. die letzte Motte auf dem Weg ins Glas).
            // VOR der amClosing-Pruefung (03.10.): CoStartClose setzt amClosing schon im ersten
            // Schritt, also im selben Frame wie Done - danach kam dieser Zweig nie mehr dran.
            try { _mech.Tick(Time.deltaTime, _lastMouse, false, false); } catch { }
            TickUi(Time.deltaTime, true);
            return;
        }
        if (amClosing != CloseState.None) return;
        try
        {
            float dt = Time.deltaTime;
            Vector2 mouse; bool down;
            if (DiagAuto && DiagFumble && AtlasMapShot.AutotestRun && (_fumbleT < FumbleSecs || _fumbleDown))
            {
                if (DiagMirror) Mirror(dt, out mouse, out down); else Fumble(dt, out mouse, out down);
            }
            else if (DiagAuto) _mech.Simulate(dt, out mouse, out down);
            else
            {
                var cam = Camera.main;
                var wp = cam != null ? cam.ScreenToWorldPoint(Input.mousePosition) : Fast.Zero3;
                mouse = transform.InverseTransformPoint(wp);
                down = Input.GetMouseButton(0);
            }
            bool pressed = down && !_wasDown;
            _wasDown = down;
            _lastMouse = mouse;

            if (pressed && _close != null && Fast.Dist(mouse, _close.transform.localPosition) < 0.35f)
            {
                Close();
                return;
            }
            _mech.Tick(dt, mouse, down, pressed);
            TickUi(dt, _mech.Done || _mech.Leave);
            DiagProgress = _mech.Progress;
            if (_mech.Leave)
            {
                _done = true;
                DiagLastEnd = $"left errors={_mech.Errors} t={Time.realtimeSinceStartup - _opened:F1}".Replace(',', '.');
                AtlasPlugin.Logger.LogInfo($"[Atlas/Task] {_mech.Name} left without a step ({Time.realtimeSinceStartup - _opened:F1}s)");
                StartCoroutine(CoStartClose(0.6f));
                return;
            }
            if (_mech.Done)
            {
                _done = true;
                DiagLastEnd = $"done errors={_mech.Errors} t={Time.realtimeSinceStartup - _opened:F1}".Replace(',', '.');
                AtlasPlugin.Logger.LogInfo($"[Atlas/Task] {_mech.Name} step {(MyNormTask != null ? MyNormTask.taskStep : -1)} {Time.realtimeSinceStartup - _opened:F1}s");
                if (DiagFumble && AtlasMapShot.AutotestRun) AtlasPlugin.Logger.LogInfo($"[Atlas/Task] diag fumble {_kind}: finished after the fumbling, errors {_mech.Errors}");
                if (AtlasWorld.IsWorldRepair(_mech.Name)) AtlasWorld.RepairDone(_mech.Name);
                else if (DiagNoComplete) AtlasPlugin.Logger.LogInfo("[Atlas/Task] diag: no matching task, nothing completed");
                else if (MyNormTask != null)
                {
                    CompleteStep(MyNormTask, _kind);
                    // Beweis-Effekt fuer alle Minispiel-Arten: nur ein Teil der Mechaniken sendet ihn selbst. Erst mit dem
                    // letzten Schritt, denn der Effekt sitzt an der Konsole in Weapons/Shields/Storage (bei Empty Garbage
                    // ist der erste Schritt an einer anderen Konsole).
                    if (MyNormTask.IsComplete) MatchKit.PlayVisualIfMissing(MyNormTask.TaskType);
                }
                StartCoroutine(CoStartClose(0.9f));
            }
        }
        catch (Exception e)
        {
            AtlasPlugin.Logger.LogError($"[Atlas/Task] update failed: {e}");
            // _done alone left the minigame open with its close button dead (the _done branch takes
            // no input): the player hung in it until a meeting. Close it instead.
            _done = true;
            try { StartCoroutine(CoStartClose(0.3f)); } catch { }
        }
    }

    /// <summary>
    /// Ein Konsolen-Schritt. Manche Skeld-Tasks zaehlen intern Unterschritte, die der Spieler nie
    /// sieht (Clean O2 Filter: ein Schritt pro Blatt; Test 23.09.: das Minispiel schloss, der Task
    /// blieb bei 1/2/3 stehen). Ohne sichtbaren Zaehler (ShowTaskStep = false) schliesst das eigene
    /// Minispiel deshalb alle Reststufen ab; mit Zaehler ("Divert Power (0/2)") genau eine.
    /// </summary>
    // Tasks, deren sichtbarer Zaehler Treffer IM Minispiel zaehlt statt Konsolenbesuche: Clear
    // Asteroids ist im Original "(0/20)", ein Schritt pro Asteroid. Das eigene Minispiel ist der ganze
    // Task (User 24.09.: Motten zum fuenften Mal, Log "ClearAsteroids: step 0 -> 1 of 20").
    private static readonly HashSet<TaskTypes> WholeTaskInOneGame = new() { TaskTypes.ClearAsteroids };

    private AtlasTaskUi _ui;
    /// <summary>Autotest: der Anzeige eine falsche Eingabe unterschieben (TaskTest "wrong:<art>").</summary>
    internal static bool DiagWrong;
    private int _diagErr;

    /// <summary>Anzeige nachfuehren; ended = das Minispiel nimmt keine Eingabe mehr (kein Wackeln).</summary>
    private void TickUi(float dt, bool ended)
    {
        if (_ui == null) return;
        // Autotest "wrong:<art>": 0,4 s nach dem Oeffnen einmal eine falsche Eingabe melden (der Selbstspieler macht keine)
        if (DiagWrong && _diagErr == 0 && AtlasMapShot.AutotestRun && Time.realtimeSinceStartup - _opened > 0.4f) _diagErr = 1;
        try { _ui.Tick(dt, _mech.Progress, _mech.Done, _mech.Errors + _diagErr, ended); }
        catch (Exception e) { AtlasPlugin.Logger.LogWarning($"[Atlas/Task] ui tick failed: {e.Message}"); _ui.Drop(); _ui = null; }
    }

    /// <summary>Zeigt das Minispiel Schrittpunkte? Nur mit sichtbarem Zaehler und wenn ein Besuch genau einen Schritt
    /// abhakt (CompleteStep); sonst stimmten die Punkte nicht mit der Taskliste ueberein.</summary>
    internal static bool StepsVisible(NormalPlayerTask task) =>
        task != null && task.ShowTaskStep && !WholeTaskInOneGame.Contains(task.TaskType);

    // Fuel-Stationen (B1, 11.12., User: auf jeder Karte): Vanilla-Refuel hat zwei Konsolen je Schritt (Kanister, dann
    // Motor) und zaehlt diese Besuche in Data[1]: gerade = Kanister, ungerade = Motor, NextStep erst nach dem Motor. Eigene
    // Minispiele riefen nur NextStep; dann blieb ValidConsole beim Kanister, und der Motor kam nie dran. Gilt fuer jeden
    // eigenen Baustein auf FuelEngines ("refuel", "chop", "handpump", ...); er waehlt seine Mechanik nach step % 2.
    /// <summary>Zaehlt dieses Minispiel Fuel-Stationen in Data[1] statt Schritte?</summary>
    internal static bool IsFuelStation(string kind, NormalPlayerTask task) =>
        task != null && task.TaskType == TaskTypes.FuelEngines && task.Data != null && task.Data.Length > 1;

    private static void CompleteStep(NormalPlayerTask task, string kind)
    {
        int before = task.taskStep, max = task.MaxStep;
        if (IsFuelStation(kind, task))
        {
            int was = task.Data[1];
            task.Data[1] = (byte)(was + 1);
            if (task.Data[1] % 2 == 0) task.NextStep();
            else task.UpdateArrowAndLocation();
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] {task.TaskType}: station {was} -> {task.Data[1]}, step {before} -> {task.taskStep} of {max} (complete={task.IsComplete}, now {task.StartAt})");
            return;
        }
        if (task.ShowTaskStep && !WholeTaskInOneGame.Contains(task.TaskType)) task.NextStep();
        else for (int guard = 0; guard < 64 && !task.IsComplete; guard++) task.NextStep();
        AtlasPlugin.Logger.LogInfo($"[Atlas/Task] {task.TaskType}: step {before} -> {task.taskStep} of {max} (showStep={task.ShowTaskStep}, complete={task.IsComplete})");
    }

    public void OnDestroy()
    {
        _ui = null;
        _mech?.Dispose();
        AtlasTaskKit.Kind = null;
        if (_loggerHandle != 0)
        {
            try { Il2CppInterop.Runtime.IL2CPP.il2cpp_gchandle_free(_loggerHandle); } catch { }
            _loggerHandle = 0;
        }
    }
}

/// <summary>Eine Minispiel-Mechanik (Baustein).</summary>
internal interface IAtlasMechanic
{
    string Name { get; }
    /// <summary>Schliessen OHNE Schritt (z. B. Probe gestartet, Wartezeit laeuft).</summary>
    bool Leave => false;
    /// <summary>Zahl der bisherigen Fehleingaben (steigt bei jeder); AtlasTaskUi wackelt und brummt bei jedem Anstieg.</summary>
    int Errors => 0;
    float Progress { get; }
    bool Done { get; }
    void Build(Transform root, AtlasTaskCtx ctx);
    void Tick(float dt, Vector2 mouse, bool down, bool pressed);
    /// <summary>Spielt sich selbst: liefert die Eingabe dieses Frames.</summary>
    void Simulate(float dt, out Vector2 mouse, out bool down);
    void Dispose();
}

internal static class AtlasTaskKit
{
    /// <summary>Baustein-Art des offenen Minispiels ("gallery"); es ist immer nur eins offen.</summary>
    internal static string Kind;

    /// <summary>Grafikdatei dieser Karte (AtlasMapDef.TaskArt): erst "art:datei", dann "datei".</summary>
    public static string Art(string file) => Lookup(AtlasMuseumBuilder.D?.TaskArt, file);

    /// <summary>Minispiel-Text dieser Karte (AtlasMapDef.TaskText), gleiche Regel wie Art.</summary>
    public static string T(string text) => Lookup(AtlasMuseumBuilder.D?.TaskText, text);

    /// <summary>Farbe eines Effekts (Splitter, Funken) aus dem TaskText der Karte: Schluessel wie "#bits", Wert "#RRGGBB" oder
    /// "#RRGGBBAA". Ohne Eintrag oder bei unlesbarem Wert gilt die Farbe des Bausteins.</summary>
    public static Color Tint(string key, Color fallback)
    {
        string s = T(key);
        if (ReferenceEquals(s, key) || s == null || (s.Length != 7 && s.Length != 9) || s[0] != '#') return fallback;
        if (!uint.TryParse(s.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out uint v)) return fallback;
        if (s.Length == 7) v = (v << 8) | 0xFF;
        return Fast.Rgba(((v >> 24) & 0xFF) / 255f, ((v >> 16) & 0xFF) / 255f, ((v >> 8) & 0xFF) / 255f, (v & 0xFF) / 255f);
    }

    private static string Lookup(Dictionary<string, string> map, string key)
    {
        if (map == null || map.Count == 0 || string.IsNullOrEmpty(key) || !(AtlasMuseumBuilder.Active || AtlasMuseumBuilder.Building)) return key;
        if (Kind != null && map.TryGetValue(Kind + ":" + key, out var own)) return own;
        return map.TryGetValue(key, out var all) ? all : key;
    }

    public static SpriteRenderer Sprite(Transform parent, string file, float ppu, Vector2 pos, int order, Vector2? pivot = null)
    {
        var go = new GameObject(file) { layer = 5 };
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(pos.x, pos.y, -order * 0.01f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = AtlasAssets.TaskSprite(file, ppu, pivot ?? new Vector2(0.5f, 0.5f));
        sr.sortingOrder = order;
        return sr;
    }
}

// ============================================================ Gemeinsame Rueckmeldung aller Minispiele

/// <summary>
/// Titelschild mit dem Task-Namen der Karte, Schrittpunkte, Fortschrittsleiste, Erfolgsstempel, Wackeln bei einer
/// Fehleingabe und kurze Toene (Grafik: tools/gen_task_ui.py). Nur Anzeige: alles haengt als Kind am Minispiel und
/// stirbt mit ihm; Task-Logik, Schrittzaehlung und Schliesszeiten bleiben unberuehrt. Das Schild leitet jede Karte
/// ueber AtlasMapDef.TaskArt ("task_ui_plaque.png" -> eigene Datei) auf ihre Variante um.
/// </summary>
internal sealed class AtlasTaskUi
{
    // Lage im Minispiel (Tafel 7,2 x 5,2): Schild auf der Oberkante, Leiste und Punkte im unteren Rahmen der Tafel
    // (Rahmenband y -2,2 bis -2,5; Fotos 04.12.: tiefer lag die Leiste halb ausserhalb ueber dem Raumnamen). Schild und
    // Leiste auf 75 %.
    // Die Ueberschriften der Mechaniken liegen bei y 2,0 bis 2,25 und bleiben frei (Schild ab y 2,39).
    private const float Scale = 0.75f, DotScale = 0.8f;
    private static readonly Vector2 PlaqueAt = new(0f, 2.66f), StampAt = new(2.3f, -1.2f);
    private const float BarY = -2.35f, BarShift = -0.45f;       // mit Punkten rueckt die Leiste nach links
    private const int Order = 40, MaxDots = 6;
    private const float DotX0 = 1.45f, DotDx = 0.32f;           // Tafelraum, rechts neben der verschobenen Leiste
    private const float FillX0 = -2.04f, FillW = 4.08f;         // Fuellfenster der Leiste: x 6..414 von 420 px
    private const float StampScale = 0.8f, StampIn = 0.16f, ShakeSecs = 0.32f;
    private static readonly Color Ink = new(0.16f, 0.12f, 0.09f);

    private Transform _root;
    private string _kind;
    private SpriteRenderer _fill, _stamp;
    private readonly List<SpriteRenderer> _dots = new();
    private Sprite _dotOn;
    private int _cur = -1, _errSeen;
    private float _shown, _stampT = -1f, _shakeT, _clock;
    private Vector3 _shakeOff;

    public static AtlasTaskUi Build(Transform root, string kind, PlayerTask any, NormalPlayerTask norm, int step)
    {
        var ui = new AtlasTaskUi { _root = root, _kind = kind };
        string title = Title(kind, any);
        var top = Group(root, "AtlasTaskUi_plaque", PlaqueAt);
        if (!string.IsNullOrEmpty(title))
        {
            AtlasTaskKit.Sprite(top, "task_ui_plaque.png", 100f, Vector2.zero, Order);
            var t = MatchKit.Text(top, Vector2.zero, title, 3f, Ink, Order + 1);
            t.text = title;                                         // nicht noch einmal ueber TaskText
            t.enableAutoSizing = true;
            t.fontSizeMin = 1.2f;
            t.fontSizeMax = 3f;
            t.rectTransform.sizeDelta = new Vector2(3.7f, 0.44f);  // Schriftfeld 388 x 48 px mit Rand
        }

        // Schrittpunkte: nur bei mehrstufigen Tasks mit sichtbarem Zaehler, und nur wenn der Task zu diesem Minispiel gehoert
        int steps = 0;
        var d = AtlasMuseumBuilder.Active || AtlasMuseumBuilder.Building ? AtlasMuseumBuilder.D : null;
        if (d != null && norm != null && d.CustomTasks.TryGetValue(norm.TaskType, out var own) && own == kind
            && AtlasMinigame.StepsVisible(norm) && norm.MaxStep >= 2 && norm.MaxStep <= MaxDots)
            steps = norm.MaxStep;
        // Fuel-Stationen: ein Punkt je Besuch (Kanister und Motor je Schritt), step ist hier der Stationszaehler Data[1]
        if (steps > 0 && AtlasMinigame.IsFuelStation(kind, norm)) steps = norm.MaxStep * 2 <= MaxDots ? norm.MaxStep * 2 : 0;
        if (steps > 0)
        {
            int done = Mathf.Clamp(step, 0, steps);
            ui._dotOn = AtlasAssets.TaskSprite("task_ui_dot_on.png", 100f, new Vector2(0.5f, 0.5f));
            var row = Group(root, "AtlasTaskUi_steps", new Vector2(0f, BarY), DotScale);
            for (int i = 0; i < steps; i++)
                ui._dots.Add(AtlasTaskKit.Sprite(row, i < done ? "task_ui_dot_on.png" : "task_ui_dot_off.png", 100f,
                    new Vector2((DotX0 + i * DotDx) / DotScale, 0f), Order));
            ui._cur = done < steps ? done : -1;
        }

        var bar = Group(root, "AtlasTaskUi_bar", new Vector2(steps > 0 ? BarShift : 0f, BarY));
        AtlasTaskKit.Sprite(bar, "task_ui_bar.png", 100f, Vector2.zero, Order);
        ui._fill = AtlasTaskKit.Sprite(bar, "task_ui_bar_fill.png", 100f, new Vector2(FillX0, 0f), Order + 1, new Vector2(0f, 0.5f));
        ui._fill.transform.localScale = new Vector3(0f, 1f, 1f);

        ui._stamp = AtlasTaskKit.Sprite(root, "task_ui_stamp.png", 100f, StampAt, Order + 20);
        ui._stamp.transform.localEulerAngles = new Vector3(0f, 0f, -12f);
        ui._stamp.gameObject.SetActive(false);

        if (AtlasMapShot.AutotestRun)
            AtlasPlugin.Logger.LogInfo($"[Atlas/Task] ui {kind}: title '{title}', steps {(steps > 0 ? $"{Mathf.Clamp(step, 0, steps)}/{steps}" : "none")}");
        return ui;
    }

    private static Transform Group(Transform root, string name, Vector2 at, float scale = Scale)
    {
        var go = new GameObject(name) { layer = 5 };
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(at.x, at.y, 0f);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        return go.transform;
    }

    /// <summary>Titel in der Schreibweise der Minispiel-Texte (Grossbuchstaben). Reihenfolge: eigener Kartentext
    /// "&lt;kind&gt;:TITLE" (TaskText), Task-Name der Karte (TaskNames zum TaskType des Tasks, sonst zum TaskType, der
    /// dieses Minispiel nutzt), Name der Vanilla-Krise, feste Namen der Stationen ohne eigenen Task.</summary>
    internal static string Title(string kind, PlayerTask task)
    {
        var d = AtlasMuseumBuilder.Active || AtlasMuseumBuilder.Building ? AtlasMuseumBuilder.D : null;
        if (d != null)
        {
            string own = AtlasTaskKit.T("TITLE");
            if (own != "TITLE" && !string.IsNullOrEmpty(own)) return own.ToUpperInvariant();
            TaskTypes? type = null;
            if (task != null && d.CustomTasks.TryGetValue(task.TaskType, out var k) && k == kind) type = task.TaskType;
            if (type == null) foreach (var kv in d.CustomTasks) if (kv.Value == kind) { type = kv.Key; break; }
            if (type != null && d.TaskNames.TryGetValue(type.Value, out var n) && !string.IsNullOrEmpty(n)) return n.ToUpperInvariant();
        }
        foreach (var c in AtlasVanillaCrisis.Defs)
            if (c.Kinds != null && Array.IndexOf(c.Kinds, kind) >= 0 && !string.IsNullOrEmpty(c.Title)) return c.Title.ToUpperInvariant();
        return kind switch
        {
            "ticketpunch" => "CONDUCTOR'S ROUND",
            "brakelever" or "handbrake" => "RUNAWAY TRAIN",
            "hatchcrank" => "SMOKE IN THE CARS",
            "rexmusic" or "rexlight" => "REX AWAKE",
            "sawlog" => "FALLEN TREE",
            "spirit" => "SPIRIT BOARD",
            _ => "",
        };
    }

    /// <summary>Ein Frame: done = Schritt geschafft (Stempel), ended = keine Eingabe mehr (Wackeln aus).</summary>
    public void Tick(float dt, float progress, bool done, int errors, bool ended)
    {
        if (done && _stampT < 0f) Finish();
        _clock += dt;                                           // eigene Uhr statt Time.time (ein Il2Cpp-Aufruf weniger je Frame)
        _shown = Mathf.MoveTowards(_shown, done ? 1f : Mathf.Clamp01(progress), dt * 2f);
        if (_fill != null) _fill.transform.localScale = Fast.V3(_shown * FillW, 1f, 1f);

        if (_cur >= 0 && _cur < _dots.Count && _dots[_cur] != null)
        {
            // der laufende Schritt atmet; beim Abschluss springt er gefuellt auf
            float s = _stampT < 0f ? 1f + 0.12f * Mathf.Sin(_clock * 5f) : Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(_stampT / 0.2f));
            _dots[_cur].transform.localScale = Fast.V3(s, s, 1f);
        }

        if (_stampT >= 0f && _stamp != null)
        {
            _stampT += dt;
            float k = Mathf.Clamp01(_stampT / StampIn);
            float e = 1f - (1f - k) * (1f - k);
            float s = Mathf.Lerp(1.8f, 1f, e) * StampScale;
            _stamp.transform.localScale = Fast.V3(s, s, 1f);
            _stamp.color = Fast.Rgba(1f, 1f, 1f, k);
        }

        if (errors > _errSeen)
        {
            _errSeen = errors;
            if (AtlasMapShot.AutotestRun) AtlasPlugin.Logger.LogInfo($"[Atlas/Task] ui {_kind}: wrong input #{errors}");
            // Brummen auch, wenn der Fehler das Minispiel schliesst (Probe verworfen); Wackeln nur bei laufender Eingabe
            if (!done) Play("err", 0.55f);
            if (!ended && !done && !CalmEffects.On) _shakeT = ShakeSecs;
        }
        var off = Fast.Zero3;
        if (_shakeT > 0f && !ended)
        {
            _shakeT -= dt;
            float a = 0.09f * Mathf.Clamp01(_shakeT / ShakeSecs);
            off = Fast.V3(Mathf.Sin(_clock * 62f) * a, 0f, 0f);
        }
        else _shakeT = 0f;
        Shift(off);
    }

    /// <summary>Anzeige aufgeben (Fehler): das Minispiel steht wieder an seinem Platz.</summary>
    public void Drop() { try { Shift(Fast.Zero3); } catch { } }

    // Nur den eigenen Versatz zuruecknehmen, nie die Lage setzen: die Oeffnungs-/Schliessanimation bewegt dasselbe Objekt.
    private void Shift(Vector3 off)
    {
        if (_root == null || off == _shakeOff) return;
        _root.localPosition += off - _shakeOff;
        _shakeOff = off;
    }

    private void Finish()
    {
        _stampT = 0f;
        if (_stamp != null)
        {
            _stamp.transform.localScale = Fast.One3 * 1.8f * StampScale;
            _stamp.color = Fast.Rgba(1f, 1f, 1f, 0f);
            _stamp.gameObject.SetActive(true);
        }
        if (_cur >= 0 && _cur < _dots.Count && _dots[_cur] != null && _dotOn != null) _dots[_cur].sprite = _dotOn;
        Play("stamp", 0.6f);
        Play("ok", 0.45f);
    }

    // ---- Toene: kurz, synthetisch, einmal erzeugt (wie AtlasWeatherFx)

    private const int Rate = 22050;
    private static readonly Dictionary<string, AudioClip> Clips = new();

    private static void Play(string name, float vol)
    {
        try
        {
            if (SoundManager.Instance == null) return;
            if (!Clips.TryGetValue(name, out var c) || c == null)
            {
                c = name is "ok" or "stamp" ? AtlasSfx.Clip("task_" + name) : null;   // Fehlerton bleibt der alte
                if (c == null)
                {
                    float[] s = name switch { "ok" => Ok(), "stamp" => Stamp(), _ => Err() };
                    c = AudioClip.Create("atlas_taskui_" + name, s.Length, 1, Rate, false);
                    c.hideFlags |= HideFlags.HideAndDontSave;
                    ClipFill.SetData(c, s, 1);
                }
                Clips[name] = c;
            }
            SoundManager.Instance.PlaySound(c, false, vol);
        }
        catch { }
    }

    /// <summary>Zwei helle Glockentoene aufwaerts (Quinte).</summary>
    private static float[] Ok()
    {
        int n = (int)(Rate * 0.55f);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate, v = Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * Mathf.Exp(-t * 7f) * 0.32f;
            if (t > 0.09f) { float u = t - 0.09f; v += Mathf.Sin(2f * Mathf.PI * 1568f * u) * Mathf.Exp(-u * 6f) * 0.3f; }
            s[i] = v * Mathf.Min(1f, t * 300f);
        }
        return s;
    }

    /// <summary>Dumpfer Stempelschlag: kurzer Rauschanschlag ueber tiefem Ton.</summary>
    private static float[] Stamp()
    {
        int n = (int)(Rate * 0.18f);
        var s = new float[n];
        var rnd = new System.Random(5);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float noise = (float)(rnd.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f) * 0.5f;
            s[i] = noise + Mathf.Sin(2f * Mathf.PI * (140f - 160f * t) * t) * Mathf.Exp(-t * 22f) * 0.6f;
        }
        return s;
    }

    /// <summary>Zwei kurze tiefe Summer.</summary>
    private static float[] Err()
    {
        int n = (int)(Rate * 0.24f);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            bool on = t < 0.09f || (t > 0.13f && t < 0.22f);
            float sq = Mathf.Sin(2f * Mathf.PI * 155f * t) > 0f ? 1f : -1f;
            s[i] = on ? (sq * 0.16f + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.08f) : 0f;
        }
        return s;
    }
}

// ============================================================ Rubbeln: Dust the Skeleton

internal sealed class DustMechanic : IAtlasMechanic
{
    public string Name => "dust";
    const int W = 280, H = 150;              // Staubschicht in Pixeln
    const float PPU = 50f;                   // -> 5,6 x 3,0 Einheiten
    const float Radius = 22f;                // Pinsel in Pixeln
    const float Goal = 0.95f;
    static readonly Vector2 Center = new(0f, -0.1f);

    private Texture2D _tex;
    private Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> _pix;
    private int _dusty, _total;
    private bool _dirty;
    private Vector2? _last;
    private SpriteRenderer _dino, _brush;
    public float Progress => _total == 0 ? 1f : 1f - (float)_dusty / _total;
    public bool Done { get; private set; }

    // The dust image comes from the asset repo; until it is there (download running or failed) a plain
    // grey layer stands in, so the task can still be done (audit 21.10.: a null texture threw and the
    // minigame closed, the task stayed open for the whole round).
    private static Texture2D FallbackDust()
    {
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        var px = new Color32[W * H];
        var rnd = new System.Random(7);
        for (int i = 0; i < px.Length; i++)
        {
            byte g = (byte)(150 + rnd.Next(40));
            px[i] = Fast.C32(g, (byte)(g - 12), (byte)(g - 28), 210);
        }
        Fast.Pixels(t, px);
        t.Apply();
        return t;
    }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_museum_panel.png", 100f, Vector2.zero, 0);
        _dino = AtlasTaskKit.Sprite(root, "task_museum_dino.png", 100f, Center, 1);
        _dino.color = new Color(0.86f, 0.86f, 0.86f);
        _tex = AtlasAssets.TaskTextureCopy("task_museum_dust.png") ?? FallbackDust();
        _tex.filterMode = FilterMode.Bilinear;
        _tex.wrapMode = TextureWrapMode.Clamp;
        _pix = _tex.GetPixels32();
        for (int i = 0; i < _pix.Length; i++) if (_pix[i].a > 60) _total++;
        _dusty = _total;
        var go = new GameObject("dust") { layer = 5 };
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(Center.x, Center.y, -0.02f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Sprite.Create(_tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU);
        sr.sortingOrder = 2;
        _brush = AtlasTaskKit.Sprite(root, "task_brush.png", 100f, Vector2.zero, 10, new Vector2(0.3f, 0.27f));
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        var bt = _brush.transform;
        bt.localPosition = Fast.V3(mouse.x, mouse.y, bt.localPosition.z);
        bt.localEulerAngles = Fast.V3(0, 0, down ? -12f + Mathf.Sin(Time.time * 30f) * 6f : 0f);
        if (Done) return;
        if (down)
        {
            // Lokal -> Pixel der Staubschicht (Pixel 0,0 = links unten)
            var p = Fast.V2((mouse.x - Center.x) * PPU + W / 2f, (mouse.y - Center.y) * PPU + H / 2f);
            if (_last.HasValue)
            {
                var a = _last.Value;
                float len = Fast.Dist(a, p);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / (Radius * 0.4f)));
                for (int i = 1; i <= n; i++) Stamp(Vector2.Lerp(a, p, i / (float)n));
            }
            else Stamp(p);
            _last = p;
        }
        else _last = null;
        if (_dirty) { _tex.SetPixels32(_pix); _tex.Apply(false); _dirty = false; }
        if (Progress >= Goal)
        {
            Done = true;
            _dino.color = Fast.White;                                  // die Knochen glaenzen auf
            _dino.transform.localScale = Fast.One3 * 1.03f;
        }
    }

    private void Stamp(Vector2 c)
    {
        int x0 = Mathf.Max(0, (int)(c.x - Radius)), x1 = Mathf.Min(W - 1, (int)(c.x + Radius));
        int y0 = Mathf.Max(0, (int)(c.y - Radius)), y1 = Mathf.Min(H - 1, (int)(c.y + Radius));
        float r2 = Radius * Radius;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x - c.x, dy = y - c.y, d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                int i = y * W + x;
                var px = _pix[i];
                if (px.a == 0) continue;
                float f = Mathf.Sqrt(d2) / Radius;                      // weicher Rand
                byte na = f < 0.65f ? (byte)0 : (byte)Mathf.Min(px.a, px.a * (f - 0.65f) / 0.35f);
                if (na == px.a) continue;
                if (px.a > 60 && na <= 60) _dusty--;
                px.a = na;
                _pix[i] = px;
                _dirty = true;
            }
    }

    // Autotest: Zickzack ueber die Schicht, wie ein Spieler, der Bahn um Bahn wischt
    private float _st;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _st += dt;
        float w = W / PPU, h = H / PPU;
        float lanes = 6f, speed = 1.25f;                       // Bahnen pro Durchgang, Bahnen pro Sekunde
        float t = _st * speed;
        int lane = (int)t % (int)lanes;
        float u = t - Mathf.Floor(t);
        float x = (lane % 2 == 0 ? u : 1f - u) * (w + 0.4f) - (w + 0.4f) / 2f;
        float y = h / 2f - (lane + 0.5f) * h / lanes + ((int)(t / lanes) % 2) * h / (lanes * 2f);
        mouse = Fast.V2(x, y) + Center;
        down = true;
    }

    public void Dispose()
    {
        if (_tex != null) Object.Destroy(_tex);
    }
}

// ============================================================ Takt: Prime the Pump

internal sealed class PumpMechanic : IAtlasMechanic
{
    public string Name => "pump";
    const int Stages = 3;
    const float Gain = 1f / 6f;                 // sechs saubere Zuege pro Stufe
    const float TooFast = 0.42f, TooSlow = 1.05f, Beat = 0.7f;
    const float Up = 22f, DownA = -28f;
    static readonly Vector2 Pivot = new(-1.4f, 1.42f);
    static readonly Vector2 GaugeC = new(2.3f, 1.1f);
    const float Lever = 2.66f;

    private Transform _handle, _needle;
    private SpriteRenderer _gauge, _water, _beat;
    private readonly List<SpriteRenderer> _lamps = new();
    private Sprite _lampOn;
    private float _angle = Up, _p, _shownP, _sinceStroke = 99f, _red, _waterA, _beatT;
    private bool _grab, _armed = true, _first = true;
    private int _stage;
    public float Progress => (_stage + _p) / Stages;
    public bool Done { get; private set; }
    public int Errors { get; private set; }

    public void Build(Transform root, AtlasTaskCtx ctx)
    {
        AtlasTaskKit.Sprite(root, "task_wald_panel.png", 100f, Vector2.zero, 0);
        AtlasTaskKit.Sprite(root, "task_pump_body.png", 100f, new Vector2(-1.4f, -0.1f), 2);
        _water = AtlasTaskKit.Sprite(root, "task_water.png", 100f, new Vector2(-0.24f, 0.05f), 1, new Vector2(10f / 140f, 1f - 12f / 180f));
        _water.color = new Color(1, 1, 1, 0);
        _handle = AtlasTaskKit.Sprite(root, "task_pump_handle.png", 100f, Pivot, 3, new Vector2(24f / 320f, 0.5f)).transform;
        _gauge = AtlasTaskKit.Sprite(root, "task_gauge.png", 100f, GaugeC, 2);
        _gauge.transform.localScale = Vector3.one * 0.82f;              // frei vom Hebel im tiefsten Punkt
        _needle = AtlasTaskKit.Sprite(root, "task_needle.png", 100f, GaugeC, 3, new Vector2(8f / 120f, 0.5f)).transform;
        _needle.localScale = Vector3.one * 0.82f;
        _lampOn = AtlasAssets.TaskSprite("task_lamp_on.png", 100f, new Vector2(0.5f, 0.5f));
        for (int i = 0; i < Stages; i++)
            _lamps.Add(AtlasTaskKit.Sprite(root, "task_lamp_off.png", 100f, new Vector2(1.0f + i * 0.8f, -1.65f), 2));
        _beat = AtlasTaskKit.Sprite(root, "task_lamp_on.png", 100f, new Vector2(0.2f, -1.65f), 2);
        _beat.transform.localScale = Vector3.one * 0.7f;
        Apply();
    }

    private Vector2 Tip(float angle)
    {
        float a = angle * Mathf.Deg2Rad;
        return Pivot + Fast.V2(Mathf.Cos(a), Mathf.Sin(a)) * Lever;
    }

    public void Tick(float dt, Vector2 mouse, bool down, bool pressed)
    {
        _sinceStroke += dt;
        if (pressed)
        {
            // den Hebel irgendwo zwischen Mitte und Griff fassen
            var tip = Tip(_angle);
            var mid = Vector2.Lerp(Pivot, tip, 0.35f);
            _grab = DistToSegment(mouse, mid, tip) < 0.45f;
        }
        if (!down) _grab = false;

        if (_grab)
        {
            var d = mouse - Pivot;
            float target = Mathf.Clamp(Mathf.Atan2(d.y, Mathf.Max(0.3f, d.x)) * Mathf.Rad2Deg, DownA, Up);
            _angle = Mathf.MoveTowards(_angle, target, 600f * dt);
        }
        else _angle = Mathf.MoveTowards(_angle, Up, 160f * dt);          // Feder zieht hoch

        if (_angle >= Up - 6f) _armed = true;
        if (_armed && _angle <= DownA + 3f) { _armed = false; Stroke(); }

        // ohne Zuege faellt der Druck langsam
        if (_sinceStroke > 1.3f) _p = Mathf.Max(0f, _p - 0.1f * dt);
        _red = Mathf.Max(0f, _red - dt * 2.5f);
        _waterA = Mathf.Max(0f, _waterA - dt * 2.2f);
        _beatT += dt;
        _shownP = Mathf.MoveTowards(_shownP, _p, dt * 1.6f);
        Apply();
    }

    private void Stroke()
    {
        float iv = _sinceStroke;
        _sinceStroke = 0f;
        _beatT = 0f;                                                     // Taktlampe folgt dem Spieler
        if (_first || iv > TooSlow) { _first = false; _p += Gain * 0.5f; _waterA = 0.35f; }
        else if (iv < TooFast) { _p = Mathf.Max(0f, _p - 0.18f); _red = 1f; Errors++; }   // Ueberdruck
        else { _p += Gain; _waterA = 0.8f; }
        if (_p >= 1f)
        {
            _lamps[_stage].sprite = _lampOn;
            _stage++;
            _p = 0f; _shownP = 0f; _first = true; _waterA = 1.4f;
            if (_stage >= Stages) Done = true;
        }
    }

    private void Apply()
    {
        _handle.localEulerAngles = Fast.V3(0, 0, _angle);
        float shake = _red > 0f ? Mathf.Sin(Time.time * 70f) * 6f * _red : 0f;
        _needle.localEulerAngles = Fast.V3(0, 0, 210f - _shownP * 240f + shake);
        _gauge.color = Color.Lerp(Fast.White, Fast.Rgba(1f, 0.55f, 0.5f), _red);
        _water.color = Fast.Rgba(1, 1, 1, Mathf.Clamp01(_waterA));
        // Taktlampe: blinkt im idealen Takt nach dem letzten Zug
        float ph = (_beatT % Beat) / Beat;
        _beat.color = Fast.Rgba(1f, 0.75f, 0.3f, ph < 0.18f ? 1f : 0.25f);
    }

    private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
        return Fast.Dist(p, a + ab * t);
    }

    // Autotest: Griff fassen, in 0,25 s runter, loslassen, im Takt von 0,7 s wiederholen
    private float _st;
    public void Simulate(float dt, out Vector2 mouse, out bool down)
    {
        _st += dt;
        float ph = _st % Beat;
        var grip = Tip(Up);
        if (ph < 0.3f)
        {
            float k = Mathf.Clamp01(ph / 0.25f);
            float a = Mathf.Lerp(Up, DownA - 8f, k);
            mouse = Tip(a) - (Tip(a) - Pivot).normalized * 0.2f;
            down = ph > 0.02f;
        }
        else { mouse = grip; down = false; }
    }

    public void Dispose() { }
}
