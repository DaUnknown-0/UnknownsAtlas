// Unknown's Atlas - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.

/*
 * The updater of this mod. Check, download, installation and the button in the main menu are in ModUpdater.cs, the file all
 * mods share. The names in here are looked up by reflection (see there) and stay as they are.
 */

using System;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace UnknownsAtlas {
    public class AtlasUpdater : MonoBehaviour {
        public const string RepositoryOwner = "DaUnknown-0";
        public const string RepositoryName = "UnknownsAtlas";
        public const string PluginAssetName = "UnknownsAtlas.dll";

        public static AtlasUpdater Instance { get; private set; }

        public AtlasUpdater(IntPtr ptr) : base(ptr) { }

        private UpdaterCore core;

        public void Awake() {
            if (Instance) Destroy(Instance);
            Instance = this;
            core = new UpdaterCore(this, new UpdaterSetup {
                Repo = RepositoryName, Dll = PluginAssetName, Name = AtlasPlugin.PluginName, Running = AtlasPlugin.Version, Log = AtlasPlugin.Logger,
                ButtonHeight = 0.66f, AnnouncementNumber = 6975
            });
        }

        public void Start() => core.Start();

        public void Update() {
            try { AtlasAssetStore.Tick(); } catch (Exception e) { AtlasPlugin.Logger?.LogWarning($"[Atlas] asset tick: {e.Message}"); }
        }

        // ---- the contract with the Mod Manager (reflection, also from older versions of Forgotten Fixes) ----
        [HideFromIl2Cpp] public bool HasUpdate() => core.HasUpdate;
        [HideFromIl2Cpp] public void TriggerUpdateFromManager() => core.InstallUpdate();
        [HideFromIl2Cpp] public int GetUpdateState() => core.State;
        [HideFromIl2Cpp] public float GetUpdateProgress() => core.Progress;
        [HideFromIl2Cpp] public bool GetCheckCompleted() => core.CheckCompleted;
        [HideFromIl2Cpp] public void TriggerCheckFromManager() => core.Check();
        [HideFromIl2Cpp] public string GetReleaseNotes() => core.ReleaseNotes;
        [HideFromIl2Cpp] public bool HasChannelRelease(bool stable) => core.HasChannelRelease(stable);
        [HideFromIl2Cpp] public void TriggerChannelSwitch(bool stable) => core.InstallChannel(stable);
        [HideFromIl2Cpp] public bool ReleasesLoaded() => core.ReleasesLoaded;
    }
}
