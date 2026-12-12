"""Freeplay-Test mit normalem Spielstart und Wiederherstellung im finally-Block."""
import csv
import ctypes
import hashlib
import io
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import threading
import time

import maptest_cfg

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parent.parent
# Optional (seit 11.12.2026, Winter-Werkzeuge): MAPTEST_GAME = eigene Spielkopie statt des Spielordners des Users. Dann
# zaehlen nur Spielprozesse aus dieser Kopie (andere Kopien und das Spiel des Users laufen daneben weiter).
# MAPTEST_APPDATA_EXTERN=1: AppData sichert und prueft der Aufrufer (mehrere Laeufe gleichzeitig), hier nicht.
# ATLAS_DLL: Atlas-DLL aus einem anderen Ordner (Kopie des Baus fuer genau diesen Lauf). Ohne die Variablen wie bisher.
GAME = Path(os.environ.get("MAPTEST_GAME") or __import__("os").path.expandvars(r"%USERPROFILE%/Downloads/Among Us - 4.7.0/Among Us - 4.7.0"))
OWN_COPY = bool(os.environ.get("MAPTEST_GAME"))
APPDATA_EXTERN = os.environ.get("MAPTEST_APPDATA_EXTERN") == "1"


def exe_path(pid):
    kernel = ctypes.windll.kernel32
    kernel.OpenProcess.restype = ctypes.c_void_p
    handle = kernel.OpenProcess(0x1000, False, pid)
    if not handle:
        return ""
    try:
        buf = ctypes.create_unicode_buffer(32768)
        size = ctypes.c_ulong(32768)
        return buf.value if kernel.QueryFullProcessImageNameW(ctypes.c_void_p(handle), 0, buf, ctypes.byref(size)) else ""
    finally:
        kernel.CloseHandle(ctypes.c_void_p(handle))


def running():
    result = subprocess.run(["tasklist", "/FO", "CSV", "/NH"], capture_output=True, text=True, check=True)
    rows = [row for row in csv.reader(io.StringIO(result.stdout)) if row and row[0].lower() == "among us.exe"]
    if not OWN_COPY:
        return bool(rows)
    base = os.path.normcase(os.path.abspath(GAME)) + os.sep
    return any(os.path.normcase(exe_path(int(row[1]))).startswith(base) for row in rows)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest() if path.exists() else None


# Seit 11.12.2026 (User: das Spiel darf nur in einem minimierten Fenster gestartet werden): das Testspiel startet minimiert
# und ohne den Fokus zu nehmen (wie eine Verknuepfung mit "Ausfuehren: Minimiert", keine Startparameter). Ein Waechter
# minimiert jedes sichtbare Fenster des Prozesses wieder, falls das Spiel sich selbst zeigt, und gibt den Fokus an das
# Fenster zurueck, das vorher vorn war. MAPTEST_SICHTBAR=1 schaltet beides ab: nur nach Absprache mit dem User.
#
# Erster Lauf (11.12., 23:39): minimiert allein reicht nicht. Das Spiel zeigt sein Fenster beim Laden selbst (Vollbild ohne
# Rahmen) und verarbeitet danach rund 25 s keine Fensternachrichten: so lange stand es sichtbar da, 124 Versuche des
# Waechters blieben liegen. Deshalb MAPTEST_FENSTER:
#   desktop  (Standard) das Spiel startet auf einem eigenen, unsichtbaren Windows-Desktop ("WinterTest"). Auf dem Desktop
#            des Users gibt es dann gar kein Fenster, keinen Eintrag in der Taskleiste und keinen Fokuswechsel.
#   min      minimiert mit Waechter wie oben (Fenster in der Taskleiste, beim Laden kurz sichtbar)
#   sichtbar wie frueher (auch MAPTEST_SICHTBAR=1)
VISIBLE = os.environ.get("MAPTEST_SICHTBAR") == "1" or os.environ.get("MAPTEST_FENSTER") == "sichtbar"
HIDDEN_DESKTOP = not VISIBLE and os.environ.get("MAPTEST_FENSTER", "desktop") == "desktop"
DESKTOP_NAME = "WinterTest"
SW_SHOWMINNOACTIVE = 7


