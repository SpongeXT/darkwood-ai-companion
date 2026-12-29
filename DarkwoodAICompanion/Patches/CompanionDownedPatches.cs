using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    internal static class CompanionDownedPrefix {
        public static bool Run(Character __instance) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            if (!__instance.alive || __instance.dying) return false;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr == null) return true;
            if (!mgr.IsDowned) mgr.SetDowned(__instance);
            return false;
        }
    }
    [HarmonyPatch(typeof(Character), "die")] internal static class CompanionDiePatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) { return CompanionDownedPrefix.Run(__instance); }
    }
    [HarmonyPatch(typeof(Character), "cutMeInHalf")] internal static class CompanionCutInHalfPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) { return CompanionDownedPrefix.Run(__instance); }
    }
    [HarmonyPatch(typeof(Character), "OnAniFinish")] internal static class CompanionOnAniFinishPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            var mgr = Companion.CompanionManager.Instance;
            return mgr == null || !mgr.IsDowned;
        }
    }
    [HarmonyPatch(typeof(Character), "processAnims")] internal static class CompanionProcessAnimsPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr == null || !mgr.IsDowned) return true;
            try {
                if (__instance.AIpath != null) {
                    __instance.AIpath.speed = 0f;
                    __instance.AIpath.canMove = false;
                    __instance.AIpath.canSearch = false;
                }
                __instance.target = null;
                __instance.superTarget = null;
                __instance.aggressiveness = Aggressiveness.neutral;
                string clip = mgr.DownedClip;
                if (__instance.animator != null && !string.IsNullOrEmpty(clip)) {
                    var cur = __instance.animator.CurrentClip;
                    if (cur == null || cur.name != clip) __instance.animator.Play(clip);
                }
} catch { }
            return false;
        }
    }
    [HarmonyPatch(typeof(Item), "disarm")] internal static class CompanionReviveDisarmPatch {
        [HarmonyPrefix] private static bool Prefix(Item __instance) {
            if (__instance == null) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr == null || !mgr.IsDownedInteract(__instance)) return true;
            if (!mgr.IsDowned) return false;
            if (!mgr.TryConsumeReviveCost()) return false;
            mgr.Revive("hand");
            return false;
        }
    }
    [HarmonyPatch(typeof(Player), "attemptToDisarm")] internal static class CompanionReviveAttemptPatch {
        [HarmonyPrefix] private static bool Prefix(Player __instance, Item trapToDisarm) {
            if (trapToDisarm == null) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr == null || !mgr.IsDowned || !mgr.IsDownedInteract(trapToDisarm)) return true;
            if (mgr.CanAffordReviveCost()) return true;
            try {
                string id = ModConfig.ReviveCostItem.Value;
                int amount = ModConfig.ReviveCostAmount.Value;
                string name = (id == "bandages") ? "绷带或消毒绷带" : (Language.HasKey(id + "_name", "Items") ? Language.Get(id + "_name", "Items") : id);
                __instance.displayMessage("需要 " + amount + " 个" + name + "才能救他。");
} catch { }
            return false;
        }
    }
}