using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using DarkwoodAICompanion.Perception;
namespace DarkwoodAICompanion.Patches {
    internal static class CompanionGuard {
        public static bool IsCompanion(Character c) {
            var mgr = Companion.CompanionManager.Instance;
            return mgr != null && c != null && mgr.Companion == c;
        }
        public static bool IsCompanionTransform(Transform t) {
            if (t == null) return false;
            var c = t.GetComponent<Character>();
            if (c == null) c = t.GetComponentInParent<Character>();
            return IsCompanion(c);
        }
    }
    [HarmonyPatch(typeof(Character), "getHit", new Type[] {
        typeof(float), typeof(Transform), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool)
    })] internal static class CompanionGetHitPatch {
        [HarmonyPrefix]
        private static bool Prefix(Character __instance, ref float Damage, Transform attackerTransform, ref bool canCutInHalf, bool byPlayer, ref bool canInterrupt, bool normalHit, bool showRedScreen, bool force, bool dontShowHealthBar) {
            var mgr0 = Companion.CompanionManager.Instance;
            if (!CompanionGuard.IsCompanion(__instance)) {
                if (mgr0 != null && !mgr0.IsFlushingMeleeHit && !mgr0.ActiveWeaponIsFirearm && attackerTransform != null && CompanionGuard.IsCompanionTransform(attackerTransform)
                    && Damage > 0f && __instance.alive && !__instance.dying) {
                    if (mgr0.ShouldQueueMeleeHit()) {
                        mgr0.QueueMeleeHit(__instance, Damage, attackerTransform, canCutInHalf, byPlayer, canInterrupt, normalHit, showRedScreen, force, dontShowHealthBar);
                        return false;
                    }
                    if (mgr0.IsMeleeWeaponActive) {
                        canCutInHalf = mgr0.ActiveWeaponCanCutInHalf;
                        canInterrupt = !mgr0.ActiveWeaponAttackDoesNotInterrupt;
                        if (!__instance.invulnerable && __instance.initialized) mgr0.OnCompanionMeleeHitLanded(__instance, Damage);
                    }
                }
                return true;
            }
            if (!__instance.alive || __instance.dying) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr != null && mgr.IsDowned) return false;
            if (__instance.invulnerable || !__instance.initialized) return true;
            bool fromPlayer = byPlayer || (attackerTransform != null && attackerTransform.GetComponent<Player>() != null);
            if (fromPlayer) return false;
            try { if (mgr != null) mgr.SyncArmorNow(); } catch { }
            float armorMod = 1f;
            try { armorMod = Mathf.Clamp(__instance.armorModifier, 0f, 5f); } catch { }
            float itemArmor = mgr != null ? mgr.ActiveArmorValue : 0f;
            float mult = Mathf.Clamp(armorMod * (1f - itemArmor), 0.05f, 1f);
            if (Damage > 0f && mult < 0.999f) {
                float origDmg = Damage;
                Damage = origDmg * mult;
            }
            if (Damage > 0f) {
                string src = attackerTransform != null ? attackerTransform.name : "env";
                if (mgr != null) mgr.NotifyCompanionHit();
            }
            bool shadow = __instance.shadowArmor != null && __instance.shadowArmor.enabled;
            if (!shadow && mgr != null && __instance.health - Damage <= 0f) {
                mgr.SetDowned(__instance);
                return false;
            }
            return true;
        }
    }
    [HarmonyPatch(typeof(Character), "attackCharacter")] internal static class CompanionAttackCharacterPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance, Transform destTransform) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            if (destTransform == null) return false;
            if (destTransform.GetComponent<Player>() != null) return false;
            var target = destTransform.GetComponent<Character>();
            if (target == null) target = destTransform.GetComponentInParent<Character>();
            if (target == null) return false;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr != null && mgr.IsDowned) return false;
            if (GameStateReader.IsHostile(target, __instance)) return true;
            return mgr != null && mgr.IsSicEmTarget(target);
        }
    }
    [HarmonyPatch(typeof(Character), "attackPlayer")] internal static class CompanionAttackPlayerPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) { return !CompanionGuard.IsCompanion(__instance); }
    }
    [HarmonyPatch(typeof(Character), "reactToCharacter")] internal static class CompanionReactToCharacterPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance, Character attackerChar, Transform attackerTransform) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            if (attackerTransform != null && attackerTransform.GetComponent<Player>() != null) return false;
            if (attackerChar == null) return false;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr != null && mgr.IsDowned) return false;
            if (mgr != null && mgr.Mode == Companion.CompanionMode.SicEm) return mgr.IsSicEmTarget(attackerChar);
            if (GameStateReader.IsHostile(attackerChar, __instance)) return true;
            return mgr != null && mgr.IsSicEmTarget(attackerChar);
        }
    }
    [HarmonyPatch(typeof(Character), "attack")] internal static class CompanionAttackPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance, GameObject GO) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr != null && mgr.IsDowned) return false;
            if (mgr != null && mgr.IsInBearTrap) return false;
            if (GO == null) return false;
            return GO.GetComponent<CharBase>() != null;
        }
    }
    [HarmonyPatch(typeof(Character), "melee")] internal static class CompanionMeleeSpawnPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            var mgr = Companion.CompanionManager.Instance;
            if (mgr == null) return true;
            return !mgr.IsMeleeWeaponActive;
        }
    }
    [HarmonyPatch(typeof(MeleeSensor), "OnTriggerEnter")] internal static class CompanionMeleeSensorPatch {
        [HarmonyPrefix] private static bool Prefix(MeleeSensor __instance, Collider _collider) {
            try {
                if (__instance == null || _collider == null) return true;
                GameObject go = _collider.gameObject;
                Character target = go.GetComponent<Character>();
                if (target == null && go.transform.parent != null) target = go.transform.parent.GetComponent<Character>();
                if (target != null && CompanionGuard.IsCompanion(target)) {
                    var cmgr = Companion.CompanionManager.Instance;
                    if (cmgr != null && cmgr.IsDowned) return false;
                }
                if (__instance.type == MeleeSensor.MeleeSensorType.player) {
                    if (target != null && CompanionGuard.IsCompanion(target)) return false;
                    return true;
                }
                if (__instance.attackerTransform != null && CompanionGuard.IsCompanionTransform(__instance.attackerTransform)) {
                    if (go.GetComponent<Player>() != null) return false;
                    if (target == null) return false;
                    var mgr = Companion.CompanionManager.Instance;
                    if (mgr != null && mgr.IsInBearTrap) return false;
                    if (mgr != null && !GameStateReader.IsHostile(target, mgr.Companion) && !mgr.IsSicEmTarget(target)) return false;
                }
} catch { }
            return true;
        }
    }
    [HarmonyPatch] internal static class CompanionBlockAutonomyPatch {
        private static readonly string[] Names = new string[16] {
            "returnToCurrentWaypoint", "gotoNextWaypoint", "gotoRandomWaypoint", "waitAfterReachingWaypoint",
            "checkOutLocation", "returnFromLocation", "returnToBaseLocation", "disconnectFromLocation", "lostEnemy", "waitAfterLosingSightOfEnemy", "runNextActivity", "checkForLure",
            "imStuck", "heardSound", "stopAndListenTo", "checkForNewEnemyCloserThanTarget"
        };
        private static IEnumerable<MethodBase> TargetMethods() {
            var list = new List<MethodBase>();
            for (int i = 0; i < Names.Length; i++) {
                MethodInfo mi = null;
                try { mi = AccessTools.Method(typeof(Character), Names[i]); } catch { }
                if (mi != null) list.Add(mi);
                else Plugin.Log.LogWarning("CompanionBlockAutonomy: Character." + Names[i] + " not found; not patched");
            }
            return list;
        }
        private static bool Prefix(Character __instance) { return !CompanionGuard.IsCompanion(__instance); }
    }
    [HarmonyPatch(typeof(Character), "removeMe")] internal static class CompanionRemoveMePatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) {
            if (Companion.CompanionInteract.Spawning) return false;
            if (CompanionGuard.IsCompanion(__instance)) return false;
            return true;
        }
    }
    [HarmonyPatch(typeof(Character), "canSeeEnemy")] internal static class EnemyTargetsCompanionPatch {
        [HarmonyPostfix] private static void Postfix(Character __instance) {
            try {
                if (__instance == null) return;
                var mgr = Companion.CompanionManager.Instance;
                if (mgr == null) return;
                var comp = mgr.Companion;
                if (comp == null || comp == __instance || !comp.alive || mgr.IsDowned) return;
                if (__instance.dummy || __instance.fakeCharacter || __instance.ethereal) return;
                if (__instance.onlyAttackPlayer || __instance.constantlyAttackPlayer) return;
                var p = Player.Instance;
                if (p == null) return;
                if (__instance.target != p.transform) return;
                var sight = __instance.charactersInSight;
                if (sight == null || !sight.Contains(comp)) return;
                if (!GameStateReader.IsHostile(__instance, comp)) return;
                float dComp = Vector3.Distance(__instance.transform.position, comp.transform.position);
                float dPlayer = Vector3.Distance(__instance.transform.position, p.transform.position);
                bool playerInSight = sight.Contains(p);
                if (!playerInSight || dComp < dPlayer * 0.85f) {
                    __instance.target = comp.transform;
                    __instance.lastKnownTargetPosition = comp.transform.position;
                }
} catch { }
        }
    }
    [HarmonyPatch(typeof(Character), "onPathFailed")] internal static class CompanionOnPathFailedPatch {
        [HarmonyPrefix] private static bool Prefix(Character __instance) {
            if (!CompanionGuard.IsCompanion(__instance)) return true;
            try {
                var mgr = Companion.CompanionManager.Instance;
                if (mgr != null) mgr.NotePathFailure(__instance);
} catch { }
            return false;
        }
    }
}