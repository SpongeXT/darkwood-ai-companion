using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
namespace DarkwoodAICompanion.Perception {
    public class NearbyEnemy {
        public Character Character;
        public string Name;
        public Faction Faction;
        public float Distance;
        public float Health;
    }
    public class GameSnapshot {
        public bool InGame;
        public Vector3 PlayerPos;
        public float PlayerHealth;
        public float PlayerMaxHealth;
        public Vector3 CompanionPos;
        public float CompanionHealth;
        public float CompanionMaxHealth;
        public bool CompanionAlive;
        public bool CompanionDowned;
        public string CompanionStatusZh = "";
        public string CompanionStatusEn = "";
        public int Day;
        public int TimeMinutes;
        public string ClockTime = "";
        public bool Night;
        public bool Rain;
        public string Place = "";
        public string LocationId = "";
        public string LocationZh = "";
        public string LocationEn = "";
        public string BiomeZh = "";
        public string BiomeEn = "";
        public string BagZh = "";
        public string BagEn = "";
        public string CompanionWeaponZh = "";
        public string CompanionWeaponEn = "";
        public string PlayerBagZh = "";
        public string PlayerBagEn = "";
        public string PlayerItemZh = "";
        public string PlayerItemEn = "";
        public float PlayerStamina;
        public float PlayerMaxStamina;
        public float PlayerSaturation;
        public float PlayerMaxSaturation;
        public bool PlayerRunning;
        public bool PlayerCrawling;
        public string PlayerStatusZh = "";
        public string PlayerStatusEn = "";
        public float CompanionDistance;
        public string TimeToNightZh = "";
        public string TimeToNightEn = "";
        public string FocusZh = "";
        public string FocusEn = "";
        public string LocksZh = "";
        public string LocksEn = "";
        public string NearbyZh = "";
        public string NearbyEn = "";
        public string KnowledgeZh = "";
        public string KnowledgeEn = "";
        public string KnowledgeHintZh = "";
        public string Doing = "";
        public List<NearbyEnemy> Enemies = new List<NearbyEnemy>();
        public float NearestEnemyDistance = 9999f;
    }
    internal static class GameStateReader {
        private const float MaxEnemyDistance = 500f;
        private static readonly GameSnapshot _snapshot = new GameSnapshot();
        private static readonly List<NearbyEnemy> _enemyPool = new List<NearbyEnemy>();
        private static Character[] _allCharacters = new Character[0];
        private static float _nextScan;
        private static readonly List<Character> _chars = new List<Character>(32);
        private static float _nextLockScan;
        private static string _locksZh = "";
        private static string _locksEn = "";
        private static readonly Collider[] NearbyBuffer = new Collider[256];
        private const int NearbyLayerMask = 44165633;
        private static float _nextNearbyScan;
        private static string _nearbyZh = "";
        private static string _nearbyEn = "";
        private static readonly HashSet<string> _knownCodes = new HashSet<string>();
        private static float _nextJournalScan;
        private static string _knowledgeZh = "";
        private static string _knowledgeEn = "";
        private static string _knowledgeHintZh = "";
        public static bool IsCodeKnown(string code) {
            if (string.IsNullOrEmpty(code)) return false;
            return _knownCodes.Contains(code);
        }
        private static void ScanJournal() {
            try {
                var ui = Singleton<UI>.Instance;
                var journal = ui != null ? ui.journal : null;
                if (journal == null) return;
                var notes = new List<KeyValuePair<int, string>>();
                var entries = new List<KeyValuePair<int, string>>();
                var locs = new List<string>();
                _knownCodes.Clear();
                var db = Singleton<JournalDatabase>.Instance;
                if (journal.notesDict != null && db != null) {
                    foreach (var kv in journal.notesDict) {
                        JournalNote.Note note = null;
                        try { note = db.getNote(kv.Key); } catch { }
                        if (note == null || note.texts == null) continue;
                        var sb = new StringBuilder();
                        for (int i = 0; i < note.texts.Count; i++) {
                            var t = note.texts[i];
                            if (t == null || string.IsNullOrEmpty(t.text)) continue;
                            string txt = "";
                            if (t.randomNumber) {
                                try { txt = Singleton<RandomNumberGenerator>.Instance.numbersDict[t.text].number.ToString(); } catch { }
} else {
                                try { txt = Language.Get(t.text, "Notes"); } catch { }
                                if (t.locationText) {
                                    try { txt = journal.convertToLocationText(txt, t.locationName, false); } catch { }
                                }
                            }
                            if (string.IsNullOrEmpty(txt)) continue;
                            if (sb.Length > 0) sb.Append(" ");
                            sb.Append(txt);
                        }
                        string full = sb.ToString().Trim();
                        if (full.Length == 0) continue;
                        foreach (Match m in Regex.Matches(full, "\\d{4}")) _knownCodes.Add(m.Value);
                        string noteTitle = "";
                        try {
                            string nk = kv.Key + "_name";
                            if (Language.HasKey(nk, "Notes")) noteTitle = Language.Get(nk, "Notes");
                            else if (Language.HasKey(nk, "Items")) noteTitle = Language.Get(nk, "Items");
} catch { }
                        if (!string.IsNullOrEmpty(noteTitle)) full = noteTitle + "：" + full;
                        if (full.Length > 180) full = full.Substring(0, 180) + "…";
                        int picked = 0;
                        try { picked = kv.Value != null ? kv.Value.timePickedUp : 0; } catch { }
                        notes.Add(new KeyValuePair<int, string>(picked, full));
                    }
                }
                if (journal.journalEntriesDict != null) {
                    foreach (var kv in journal.journalEntriesDict) {
                        string txt = "";
                        try { txt = Language.Get(kv.Key + "_desc", "JournalEntries"); } catch { }
                        if (string.IsNullOrEmpty(txt) || txt == kv.Key + "_desc") continue;
                        try {
                            var je = db != null ? db.getJournalEntry(kv.Key) : null;
                            if (je != null && !string.IsNullOrEmpty(je.locationName)) txt = journal.convertToLocationText(txt, je.locationName, false);
} catch { }
                        txt = txt.Replace("\r", " ").Replace("\n", " ").Trim();
                        string entryTitle = "";
                        try { entryTitle = Language.Get(kv.Key + "_name", "JournalEntries"); } catch { }
                        if (!string.IsNullOrEmpty(entryTitle) && entryTitle != kv.Key + "_name") txt = entryTitle + "：" + txt;
                        if (txt.Length > 160) txt = txt.Substring(0, 160) + "…";
                        int entryDay = 0;
                        try { entryDay = kv.Value != null ? kv.Value.day : 0; } catch { }
                        entries.Add(new KeyValuePair<int, string>(entryDay, txt));
                    }
                }
                if (journal.locationsDict != null) {
                    foreach (var kv in journal.locationsDict) {
                        string txt = "";
                        try { txt = Language.Get(kv.Value, "Notes"); } catch { }
                        if (string.IsNullOrEmpty(txt) || txt == kv.Value) continue;
                        locs.Add(txt);
                    }
                }
                notes.Sort((a, b) => b.Key.CompareTo(a.Key));
                entries.Sort((a, b) => b.Key.CompareTo(a.Key));
                int chapterId = 0;
                try { var wg = Singleton<WorldGenerator>.Instance; if (wg != null) chapterId = wg.chapterID; } catch { }
                _knowledgeZh = ComposeKnowledge(chapterId, notes, entries, locs, 8, 10, 12, 3400);
                _knowledgeEn = _knowledgeZh;
                _knowledgeHintZh = ComposeKnowledge(chapterId, notes, entries, locs, 12, 20, 16, 6000);
} catch { }
        }
        private static string ComposeKnowledge(int chapterId, List<KeyValuePair<int, string>> notes, List<KeyValuePair<int, string>> entries, List<string> locs, int maxNotes, int maxEntries, int maxLocs, int maxChars) {
            var sb = new StringBuilder();
            if (chapterId > 0) sb.Append(chapterId == 1 ? "你在第一章。" : (chapterId == 2 ? "你在第二章。" : "你在第" + chapterId + "章。"));
            if (notes.Count > 0) {
                sb.Append("你翻过的笔记：");
                int n = Mathf.Min(notes.Count, maxNotes);
                for (int i = 0; i < n; i++) { if (i > 0) sb.Append(" / "); sb.Append(notes[i].Value); }
                sb.Append("。\n");
            }
            if (entries.Count > 0) {
                sb.Append("你听来的事：");
                int n = Mathf.Min(entries.Count, maxEntries);
                for (int i = 0; i < n; i++) { if (i > 0) sb.Append(" / "); sb.Append(entries[i].Value); }
                sb.Append("。\n");
            }
            if (locs.Count > 0) {
                sb.Append("去过/听说过的地方：");
                int n = Mathf.Min(locs.Count, maxLocs);
                for (int i = 0; i < n; i++) { if (i > 0) sb.Append("、"); sb.Append(locs[i]); }
                sb.Append("。");
            }
            string text = Regex.Replace(sb.ToString(), @"\{[0-9]+\}", "").Trim();
            if (text.Length > maxChars) text = text.Substring(0, maxChars) + "…";
            return text;
        }
        private static void ScanNearby(Character companion, Vector3 playerPos) {
            _nearbyZh = "";
            _nearbyEn = "";
            try {
                int n = Physics.OverlapSphereNonAlloc(playerPos, 420f, NearbyBuffer, NearbyLayerMask, QueryTriggerInteraction.Collide);
                var names = new List<string>();
                for (int i = 0; i < n && names.Count < 8; i++) {
                    var col = NearbyBuffer[i];
                    if (col == null) continue;
                    var item = col.GetComponent<Item>();
                    if (item == null) item = col.GetComponentInParent<Item>();
                    if (item == null) continue;
                    if (companion != null && (item.gameObject == companion.gameObject || item.transform.IsChildOf(companion.transform))) continue;
                    var p = Player.Instance;
                    if (p != null && (item.gameObject == p.gameObject || item.transform.IsChildOf(p.transform))) continue;
                    bool container = !item.isDroppedItem;
                    if (container) {
                        if (!DarkwoodAICompanion.Companion.CompanionInventory.IsSearchableContainer(item, playerPos, 0f, true)) continue;
} else { if (!DarkwoodAICompanion.Companion.CompanionInventory.IsLootable(item, playerPos, 0f, true)) continue; }
                    var inv = item.GetComponent<Inventory>();
                    if (inv == null || inv.slots == null || inv.slots.Count == 0) continue;
                    bool any = false;
                    string type = "";
                    for (int s = 0; s < inv.slots.Count; s++) {
                        var slot = inv.slots[s];
                        if (slot == null || !DarkwoodAICompanion.Companion.CompanionInventory.IsLootableInvItem(slot.invItem)) continue;
                        any = true;
                        if (string.IsNullOrEmpty(type)) type = slot.invItem.type;
                    }
                    if (!any) continue;
                    string name = "";
                    if (container) {
                        try { name = Language.Get(item.name, "Objects"); } catch { }
                        if (name == item.name) name = "";
                    }
                    if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(type)) name = DarkwoodAICompanion.Companion.CompanionInventory.DisplayName(type);
                    if (string.IsNullOrEmpty(name)) name = item.name;
                    if (string.IsNullOrEmpty(name) || names.Contains(name)) continue;
                    names.Add(name);
                }
                if (names.Count > 0) {
                    _nearbyZh = string.Join("、", names.ToArray());
                    _nearbyEn = string.Join(", ", names.ToArray());
                }
} catch { }
        }
        private static void ReadFocus(GameSnapshot s, Player p) {
            s.FocusZh = "";
            s.FocusEn = "";
            try {
                Transform t = p.selectedObject;
                if (t == null) return;
                var pad = t.GetComponentInParent<Padlock>();
                if (pad != null) {
                    string code = pad.combination ?? "";
                    bool locked = pad.locked;
                    if (locked && code.Length > 0 && IsCodeKnown(code)) {
                        s.FocusZh = "一个密码锁，还锁着，密码是 " + code;
                        s.FocusEn = "a padlock, still locked, the combination is " + code;
} else if (locked) {
                        s.FocusZh = "一个密码锁，还锁着，密码你不知道（你还没找到写着密码的笔记）";
                        s.FocusEn = "a padlock, still locked — you don't know the combination";
} else {
                        s.FocusZh = "一个已经打开的密码锁";
                        s.FocusEn = "an opened padlock";
                    }
                    return;
                }
                var ch = t.GetComponentInParent<Character>();
                if (ch != null) {
                    string nm = ch.gameObject.name;
                    s.FocusZh = DarkwoodAICompanion.Brain.PromptBuilder.DescribeEnemy(nm, true);
                    s.FocusEn = DarkwoodAICompanion.Brain.PromptBuilder.DescribeEnemy(nm, false);
                    return;
                }
                var door = t.GetComponentInParent<Door>();
                if (door != null) {
                    string zh = "一扇门";
                    string en = "a door";
                    if (door.destroyed) { zh += "，已经坏了"; en += ", broken"; }
                    else if (door.barricaded) { zh += "，被钉死了"; en += ", barricaded"; }
                    else if (door.blocked) { zh += "，打不开"; en += ", blocked"; }
                    s.FocusZh = zh;
                    s.FocusEn = en;
                    return;
                }
                var gen = t.GetComponentInParent<Generator>();
                if (gen != null) {
                    s.FocusZh = gen.isOn ? "发电机，开着" : "发电机，关着";
                    s.FocusEn = gen.isOn ? "a generator, running" : "a generator, switched off";
                    return;
                }
                var item = t.GetComponentInParent<Item>();
                if (item != null) {
                    string nm = DarkwoodAICompanion.Companion.CompanionInventory.DisplayName(item.name);
                    if (string.IsNullOrEmpty(nm)) nm = item.name;
                    string zh = item.isDroppedItem ? "地上的" + nm : nm;
                    string en = item.isDroppedItem ? nm + " on the ground" : nm;
                    var inv = item.GetComponent<Inventory>();
                    if (inv != null && inv.slots != null && inv.slots.Count > 0) {
                        string inside = DarkwoodAICompanion.Companion.CompanionInventory.Describe(inv, true);
                        if (!string.IsNullOrEmpty(inside)) {
                            if (inside.Length > 60) inside = inside.Substring(0, 60) + "…";
                            zh += "（里面有：" + inside + "）";
                            en += " (inside: " + inside + ")";
} else if (!item.isDroppedItem) {
                            zh += "（空的）";
                            en += " (empty)";
                        }
                    }
                    s.FocusZh = zh;
                    s.FocusEn = en;
                    return;
                }
                string raw = t.gameObject.name;
                if (!string.IsNullOrEmpty(raw)) {
                    s.FocusZh = raw;
                    s.FocusEn = raw;
                }
} catch { }
        }
        private static void ScanLocks(Vector3 playerPos) {
            _locksZh = "";
            _locksEn = "";
            try {
                var locks = UnityEngine.Object.FindObjectsOfType<Padlock>();
                for (int i = 0; i < locks.Length && i < 64; i++) {
                    var pad = locks[i];
                    if (pad == null || !pad.locked) continue;
                    string code = pad.combination ?? "";
                    if (code.Length == 0) continue;
                    float d = Core.trueDistance(pad.transform.position, playerPos);
                    if (d > 150f) continue;
                    if (IsCodeKnown(code)) {
                        _locksZh = "旁边有个密码锁，密码是 " + code;
                        _locksEn = "there's a padlock nearby, the combination is " + code;
} else {
                        _locksZh = "旁边有个密码锁，锁着，密码你不知道";
                        _locksEn = "there's a padlock nearby, locked — you don't know the combination";
                    }
                    break;
                }
} catch { }
        }
        public static void LocationName(string id, out string zh, out string en) {
            zh = null;
            en = null;
            switch (id) {
                case "med_cottage_tree_01": zh = "干枯草地庇护所"; en = "Dry Meadow hideout"; break;
                case "big_farm_02": zh = "寂静森林庇护所"; en = "Silent Forest hideout"; break;
                case "big_hideout_03": zh = "古老之森庇护所"; en = "Old Woods hideout"; break;
                case "med_hideout_05": zh = "庇护所"; en = "Hideout"; break;
                case "big_pigsheds_01": zh = "猪棚"; en = "Pig shed"; break;
                case "big_church_ruins_01": zh = "教堂遗址"; en = "Church ruins"; break;
                case "med_junkyard_01": zh = "垃圾场"; en = "Junkyard"; break;
                case "sub_radioTower": zh = "无线电塔"; en = "Radio tower"; break;
                case "big_hunter_01": zh = "猎人小屋"; en = "Hunter's house"; break;
                case "med_musicianHideout_01": zh = "筒仓"; en = "Silo"; break;
                case "med_cottageTrailer_01": zh = "玉米地后的小屋"; en = "Cottage behind the corn field"; break;
                case "sub_border_gate_05_treeVillage": zh = "村庄"; en = "Village"; break;
                case "big_trainWreck_01":
                case "big_trainWre": zh = "火车残骸"; en = "Train wreck"; break;
                case "med_camp_swamp_01": zh = "营地"; en = "Campsite"; break;
                case "sub_snail_01": zh = "垃圾场边的小屋"; en = "Cottage near the junkyard"; break;
                case "outside_cottage_snail_01": zh = "蜗牛小屋"; en = "Snail's cottage"; break;
                case "sub_burned_01": zh = "被烧毁的小屋"; en = "Burned cottage"; break;
                case "sub_border_road_01": zh = "公路"; en = "Road"; break;
                case "sub_border_railroad_01": zh = "铁路轨道"; en = "Railroad tracks"; break;
                case "med_wolfman_camp_01":
                case "med_wolfman_camp_02": zh = "狼人营地"; en = "Wolf's camp"; break;
                case "med_wolfmanHideout_01": zh = "畜棚废墟"; en = "Barn ruins"; break;
                case "outside_village_ch2_cellar_01": zh = "地窖"; en = "Cellar"; break;
                case "outside_church_underground_01":
                case "outside_church_underground_02": zh = "教堂地下"; en = "Church underground"; break;
                case "sub_borderDoctor_01": zh = "营地"; en = "Camp"; break;
                case "sub_gate_villageEntrance_01": zh = "前往村庄之路"; en = "Road to the village"; break;
                case "sub_gate_meadowForest_01": zh = "寂静森林入口"; en = "Entrance to Silent Forest"; break;
                case "sub_gate_doctorEntrance_01": zh = "通往医生家的路"; en = "Road to the Doctor's house"; break;
                case "big_burned_houses_01": zh = "被烧毁的宅子"; en = "Burned houses"; break;
                case "med_cottage_dogs_01": zh = "村舍"; en = "Cottage"; break;
                case "sub_cottage_dogs_01":
                case "sub_border_cottage_01": zh = "小屋"; en = "Cottage"; break;
                case "sub_burned_house_small_01":
                case "mini_burned_house_01": zh = "被烧毁的房屋"; en = "Burned house"; break;
                case "mini_tent_camp_01":
                case "mini_tent_camp_02":
                case "gridObj_tent_respawn_01": zh = "营地"; en = "Camp"; break;
                case "big_baba_01": zh = "鸡夫人的房子"; en = "Chicken Lady's house"; break;
                case "big_piotrek_01": zh = "皮奥特克的住宅"; en = "Piotrek's house"; break;
                case "big_swamp_lake_02": zh = "大湖"; en = "Great lake"; break;
                case "med_bunker_enter_01": zh = "地下入口"; en = "Underground entrance"; break;
                case "med_butcher_house_01": zh = "房屋"; en = "House"; break;
                case "med_mushroomGranny_01": zh = "蘑菇林空地"; en = "Mushroom glade"; break;
                case "med_musican_house_01": zh = "诡异的屋子"; en = "Creepy house"; break;
                case "med_wolf_01": zh = "锯木厂"; en = "Sawmill"; break;
                case "mini_tank_wreck_01":
                case "mini_tank_wreck_02": zh = "坦克残骸"; en = "Tank wreck"; break;
                case "outside_bunker_underground_02":
                case "outside_bunker_underground_part2_01": zh = "地下通道"; en = "Underground passage"; break;
                case "outside_doctor_house_01": zh = "医生的住宅"; en = "Doctor's house"; break;
                case "sub_border_dziura_01": zh = "洞穴"; en = "Holes"; break;
                case "sub_border_gate_02_bridge": zh = "木桥"; en = "Bridge"; break;
                case "sub_border_river_01": zh = "小溪"; en = "Brook"; break;
                case "sub_maskFamily_cottage_01": zh = "沼泽小屋"; en = "Swamp cottage"; break;
                case "sub_maskFamily_shed_01": zh = "旧棚"; en = "Old shed"; break;
                case "sub_quarry_01": zh = "采石场"; en = "Quarry"; break;
                case "sub_sunkenHouse_01": zh = "沉入水的房子"; en = "Sunken house"; break;
                case "sub_mi17_01": zh = "直升机残骸"; en = "Wreckage"; break;
                case "sub_dream_tutorial_cottage_01": zh = "被遗弃的房屋"; en = "Abandoned house"; break;
                case "sub_dream_tutorial_brokenTree_01": zh = "倒下的树"; en = "Fallen tree"; break;
                case "gridObj_cottageRuin_1_01":
                case "gridObj_cottageRuin_1_02":
                case "gridObj_cottageRuin_1_03":
                case "gridObj_cottageRuin_1_04":
                case "gridObj_cottageRuin_1_05":
                case "gridObj_cottageRuin_1_06":
                case "gridObj_cottageRuin_2_01":
                case "gridObj_cottageRuin_2_02":
                case "gridObj_cottageRuin_2_04": zh = "废墟"; en = "Ruin"; break;
            }
        }
        public static Character[] AllCharacters {
            get {
                if (Time.time >= _nextScan) {
                    _nextScan = Time.time + 0.5f;
                    _chars.Clear();
                    var p = Player.Instance;
                    if (p != null) {
                        try {
                            var cols = Core.getCharactersAround(p.transform.position, MaxEnemyDistance);
                            for (int i = 0; i < cols.Length; i++) {
                                var c = cols[i] != null ? cols[i].GetComponentInParent<Character>() : null;
                                if (c != null && !_chars.Contains(c)) _chars.Add(c);
                            }
} catch { }
                    }
                    _allCharacters = _chars.ToArray();
                }
                return _allCharacters;
            }
        }
        public static bool IsHostileFaction(Faction f) { return f == Faction.mutant || f == Faction.animalAggressive || f == Faction.villagerPsycho || f == Faction.army; }
        public static bool IsHostile(Character c, Character companion) {
            if (c == null || !c.alive) return false;
            if (c == companion) return false;
            if (c.invisible || c.ignoreMe || c.dummy || c.fakeCharacter) return false;
            if (c.faction == Faction.player) return false;
            bool attacksPlayer = false;
            try { attacksPlayer = c.attacksFaction(Faction.player); } catch { }
            if (attacksPlayer) return true;
            if (c.aggressiveness == Aggressiveness.follower || c.aggressiveness == Aggressiveness.neutral) return false;
            return IsHostileFaction(c.faction);
        }
        public static GameSnapshot Read(Character companion) {
            var s = _snapshot;
            s.InGame = false;
            s.Enemies.Clear();
            s.NearestEnemyDistance = 9999f;
            s.CompanionAlive = false;
            s.CompanionDowned = false;
            s.CompanionHealth = 0f;
            s.CompanionMaxHealth = 0f;
            s.CompanionStatusZh = "";
            s.CompanionStatusEn = "";
            s.PlayerStatusZh = "";
            s.PlayerStatusEn = "";
            s.CompanionDistance = 0f;
            s.TimeToNightZh = "";
            s.TimeToNightEn = "";
            var p = Player.Instance;
            if (p == null) return s;
            var ctrl = Controller.Instance;
            s.InGame = p.alive && !p.dying && ctrl != null && !Core.loadingGame;
            s.PlayerPos = p.transform.position;
            s.PlayerHealth = p.health;
            s.PlayerMaxHealth = p.maxHealth;
            if (companion != null) {
                s.CompanionPos = companion.transform.position;
                s.CompanionHealth = companion.health;
                s.CompanionMaxHealth = companion.maxHealth;
                s.CompanionAlive = companion.alive;
                try { s.CompanionDistance = Vector3.Distance(companion.transform.position, p.transform.position); } catch { }
                var mgr = DarkwoodAICompanion.Companion.CompanionManager.Instance;
                bool downed = mgr != null && mgr.IsDowned;
                s.CompanionDowned = downed;
                var zh = new List<string>();
                var en = new List<string>();
                if (downed) { zh.Add("重伤倒地，动弹不得，等对方来救"); en.Add("DOWNED and immobilized, waiting to be revived"); }
                if (companion.inBearTrap) { zh.Add("被捕兽夹夹住了，动不了"); en.Add("caught in a bear trap, immobilized"); }
                try {
                    if (companion.effects != null) {
                        if (companion.effects.hasEffectType(CharacterEffectType.burn) || companion.effects.hasEffectType(CharacterEffectType.burnSpecial)) { zh.Add("正在燃烧，持续掉血"); en.Add("burning"); }
                        if (companion.effects.hasEffectType(CharacterEffectType.gas)) { zh.Add("在毒雾里呛着，持续掉血"); en.Add("choking in toxic gas"); }
                        if (companion.poisoned || companion.effects.hasEffectType(CharacterEffectType.poison)) { zh.Add("中毒了"); en.Add("poisoned"); }
                        if (companion.bleeding || companion.effects.hasEffectType(CharacterEffectType.bleeding)) { zh.Add("在流血"); en.Add("bleeding"); }
} else {
                        if (companion.poisoned) { zh.Add("中毒了"); en.Add("poisoned"); }
                        if (companion.bleeding) { zh.Add("在流血"); en.Add("bleeding"); }
                    }
} catch { }
                s.CompanionStatusZh = zh.Count > 0 ? string.Join("，", zh.ToArray()) : "正常";
                s.CompanionStatusEn = en.Count > 0 ? string.Join(", ", en.ToArray()) : "fine";
            }
            try {
                var w = p.whereAmI;
                if (w != null) {
                    string biome = "";
                    try {
                        if (w.currentBiome != null) {
                            switch (w.currentBiome.type) {
                                case Biome.Type.forest: biome = "forest"; break;
                                case Biome.Type.forest_dense: biome = "dense_forest"; break;
                                case Biome.Type.forest_mutated: biome = "mutated_forest"; break;
                                case Biome.Type.swamp: biome = "swamp"; break;
                                case Biome.Type.meadow: biome = "meadow"; break;
                            }
                        }
} catch { }
                    bool inside = false, underground = false;
                    try { inside = w.bigLocation != null; } catch { }
                    try { underground = w.inUndergroundLocation; } catch { }
                    s.Place = underground ? "underground" : (inside ? "inside" : biome);
                    switch (biome) {
                        case "meadow": s.BiomeZh = "干枯草地"; s.BiomeEn = "Dry Meadow"; break;
                        case "forest": s.BiomeZh = "寂静森林"; s.BiomeEn = "Silent Forest"; break;
                        case "dense_forest": s.BiomeZh = "密林深处"; s.BiomeEn = "deep dense forest"; break;
                        case "mutated_forest": s.BiomeZh = "古老之森"; s.BiomeEn = "Old Woods"; break;
                        case "swamp": s.BiomeZh = "沼泽地"; s.BiomeEn = "Swamp"; break;
                        default: s.BiomeZh = ""; s.BiomeEn = ""; break;
                    }
                    s.LocationId = "";
                    s.LocationZh = "";
                    s.LocationEn = "";
                    try {
                        Location loc = w.location != null ? w.location : w.bigLocation;
                        if (loc != null) {
                            string id = Core.getTrueLocationName(loc.name);
                            s.LocationId = id ?? "";
                            string lzh, len;
                            LocationName(id, out lzh, out len);
                            if (lzh == null) {
                                try { lzh = Language.Get(id, "UI"); } catch { }
                                if (lzh == id) lzh = "";
                                len = lzh;
                            }
                            s.LocationZh = lzh ?? "";
                            s.LocationEn = len ?? "";
                        }
} catch { }
                }
} catch { }
            try {
                s.PlayerStamina = p.stamina;
                s.PlayerMaxStamina = p.maxStamina;
                s.PlayerSaturation = p.saturation;
                s.PlayerMaxSaturation = p.maxSaturation;
                s.PlayerRunning = p.running;
                s.PlayerCrawling = p.crawling;
} catch { }
            try {
                var pzh = new List<string>();
                var pen = new List<string>();
                if (p.inBearTrap) { pzh.Add("被捕兽夹夹住了"); pen.Add("caught in a bear trap"); }
                try {
                    if (p.effects != null) {
                        if (p.effects.hasEffectType(CharacterEffectType.burn) || p.effects.hasEffectType(CharacterEffectType.burnSpecial)) { pzh.Add("正在燃烧"); pen.Add("burning"); }
                        if (p.effects.hasEffectType(CharacterEffectType.gas)) { pzh.Add("在毒雾里呛着"); pen.Add("choking in toxic gas"); }
                        if (p.poisoned || p.effects.hasEffectType(CharacterEffectType.poison)) { pzh.Add("中毒了"); pen.Add("poisoned"); }
                        if (p.bleeding || p.effects.hasEffectType(CharacterEffectType.bleeding)) { pzh.Add("在流血"); pen.Add("bleeding"); }
} else {
                        if (p.poisoned) { pzh.Add("中毒了"); pen.Add("poisoned"); }
                        if (p.bleeding) { pzh.Add("在流血"); pen.Add("bleeding"); }
                    }
} catch { }
                s.PlayerStatusZh = string.Join("，", pzh.ToArray());
                s.PlayerStatusEn = string.Join(", ", pen.ToArray());
} catch { }
            try {
                var it = p.currentItem;
                if (!InvItemClass.isNull(it)) {
                    string type = it.type;
                    if (string.IsNullOrEmpty(type) && it.baseClass != null) type = it.baseClass.name;
                    if (!string.IsNullOrEmpty(type)) {
                        string dn = DarkwoodAICompanion.Companion.CompanionInventory.DisplayName(type);
                        s.PlayerItemZh = dn;
                        s.PlayerItemEn = dn;
                    }
} else {
                    s.PlayerItemZh = "";
                    s.PlayerItemEn = "";
                }
} catch { }
            try {
                if (p.Inventory != null) {
                    s.PlayerBagZh = DarkwoodAICompanion.Companion.CompanionInventory.Describe(p.Inventory, true);
                    s.PlayerBagEn = DarkwoodAICompanion.Companion.CompanionInventory.Describe(p.Inventory, false);
                }
} catch { }
            ReadFocus(s, p);
            if (Time.unscaledTime >= _nextJournalScan) {
                _nextJournalScan = Time.unscaledTime + 2f;
                ScanJournal();
            }
            s.KnowledgeZh = _knowledgeZh;
            s.KnowledgeEn = _knowledgeEn;
            s.KnowledgeHintZh = _knowledgeHintZh;
            if (Time.unscaledTime >= _nextLockScan) {
                _nextLockScan = Time.unscaledTime + 2f;
                ScanLocks(s.PlayerPos);
            }
            s.LocksZh = _locksZh;
            s.LocksEn = _locksEn;
            if (Time.unscaledTime >= _nextNearbyScan) {
                _nextNearbyScan = Time.unscaledTime + 2f;
                ScanNearby(companion, s.PlayerPos);
            }
            s.NearbyZh = _nearbyZh;
            s.NearbyEn = _nearbyEn;
            try {
                var mgr = DarkwoodAICompanion.Companion.CompanionManager.Instance;
                if (mgr != null && mgr.Companion != null) s.Doing = mgr.Mode.ToString() + "|" + (mgr.State ?? "");
} catch { }
            if (companion != null) {
                try {
                    if (companion.inventory != null) {
                        s.BagZh = DarkwoodAICompanion.Companion.CompanionInventory.Describe(companion.inventory, true);
                        s.BagEn = DarkwoodAICompanion.Companion.CompanionInventory.Describe(companion.inventory, false);
                    }
                    var cm = DarkwoodAICompanion.Companion.CompanionManager.Instance;
                    if (cm != null && !string.IsNullOrEmpty(cm.ActiveWeaponType)) {
                        string wZh = DarkwoodAICompanion.Companion.CompanionInventory.DisplayName(cm.ActiveWeaponType);
                        s.CompanionWeaponZh = !string.IsNullOrEmpty(wZh) ? wZh : cm.ActiveWeaponType;
                        s.CompanionWeaponEn = cm.ActiveWeaponType.Replace('_', ' ');
                    }
} catch { }
            }
            if (ctrl != null) {
                s.Day = ctrl.day;
                int tm = ctrl.CurrentTime;
                if (tm != s.TimeMinutes || string.IsNullOrEmpty(s.ClockTime)) {
                    s.TimeMinutes = tm;
                    try { s.ClockTime = ctrl.toNormalTime(tm) ?? ""; } catch { s.ClockTime = ""; }
                }
                s.Night = ctrl.nightTime > 0f && (tm >= ctrl.nightTime || tm < ctrl.dayTime);
                s.Rain = ctrl.rain != null && ctrl.rain.Raining;
                try {
                    if (s.Night) {
                        int mins = (int)ctrl.dayTime + 1440 - tm;
                        if (mins > 0 && mins < 1440) { int h = Mathf.Max(1, mins / 60); s.TimeToNightZh = "离天亮还有约" + h + "小时"; s.TimeToNightEn = "about " + h + " h until dawn"; }
} else {
                        int mins = (int)ctrl.nightTime - tm;
                        if (mins > 0 && mins < 1440) { int h = Mathf.Max(1, mins / 60); s.TimeToNightZh = "离天黑还有约" + h + "小时"; s.TimeToNightEn = "about " + h + " h until dark"; }
                    }
} catch { }
            }
            var all = AllCharacters;
            for (int i = 0; i < all.Length; i++) {
                var c = all[i];
                if (!IsHostile(c, companion)) continue;
                float d = Vector3.Distance(c.transform.position, s.PlayerPos);
                if (d > MaxEnemyDistance) continue;
                NearbyEnemy e;
                if (i < _enemyPool.Count) e = _enemyPool[i];
                else { e = new NearbyEnemy(); _enemyPool.Add(e); }
                e.Character = c;
                e.Name = c.gameObject.name;
                e.Faction = c.faction;
                e.Distance = d;
                e.Health = c.health;
                s.Enemies.Add(e);
            }
            s.Enemies.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            if (s.Enemies.Count > 0) s.NearestEnemyDistance = s.Enemies[0].Distance;
            return s;
        }
    }
}