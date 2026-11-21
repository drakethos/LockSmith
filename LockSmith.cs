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
    [BepInDependency(CustomizeLibsPlugin.GUID)]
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
            // Defensive host: patch classes are applied one by one, runtime errors are attributed to the mod that
            // threw them, and BepInEx/DrakeMods-compat-report.txt lists which other mods touch the same methods.
            var guard = global::LockSmith.Defense.ModGuard.Create(ModName, GUID, Version, typeof(LockSmith).Assembly, _harmony, Logger);
            guard.ReportTo = "the mod's Hexium page (https://valheim.hexium.gg/mods/DrakeMods/LockSmith, Threads tab) or drakethos@gmail.com";
            guard.PatchAll();
            // One-liner: scan optional ward/cheat mods and apply their soft patches.
            guard.Try("soft-dependency compat modules", () => CompatibilityManager.Initialize(_harmony));
            guard.Arm();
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