class _StartupInfo(ctypes.Structure):
    _fields_ = [("cb", ctypes.c_ulong), ("lpReserved", ctypes.c_wchar_p), ("lpDesktop", ctypes.c_wchar_p),
                ("lpTitle", ctypes.c_wchar_p), ("dwX", ctypes.c_ulong), ("dwY", ctypes.c_ulong),
                ("dwXSize", ctypes.c_ulong), ("dwYSize", ctypes.c_ulong), ("dwXCountChars", ctypes.c_ulong),
                ("dwYCountChars", ctypes.c_ulong), ("dwFillAttribute", ctypes.c_ulong), ("dwFlags", ctypes.c_ulong),
                ("wShowWindow", ctypes.c_ushort), ("cbReserved2", ctypes.c_ushort), ("lpReserved2", ctypes.c_void_p),
                ("hStdInput", ctypes.c_void_p), ("hStdOutput", ctypes.c_void_p), ("hStdError", ctypes.c_void_p)]


class _ProcessInfo(ctypes.Structure):
    _fields_ = [("hProcess", ctypes.c_void_p), ("hThread", ctypes.c_void_p),
                ("dwProcessId", ctypes.c_ulong), ("dwThreadId", ctypes.c_ulong)]


class _DesktopProcess:
    """Kleinster Ersatz fuer subprocess.Popen (pid, poll, wait, terminate) fuer den Start ueber CreateProcessW. Haelt den
    Desktop offen, solange das Spiel laeuft (ohne offenen Griff und ohne Prozess raeumt Windows ihn ab)."""

    def __init__(self, handle, pid, desktop):
        self.handle, self.pid, self.desktop, self.code = handle, pid, desktop, None
        self.kernel = ctypes.windll.kernel32

    def poll(self):
        if self.code is None and self.kernel.WaitForSingleObject(ctypes.c_void_p(self.handle), 0) == 0:
            code = ctypes.c_ulong(0)
            self.kernel.GetExitCodeProcess(ctypes.c_void_p(self.handle), ctypes.byref(code))
            self.code = code.value
            self.kernel.CloseHandle(ctypes.c_void_p(self.handle))
            ctypes.windll.user32.CloseDesktop(ctypes.c_void_p(self.desktop))
        return self.code

    def wait(self, timeout=None):
        end = None if timeout is None else time.monotonic() + timeout
        while self.poll() is None:
            if end is not None and time.monotonic() >= end:
                raise subprocess.TimeoutExpired("Among Us.exe", timeout)
            time.sleep(0.1)
        return self.code

    def terminate(self):
        if self.poll() is None:
            self.kernel.TerminateProcess(ctypes.c_void_p(self.handle), 1)


def start_on_hidden_desktop():
    user, kernel = ctypes.windll.user32, ctypes.windll.kernel32
    user.CreateDesktopW.restype = ctypes.c_void_p
    # GENERIC_ALL; gibt es den Desktop schon (zweiter Platz laeuft), oeffnet CreateDesktop ihn
    desktop = user.CreateDesktopW(DESKTOP_NAME, None, None, 0, 0x10000000, None)
    if not desktop:
        raise OSError(f"CreateDesktop fehlgeschlagen ({ctypes.GetLastError()})")
    info = _StartupInfo()
    info.cb = ctypes.sizeof(info)
    info.lpDesktop = "WinSta0\\" + DESKTOP_NAME
    made = _ProcessInfo()
    exe = str(GAME / "Among Us.exe")
    ok = kernel.CreateProcessW(exe, ctypes.create_unicode_buffer(f'"{exe}"'), None, None, False, 0, None, str(GAME),
                               ctypes.byref(info), ctypes.byref(made))
    if not ok:
        error = ctypes.GetLastError()
        user.CloseDesktop(ctypes.c_void_p(desktop))
        raise OSError(f"CreateProcess fehlgeschlagen ({error})")
    kernel.CloseHandle(ctypes.c_void_p(made.hThread))
    return _DesktopProcess(made.hProcess, made.dwProcessId, desktop)


def start_game():
    if VISIBLE:
        return subprocess.Popen([str(GAME / "Among Us.exe")], cwd=GAME)
    if HIDDEN_DESKTOP:
        return start_on_hidden_desktop()
    info = subprocess.STARTUPINFO()
    info.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    info.wShowWindow = SW_SHOWMINNOACTIVE
    return subprocess.Popen([str(GAME / "Among Us.exe")], cwd=GAME, startupinfo=info)


