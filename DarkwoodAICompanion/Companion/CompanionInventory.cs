using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionInventory {
        private const string KeyPrefix = "dwai.companion.";
        public struct Entry {
            public string Type;
            public int Amount;
            public float Durability;
            public int Ammo;
            public bool HasAmmo;
        }
        private static string Key(string name) {
            int id = Core.currentProfile != null ? Core.currentProfile.id : 0;
            return KeyPrefix + id + "." + name;
        }
        public static Inventory Ensure(Character c) {
            if (c == null) return null;
            try {
                var inv = c.inventory;
                if (inv == null) inv = c.gameObject.GetComponent<Inventory>();
                bool added = false;
                if (inv == null) {
                    inv = c.gameObject.AddComponent<Inventory>();
                    added = true;
                }
                c.inventory = inv;
                if (inv.invType != Inventory.InvType.itemInv) inv.invType = Inventory.InvType.itemInv;
                inv.removeWhenEmpty = false;
                inv.dontInitialize = false;
                int want = 8;
                try { if (ModConfig.CompanionSlots != null) want = Mathf.Clamp(ModConfig.CompanionSlots.Value, 4, 24); } catch { }
                if (added || !inv.open) {
                    try { inv.init(true, false); } catch { }
                }
                int guard = 0;
                while (inv.slots.Count < want && guard++ < 32) inv.addSlot();
                if (inv.maxColumns < 4) inv.maxColumns = 4;
                return inv;
} catch (Exception e) {
                Plugin.Log.LogWarning("CompanionInventory.Ensure failed: " + e.Message);
                return null;
            }
        }
        private static float _nextFlushAt;
        public static void Save(Character c) {
            if (c == null || c.inventory == null) return;
            try {
                if (ModConfig.PersistState != null && !ModConfig.PersistState.Value) return;
                PlayerPrefs.SetString(Key("inv"), SerializeEntries(ReadEntries(c.inventory)));
                if (Time.time >= _nextFlushAt) {
                    _nextFlushAt = Time.time + 5f;
                    PlayerPrefs.Save();
                }
} catch (Exception e) { Plugin.Log.LogWarning("CompanionInventory.Save failed: " + e.Message); }
        }
        public static void Load(Character c) {
            var inv = Ensure(c);
            if (inv == null) return;
            try {
                if (ModConfig.PersistState != null && !ModConfig.PersistState.Value) return;
                string raw = PlayerPrefs.GetString(Key("inv"), "");
                var entries = DeserializeEntries(raw);
                ClearSlots(inv);
                int slot = 0;
                for (int i = 0; i < entries.Count && slot < inv.slots.Count; i++) {
                    var e = entries[i];
                    if (string.IsNullOrEmpty(e.Type) || e.Amount <= 0) continue;
                    if (!ItemTypeExists(e.Type)) continue;
                    try {
                        int amt = e.Amount;
                        try {
                            var db = Singleton<ItemsDatabase>.Instance;
                            var dbItem = db != null ? db.getItem(e.Type, false) : null;
                            if (dbItem != null && dbItem.stackable) amt = Mathf.Clamp(amt, 1, Mathf.Max(1, dbItem.maxAmount));
} catch { }
                        var created = inv.slots[slot].createItem(e.Type, amt, Mathf.Clamp01(e.Durability));
                        if (created != null) {
                            if (created.baseClass != null && created.baseClass.hasAmmo) {
                                int rounds = e.Ammo >= 0 ? e.Ammo : e.Amount;
                                created.ammo = Mathf.Clamp(rounds, 0, created.baseClass.clipSize);
                            }
                            slot++;
                        }
} catch { }
                }
                inv.refresh();
} catch (Exception e) { Plugin.Log.LogWarning("CompanionInventory.Load failed: " + e.Message); }
        }
        public static void ClearSaved() {
            try {
                PlayerPrefs.SetString(Key("inv"), "");
                PlayerPrefs.Save();
} catch { }
        }
        public static void Clear(Character c) {
            if (c == null || c.inventory == null) return;
            try {
                ClearSlots(c.inventory);
                c.inventory.refresh();
                Save(c);
} catch { }
        }
        private static void ClearSlots(Inventory inv) {
            for (int i = 0; i < inv.slots.Count; i++) {
                var s = inv.slots[i];
                if (s != null && !InvItemClass.isNull(s.invItem)) s.removeItem();
            }
        }
        private static bool ItemTypeExists(string type) {
            try {
                var db = Singleton<ItemsDatabase>.Instance;
                return db != null && db.hasItem(type);
} catch { return false; }
        }
        public static List<Entry> ReadEntries(Inventory inv) {
            var list = new List<Entry>();
            if (inv == null) return list;
            for (int i = 0; i < inv.slots.Count; i++) {
                var it = inv.slots[i] != null ? inv.slots[i].invItem : null;
                if (InvItemClass.isNull(it)) continue;
                float frac = 1f;
                if (it.baseClass != null && it.baseClass.maxDurability > 0f) frac = Mathf.Clamp01(it.durability / it.baseClass.maxDurability);
                int amt = it.amount;
                if (amt <= 0) amt = 1;
                bool hasAmmo = it.baseClass != null && it.baseClass.hasAmmo;
                list.Add(new Entry { Type = it.type, Amount = amt, Durability = frac, Ammo = it.ammo, HasAmmo = hasAmmo });
            }
            return list;
        }
        public static string SerializeEntries(List<Entry> entries) {
            if (entries == null || entries.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                if (string.IsNullOrEmpty(e.Type) || e.Amount <= 0) continue;
                string t = e.Type.Replace("|", "").Replace(";", "").Replace(",", "").Trim();
                if (t.Length == 0) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(t).Append('|').Append(e.Amount).Append('|').Append(e.Durability.ToString("0.###", CultureInfo.InvariantCulture));
                if (e.Ammo > 0 || e.HasAmmo) sb.Append('|').Append(Mathf.Max(0, e.Ammo));
            }
            return sb.ToString();
        }
        public static List<Entry> DeserializeEntries(string raw) {
            var list = new List<Entry>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            string[] parts = raw.Split(';');
            for (int i = 0; i < parts.Length; i++) {
                string p = parts[i].Trim();
                if (p.Length == 0) continue;
                string[] f = p.Split('|');
                if (f.Length < 2) continue;
                int amt;
                if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out amt) || amt <= 0) continue;
                float dur = 1f;
                if (f.Length >= 3) {
                    float parsedDur;
                    if (float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out parsedDur) && !float.IsNaN(parsedDur) && !float.IsInfinity(parsedDur))
                        dur = Mathf.Clamp01(parsedDur);
                }
                bool hasAmmo = f.Length >= 4;
                int ammo = -1;
                if (hasAmmo) {
                    int parsedAmmo;
                    if (int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsedAmmo)) ammo = parsedAmmo;
                }
                if (ammo < -1) ammo = -1;
                list.Add(new Entry { Type = f[0].Trim(), Amount = amt, Durability = dur, Ammo = ammo, HasAmmo = hasAmmo });
            }
            return list;
        }
        public static string FormatEntries(List<Entry> entries, Func<string, string> nameOf, bool zh) {
            if (entries == null || entries.Count == 0) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < entries.Count; i++) {
                var e = entries[i];
                if (string.IsNullOrEmpty(e.Type) || e.Amount <= 0) continue;
                if (sb.Length > 0) sb.Append(zh ? "、" : ", ");
                string n = nameOf != null ? nameOf(e.Type) : e.Type;
                if (string.IsNullOrEmpty(n)) n = e.Type;
                sb.Append(n);
                if (e.Ammo > 0 || e.HasAmmo) {
                    int rounds = Mathf.Max(0, e.Ammo);
                    if (zh) sb.Append("（" + rounds + "发）");
                    else sb.Append(" (" + rounds + (rounds == 1 ? " round)" : " rounds)"));
} else if (e.Amount > 1) sb.Append(" x").Append(e.Amount);
            }
            return sb.ToString();
        }
        private static Dictionary<string, string> _enItems;
        private static bool _enItemsTried;
        private static string EnglishItemName(string type) {
            if (!_enItemsTried) {
                _enItemsTried = true;
                try {
                    var ta = Resources.Load<TextAsset>("Languages/EN_Items");
                    if (ta != null) {
                        var map = new Dictionary<string, string>();
                        using (var sr = new System.IO.StringReader(ta.text)) using (var xr = System.Xml.XmlReader.Create(sr)) {
                            while (xr.ReadToFollowing("entry")) {
                                xr.MoveToFirstAttribute();
                                string k = xr.Value;
                                xr.MoveToElement();
                                string v = xr.ReadElementContentAsString().Trim();
                                if (!string.IsNullOrEmpty(k)) map[k] = v;
                            }
                        }
                        if (map.Count > 0) _enItems = map;
                    }
                } catch { }
            }
            if (_enItems == null) return null;
            string nameKey = type + "_name";
            string val;
            if (_enItems.TryGetValue(nameKey, out val)) return val;
            if (_enItems.TryGetValue(type, out val)) return val;
            return null;
        }
        public static string DisplayName(string type) {
            if (string.IsNullOrEmpty(type)) return "";
            try {
                if (Loc.IsEn) {
                    string en = EnglishItemName(type);
                    if (!string.IsNullOrEmpty(en)) return en;
                }
                string key = type + "_name";
                if (Language.HasKey(key, "Items")) return Language.Get(key, "Items");
                if (Language.HasKey(type, "Items")) return Language.Get(type, "Items");
} catch { }
            return type;
        }
        public static string Describe(Inventory inv, bool zh) { return FormatEntries(ReadEntries(inv), DisplayName, zh); }
        private static bool PlayerFocusAllows(Item item, Vector3 playerPos, float minPlayerDist, bool ignorePlayerFocus) {
            var p = Player.Instance;
            if (p != null) {
                if (!ignorePlayerFocus && p.selectedObject == item.transform) return false;
                if (!ignorePlayerFocus && p.dragging) return false;
                if (!ignorePlayerFocus && p.Inventory != null && p.Inventory.open) return false;
            }
            if (minPlayerDist > 0f) {
                Vector3 d = item.transform.position - playerPos;
                d.y = 0f;
                if (d.sqrMagnitude < minPlayerDist * minPlayerDist) return false;
            }
            return true;
        }
        private static int TransferAll(InvSlot slot, Inventory inv) {
            int before = slot.invItem.amount;
            int guard = 0;
            while (!InvItemClass.isNull(slot.invItem) && slot.invItem.amount > 0 && guard++ < 1000) {
                int prev = slot.invItem.amount;
                if (!slot.transferItemTo(inv)) break;
                if (!InvItemClass.isNull(slot.invItem) && slot.invItem.amount >= prev) break;
            }
            int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
            return before - remaining;
        }
        public static bool IsLootable(Item item, Vector3 playerPos, float minPlayerDist, bool ignorePlayerFocus = false) {
            if (item == null) return false;
            try {
                if (!item.isDroppedItem || item.destroyed || item.disabled || item.beingDragged) return false;
                if (!item.gameObject.activeInHierarchy) return false;
                if (item.GetComponent<Trigger>() != null || item.GetComponent<QuestItem>() != null) return false;
                if (item.GetComponent<QuestItemReference>() != null || item.GetComponent<KeyReference>() != null || item.GetComponent<JournalNoteReference>() != null) return false;
                var inv = item.GetComponent<Inventory>();
                if (inv == null || inv.slots == null || inv.slots.Count == 0) return false;
                var slot = inv.slots[0];
                if (slot == null || !IsLootableInvItem(slot.invItem)) return false;
                return PlayerFocusAllows(item, playerPos, minPlayerDist, ignorePlayerFocus);
} catch { return false; }
        }
        public static bool IsLootableInvItem(InvItemClass it) {
            if (InvItemClass.isNull(it)) return false;
            var bc = it.baseClass;
            if (bc == null || bc.isImportantItem || bc.isMap || bc.needsToBeOnHotbar) return false;
            if (string.IsNullOrEmpty(it.type)) return false;
            return true;
        }
        public static string ExplainUnsearchableContainer(Item item, Vector3 playerPos) {
            if (item == null) return "null";
            try {
                if (item.isDroppedItem) return "isDroppedItem";
                if (item.disabled) return "disabled";
                if (item.beingDragged) return "beingDragged";
                if (!item.gameObject.activeInHierarchy) return "inactive";
                if (!item.hasInventory) return "hasInventory=false";
                if (item.GetComponent<Trigger>() != null) return "Trigger";
                if (item.GetComponent<QuestItem>() != null || item.GetComponent<QuestItemReference>() != null || item.GetComponent<KeyReference>() != null || item.GetComponent<JournalNoteReference>() != null) return "Quest/Key/Journal";
                if (item.shadowArmor != null) return "shadowArmor";
                if (item.destroyToAccessInventory && !item.destroyed) return "destroyToAccess";
                if (item.disarmTime > 0f && !item.searched) return "disarmTime=" + item.disarmTime;
                var locked = item.GetComponent<Locked>();
                if (locked != null && locked.locked) return "Locked";
                var padlock = item.GetComponent<Padlock>();
                if (padlock != null && padlock.locked) return "Padlock";
                if (item.GetComponent<Workbench>() != null || item.GetComponent<Feeder>() != null) return "Workbench/Feeder";
                if (item.GetComponent<Generator>() != null || item.GetComponent<Saw>() != null) return "Gen/Saw";
                var owner = item.GetComponent<Character>();
                if (owner != null && owner.alive) return "aliveOwner";
                var inv = item.GetComponent<Inventory>() ?? item.GetComponentInChildren<Inventory>(true);
                if (inv == null) return "inv=null";
                if (inv.slots == null || inv.slots.Count == 0) return "slots=0";
                string types = "";
                int lootable = 0;
                for (int i = 0; i < inv.slots.Count; i++) {
                    var s = inv.slots[i];
                    var it = s != null ? s.invItem : null;
                    if (InvItemClass.isNull(it)) continue;
                    bool ok = IsLootableInvItem(it);
                    if (ok) lootable++;
                    types += (types.Length > 0 ? "," : "") + it.type + (ok ? ":ok" : ":skip");
                }
                if (lootable == 0) return "noLootable:[" + types + "]";
                return "ok:[" + types + "]";
} catch (System.Exception e) { return "ex:" + e.Message; }
        }
        public static bool IsSearchableContainer(Item item, Vector3 playerPos, float minPlayerDist, bool ignorePlayerFocus = false) {
            if (item == null) return false;
            try {
                if (item.isDroppedItem || item.disabled || item.beingDragged) return false;
                if (!item.gameObject.activeInHierarchy) return false;
                if (!item.hasInventory) return false;
                if (item.GetComponent<Trigger>() != null) return false;
                if (item.GetComponent<QuestItem>() != null || item.GetComponent<QuestItemReference>() != null || item.GetComponent<KeyReference>() != null || item.GetComponent<JournalNoteReference>() != null) return false;
                if (item.shadowArmor != null) return false;
                if (item.destroyToAccessInventory && !item.destroyed) return false;
                if (item.disarmTime > 0f && !item.searched) return false;
                var locked = item.GetComponent<Locked>();
                if (locked != null && locked.locked) return false;
                var padlock = item.GetComponent<Padlock>();
                if (padlock != null && padlock.locked) return false;
                if (item.GetComponent<Workbench>() != null || item.GetComponent<Feeder>() != null) return false;
                if (item.GetComponent<Generator>() != null || item.GetComponent<Saw>() != null) return false;
                var owner = item.GetComponent<Character>();
                if (owner != null && owner.alive) return false;
                var inv = item.GetComponent<Inventory>() ?? item.GetComponentInChildren<Inventory>(true);
                if (inv == null || inv.slots == null || inv.slots.Count == 0) return false;
                bool any = false;
                for (int i = 0; i < inv.slots.Count; i++) {
                    var s = inv.slots[i];
                    if (s != null && IsLootableInvItem(s.invItem)) { any = true; break; }
                }
                if (!any) return false;
                return PlayerFocusAllows(item, playerPos, minPlayerDist, ignorePlayerFocus);
} catch { return false; }
        }
        public static bool TrySearchContainer(Item container, Character c, Dictionary<string, int> found) {
            if (container == null || c == null) return false;
            var inv = c.inventory;
            if (inv == null) return false;
            try {
                var src = container.GetComponent<Inventory>();
                if (src == null || src.slots == null || src.slots.Count == 0) return false;
                bool movedAny = false;
                for (int i = 0; i < src.slots.Count; i++) {
                    var slot = src.slots[i];
                    if (slot == null || !IsLootableInvItem(slot.invItem)) continue;
                    if (!CanAccept(inv, slot.invItem)) continue;
                    string type = slot.invItem.type;
                    int moved = TransferAll(slot, inv);
                    if (moved > 0) {
                        movedAny = true;
                        if (found != null) {
                            int cur;
                            found.TryGetValue(type, out cur);
                            found[type] = cur + moved;
                        }
                    }
                }
                if (!movedAny) return false;
                container.searched = true;
                try {
                    var ch = container.GetComponent<Character>();
                    if (ch != null) ch.searched = true;
} catch { }
                try { src.refresh(); } catch { }
                try { inv.refresh(); } catch { }
                try { AudioController.Play("open_drawer"); } catch { }
                return true;
} catch (Exception e) {
                Plugin.Log.LogWarning("CompanionInventory.TrySearchContainer failed: " + e.Message);
                return false;
            }
        }
        public static bool CanAccept(Inventory inv, InvItemClass item) {
            if (inv == null || InvItemClass.isNull(item)) return false;
            try {
                int need = Mathf.Max(1, item.amount);
                int free = inv.getFreeSlots().Count;
                if (item.baseClass != null && item.baseClass.stackable) {
                    int max = Mathf.Max(1, item.baseClass.maxAmount);
                    int room = 0;
                    for (int i = 0; i < inv.slots.Count; i++) {
                        var it = inv.slots[i] != null ? inv.slots[i].invItem : null;
                        if (!InvItemClass.isNull(it) && it.type == item.type && it.amount < max) room += max - it.amount;
                    }
                    if (room >= need) return true;
                    return free > 0 && room + free * max >= need;
                }
                return free > 0;
} catch { return false; }
        }
        public static bool TryPickup(Item item, Character c, out string type, out int amount) {
            type = "";
            amount = 0;
            if (item == null || c == null) return false;
            var inv = c.inventory;
            if (inv == null) return false;
            try {
                if (!item.isDroppedItem || item.destroyed) return false;
                var src = item.GetComponent<Inventory>();
                if (src == null || src.slots == null || src.slots.Count == 0) return false;
                var slot = src.slots[0];
                if (slot == null || InvItemClass.isNull(slot.invItem)) return false;
                if (!CanAccept(inv, slot.invItem)) return false;
                type = slot.invItem.type;
                amount = TransferAll(slot, inv);
                if (amount <= 0) {
                    type = "";
                    return false;
                }
                int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
                if (remaining <= 0) {
                    try {
                        var p = Player.Instance;
                        if (p != null && p.selectedObject == item.transform) p.deselectObject();
} catch { }
                    try { Core.removeFromSaveable(item.transform); } catch { }
                    try {
                        var so = item.GetComponent<SaveableObject>();
                        if (so != null) so.removeFromSavedObjects();
} catch { }
                    try { UnityEngine.Object.Destroy(item.gameObject); } catch { }
                }
                inv.refresh();
                return true;
} catch (Exception e) {
                Plugin.Log.LogWarning("CompanionInventory.TryPickup failed: " + e.Message);
                return false;
            }
        }
        public static void GiveAllToPlayer(Character c, out int moved, out int left) {
            moved = 0;
            left = 0;
            if (c == null || c.inventory == null || Player.Instance == null) return;
            var inv = c.inventory;
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null || InvItemClass.isNull(slot.invItem)) continue;
                    int before = slot.invItem.amount;
                    try { slot.transferItemAllToPlayer(); } catch { }
                    int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
                    moved += before - remaining;
                    left += remaining;
                }
                if (moved > 0) {
                    try { Player.Instance.refreshRecipes(); } catch { }
                    inv.refresh();
                }
} catch (Exception e) { Plugin.Log.LogWarning("CompanionInventory.GiveAllToPlayer failed: " + e.Message); }
        }
        public static bool GiveSlotToPlayer(Character c, int index) {
            if (c == null || c.inventory == null || Player.Instance == null) return false;
            var inv = c.inventory;
            if (index < 0 || index >= inv.slots.Count) return false;
            var slot = inv.slots[index];
            if (slot == null || InvItemClass.isNull(slot.invItem)) return false;
            try {
                int before = slot.invItem.amount;
                slot.transferItemAllToPlayer();
                int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
                if (before - remaining > 0) {
                    try { Player.Instance.refreshRecipes(); } catch { }
                    inv.refresh();
                    return true;
                }
                return false;
} catch (Exception e) {
                Plugin.Log.LogWarning("CompanionInventory.GiveSlotToPlayer failed: " + e.Message);
                return false;
            }
        }
        private static readonly Dictionary<string, string> QueryAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "绷带", "bandages" }, { "酒精绷带", "bandages_alcohol" }, { "bandage", "bandages" }, { "bandages", "bandages" },
            { "木头", "wood" }, { "木材", "wood" }, { "木板", "plank" }, { "钉子", "nail" },
            { "布条", "cloth" }, { "布", "cloth" }, { "废铁", "junk" }, { "零件", "junk" },
            { "肉", "meat" }, { "罐头", "canned_meat" }, { "面包", "bread" }, { "蘑菇", "mushroom" },
            { "药", "pills" }, { "止痛药", "painkillers" }, { "止痛", "painkillers" }, { "酒", "alcohol" },
            { "酒精", "alcohol" }, { "烈酒", "alcohol" }, { "伏特加", "vodka" }, { "空瓶", "empty_bottle" },
            { "瓶子", "bottle" }, { "玻璃瓶", "bottle" }, { "汽油", "gasoline" }, { "火柴", "matches" },
            { "火把", "torch" }, { "信号弹", "flare" }, { "信号棒", "flare" }, { "照明弹", "flare" },
            { "照明棒", "flare" }, { "燃烧瓶", "molotov" }, { "火瓶", "molotov" }, { "莫洛托夫", "molotov" },
            { "汽油瓶", "molotov" }, { "手电", "flashlight" }, { "电池", "battery" }, { "弹药", "ammo" },
            { "子弹", "ammo" }
        };
        private static string NormalizeQuery(string q) {
            q = (q ?? "").Trim().ToLowerInvariant();
            q = System.Text.RegularExpressions.Regex.Replace(q, @"^(?:a|an|the|one|some|any)(?:\s+|$)", "");
            q = System.Text.RegularExpressions.Regex.Replace(q, @"^(?:一|1)?(?:个|些|点|把|件|瓶|包|盒|份|张|块|根|条|支|颗|粒)", "");
            return q.Trim();
        }
        public static string ResolveQuery(string query) {
            string q = NormalizeQuery(query);
            if (string.IsNullOrEmpty(q)) return "";
            string alias;
            if (QueryAliases.TryGetValue(q, out alias)) return alias;
            return q;
        }
        public static bool HasMatchingItem(Character c, string query) {
            if (c == null || c.inventory == null || string.IsNullOrWhiteSpace(query)) return false;
            string q = ResolveQuery(query);
            if (string.IsNullOrEmpty(q)) return false;
            var inv = c.inventory;
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null || InvItemClass.isNull(slot.invItem)) continue;
                    string type = slot.invItem.type ?? "";
                    string name = DisplayName(type).ToLowerInvariant();
                    if (type.ToLowerInvariant().Contains(q) || name.Contains(q)) return true;
                }
} catch { }
            return false;
        }
        public static int GiveTypeToPlayer(Character c, string query, out int moved) {
            moved = 0;
            if (c == null || c.inventory == null || Player.Instance == null || string.IsNullOrWhiteSpace(query)) return 0;
            string q = NormalizeQuery(query);
            if (string.IsNullOrEmpty(q)) return 0;
            string alias;
            if (QueryAliases.TryGetValue(q, out alias)) q = alias;
            var inv = c.inventory;
            int touched = 0;
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null || InvItemClass.isNull(slot.invItem)) continue;
                    string type = slot.invItem.type ?? "";
                    string name = DisplayName(type).ToLowerInvariant();
                    if (!(type.ToLowerInvariant().Contains(q) || name.Contains(q))) continue;
                    int before = slot.invItem.amount;
                    try { slot.transferItemAllToPlayer(); } catch { }
                    int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
                    moved += before - remaining;
                    touched++;
                }
                if (moved > 0) {
                    try { Player.Instance.refreshRecipes(); } catch { }
                    inv.refresh();
                }
} catch (Exception e) { Plugin.Log.LogWarning("CompanionInventory.GiveTypeToPlayer failed: " + e.Message); }
            return touched;
        }
        public static bool GiveOneToPlayer(Character c, string type) {
            if (c == null || c.inventory == null || Player.Instance == null || string.IsNullOrEmpty(type)) return false;
            var inv = c.inventory;
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    if (slot == null || InvItemClass.isNull(slot.invItem) || slot.invItem.type != type) continue;
                    int before = slot.invItem.amount;
                    slot.transferItemToPlayer();
                    int remaining = InvItemClass.isNull(slot.invItem) ? 0 : slot.invItem.amount;
                    if (before - remaining > 0) {
                        try { Player.Instance.refreshRecipes(); } catch { }
                        inv.refresh();
                        return true;
                    }
                }
} catch (Exception e) { Plugin.Log.LogWarning("CompanionInventory.GiveOneToPlayer failed: " + e.Message); }
            return false;
        }
        public static int CountType(Character c, string type) {
            if (c == null || c.inventory == null || string.IsNullOrEmpty(type)) return 0;
            try { return c.inventory.getItemAmount(type); } catch { return 0; }
        }
        public static bool Open(Character c) {
            if (c == null || Player.Instance == null) return false;
            var p = Player.Instance;
            if (p.Inventory == null || !p.alive || p.dying || p.inEpilogue || Core.mainMenu || Core.loadingGame || Core.Paused
                || p.inMenu() || (p.Crafting != null && p.Crafting.open) || (Controller.Instance != null && Controller.Instance.playingCutscene) || Time.timeScale <= 0f) return false;
            var inv = Ensure(c);
            if (inv == null) return false;
            try {
                if (inv.open) {
                    if (p.openedItemInventory == inv && p.Inventory != null && p.Inventory.open) return true;
                    try { inv.hide(); } catch { }
                }
                if (p.openedItemInventory != null || p.openedItemInventory2 != null || (p.Inventory != null && p.Inventory.open)) {
                    try { p.closeInventory(); } catch { }
                }
                try { p.closePopups(); } catch { }
                if (p.dragging && p.itemBeingDragged != null) { try { p.itemBeingDragged.dragMe(); } catch { } }
                string name = (ModConfig.CompanionName.Value ?? "").Trim();
                if (name.Length == 0) name = "Steve";
                try { p.interruptProgressBar(); } catch { }
                try { p.stopRunning(); } catch { }
                try { p.deselectObject(true); } catch { }
                p.setOpenedItemInventory(inv);
                p.openInventory();
                inv.show(name + "的背包");
                try { AudioController.Play("open_drawer"); } catch { }
                return true;
} catch (Exception e) {
                Plugin.Log.LogWarning("CompanionInventory.Open failed: " + e.Message);
                return false;
            }
        }
        public static void CloseIfOpen(Character c) {
            if (c == null || c.inventory == null || Player.Instance == null) return;
            try {
                var inv = c.inventory;
                if (Player.Instance.openedItemInventory == inv || Player.Instance.openedItemInventory2 == inv) {
                    Player.Instance.closeInventory();
                    if (Player.Instance.openedItemInventory == inv) Player.Instance.setOpenedItemInventory(null);
                    if (Player.Instance.openedItemInventory2 == inv) Player.Instance.openedItemInventory2 = null;
} else if (inv.open) {
                    inv.hide();
                    try { AudioController.Play("close_drawer"); } catch { }
                }
} catch { }
        }
        public static bool IsOpen(Character c) { return c != null && c.inventory != null && c.inventory.open; }
        private static int CountType(Inventory inv, string type) {
            if (inv == null || inv.slots == null || string.IsNullOrEmpty(type)) return 0;
            int total = 0;
            for (int i = 0; i < inv.slots.Count; i++) {
                var sl = inv.slots[i];
                var it = sl != null ? sl.invItem : null;
                if (it == null || InvItemClass.isNull(it) || it.type != type) continue;
                total += Math.Max(0, it.amount);
            }
            return total;
        }
        public static bool AddItemSafe(Character c, InvItemClass item, bool dropIfFull = true) {
            if (c == null || c.inventory == null || item == null || InvItemClass.isNull(item)) return false;
            try {
                var inv = c.inventory;
                string t = item.type ?? "";
                int origAmt = Math.Max(1, item.amount);
                int before = CountType(inv, t);
                try { inv.addItem(item, false); } catch { }
                int after = CountType(inv, t);
                int added = Math.Max(0, Math.Min(origAmt, after - before));
                int remain = origAmt - added;
                if (remain <= 0) return true;
                if (dropIfFull && Player.Instance != null) {
                    try {
                        var drop = new InvItemClass(t, item.durability > 0f ? item.durability : 1f, remain);
                        if (item.ammo > 0) drop.ammo = item.ammo;
                        Transform spawned = Player.Instance.spawnDroppedInvItem(drop);
                        if (spawned != null) {
                            Vector3 cpos = c.transform.position;
                            float jx = UnityEngine.Random.Range(-14f, 14f);
                            float jz = UnityEngine.Random.Range(-14f, 14f);
                            spawned.position = new Vector3(cpos.x + jx, cpos.y, cpos.z + jz);
                        }
} catch (Exception de) { Plugin.Log.LogWarning("[Inv] drop overflow failed (" + t + "): " + de.Message); }
                }
                return false;
} catch (Exception e) {
                Plugin.Log.LogWarning("[Inv] AddItemSafe failed (" + (item.type ?? "?") + "): " + e.Message);
                return false;
            }
        }
        public static void RefreshLabel(Character c) {
            if (c == null || c.inventory == null || !c.inventory.open || c.inventory.thisLabel == null) return;
            try {
                string name = (ModConfig.CompanionName.Value ?? "").Trim();
                if (name.Length == 0) name = "Steve";
                c.inventory.thisLabel.leftText.text = name + "的背包";
                c.inventory.thisLabel.leftText.Commit();
} catch { }
        }
    }
}