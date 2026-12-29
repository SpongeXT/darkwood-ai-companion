using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionEffectMirror {
        private static readonly Dictionary<int, float> HealLastAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> HealInterval = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> HealPerTick = new Dictionary<int, float>();
        private static readonly Dictionary<int, bool> MirrorPoisonImm = new Dictionary<int, bool>();
        private static readonly Dictionary<int, bool> MirrorGasImm = new Dictionary<int, bool>();
        private static readonly Dictionary<int, bool> MirrorInvuln = new Dictionary<int, bool>();
        public static CharacterEffects EnsureEffects(Character c) {
            if (c == null) return null;
            try {
                if (c.effects == null) c.effects = c.GetComponent<CharacterEffects>();
                if (c.effects == null) { c.effects = c.gameObject.AddComponent<CharacterEffects>(); }
                if (c.effects != null && c.effects.activeEffects == null) c.effects.activeEffects = new List<CharacterEffect>();
} catch (Exception e) { Plugin.Log.LogWarning("[Effects] EnsureEffects failed: " + e.Message); }
            return c.effects;
        }
        public static void AfterActivate(Character c, CharacterEffectType type, float modifier, float interval, float duration) {
            if (c == null) return;
            try {
                if (type == CharacterEffectType.heal) {
                    int id = c.GetInstanceID();
                    float iv = interval > 0.01f ? interval : 1f;
                    HealInterval[id] = iv;
                    HealPerTick[id] = modifier;
                    HealLastAt[id] = Time.time;
                }
} catch { }
        }
        public static void ClearHeal(int id) {
            HealLastAt.Remove(id);
            HealInterval.Remove(id);
            HealPerTick.Remove(id);
            MirrorPoisonImm.Remove(id);
            MirrorGasImm.Remove(id);
            MirrorInvuln.Remove(id);
        }
        public static void NoteProtectionOwned(Character c, CharacterEffectType type) {
            if (c == null) return;
            try {
                int id = c.GetInstanceID();
                if (type == CharacterEffectType.protectionFromPoison && c.poisonImmunity) MirrorPoisonImm[id] = true;
                else if (type == CharacterEffectType.protectionFromGas && c.gasImmunity) MirrorGasImm[id] = true;
                else if (type == CharacterEffectType.invulnerability && c.invulnerable) MirrorInvuln[id] = true;
} catch { }
        }
        public static void OnEffectRemoved(Character c, CharacterEffectType type) {
            if (c == null) return;
            try {
                int id = c.GetInstanceID();
                if (type == CharacterEffectType.heal) {
                    HealLastAt.Remove(id);
                    HealInterval.Remove(id);
                    HealPerTick.Remove(id);
} else if (type == CharacterEffectType.protectionFromPoison) {
                    bool owned; if (MirrorPoisonImm.TryGetValue(id, out owned) && owned) { c.poisonImmunity = false; MirrorPoisonImm[id] = false; }
} else if (type == CharacterEffectType.protectionFromGas) {
                    bool owned; if (MirrorGasImm.TryGetValue(id, out owned) && owned) { c.gasImmunity = false; MirrorGasImm[id] = false; }
} else if (type == CharacterEffectType.invulnerability) {
                    bool owned; if (MirrorInvuln.TryGetValue(id, out owned) && owned) { c.invulnerable = false; MirrorInvuln[id] = false; }
                }
} catch { }
        }
        public static float Tick(Character c) {
            if (c == null || !c.alive || c.dying) return 0f;
            EnsureEffects(c);
            float extraArmor = 0f;
            bool hasHeal = false;
            bool protPoison = false;
            bool protGas = false;
            bool invuln = false;
            try {
                if (c.effects != null && c.effects.activeEffects != null) {
                    for (int i = 0; i < c.effects.activeEffects.Count; i++) {
                        var ef = c.effects.activeEffects[i];
                        if (ef == null) continue;
                        switch (ef.type) {
                            case CharacterEffectType.heal: hasHeal = true; break;
                            case CharacterEffectType.protectionFromPoison: protPoison = true; break;
                            case CharacterEffectType.protectionFromGas: protGas = true; break;
                            case CharacterEffectType.invulnerability: invuln = true; break;
                            case CharacterEffectType.nightVision:
                                break;
                        }
                    }
                }
} catch { }
            try {
                int mid = c.GetInstanceID();
                bool hadPo = false, hadGa = false, hadInv = false;
                MirrorPoisonImm.TryGetValue(mid, out hadPo);
                MirrorGasImm.TryGetValue(mid, out hadGa);
                MirrorInvuln.TryGetValue(mid, out hadInv);
                if (protPoison) { if (!c.poisonImmunity) { c.poisonImmunity = true; MirrorPoisonImm[mid] = true; } else if (!hadPo) MirrorPoisonImm[mid] = false; }
                else if (hadPo) { c.poisonImmunity = false; MirrorPoisonImm[mid] = false; }
                if (protGas) { if (!c.gasImmunity) { c.gasImmunity = true; MirrorGasImm[mid] = true; } else if (!hadGa) MirrorGasImm[mid] = false; }
                else if (hadGa) { c.gasImmunity = false; MirrorGasImm[mid] = false; }
                if (invuln) { if (!c.invulnerable) { c.invulnerable = true; MirrorInvuln[mid] = true; } else if (!hadInv) MirrorInvuln[mid] = false; }
                else if (hadInv) { c.invulnerable = false; MirrorInvuln[mid] = false; }
} catch { }
            if (hasHeal) {
                int id = c.GetInstanceID();
                float last; float iv; float per;
                if (HealLastAt.TryGetValue(id, out last) && HealInterval.TryGetValue(id, out iv) && HealPerTick.TryGetValue(id, out per)) {
                    if (Time.time - last >= iv && per > 0f && c.health < c.maxHealth) {
                        float before = c.health;
                        c.health = Mathf.Min(c.maxHealth, c.health + per * Mathf.Max(0f, c.healthRegenModifier));
                        HealLastAt[id] = Time.time;
                    }
} else {
                    try {
                        if (c.effects != null && c.effects.activeEffects != null) {
                            for (int i = 0; i < c.effects.activeEffects.Count; i++) {
                                var ef = c.effects.activeEffects[i];
                                if (ef != null && ef.type == CharacterEffectType.heal) {
                                    HealInterval[id] = ef.interval > 0.01f ? ef.interval : 1f;
                                    HealPerTick[id] = ef.modifier;
                                    HealLastAt[id] = Time.time;
                                    break;
                                }
                            }
                        }
} catch { }
                }
} else {
                try { ClearHeal(c.GetInstanceID()); } catch { }
            }
            return extraArmor;
        }
    }
}