class Minimizer(threading.Thread):
    """Haelt alle Fenster des Testspiels minimiert. shown zaehlt, wie oft ein Fenster sichtbar war und zurueckgelegt wurde."""

    def __init__(self, pid):
        super().__init__(daemon=True)
        self.pid, self.shown, self.done = pid, 0, threading.Event()
        user = ctypes.windll.user32
        user.GetForegroundWindow.restype = ctypes.c_void_p
        self.front = user.GetForegroundWindow()

    def run(self):
        user = ctypes.windll.user32
        proc = ctypes.WINFUNCTYPE(ctypes.c_bool, ctypes.c_void_p, ctypes.c_void_p)
        found = []

        def each(hwnd, _):
            owner = ctypes.c_ulong(0)
            user.GetWindowThreadProcessId(ctypes.c_void_p(hwnd), ctypes.byref(owner))
            if owner.value == self.pid and user.IsWindowVisible(ctypes.c_void_p(hwnd)) and not user.IsIconic(ctypes.c_void_p(hwnd)):
                found.append(hwnd)
            return True

        callback = proc(each)
        while not self.done.is_set():
            found.clear()
            try:
                user.EnumWindows(callback, 0)
                for hwnd in found:
                    was_front = user.GetForegroundWindow() == hwnd
                    user.ShowWindowAsync(ctypes.c_void_p(hwnd), SW_SHOWMINNOACTIVE)
                    self.shown += 1
                    if was_front and self.front:
                        user.SetForegroundWindow(ctypes.c_void_p(self.front))
                if not found:
                    now = user.GetForegroundWindow()
                    if now:
                        owner = ctypes.c_ulong(0)
                        user.GetWindowThreadProcessId(ctypes.c_void_p(now), ctypes.byref(owner))
                        if owner.value != self.pid:
                            self.front = now          # der User hat inzwischen ein anderes Fenster vorn
            except Exception:
                pass
            self.done.wait(0.2)

    def end(self):
        self.done.set()


