using HarmonyLib;
namespace DarkwoodAICompanion.Patches {
    [HarmonyPatch(typeof(NPC), "Awake")] internal static class CompanionNpcAwakePatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance) {
            try { return !(Companion.CompanionInteract.Spawning || Companion.CompanionInteract.IsCompanion(__instance)); }
            catch { return true; }
        }
    }
    [HarmonyPatch(typeof(NPC), "OnEnable")] internal static class CompanionNpcOnEnablePatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance) {
            try { return !(Companion.CompanionInteract.Spawning || Companion.CompanionInteract.IsCompanion(__instance)); }
            catch { return true; }
        }
    }
    [HarmonyPatch(typeof(NPC), "init")] internal static class CompanionNpcInitPatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance) {
            try { return !(Companion.CompanionInteract.Spawning || Companion.CompanionInteract.IsCompanion(__instance)); }
            catch { return true; }
        }
    }
    [HarmonyPatch(typeof(NPC), "initNPCState")] internal static class CompanionNpcInitStatePatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance) {
            try { return !(Companion.CompanionInteract.Spawning || Companion.CompanionInteract.IsCompanion(__instance)); }
            catch { return true; }
        }
    }
    [HarmonyPatch(typeof(NPC), "get_wantsToTalk")] internal static class CompanionNpcWantsToTalkPatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance, ref bool __result) {
            try {
                if (Companion.CompanionInteract.IsCompanion(__instance)) {
                    __result = true;
                    return false;
                }
} catch { }
            return true;
        }
    }
    [HarmonyPatch(typeof(InputScript), "onPressEsc")] internal static class CompanionEscPatch {
        [HarmonyPrefix] private static bool Prefix() {
            try {
                if (CompanionHoverMenu.Visible) {
                    CompanionHoverMenu.CloseByEsc();
                    return false;
                }
                var mgr = Companion.CompanionManager.Instance;
                if (mgr != null && mgr.SicEmPickArmed) {
                    mgr.CancelSicEm("esc");
                    return false;
                }
} catch { }
            return true;
        }
    }
    [HarmonyPatch(typeof(NPC), "talkTo")] internal static class CompanionTalkToPatch {
        [HarmonyPrefix] private static bool Prefix(NPC __instance) {
            try {
                if (Companion.CompanionInteract.IsCompanion(__instance)) {
                    CompanionHoverMenu.OpenMenu();
                    return false;
                }
} catch { }
            return true;
        }
    }
}