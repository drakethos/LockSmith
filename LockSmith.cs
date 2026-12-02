using System;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using DrakeModsLibs;
using HarmonyLib;
using Jotunn;
using Jotunn.Managers;
using Jotunn.Utils;
using LockSmith.Access;
using LockSmith.Compat;

namespace LockSmith
{
    [BepInPlugin(GUID, ModName, Version)]
    [BepInDependency(Main.ModGuid)]
    // DrakeModsLibs is compiled into this mod. Soft: loads the Libs settings plugin (and an old standalone Libs) first.
    [BepInDependency(CustomizeLibsPlugin.GUID, BepInDependency.DependencyFlags.SoftDependency)]
    // SoftDependency = optional load-order only. Missing plugins do not block LockSmith.
    [BepInDependency(CompatibilityManager.SoftGuids.WardIsLove, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CompatibilityManager.SoftGuids.ProtectiveWards, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CompatibilityManager.SoftGuids.ArcaneWard, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(CompatibilityManager.SoftGuids.DevCommands, BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public partial class LockSmith : BaseUnityPlugin
    {
        public static LockSmith Instance { get; private set; } = null!;

        public static ManualLogSource? Log { get; private set; }

        private readonly Harmony _harmony = new Harmony(GUID);

        private void Awake()
        {
            DrakeModsLibs.DrakeLibs.Attach(this);
            // No DrakeLibs.Use(): this mod needs none of the Libs item patches (UI, sync and piece tabs need none).
            Instance = this;
            Log = Logger;

            // BepInEx rewrites the whole .cfg on every Bind by default: batch them into one save.
            var saveOnSet = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try { LockSmithConfig.Bind(Config, Logger); }
            finally { Config.SaveOnConfigSet = saveOnSet; }
            Config.Save();
            UI.PieceAccessMenu.RegisterInteractClaim();



            PrefabManager.OnVanillaPrefabsAvailable += OnVanillaPrefabs;
            _harmony.PatchAll();
            // One-liner: scan optional ward/cheat mods and apply their soft patches.
            CompatibilityManager.Initialize(_harmony);
            Logger.LogInfo($"{ModName} {Version} Awake.");
        }

        private void Update()
        {
            try
            {
                PieceRpc.Tick();
            }
            catch (Exception ex)
            {
                Logger.LogError($"PieceRpc tick failed: {ex}");
                PieceRpc.Clear();
            }

            try
            {
                PieceMenuLock.Tick();
                UI.PieceAccessMenu.Tick();
                UI.LockWheel.Tick();
                UI.ClipboardKeys.Tick();
            }
            catch (Exception ex)
            {
                Logger.LogError($"LockSmith menu/recipe tick failed: {ex}");
                UI.PieceAccessMenu.Close();
            }
        }

        private void OnVanillaPrefabs()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= OnVanillaPrefabs;
            try
            {
                LockSmithLocalization.Register();
                PublicPieceRegistration.TryRegisterAll("OnVanillaPrefabsAvailable");
            }
            catch (Exception ex)
            {
                Logger.LogError($"LockSmith content registration failed: {ex}");
            }
        }
    }
}