def main(args):
    mp, task, wait = args[0], args[1] if len(args) > 1 else "colliders", float(args[2]) if len(args) > 2 else 80
    if running():
        print("Among Us laeuft schon. Abbruch ohne Aenderungen.", flush=True)
        return 3
    out = Path(os.environ.get("OUTDIR", HERE / "_out" / "maptest")).resolve()
    audit = PROJECT.parent / "Audits/2026-11-17/atlas_merge"
    if not (out.is_relative_to(PROJECT) or out.is_relative_to(audit.resolve())):
        raise ValueError("OUTDIR muss im Projekt oder im freigegebenen Auditordner liegen")
    out.mkdir(parents=True, exist_ok=True)
    backup = out / f"_backup_{os.getpid()}"
    backup.mkdir()
    plugins, config = GAME / "BepInEx/plugins", GAME / "BepInEx/config"
    sources = {
        plugins / "UnknownsAtlas.dll": Path(os.environ.get("ATLAS_DLL") or PROJECT / "bin/Release/net6.0/UnknownsAtlas.dll"),
    }
    # Optional: weitere frisch gebaute DLLs fuer den Lauf (EXTRA_DLLS, mit ";" getrennt), z. B. eine Mod, die eigene Karten
    # anmeldet. Sie werden unter ihrem Dateinamen eingelegt und wie die Atlas-DLL gesichert und zurueckgelegt.
    for extra in filter(None, os.environ.get("EXTRA_DLLS", "").split(";")):
        sources[plugins / Path(extra).name] = Path(extra)
    config_before ={p.relative_to(config).as_posix(): digest(p) for p in config.rglob("*") if p.is_file()}
    shutil.copytree(config, backup / "config")
    configs = []
    log = GAME / "BepInEx/LogOutput.log"
    originals = {path: digest(path) for path in [*sources, *configs, log]}
    for path, sha in originals.items():
        if sha is not None:
            shutil.copy2(path, backup / path.name)
    shots = GAME / "AtlasShots"
    asset_cache = GAME / "BepInEx/atlas-assets"
    appdata = Path(os.environ["USERPROFILE"]) / "AppData/LocalLow/Innersloth/Among Us"
    app_before = {} if APPDATA_EXTERN else {p.name: digest(p) for p in appdata.iterdir() if p.is_file()}
    (backup / "appdata").mkdir()
    for name in app_before:
        shutil.copy2(appdata / name, backup / "appdata" / name)
    # Der lokale Download soll mit leerem Cache erfolgen; Nutzerdaten bleiben separat gesichert.
    cache_before = {p.relative_to(asset_cache).as_posix(): digest(p) for p in asset_cache.rglob("*") if p.is_file()}
    shots_before = {p.relative_to(shots).as_posix(): digest(p) for p in shots.rglob("*") if p.is_file()}
    moved_cache = False
    process = None
    keeper = None
    moved_shots = False
    modified = False
    status = 1
    try:
        for source in sources.values():
            if not source.is_file():
                raise FileNotFoundError(source)
        if running():
            return 3
        modified = True
        if asset_cache.exists():
            shutil.move(str(asset_cache), str(backup / "atlas-assets_user"))
            moved_cache = True
        if os.environ.get("PREFILL_CACHE"):
            # Optional: Cache vorab aus einem Ordner fuellen (z. B. UnknownsAtlas-Assets/files), damit grosse Pakete
            # wie der Vorspann beim Test schon da sind; der Store prueft sie trotzdem gegen den Katalog.
            shutil.copytree(os.environ["PREFILL_CACHE"], asset_cache)
        if shots.exists():
            # Spiel und Arbeitskopie liegen auf verschiedenen Laufwerken.
            shutil.move(str(shots), str(backup / "AtlasShots_user"))
            moved_shots = True
        for target, source in sources.items():
            shutil.copy2(source, target)
        overrides = os.environ.get("EXTRA", "").split()
        if os.environ.get("ASSET_SOURCE"):
            overrides.append("Assets.Download source=" + os.environ["ASSET_SOURCE"])
        maptest_cfg.main([str(config), mp, task, *overrides])
        log.unlink(missing_ok=True)
        if running():
            raise RuntimeError("Among Us wurde inzwischen extern gestartet; kein eigener Start")
        # Normaler Start ohne Parameter oder veraenderte Prozessumgebung.
        (out / "tasklist_before_start.txt").write_text(subprocess.check_output(["tasklist", "/FO", "CSV", "/NH"], text=True), encoding="utf-8")
        process = start_game()
        if not VISIBLE:
            # auch auf dem eigenen Desktop: der Waechter sieht nur Fenster auf dem Desktop des Users und zaehlt so mit,
            # falls doch einmal eines dort auftaucht
            keeper = Minimizer(process.pid)
            keeper.start()
        how = "sichtbar" if VISIBLE else f"auf dem unsichtbaren Desktop {DESKTOP_NAME}" if HIDDEN_DESKTOP else "minimiert"
        print(f"Test gestartet: PID {process.pid}, {how}, DLL aus {sources[plugins / 'UnknownsAtlas.dll'].parent}", flush=True)
        deadline = time.monotonic() + 260
        built = False
        while process.poll() is None and time.monotonic() < deadline:
            if log.exists() and "BUILD DONE" in log.read_text(encoding="utf-8", errors="replace"):
                built = True
                break
            time.sleep(1)
        if not built:
            raise RuntimeError("Kein BUILD DONE im Testlauf")
        deadline = time.monotonic() + wait
        checked = time.monotonic()
        while process.poll() is None and time.monotonic() < deadline:
            time.sleep(0.5)
            # Der Task-Autotest meldet sein Ende selbst: dann nicht die restliche Zeit im Leerlauf stehen (sieht wie ein
            # haengender Test aus), sondern nach ein paar Sekunden fuer die letzten Fotos beenden.
            if time.monotonic() - checked >= 2:
                checked = time.monotonic()
                if log.exists() and "[Atlas/Task] diag: all done" in log.read_text(encoding="utf-8", errors="replace"):
                    print("Autotest meldet 'diag: all done', Lauf endet vorzeitig", flush=True)
                    time.sleep(4)
                    break
        status = 0 if process.poll() is None else 1
    finally:
        errors = []
        if keeper is not None:
            keeper.end()
            print(f"Fenster des Testspiels: {keeper.shown} mal sichtbar gewesen und wieder minimiert", flush=True)
        try:
            if process is not None and process.poll() is None:
                process.terminate()
                process.wait(timeout=20)
            if modified:
                if log.exists():
                    shutil.copy2(log, out / f"{mp}_full.log")
                    maptest_cfg.main(["--log", str(log), str(out / f"{mp}.log")])
                if shots.exists():
                    result_shots = out / f"{mp}_shots"
                    result_shots.mkdir(exist_ok=True)
                    shutil.copytree(shots, result_shots, dirs_exist_ok=True)
                    shutil.rmtree(shots)
        except Exception as error:
            errors.append(str(error))
        finally:
            # Nur der eigene Prozess wird beendet. Bei fremden Starts auf deren Ende warten.
            while running():
                print("Fremder Spielprozess aktiv. Wiederherstellung wartet auf dessen Ende.", flush=True)
                time.sleep(5)
            if moved_cache or asset_cache.exists():
                try:
                    downloads = {p.relative_to(asset_cache).as_posix(): digest(p) for p in asset_cache.rglob("*") if p.is_file()}
                    (out / "downloaded_assets.json").write_text(json.dumps(downloads, indent=2), encoding="utf-8")
                    if asset_cache.exists():
                        shutil.rmtree(asset_cache)
                    if moved_cache:
                        shutil.move(str(backup / "atlas-assets_user"), str(asset_cache))
                except Exception as error:
                    errors.append(str(error))
            if modified and not APPDATA_EXTERN:
                try:
                    for p in appdata.iterdir():
                        if p.is_file() and p.name not in app_before:
                            p.unlink()
                    for name in app_before:
                        shutil.copy2(backup / "appdata" / name, appdata / name)
                except Exception as error:
                    errors.append(str(error))
            if moved_shots:
                try:
                    shutil.move(str(backup / "AtlasShots_user"), str(shots))
                except Exception as error:
                    errors.append(str(error))
            if modified:
                try:
                    for path in config.rglob("*"):
                        if path.is_file() and path.relative_to(config).as_posix() not in config_before:
                            path.unlink()
                    shutil.copytree(backup / "config", config, dirs_exist_ok=True)
                except Exception as error:
                    errors.append(str(error))
                for path, sha in originals.items():
                    try:
                        if sha is None:
                            path.unlink(missing_ok=True)
                        else:
                            shutil.copy2(backup / path.name, path)
                    except Exception as error:
                        errors.append(str(error))
        checks = {str(path): {"before": sha, "after": digest(path)} for path, sha in originals.items()}
        (out / "restore.json").write_text(json.dumps(checks, indent=2), encoding="utf-8")
        if any(row["before"] != row["after"] for row in checks.values()):
            raise RuntimeError(f"RESTORE FEHLER. Sicherung bleibt unter {backup}")
        extra_checks = {
            "configs_identisch": config_before == {p.relative_to(config).as_posix(): digest(p) for p in config.rglob("*") if p.is_file()},
            "appdata_identisch": "extern" if APPDATA_EXTERN else app_before == {p.name: digest(p) for p in appdata.iterdir() if p.is_file()},
            "asset_cache_identisch": cache_before == {p.relative_to(asset_cache).as_posix(): digest(p) for p in asset_cache.rglob("*") if p.is_file()},
            "shots_identisch": shots_before == {p.relative_to(shots).as_posix(): digest(p) for p in shots.rglob("*") if p.is_file()},
            "spiel_laeuft": running(),
        }
        (out / "outer_restore.json").write_text(json.dumps(extra_checks, indent=2), encoding="utf-8")
        if not all(v for k, v in extra_checks.items() if k != "spiel_laeuft") or extra_checks["spiel_laeuft"]:
            errors.append("Aeusserer Wiederherstellungsvergleich fehlgeschlagen")
        if errors:
            raise RuntimeError(f"Test/Nachbereitung fehlgeschlagen: {errors}. Sicherung: {backup}")
        shutil.rmtree(backup)
        print("DLL, Config, Log, Asset-Cache, Bilder und AppData zurueckgelegt und per SHA256 geprueft", flush=True)
    return status


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
