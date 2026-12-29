using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionItemUse {
        public const string TorchType = "torch";
        public const string FlashlightType = "flashlight";
        public const string Flashlight2Type = "flashlight_02";
        public const string LanternType = "lantern";
        public const string FlareType = "flare";
        public const string MolotovType = "molotov";
        public static InvItemClass FindLightItem(Inventory inv, string preferredType = "") {
            if (inv == null) return null;
            if (!string.IsNullOrEmpty(preferredType)) {
                if (preferredType == "flashlight") return FindItem(inv, Flashlight2Type) ?? FindItem(inv, FlashlightType);
                if (preferredType == "lantern") return FindItem(inv, LanternType);
                var exact = FindItem(inv, preferredType);
                if (exact != null) return exact;
            }
            return FindItem(inv, TorchType) ?? FindItem(inv, Flashlight2Type) ?? FindItem(inv, FlashlightType) ?? FindItem(inv, LanternType);
        }
        public static InvItemClass FindItem(Inventory inv, string type) {
            if (inv == null || inv.slots == null || string.IsNullOrEmpty(type)) return null;
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null) continue;
                    var it = slot.invItem;
                    if (it == null || InvItemClass.isNull(it) || it.baseClass == null) continue;
                    if (it.type != type) continue;
                    if (it.baseClass.hasDurability && it.durability <= 0f) continue;
                    return it;
                }
} catch { }
            return null;
        }
        public static bool HasItem(Inventory inv, string type) { return FindItem(inv, type) != null; }
        public static InvItemClass FindMatchingItem(Inventory inv, string query) {
            if (inv == null || inv.slots == null || string.IsNullOrEmpty(query)) return null;
            var exact = FindItem(inv, query);
            if (exact != null) return exact;
            string q = CompanionInventory.ResolveQuery(query);
            if (string.IsNullOrEmpty(q)) return null;
            exact = FindItem(inv, q);
            if (exact != null) return exact;
            if (q == "alcohol") { exact = FindItem(inv, "vodka"); if (exact != null) return exact; }
            else if (q == "vodka") { exact = FindItem(inv, "alcohol"); if (exact != null) return exact; }
            else if (q == "bottle") { exact = FindItem(inv, "empty_bottle"); if (exact != null) return exact; }
            try {
                string ql = q.ToLowerInvariant();
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null) continue;
                    var it = slot.invItem;
                    if (it == null || InvItemClass.isNull(it) || it.baseClass == null) continue;
                    if (it.baseClass.hasDurability && it.durability <= 0f) continue;
                    string t = (it.type ?? "").ToLowerInvariant();
                    string dn = CompanionInventory.DisplayName(it.type ?? "").ToLowerInvariant();
                    if (t.Contains(ql) || dn.Contains(ql)) return it;
                }
} catch { }
            return null;
        }
        public static bool UseItem(Character c, string query, out string fail, out string usedType) {
            fail = "";
            usedType = "";
            if (c == null || c.inventory == null) { fail = "no_item"; return false; }
            var item = FindMatchingItem(c.inventory, query);
            if (item == null || item.baseClass == null) { fail = "no_item"; return false; }
            var bc = item.baseClass;
            usedType = item.type ?? "";
            if (bc.isFirearm) {
                var mgr = CompanionManager.Instance;
                if (mgr != null) {
                    string eqType;
                    mgr.EquipWeapon(usedType, out eqType);
                    string shotType;
                    if (mgr.ShootFirearmAt(usedType, out shotType)) return true;
                    if (mgr.LastItemFail == "no_target" || mgr.LastItemFail == "reloading" || mgr.LastItemFail == "aiming") return true;
                    fail = !string.IsNullOrEmpty(mgr.LastItemFail) ? mgr.LastItemFail : "no_ammo";
                    return false;
                }
                fail = "error";
                return false;
            }
            if (bc.isMelee && !bc.useable) {
                var mgr = CompanionManager.Instance;
                string eqType;
                if (mgr != null && mgr.EquipWeapon(usedType, out eqType)) return true;
                fail = mgr != null && !string.IsNullOrEmpty(mgr.LastItemFail) ? mgr.LastItemFail : "error";
                return false;
            }
            if (bc.isThrowable && bc.item != null) {
                bool atEnemy;
                var mgr = CompanionManager.Instance;
                if (mgr != null && mgr.ThrowItemAt(usedType, usedType == MolotovType, out atEnemy, "")) return true;
                fail = mgr != null && !string.IsNullOrEmpty(mgr.LastItemFail) ? mgr.LastItemFail : "not_throwable";
                return false;
            }
            if (bc.isFlashlight || bc.lightEmitter != null || bc.lightRadius > 0f) {
                var mgr = CompanionManager.Instance;
                if (mgr != null && mgr.TakeOutLight(usedType == Flashlight2Type ? "flashlight" : usedType, false)) return true;
                fail = "is_light";
                return false;
            }
            if (!bc.useable && (bc.effects == null || bc.effects.Count == 0)) {
                fail = "not_useable";
                return false;
            }
            if (IsPlayerOnlyItem(bc)) {
                fail = "not_useable";
                return false;
            }
            if (bc.isArmor || bc.needsToBeOnHotbar) {
                fail = "equipment";
                return false;
            }
            {
                var mgrD = CompanionManager.Instance;
                if (mgrD != null && mgrD.BeginPendingUse(item)) {
                    fail = "using";
                    return false;
                }
            }
            if (Patches.CompanionNativeItemUse.Use(item, c)) { return true; }
            fail = "error";
            return false;
        }
        private static bool IsPlayerOnlyItem(InvItem bc) {
            if (bc == null) return false;
            if (bc.addsHotbarSlot || bc.addsInventorySlot || bc.isExpItem || bc.isMap) return true;
            string t = bc.type ?? "";
            return t == "healthUpgrade" || t == "staminaUpgrade" || t == "porterWhistle";
        }
        public static bool ApplyConsumableNow(Character c, string usedType) {
            if (c == null || c.inventory == null || string.IsNullOrEmpty(usedType)) return false;
            var item = FindItem(c.inventory, usedType);
            if (item == null || item.baseClass == null) return false;
            var bc = item.baseClass;
            if (IsPlayerOnlyItem(bc)) return false;
            if (bc.isArmor || bc.needsToBeOnHotbar) return false;
            bool ok = Patches.CompanionNativeItemUse.Use(item, c);
            return ok;
        }
        public static List<string> GetAllSpawnableItemIds() {
            var list = new List<string>();
            int skippedImportant = 0;
            try {
                var db = Singleton<ItemsDatabase>.Instance;
                if (db == null || db.itemsDict == null) return list;
                foreach (var kv in db.itemsDict) {
                    string id = kv.Key;
                    if (string.IsNullOrEmpty(id)) continue;
                    if (id.StartsWith("_") || id.Equals("none", System.StringComparison.OrdinalIgnoreCase)) continue;
                    var bc = db.getItem(id, false);
                    if (bc == null) continue;
                    if (bc.isImportantItem || bc.isWorkbenchUpgrade || bc.isMap || bc.examinable) { skippedImportant++; continue; }
                    bool aiTestable = bc.useable || bc.isThrowable || bc.isMelee || bc.isFirearm
                        || bc.isFlashlight || bc.lightEmitter != null || bc.lightRadius > 0f || bc.isArmor || bc.isAmmo || bc.isRepairKit;
                    if (!aiTestable) { skippedImportant++; continue; }
                    list.Add(id);
                }
                list.Sort(System.StringComparer.OrdinalIgnoreCase);
} catch (System.Exception e) { Plugin.Log.LogWarning("[ItemUse] GetAllSpawnableItemIds failed: " + e.Message); }
            return list;
        }
        public static GameObject AttachLight(Character c, InvItemClass item, out GameObject flameGo) {
            flameGo = null;
            if (c == null || item == null || item.baseClass == null) return null;
            GameObject lightGo = null;
            try {
                var bc = item.baseClass;
                if (bc.isFlashlight) {
                    var p = Player.Instance;
                    Light2D pFlash = null;
                    if (p != null) {
                        var fi = typeof(Player).GetField("Flashlight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                        if (fi != null) pFlash = fi.GetValue(p) as Light2D;
                    }
                    if (pFlash != null) {
                        lightGo = Object.Instantiate(pFlash.gameObject);
                        lightGo.name = "DWAI_Flashlight";
                        lightGo.transform.SetParent(c.transform, false);
                        lightGo.transform.localPosition = Vector3.zero;
                        lightGo.transform.localRotation = Quaternion.identity;
                        lightGo.SetActive(true);
                        var l2d = lightGo.GetComponent<Light2D>();
                        if (l2d != null) {
                            l2d.enabled = true;
                            l2d.LightRadius = 520f;
                            l2d.LightColor = new Color(0.28f, 0.28f, 0.26f, 0f);
                        }
                    }
} else {
                    if (bc.lightEmitter != null) lightGo = Core.AddPrefab(bc.lightEmitter, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c.gameObject);
                    else if (bc.lightRadius > 0f) {
                        var db = Singleton<ItemsDatabase>.Instance;
                        var torchBc = db != null ? db.getItem(TorchType, false) : null;
                        if (torchBc != null && torchBc.lightEmitter != null) {
                            lightGo = Core.AddPrefab(torchBc.lightEmitter, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c.gameObject);
                            if (lightGo != null) {
                                lightGo.name = "DWAI_" + (item.type ?? "Lantern");
                                var l2d = lightGo.GetComponent<Light2D>();
                                if (l2d != null) {
                                    l2d.enabled = true;
                                    l2d.LightRadius = bc.lightRadius;
                                    l2d.LightColor = new Color(0.95f, 0.72f, 0.42f, 0f);
                                }
                            }
                        }
                    }
                    if (bc._particleEmitter != null) { flameGo = Core.AddPrefab(bc._particleEmitter, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c.gameObject); }
                }
} catch (System.Exception e) { Plugin.Log.LogWarning("[ItemUse] AttachLight failed: " + e.Message); }
            return lightGo;
        }
        public static void DestroyLight(GameObject lightGo, GameObject flameGo) {
            try {
                if (lightGo != null) {
                    var l2d = lightGo.GetComponent<Light2D>();
                    if (l2d != null) {
                        try { l2d.unlightGraphNodes(); } catch { }
                        try { if (Controller.Instance != null) Controller.Instance.logicLights.Remove(l2d); } catch { }
                    }
                    Object.Destroy(lightGo);
                    try { if (Controller.Instance != null) Controller.Instance.updateLogicLights(); } catch { }
                }
} catch { }
            try { if (flameGo != null) Object.Destroy(flameGo); } catch { }
        }
        public static bool Throw(Character c, InvItemClass item, Vector3 targetPos, out string fail) {
            fail = "";
            if (c == null || item == null || item.baseClass == null) { fail = "none"; return false; }
            var bc = item.baseClass;
            if (bc.item == null) { fail = "not_throwable"; return false; }
            try {
                Vector3 from = c.transform.position;
                Vector3 to = targetPos;
                to.y = from.y;
                Vector3 dir = to - from;
                float dist = dir.magnitude;
                if (dist < 1f) {
                    dir = c.transform.up;
                    dist = 120f;
                }
                dir.Normalize();
                float num = Mathf.Clamp(dist, 40f, 370f);
                dir = Quaternion.Euler(0f, Random.Range(-5f, 5f), 0f) * dir;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                GameObject go = Core.AddPrefab(bc.item, from, Quaternion.Euler(90f, yaw, 0f), null, true);
                if (go == null) { fail = "spawn"; return false; }
                var rb = go.GetComponent<Rigidbody>();
                if (rb != null) rb.drag = 2f;
                var ti = go.GetComponent<ThrownItem>();
                if (ti != null) {
                    ti.landTarget = from + dir * num;
                    if (rb != null) {
                        if (ti.initialVelocity == 0f) rb.velocity = dir * num * 2.5f;
                        else rb.velocity = dir * ti.initialVelocity;
                        if (ti.initialRotationForce == 0f) rb.angularVelocity = Vector3.zero;
                        else rb.AddTorque(0f, ti.initialRotationForce * 1000f, 0f);
                    }
                    ti.thrown = true;
                    ti.objectThatSpawnedMe = c.transform;
                    ti.setFallSpeed(num);
                }
                var ex = go.GetComponent<Explodes>();
                if (ex != null) ex.objectThatSpawnedMe = c.transform;
                var rend = go.GetComponent<Renderer>();
                if (rend != null) rend.enabled = true;
                var col = go.GetComponent<Collider>();
                if (col != null) {
                    try {
                        var mine = c.GetComponentsInChildren<Collider>(true);
                        for (int i = 0; i < mine.Length; i++) if (mine[i] != null) Physics.IgnoreCollision(col, mine[i]);
                        if (Player.Instance != null) {
                            var pc = Player.Instance.GetComponentsInChildren<Collider>(true);
                            for (int i = 0; i < pc.Length; i++) if (pc[i] != null) Physics.IgnoreCollision(col, pc[i]);
                        }
} catch { }
                }
                try { Core.addToSaveable(go, isDynamic: true); } catch { }
                try {
                    int rem = c.inventory.removeItemAmount(item.type, 1);
                    if (rem != 0) Plugin.Log.LogWarning("[Throw] removeItemAmount incomplete type=" + item.type + " rem=" + rem);
} catch { }
                return true;
} catch (System.Exception e) {
                fail = "error";
                Plugin.Log.LogWarning("[Throw] failed: " + e.Message);
                return false;
            }
        }
    }
}