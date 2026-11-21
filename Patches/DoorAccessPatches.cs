using LockSmith.Access;
using HarmonyLib;
using LockSmith.UI;

namespace LockSmith.Patches;

/// <summary>Thin Door adapters. Logic lives in <see cref="DoorAccessService"/>.</summary>
[HarmonyPatch(typeof(Door))]
public static class DoorAccessPatches
{
    private static bool _loggedHoverFault;
    private static bool _loggedInteractFault;
    private static bool _loggedAwakeFault;

    [HarmonyPostfix]
    [HarmonyPatch(GameHookTargets.DoorAwake)]
    private static void AwakePostfix(Door __instance)
    {
        try
        {
            DoorAccessService.RegisterRpc(__instance);
        }
        catch (System.Exception ex)
        {
            if (_loggedAwakeFault)
                return;
            _loggedAwakeFault = true;
            global::LockSmith.Defense.ModGuard.PatchFailed("Door.Awake RPC register", ex);
        }
    }

    /// <summary>
    /// Prefix: AltPlace+E opens the Lock menu and skips vanilla open.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(GameHookTargets.DoorInteract)]
    private static bool InteractPrefix(
        Door __instance,
        Humanoid character,
        bool hold,
        bool alt,
        ref bool __result,
        ref bool __state)
    {
        __state = false;
        try
        {
            PieceAccessState.SyncGuardStoneFromZdo(__instance);

            if (alt && !hold && LockWheel.TryBegin(__instance, character))
            {
                __result = true;
                return false;
            }

            if (PieceGuestService.TryHandleOptInInteract(__instance, character, hold, alt))
            {
                __result = true;
                return false;
            }

            // Join is open for someone WIL would deny. E already joined above.
            // Do not fall through to vanilla open — WIL-only wards are not PrivateArea.
            if (PieceGuestService.IsJoinOpenForStranger(__instance))
            {
                __result = false;
                return false;
            }

            if (!DoorAccessService.ShouldBypassWardCheck(__instance))
                return true;

            if (!__instance.m_checkGuardStone)
                return true;

            __instance.m_checkGuardStone = false;
            __state = true;
        }
        catch (System.Exception ex)
        {
            if (!_loggedInteractFault)
            {
                _loggedInteractFault = true;
                global::LockSmith.Defense.ModGuard.PatchFailed("Door.Interact prefix", ex);
            }
        }

        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(GameHookTargets.DoorInteract)]
    private static void InteractPostfix(Door __instance, bool __state)
    {
        if (!__state)
            return;

        try
        {
            // Only restore if ZDO still says private; public stays off.
            if (!DoorAccessService.ShouldBypassWardCheck(__instance))
                __instance.m_checkGuardStone = true;
        }
        catch (System.Exception ex)
        {
            global::LockSmith.Defense.ModGuard.PatchFailed("Door.Interact postfix", ex);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(GameHookTargets.DoorGetHoverText)]
    private static bool GetHoverTextPrefix(Door __instance, ref string __result, ref bool __state)
    {
        __state = false;
        try
        {
            PieceAccessState.SyncGuardStoneFromZdo(__instance);

        if (PieceGuestService.TryBuildGuestAccessHover(__instance, out var guestHover))
        {
            __result = guestHover;
            __state = true;
            return false;
        }

        if (PieceGuestService.TryBuildStrangerJoinHover(__instance, out var joinHover))
        {
            __result = joinHover;
            __state = true;
            return false;
        }
        }
        catch (System.Exception ex)
        {
            // Hover runs every frame — never spam.
            if (!_loggedHoverFault)
            {
                _loggedHoverFault = true;
                global::LockSmith.Defense.ModGuard.PatchFailed("Door.GetHoverText prefix", ex);
            }
        }

        return true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(GameHookTargets.DoorGetHoverText)]
    private static void GetHoverTextPostfix(Door __instance, ref string __result, bool __state)
    {
        if (__state)
            return;

        try
        {
            var suffix = DoorAccessService.GetPublicStatusSuffix(__instance);
            if (!string.IsNullOrEmpty(suffix))
                __result += suffix;

            // Vanilla hover: Join / Lock menu hint only for players with options (strangers see nothing).
            var hint = PieceAccessMenu.LockMenuHint(__instance);
            if (hint.Length > 0)
                __result += "\n" + hint;
        }
        catch (System.Exception ex)
        {
            if (!_loggedHoverFault)
            {
                _loggedHoverFault = true;
                global::LockSmith.Defense.ModGuard.PatchFailed("Door.GetHoverText postfix", ex);
            }
        }
    }
}
