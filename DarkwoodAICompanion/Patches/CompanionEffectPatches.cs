using System;
using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    [HarmonyPatch(typeof(CharacterEffect), "initialize", new Type[] { typeof(InvItemEffect) })] internal static class CompanionEffectInitPatch {
        [HarmonyPostfix] private static void Postfix(CharacterEffect __instance, InvItemEffect effect) {
            try {
                if (__instance == null || effect == null) return;
                var c = __instance.GetComponent<Character>();
                if (!CompanionGuard.IsCompanion(c)) return;
                Companion.CompanionEffectMirror.AfterActivate(c, __instance.type, __instance.modifier, __instance.interval, __instance.duration);
                Companion.CompanionEffectMirror.NoteProtectionOwned(c, __instance.type);
} catch { }
        }
    }
    [HarmonyPatch(typeof(MonoBehaviour), "StartCoroutine", new Type[] { typeof(string) })] internal static class CompanionStartCoroutinePatch {
        [HarmonyPrefix] private static bool Prefix(MonoBehaviour __instance, string methodName, ref Coroutine __result) {
            if (methodName != "healthRegen") return true;
            var c = __instance as Character;
            if (c == null) return true;
            if (!CompanionGuard.IsCompanion(c)) return true;
            __result = null;
            return false;
        }
    }
    [HarmonyPatch(typeof(CharacterEffect), "removeIcon")] internal static class CompanionEffectRemoveIconPatch {
        [HarmonyPrefix] private static bool Prefix(CharacterEffect __instance) {
            try {
                if (__instance == null) return true;
                var c = __instance.GetComponent<Character>();
                if (CompanionGuard.IsCompanion(c)) return false;
} catch { }
            return true;
        }
    }
    [HarmonyPatch(typeof(CharacterEffect), "remove")] internal static class CompanionEffectRemovePatch {
        [HarmonyPrefix] private static void Prefix(CharacterEffect __instance) {
            try {
                if (__instance == null) return;
                var c = __instance.GetComponent<Character>();
                if (!CompanionGuard.IsCompanion(c)) return;
                Companion.CompanionEffectMirror.OnEffectRemoved(c, __instance.type);
} catch { }
        }
    }
}