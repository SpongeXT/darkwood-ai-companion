using System;
using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    [HarmonyPatch(typeof(Player), "getHit", new Type[] {
        typeof(float), typeof(Transform), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool)
    })] internal static class PlayerGetHitPatch {
        [HarmonyPrefix] private static void Prefix(Transform attackerTransform, bool byPlayer) {
            if (attackerTransform == null || byPlayer) return;
            try {
                var mgr = Companion.CompanionManager.Instance;
                if (mgr != null) mgr.NoteOwnerHit(attackerTransform);
} catch { }
        }
    }
}