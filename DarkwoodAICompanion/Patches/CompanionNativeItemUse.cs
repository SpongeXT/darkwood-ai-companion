using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    internal static class CompanionNativeItemUse {
        public static bool InNativeUseCall;
        private static Player _shell;
        private static readonly BindingFlags BF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo _fEffects = typeof(CharBase).GetField("effects", BF);
        private static readonly FieldInfo _fInventory = typeof(Player).GetField("Inventory", BF);
        private static readonly FieldInfo _fHotbar = typeof(Player).GetField("Hotbar", BF);
        private static readonly FieldInfo _fWhereAmI = typeof(Player).GetField("whereAmI", BF);
        private static readonly FieldInfo _fTransform = typeof(Player).GetField("_transform", BF);
        private static readonly FieldInfo _fActiveItems = typeof(Player).GetField("activeItems", BF);
        private static readonly FieldInfo _fHotbarUp = typeof(Player).GetField("hotbarUpgrades", BF);
        private static readonly FieldInfo _fInvUp = typeof(Player).GetField("inventoryUpgrades", BF);
        private static readonly FieldInfo _fHealthUp = typeof(Player).GetField("healthUpgrades", BF);
        private static readonly FieldInfo _fStaminaUp = typeof(Player).GetField("staminaUpgrades", BF);
        public static Player Shell => _shell;
        public static bool Use(InvItemClass item, Character c) {
            if (item == null || item.baseClass == null || c == null || c.inventory == null) {
                Plugin.Log.LogWarning("[NativeUse] fail null args item=" + (item != null) + " bc=" + (item != null && item.baseClass != null) + " c=" + (c != null) + " inv=" + (c != null && c.inventory != null));
                return false;
            }
            if (c.effects == null) Companion.CompanionEffectMirror.EnsureEffects(c);
            if (c.effects == null) {
                Plugin.Log.LogWarning("[NativeUse] companion has no CharacterEffects component type=" + (item.type ?? ""));
                return false;
            }
            try { if (!item.useRequirementsMet()) { return false; } } catch { }
            if ((object)_shell == null) {
                try { _shell = (Player)FormatterServices.GetUninitializedObject(typeof(Player)); }
                catch { return false; }
                if ((object)_shell == null) return false;
                try {
                    if (_fActiveItems != null) _fActiveItems.SetValue(_shell, new List<InvItemClass>());
                    if (_fHotbarUp != null) _fHotbarUp.SetValue(_shell, 99);
                    if (_fInvUp != null) _fInvUp.SetValue(_shell, 99);
                    if (_fHealthUp != null) _fHealthUp.SetValue(_shell, 99);
                    if (_fStaminaUp != null) _fStaminaUp.SetValue(_shell, 99);
} catch { }
            }
            try {
                if (_fEffects != null) _fEffects.SetValue(_shell, c.effects);
                if (_fInventory != null) _fInventory.SetValue(_shell, c.inventory);
                if (_fHotbar != null) _fHotbar.SetValue(_shell, c.inventory);
                if (_fWhereAmI != null && Player.Instance != null) _fWhereAmI.SetValue(_shell, Player.Instance.whereAmI);
                if (_fTransform != null) _fTransform.SetValue(_shell, c.transform);
} catch (Exception e) {
                Plugin.Log.LogWarning("[NativeUse] shell field set failed: " + e.Message);
                return false;
            }
            List<InvItemEffect> origEffects = null;
            List<InvItemEffect> maskedOverlay = null;
            try {
                var effs = item.baseClass.effects;
                if (effs != null) {
                    List<InvItemEffect> keep = null;
                    for (int i = 0; i < effs.Count; i++) {
                        var ef = effs[i];
                        if (ef == null) continue;
                        if (IsPlayerOnlyEffect(ef.type)) {
                            if (keep == null) { keep = new List<InvItemEffect>(); for (int j = 0; j < i; j++) if (effs[j] != null) keep.Add(effs[j]); }
                            continue;
                        }
                        if (ef.hasPoisonOverlay) {
                            if (maskedOverlay == null) maskedOverlay = new List<InvItemEffect>();
                            maskedOverlay.Add(ef);
                            ef.hasPoisonOverlay = false;
                        }
                        if (keep != null) keep.Add(ef);
                    }
                    if (keep != null) {
                        origEffects = effs;
                        item.baseClass.effects = keep;
                    }
                }
} catch { }
            var bc = item.baseClass;
            string itemType = item.type ?? "";
            InNativeUseCall = true;
            try {
                item.use();
                return true;
} catch (Exception e) {
                var ie = e.InnerException ?? e;
                string st = (ie.StackTrace ?? "").Replace("\r", "").Replace("\n", " <- ");
                if (st.Length > 600) st = st.Substring(0, 600);
                Plugin.Log.LogWarning("[NativeUse] use threw: " + ie.GetType().Name + " " + ie.Message + " @ " + st);
                return false;
} finally {
                InNativeUseCall = false;
                if (origEffects != null && bc != null) { try { bc.effects = origEffects; } catch { } }
                if (maskedOverlay != null) {
                    for (int i = 0; i < maskedOverlay.Count; i++) { try { maskedOverlay[i].hasPoisonOverlay = true; } catch { } }
                }
            }
        }
        private static bool IsPlayerOnlyEffect(CharacterEffectType t) {
            switch (t) {
                case CharacterEffectType.runner:
                case CharacterEffectType.moth:
                case CharacterEffectType.thirdEye:
                case CharacterEffectType.thirdEyeRegen:
                case CharacterEffectType.hunger:
                case CharacterEffectType.preHunger:
                case CharacterEffectType.timeFreeze:
                case CharacterEffectType.invertControls:
                case CharacterEffectType.ninja:
                    return true;
                default:
                    return false;
            }
        }
    }
    [HarmonyPatch(typeof(Player), "get_Instance")] internal static class CompanionNativePlayerInstancePatch {
        static bool Prefix(ref Player __result) {
            if (!CompanionNativeItemUse.InNativeUseCall) return true;
            var sh = CompanionNativeItemUse.Shell;
            if ((object)sh == null) return true;
            __result = sh;
            return false;
        }
    }
    [HarmonyPatch(typeof(Player), "refreshRecipes")] internal static class CompanionNativeRefreshRecipesPatch {
        static bool Prefix(Player __instance) {
            if (CompanionNativeItemUse.InNativeUseCall && (object)__instance == (object)CompanionNativeItemUse.Shell) return false;
            return true;
        }
    }
    [HarmonyPatch(typeof(Player), "displayMessage")] internal static class CompanionNativeDisplayMessagePatch {
        static bool Prefix(Player __instance, ref CharacterMessage __result) {
            if (CompanionNativeItemUse.InNativeUseCall && (object)__instance == (object)CompanionNativeItemUse.Shell) {
                __result = null;
                return false;
            }
            return true;
        }
    }
    [HarmonyPatch(typeof(UI), "refreshLives")] internal static class CompanionNativeRefreshLivesPatch {
        static bool Prefix() { return !CompanionNativeItemUse.InNativeUseCall; }
    }
    [HarmonyPatch(typeof(Inventory), "addItemTypeToPlayer")] internal static class CompanionNativeAddItemPatch {
        static bool Prefix(string type, int amount, ref InvItemClass __result) {
            if (!CompanionNativeItemUse.InNativeUseCall) return true;
            try {
                var mgr = Companion.CompanionManager.Instance;
                var c = mgr != null ? mgr.Companion : null;
                if (c != null && c.inventory != null && !string.IsNullOrEmpty(type)) { Companion.CompanionInventory.AddItemSafe(c, new InvItemClass(type, 1f, Mathf.Max(1, amount)), true); }
} catch { }
            __result = null;
            return false;
        }
    }
}