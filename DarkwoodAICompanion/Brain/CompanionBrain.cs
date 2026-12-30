using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DarkwoodAICompanion.Companion;
using DarkwoodAICompanion.Perception;
using UnityEngine;
namespace DarkwoodAICompanion.Brain {
    internal class CompanionBrain {
        public static CompanionBrain Instance;
        private readonly LlmClient _client = new LlmClient();
        public string Emotion = "calm";
        public float Trust = 0.5f;
        public const float TrustStrangerMax = 0.35f;
        public const float TrustAllyMin = 0.65f;
        private const float EmotionDecaySeconds = 90f;
        private const int RecentSaidMax = 6;
        private const int MaxRememberPerDay = 2;
        private const float CommandBudgetSeconds = 18f;
        private const float AmbientBudgetSeconds = 12f;
        private const float AmbientColorMaxAge = 12f;
        private const float AmbientFallbackSeconds = 4f;
        private float _emotionSetAt;
        private int _eventGeneration;
        private readonly List<string> _recentSaid = new List<string>();
        private readonly List<DialogueTurn> _recentDialogue = new List<DialogueTurn>();
        private readonly List<string> _memory = new List<string>();
        private readonly Dictionary<int, DayLog> _dayLogs = new Dictionary<int, DayLog>();
        private int _rememberDay = -1;
        private int _rememberCount;
        private float _nextChatter;
        private float _lastEnemyWarn = -999f;
        private float _lastPlayerHurt = -999f;
        private bool _wasNight;
        private bool _wasEnemyNear;
        private string _lastPlace = "";
        private float _lastPlaceChangeAt = -999f;
        private bool _wasRain;
        private float _lastLowHealthWarn = -999f;
        private int _lastSeenDay = -1;
        private float _quietUntil;
        private float _lastPlayerChatAt = -999f;
        private sealed class PendingAction { public string Intent; public string Arg; public string PlayerMsg; }
        private readonly Queue<PendingAction> _pendingActions = new Queue<PendingAction>();
        private void AdvancePendingActions() {
            bool zh = Zh();
            while (_pendingActions.Count > 0) {
                var next = _pendingActions.Dequeue();
                string failLine;
                bool ok = ApplyWorldIntent(next.Intent, next.PlayerMsg, out failLine, next.Arg);
                _lastActionResult = ok
                    ? (next.Intent + " -> OK (light=" + ActiveLightLabel(zh) + ")")
                    : (next.Intent + " -> FAIL (" + (failLine ?? "none") + ")");
                if (!ok) {
                    if (!string.IsNullOrEmpty(failLine)) Say(failLine);
                    continue;
                }
                if (IntentCatalog.IsBlocking(next.Intent)) return;
                Say(LocalLine(next.Intent, zh));
            }
        }
        private float _lastPlayerHealth = -1f;
        private float _nextLowHealthWarnAt;
        private float _nextAutoBandageAt;
        private bool _autoRetreat;
        private bool _manualRetreat;
        private float _autoRetreatSuppressedUntil;
        private string _lastPlayerLang;
        private GameSnapshot _snap;
        private float _nextRead;
        private string _pendingEvent;
        private string _pendingDetail;
        private bool _pendingIsCommand;
        private string _pendingPlayerMessage;
        private float _nextEventFlush;
        public bool Busy => _client.Busy;
        public bool WillSpeak {
            get {
                if (!_client.Busy) return false;
                string tag = _client.CurrentTag;
                if (tag == "companion_downed" || tag == "companion_revived") return false;
                if (tag == "player_message") return true;
                return _client.CurrentAge <= AmbientColorMaxAge;
            }
        }
        public string LastError => _client.LastError;
        public float LastLatency => _client.LastLatency;
        public string LastModel => _client.LastModel;
        public int Calls => _client.Calls;
        public int Failures => _client.Failures;
        public int OocRejects { get; private set; }
        public void SuppressAutoRetreat() {
            _autoRetreat = false;
            _manualRetreat = false;
            _autoRetreatSuppressedUntil = Time.time + 20f;
        }
        public void Init() {
            Instance = this;
            _nextChatter = Time.time + 20f;
            _dayLogs.Clear();
            LoadLongMemory();
        }
        public void ResetForScene(bool clearRelationship) {
            _client.CancelSilent();
            VoiceChat.ResetSession();
            _snap = null;
            _nextRead = 0f;
            _pendingEvent = null;
            _pendingDetail = null;
            _pendingIsCommand = false;
            _pendingPlayerMessage = null;
            _nextEventFlush = 0f;
            _nextChatter = Time.time + 20f;
            _lastEnemyWarn = -999f;
            _lastPlayerHurt = -999f;
            _wasNight = false;
            _wasEnemyNear = false;
            _lastPlace = "";
            _lastPlaceChangeAt = -999f;
            _wasRain = false;
            _lastLowHealthWarn = -999f;
            _lastSeenDay = -1;
            _quietUntil = 0f;
            _lastPlayerChatAt = -999f;
            _lastPlayerHealth = -1f;
            _autoRetreat = false;
            _manualRetreat = false;
            _autoRetreatSuppressedUntil = 0f;
            _lastPlayerLang = null;
            _fastIntent = null;
            _pendingActions.Clear();
            if (clearRelationship) ResetRelationship(0.5f);
        }
        private void ResetRelationship(float trust) {
            Emotion = "calm";
            _emotionSetAt = 0f;
            Trust = trust;
            _memory.Clear();
            _recentSaid.Clear();
            _recentDialogue.Clear();
            _lastActionResult = "";
            ChatWindow.ResetHistory();
            _dayLogs.Clear();
            _rememberDay = -1;
            _rememberCount = 0;
        }
        public void ResetForNewGame() {
            ResetForScene(false);
            ResetRelationship(0.5f);
            MemoryStore.ResetForNewGame(CurrentProfileId());
        }
        public void ResetForLoad(float trust) {
            ResetForScene(false);
            ResetRelationship((trust >= 0f && !float.IsNaN(trust)) ? Mathf.Clamp01(trust) : 0.5f);
            LoadLongMemory();
        }
        public void OnCompanionDied() {
            _client.CancelSilent();
            _autoRetreat = false;
            _manualRetreat = false;
            _wasEnemyNear = false;
            _lastPlayerHealth = -1f;
            GetDayLog(CurrentDay()).Deaths++;
            _fastIntent = null;
            ClearPending();
        }
        private void ClearPending() {
            _pendingEvent = null;
            _pendingDetail = null;
            _pendingIsCommand = false;
            _pendingPlayerMessage = null;
            _pendingActions.Clear();
            _nextEventFlush = 0f;
            _ambientFallbackAt = 0f;
            _ambientFallbackEvt = null;
            _ambientFallbackSpoken = false;
        }
        public void OnCompanionRespawned() {
            _autoRetreat = false;
            _manualRetreat = false;
            _autoRetreatSuppressedUntil = 0f;
            _wasEnemyNear = false;
            _lastPlayerHealth = -1f;
            _nextChatter = Time.time + 20f;
        }
        public void OnCompanionDowned() {
            _client.CancelSilent();
            _autoRetreat = false;
            _manualRetreat = false;
            _wasEnemyNear = false;
            _lastPlayerHealth = -1f;
            GetDayLog(CurrentDay()).Downs++;
            _fastIntent = null;
            ClearPending();
            QueueAmbient("companion_downed", "你倒下了，等人来救");
        }
        public void OnCompanionRevived(string reason) {
            _autoRetreat = false;
            _manualRetreat = false;
            _autoRetreatSuppressedUntil = 0f;
            _wasEnemyNear = false;
            _lastPlayerHealth = -1f;
            _nextChatter = Time.time + 20f;
            var log = GetDayLog(CurrentDay());
            log.Revives++;
            if (string.Equals(reason, "bandage", System.StringComparison.OrdinalIgnoreCase) || string.Equals(reason, "hand", System.StringComparison.OrdinalIgnoreCase)) {
                log.RevivedByPlayer++;
                Trust = Mathf.Clamp01(Trust + 0.05f);
                CompanionPersistence.Save(CompanionManager.Instance, this);
            }
            QueueAmbient("companion_revived", reason ?? "");
        }
        public void OnEnemyKilled(string rawName) {
            var log = GetDayLog(CurrentDay());
            log.Kills++;
            string name = CleanEnemyName(rawName);
            if (name.Length > 0 && !log.KillNames.Contains(name)) log.KillNames.Add(name);
        }
        private int _lootSaid;
        private float _nextLootLineAt;
        private float _nextBandageOfferAt;
        public void OnCompanionLooted(string type, int amount) {
            if (string.IsNullOrEmpty(type) || amount <= 0) return;
            if (_client.Busy) return;
            float now = Time.time;
            if (now < _nextLootLineAt) return;
            bool zh = Zh();
            _lootSaid++;
            if (_lootSaid == 1 || _lootSaid % 4 == 0) {
                _nextLootLineAt = now + 18f;
                if (_lootSaid == 1) {
                    string name = CompanionInventory.DisplayName(type);
                    Say(zh ? "捡了" + name + "。" : "Got " + name + ".");
} else { Say(zh ? Pick(LootZh, "zh:loot") : Pick(LootEn, "en:loot")); }
            }
        }
        private void TryOfferBandage(GameSnapshot snap, CompanionManager mgr, float now) {
            if (now < _nextBandageOfferAt || mgr == null || !mgr.HasCompanion || mgr.IsDowned) return;
            if (_client.Busy) return;
            if (snap.PlayerMaxHealth <= 0f || snap.PlayerHealth / snap.PlayerMaxHealth > 0.35f) return;
            if (snap.Enemies.Count > 0) return;
            if (mgr.Companion != null && Player.Instance != null && Vector3.Distance(mgr.Companion.transform.position, Player.Instance.transform.position) > 200f) return;
            if (Player.Instance == null || Player.Instance.Inventory == null) return;
            try { if (Player.Instance.Inventory.haveItemAmountInPlayer("bandages") >= 1f) return; } catch { return; }
            if (CompanionInventory.CountType(mgr.Companion, "bandages") <= 0) return;
            if (CompanionInventory.GiveOneToPlayer(mgr.Companion, "bandages")) {
                try { CompanionInventory.Save(mgr.Companion); } catch { }
                _nextBandageOfferAt = now + 30f;
                bool zh = Zh();
                Say(zh ? "我这儿有绷带，接着！" : "I've got bandages — catch!");
} else _nextBandageOfferAt = now + 5f;
        }
        public void OnBagFull() {
            if (_client.Busy) _client.CancelSilent();
            bool zh = Zh();
            Say(zh
                ? Pick(new[] { "背不动了，包满了。", "包塞满了，拿不了东西。", "我包里没地方了，先腾点出来。" }, "zh:bag_full")
                : Pick(new[] { "My pack's full.", "No room in my pack.", "I'm carrying too much already." }, "en:bag_full"));
        }
        private void BeginLocalCommand(string text) {
            _pendingActions.Clear();
            _lastPlayerLang = ContainsCjk(text) ? "zh" : "en";
            if (_client.Busy) _client.CancelSilent();
            _fastIntent = null;
            if (_pendingEvent != null && _pendingIsCommand) {
                _pendingEvent = null;
                _pendingDetail = null;
                _pendingIsCommand = false;
                _pendingPlayerMessage = null;
            }
        }
        private bool TryHandleLocalCommand(string text) {
            string newName;
            if (TryParseRename(text, out newName)) {
                BeginLocalCommand(text);
                ApplyRename(newName);
                return true;
            }
            string action, arg;
            if (TryParseBagCommand(text, out action, out arg)) {
                BeginLocalCommand(text);
                HandleBagCommand(action, arg);
                return true;
            }
            if (TryParseDragCommand(text, out action, out arg)) {
                BeginLocalCommand(text);
                HandleBagCommand(action, arg, text);
                return true;
            }
            return false;
        }
        public static bool TryParseDragCommand(string text, out string action, out string arg) {
            action = null;
            arg = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim();
            string lower = t.ToLowerInvariant();
            string compact = Regex.Replace(lower, @"[\s，。！？、,.!?~～…]+", "");
            if (Regex.IsMatch(compact, "^(?:别|不要|不用|不许|不准|停止|停下|够了|放下|松手|停)(?:再)?(?:拖|推|挪|搬|拉|拽|移)(?:了|吧|啊|呀|嘛|啦|东西|它)?$") || Regex.IsMatch(compact, "^(?:松手|放手|停下|停|放下)$")
                || Regex.IsMatch(lower, @"\b(?:stop|don'?t|quit)\s+(?:drag(?:ging)?|push(?:ing)?|mov(?:e|ing)|haul(?:ing)?)\b")) {
                action = "drag_stop";
                return true;
            }
            string c2 = Regex.Replace(compact, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|麻烦|能不能|可不可以|可以|能|请|把东西)+", "");
            c2 = Regex.Replace(c2, "(?:谢谢|谢了|拜托|麻烦了|好吗|行吗|可以吗|好不好)(?:啦|了|啊|呀|吧|嘛)*$", "");
            const string obj = "(?:这|那|这个|那个|这口|那口|这张|那张|这把|那把|这个破|那个破)?(?:衣柜|柜子|柜橱|橱柜|木柜|药柜|柜|箱子|木箱|板条箱|箱|家具|桌子|木桌|餐桌|书桌|茶几|桌|椅子|椅|凳子|板凳|长凳|矮凳|凳|架子|书架|货架|木架|沙发|木床|床|木桶|桶|摆设|障碍|东西|它|他|她|这个|那个)";
            const string verb = "(?:拖|推|挪|搬|移|拉|拽|放)";
            const string suf = "(?:走|开|动|过去|过来|出去|出来|进去|进来|回去|回原位|回来|一下|下|到.{0,10}|一边|旁边|这边|那边|外面|里面|远点|远一点|一点|点|吧|啊|呀|嘛|啦|了|呗|去|吗)*";
            if (Regex.IsMatch(c2, "^(?:把|将)?" + obj + "?(?:给我|帮我)?" + verb + suf + "$")
                || Regex.IsMatch(c2, "^(?:把|将)?" + obj + "?(?:往|向|朝).{0,6}" + verb + suf + "$") || Regex.IsMatch(c2, "^" + verb + suf + obj + "?" + suf + "$")
                || Regex.IsMatch(c2, "^" + obj + verb + suf + "$")) {
                if (Regex.IsMatch(c2, "(?:回去|回原位|原处|原来)")) {
                    action = "drag_back";
                    arg = ExtractDragObject(c2);
                    return true;
                }
                if (verb == "(?:拖|推|挪|搬|移|拉|拽|放)" && Regex.IsMatch(c2, "^(?:把|将)?.*放(?!回)")) {
} else {
                    action = "drag";
                    arg = ExtractDragObject(c2);
                    return true;
                }
            }
            if (Regex.IsMatch(c2, "^(?:用|拿|把|将)?" + obj + "(?:给我|帮我|去)?(?:堵|抵|挡|顶|塞|卡)(?:住|上|死|好|严|紧)?(?:这扇|那扇|这个|那个|木|屋|大)?(?:门|门口|门缝|口|缝)(?:吧|啊|呀|嘛|啦|了|呗|去|吗)*$")
                || Regex.IsMatch(c2, "^(?:用|拿|把|将)?(?:堵|抵|挡|顶|塞|卡)(?:住|上|死|好|严|紧)?(?:这扇|那扇|这个|那个|木|屋|大)?(?:门|门口|门缝)(?:吧|啊|呀|嘛|啦|了|呗|去|吗)*$")) {
                action = "drag";
                arg = ExtractDragObject(c2);
                return true;
            }
            if (Regex.IsMatch(lower, @"\b(?:drag|push|haul|shove|move)\s+(?:this|that|the)?\s*(?:wardrobe|cabinet|cupboard|dresser|locker|crate|box|chest|furniture|table|desk|chair|stool|bench|shelf|rack|bookcase|sofa|couch|bed|barrel|keg|it|stuff)\b")
                || Regex.IsMatch(lower, @"^(?:drag|push|haul|shove|move)\s+(?:it|this|that)(?:\s+(?:away|over|aside|here|there))?$")
                || Regex.IsMatch(lower, @"\b(?:block|barricade|wedge|brace|jam|prop)\b.{0,28}\bdoor(?:way)?\b")) {
                action = "drag";
                arg = ExtractDragObjectEn(lower);
                return true;
            }
            return false;
        }
        private static bool IsGenericDragKeyword(string kw) {
            return kw == "东西" || kw == "它" || kw == "他" || kw == "她" || kw == "家具" || kw == "摆设" || kw == "障碍" || kw == "furniture" || kw == "stuff" || kw == "it";
        }
        private static bool TryDragAtCursor(CompanionManager mgr, string playerText, bool toDoor, out string kw, string argHint = null) {
            kw = ExtractDragObject(playerText ?? "");
            if (string.IsNullOrEmpty(kw)) kw = ExtractDragObjectEn((playerText ?? "").ToLowerInvariant());
            if (!string.IsNullOrEmpty(argHint) && (string.IsNullOrEmpty(kw) || IsGenericDragKeyword(kw))) {
                string hint = ExtractDragObject(argHint);
                if (string.IsNullOrEmpty(hint)) hint = ExtractDragObjectEn(argHint.ToLowerInvariant());
                if (!string.IsNullOrEmpty(hint) && !IsGenericDragKeyword(hint)) kw = hint;
            }
            Vector3 prefer = Vector3.zero;
            bool hasPrefer = false;
            if (!ChatWindow.MouseOver && !ModMenu.MouseOver) {
                try { prefer = Core.mouseWorldPosition(true); hasPrefer = true; } catch { }
            }
            return mgr.DragNearest(prefer, hasPrefer, kw, toDoor);
        }
        private static string ExtractDragObject(string compact) {
            string[] keys = { "衣柜", "柜子", "橱柜", "柜橱", "木柜", "药柜", "柜", "箱子", "木箱", "板条箱", "箱", "家具", "桌子", "木桌", "餐桌", "书桌", "茶几", "桌", "椅子", "椅", "凳子", "板凳", "长凳", "矮凳", "凳", "架子", "书架", "货架", "木架", "沙发", "木床", "床", "木桶", "桶", "摆设", "障碍", "东西", "它", "他", "她" };
            for (int i = 0; i < keys.Length; i++) if (compact.IndexOf(keys[i], System.StringComparison.Ordinal) >= 0) return keys[i];
            return "";
        }
        private static string ExtractDragObjectEn(string lower) {
            string[] keys = { "wardrobe", "cabinet", "cupboard", "dresser", "locker", "crate", "box", "chest", "furniture", "table", "desk", "chair", "stool", "bench", "shelf", "rack", "bookcase", "sofa", "couch", "bed", "barrel", "keg" };
            for (int i = 0; i < keys.Length; i++) if (Regex.IsMatch(lower, @"\b" + keys[i] + @"\b")) return keys[i];
            return "";
        }
        private float _nextFollowLineAt;
        public void OnFollowedThroughTransition() {
            float now = Time.time;
            if (now < _nextFollowLineAt) return;
            _nextFollowLineAt = now + 12f;
            bool zh = Zh();
            Say(zh
                ? Pick(new[] { "跟上了。", "来了，别丢下我。", "跟上了，这地方小心点。", "我跟着呢，走你的。" }, "zh:follow_teleport")
                : Pick(new[] { "Right behind you.", "I'm here. Don't leave me behind.", "Caught up. Watch yourself in here.", "With you. Keep moving." }, "en:follow_teleport"));
        }
        public void OnDoorDone(bool ok, bool close) {
            bool zh = Zh();
            if (ok) Say(close
                    ? Pick(zh ? new[] { "门带上了。", "关好了。" } : new[] { "Door's shut.", "Closed it." }, "door_close_done")
                    : Pick(zh ? new[] { "门开了。", "开了，走吧。" } : new[] { "Door's open.", "Open. Go on." }, "door_open_done"));
            else Say(close
                    ? Pick(zh ? new[] { "够不着门，关不上。", "过不去，门那边走不到。" } : new[] { "Can't reach the door to close it.", "No way through to the door." }, "door_close_fail")
                    : Pick(zh ? new[] { "够不着门，开不了。", "过不去，门那边走不到。" } : new[] { "Can't reach the door.", "No way through to the door." }, "door_open_fail"));
            AdvancePendingActions();
        }
        public void OnTorchBurnedOut() {
            bool zh = Zh();
            Say(Pick(zh ? new[] { "火把烧完了。", "火把灭了，烧没了。" } : new[] { "Torch burned out.", "That's the last of the torch." }, "torch_burned"));
        }
        public void OnAutoFlare() {
            bool zh = Zh();
            Say(Pick(zh ? new[] { "太黑了，我扔个信号棒。", "扔个信号棒照照亮。", "黑得伸手不见五指，信号棒来了。" } : new[] { "Too dark. I'm throwing a flare.", "Throwing a flare for some light.", "Can't see a thing. Flare's coming." }, "auto_flare"));
        }
        public void OnAutoMolotov() {
            bool zh = Zh();
            Say(Pick(zh ? new[] { "尝尝这个！", "烧死你们！", "都给我聚一块儿，省得我扔两次。" } : new[] { "Try this!", "Burn, you bastards!", "Stay bunched up, saves me a throw." }, "auto_molotov"));
        }
        public void OnAutoTorch(bool on, bool dark) {
            bool zh = Zh();
            if (on && dark) Say(Pick(zh ? new[] { "天黑了，火把点上。", "这地方太黑，我点个火把。", "地下黑得很，火把拿出来了。" } : new[] { "Getting dark. Lighting the torch.", "Too dark in here. Torch is out.", "Can't see down here. Torch is lit." }, "torch_auto_on"));
            else if (on) Say(Pick(zh ? new[] { "行，我也点上。", "火把也点上了。" } : new[] { "Alright, mine's lit too.", "Torch is lit as well." }, "torch_auto_on_follow"));
            else Say(Pick(zh ? new[] { "天亮了，火把收了。", "白天了，省根火把。", "看得见了，火把先收着。" } : new[] { "It's light out. Torch is put away.", "Daylight. Saving the torch.", "I can see fine. Torch is off." }, "torch_auto_off"));
        }
        public void OnDragDone(bool moved) {
            bool zh = Zh();
            string k = (zh ? "zh:" : "en:") + (moved ? "drag_done" : "drag_fail");
            if (moved) Say(Pick(zh ? new[] { "行了，挪到这儿了。", "拖过来了。还要往哪挪？", "就放这儿吧，再拖我胳膊要断了。" } : new[] { "There. Moved it.", "Hauled it over. Where to now?", "It's here. My arms are done." }, k));
            else Say(Pick(zh ? new[] { "过不去，够不着那东西。", "拖不动，那玩意儿太沉了。", "没找到能下手的地方。" } : new[] { "Can't get to it.", "Too heavy to budge.", "Can't get a grip on it." }, k));
            AdvancePendingActions();
        }
        public bool Rename(string name) {
            name = CleanName(name ?? "");
            if (name.Length > 16) name = name.Substring(0, 16);
            if (!IsValidName(name)) return false;
            string old = (ModConfig.CompanionName.Value ?? "").Trim();
            if (name == old) return true;
            _client.CancelSilent();
            _fastIntent = null;
            ClearPending();
            ApplyRename(name);
            return true;
        }
        private void ApplyRename(string name) {
            string old = (ModConfig.CompanionName.Value ?? "").Trim();
            bool zh = Zh();
            if (string.IsNullOrEmpty(name) || name == old) {
                string cur = old.Length > 0 ? old : name;
                Say(zh ? "我就叫" + cur + "。" : "My name's already " + cur + ".");
                return;
            }
            ModConfig.CompanionName.Value = name;
            Plugin.SaveConfig();
            try {
                var mgr = CompanionManager.Instance;
                if (mgr != null && mgr.Companion != null) {
                    CompanionInteract.SyncName(mgr.Companion, name);
                    CompanionInventory.RefreshLabel(mgr.Companion);
                }
} catch { }
            Say(zh ? "行，以后叫我" + name + "。" : "Fine. Call me " + name + ".");
            try {
                int day = CurrentDay();
                MemoryStore.Add(MemoryTypes.Preference, zh ? "我现在叫" + name : "My name is " + name, day, 0.8f, null, false);
} catch { }
        }
        private void HandleBagCommand(string action, string arg, string rawText = "") {
            var mgr = CompanionManager.Instance;
            bool zh = Zh();
            if (mgr == null || !mgr.HasCompanion) return;
            switch (action) {
                case "loot_off":
                    if (ModConfig.AutoLoot != null) ModConfig.AutoLoot.Value = false;
                    Plugin.SaveConfig();
                    mgr.CancelLoot();
                    if (mgr.Mode == CompanionMode.Scavenge) mgr.SetMode(CompanionMode.Follow);
                    Say(zh ? "行，不捡了。" : "Fine. I'll leave it.");
                    break;
                case "scavenge_stop":
                    if (mgr.Mode == CompanionMode.Scavenge) mgr.SetMode(CompanionMode.Follow);
                    Say(zh ? "行，不搜了。" : "Fine. I'll stop.");
                    break;
                case "loot_on":
                    if (ModConfig.AutoLoot != null) ModConfig.AutoLoot.Value = true;
                    Plugin.SaveConfig();
                    Say(zh ? "好，我捡。" : "Alright, I'll pick things up.");
                    break;
                case "open":
                    if (mgr.OpenCompanionInventory()) Say(zh ? "喏，自己看。" : "Here, take a look.");
                    else Say(zh ? "现在打不开。" : "Can't open it now.");
                    break;
                case "list": {
                    string items = CompanionInventory.Describe(mgr.CompanionBag, zh);
                    if (string.IsNullOrEmpty(items)) Say(zh ? "我这儿空着呢。" : "My pack's empty.");
                    else Say(zh ? "我这儿有：" + items + "。" : "I've got: " + items + ".");
                    break;
                }
                case "giveall": {
                    int moved, left;
                    mgr.GiveAllToPlayer(out moved, out left);
                    if (moved <= 0) Say(left > 0 ? (zh ? "你背不下了。" : "You can't carry any more.") : (zh ? "我这儿没东西给你。" : "I've got nothing to give."));
                    else if (left > 0) Say(zh ? "给了你 " + moved + " 件，剩下的你背不下了。" : "Gave you " + moved + "; the rest won't fit.");
                    else Say(zh ? "都给你了。" : "All yours.");
                    break;
                }
                case "givetype": {
                    int moved;
                    int found = mgr.GiveTypeToPlayer(arg, out moved);
                    if (moved <= 0) Say(found > 0
                            ? (zh ? "你背不下了。" : "You can't carry any more.")
                            : (zh ? "我这儿没有" + arg + "。" : "I don't have any " + arg + "."));
                    else Say(zh ? "给你。" : "Here.");
                    break;
                }
                case "drag_back": {
                    if (mgr.DragLastBack()) Say(zh ? "行，我把它挪回去。" : "Alright, hauling it back.");
                    else if (mgr.LastDragFail == "beartrap") Say(zh ? "我脚还被夹着呢，腾不出手。" : "I'm stuck in a bear trap.");
                    else if (mgr.LastDragFail == "busy") Say(zh ? "那个你正拖着呢，先松手。" : "You're hauling that one yourself — let go first.");
                    else {
                        Vector3 prefer = Vector3.zero;
                        bool hasPrefer = false;
                        if (!ChatWindow.MouseOver && !ModMenu.MouseOver) {
                            try { prefer = Core.mouseWorldPosition(true); hasPrefer = true; } catch { }
                        }
                        if (mgr.DragNearest(prefer, hasPrefer, arg)) Say(zh ? "行，我把它挪动一下。" : "Alright, I'll move it.");
                        else Say(zh ? "我不记得刚挪过哪个东西了。" : "I don't remember moving anything to put back.");
                    }
                    break;
                }
                case "drag": {
                    bool toDoor = IsBarricadeOrder(rawText);
                    Vector3 prefer = Vector3.zero;
                    bool hasPrefer = false;
                    if (!ChatWindow.MouseOver && !ModMenu.MouseOver) {
                        try { prefer = Core.mouseWorldPosition(true); hasPrefer = true; } catch { }
                    }
                    if (mgr.DragNearest(prefer, hasPrefer, arg, toDoor)) Say(toDoor
                            ? (zh ? "行，我把东西拖去抵住门。" : "Alright, I'll haul it against the door.")
                            : (zh ? "行，我把它拖走。" : "Alright, I'll haul it."));
                    else if (mgr.LastDragFail == "beartrap") Say(zh ? "我脚还被夹着呢，腾不出手。" : "I'm stuck in a bear trap.");
                    else if (mgr.LastDragFail == "no_door") Say(zh ? "附近没找到能抵的门。" : "No door nearby to block.");
                    else if (mgr.LastDragFail == "busy") Say(zh ? "那个你正拖着呢，先松手。" : "You're hauling that one yourself — let go first.");
                    else if (mgr.LastDragFail == "heavy") Say(zh ? "那玩意儿太沉，拖不动。" : "Too heavy for me to budge.");
                    else if (zh && !string.IsNullOrEmpty(arg) && arg != "东西" && arg != "它") Say("附近没找到" + arg + "。");
                    else Say(zh ? "附近没找到能拖的东西。" : "Nothing around here I can drag.");
                    break;
                }
                case "open_door":
                case "close_door": {
                    bool close = action == "close_door";
                    if (mgr.GoOpenDoor(close)) Say(close ? (zh ? "行，把门带上。" : "Alright, closing it.") : (zh ? "行，我去开门。" : "Alright, opening it."));
                    else if (mgr.LastDoorFail == "beartrap") Say(zh ? "我脚还被夹着呢，腾不出手。" : "I'm stuck in a bear trap.");
                    else if (mgr.LastDoorFail == "locked") Say(zh ? "门锁着，我打不开。" : "It's locked. I can't open it.");
                    else if (mgr.LastDoorFail == "blocked") Say(zh ? "门被堵死了，推不开。" : "It's barricaded. I can't budge it.");
                    else if (mgr.LastDoorFail == "already") Say(close ? (zh ? "门本来就关着。" : "It's already shut.") : (zh ? "门已经开着了。" : "It's already open."));
                    else Say(close ? (zh ? "附近没找到开着的门。" : "No open door around here.") : (zh ? "附近没找到能开的门。" : "No door around here to open."));
                    break;
                }
                case "flashlight_on":
                    if (mgr.TakeOutLight("flashlight", false)) Say(zh ? "行，手电打开了。" : "Alright, flashlight's on.");
                    else if (mgr.LastItemFail == "already") Say(zh ? "手电开着呢。" : "Flashlight's already on.");
                    else if (mgr.LastItemFail == "no_light") Say(zh ? "手电打不开，见鬼。" : "Can't get the flashlight on.");
                    else Say(zh ? "我包里没手电筒。" : "I don't have a flashlight.");
                    break;
                case "lantern_on":
                    if (mgr.TakeOutLight("lantern", false)) Say(zh ? "行，提灯点上了。" : "Alright, lantern's lit.");
                    else if (mgr.LastItemFail == "already") Say(zh ? "提灯开着呢。" : "Lantern's already on.");
                    else if (mgr.LastItemFail == "no_light") Say(zh ? "提灯点不着，见鬼。" : "Can't get the lantern lit.");
                    else Say(zh ? "我包里没提灯。" : "I don't have a lantern.");
                    break;
                case "torch_on":
                    if (mgr.TakeOutTorch(false))
                        Say(Pick(zh ? new[] { "行，火把点上了。", "火把点着了，走。", "火把拿出来了。" } : new[] { "Alright, torch is lit.", "Torch is out. Let's go.", "Got the torch lit." }, "torch_on_ok"));
                    else if (mgr.LastItemFail == "already")
                        Say(Pick(zh ? new[] { "火把举着呢。", "火把不就在我手上吗。", "点着呢，没瞎。" } : new[] { "Torch is already out.", "It's already lit.", "I'm holding it, see?" }, "torch_already"));
                    else if (mgr.LastItemFail == "no_light") Say(zh ? "火把点不着，见鬼。" : "Can't get the torch lit.");
                    else Say(Pick(zh ? new[] { "我这儿没火把。", "包里没火把，拿什么点。", "没火把了，省着点用眼睛吧。" } : new[] { "I don't have a torch.", "No torch in my pack.", "I'm out of torches." }, "torch_no_item"));
                    break;
                case "torch_off":
                    if (mgr.PutAwayTorch()) Say(Pick(zh ? new[] { "行，火把收了。", "火把灭了，收起来了。", "收好了。" } : new[] { "Fine, torch's out.", "Torch is put away.", "Put it out." }, "torch_off_ok"));
                    else Say(Pick(zh ? new[] { "我没举火把。", "火把本来就没点。", "收什么？我手里没火把。" } : new[] { "I'm not holding a torch.", "Nothing to put away.", "I don't have a torch out." }, "torch_off_none"));
                    break;
                case "light_up": {
                    if (mgr.TorchOn) { Say(Pick(zh ? new[] { "火把举着呢。", "点着呢，没瞎。" } : new[] { "Torch is already lit.", "It's already lit." }, "torch_already")); break; }
                    if (mgr.TakeOutTorch(false)) { Say(Pick(zh ? new[] { "行，火把点上了。", "火把点着了，走。" } : new[] { "Alright, torch is lit.", "Torch is out. Let's go." }, "torch_on_ok")); break; }
                    if (mgr.HasItem("flare")) {
                        bool atEnemy;
                        if (mgr.ThrowItemAt("flare", false, out atEnemy, "cursor")) {
                            Say(Pick(zh ? new[] { "没火把，扔个信号棒凑合。", "行，扔个信号棒照亮。" } : new[] { "No torch — I'll throw a flare.", "Alright, throwing a flare." }, "light_up_flare"));
                            break;
                        }
                    }
                    Say(Pick(zh ? new[] { "我这儿没火把也没信号棒。", "没火把，也没信号棒，黑着走吧。" } : new[] { "I've got no torch and no flare.", "No torch, no flare. We walk in the dark." }, "light_up_none"));
                    break;
                }
                case "throw_flare":
                case "throw_molotov":
                case "throw_bare": {
                    string type = action == "throw_flare" ? "flare" : (action == "throw_molotov" ? "molotov" : (mgr.HasItem("molotov") ? "molotov" : (mgr.HasItem("flare") ? "flare" : "")));
                    if (type == "") {
                        Say(Pick(zh ? new[] { "我这儿没燃烧瓶也没信号棒。", "没东西可扔。" } : new[] { "I've got nothing to throw.", "No molotovs, no flares." }, "throw_none"));
                        break;
                    }
                    if (!mgr.HasItem(type)) {
                        Say(Pick(type == "flare"
                            ? (zh ? new[] { "我这儿没信号棒。", "信号棒用完了。", "没信号棒了，省着点用火把吧。" } : new[] { "I don't have a flare.", "I'm out of flares.", "No flares left." })
                            : (zh ? new[] { "我这儿没燃烧瓶。", "燃烧瓶用完了。", "没燃烧瓶了，拿什么烧。" } : new[] { "I don't have a molotov.", "I'm out of molotovs.", "No molotovs left." }), "no_" + type));
                        break;
                    }
                    bool preferEnemy = arg == "enemy" || type == "molotov" || (type != "flare" && arg != "cursor");
                    bool atEnemy;
                    if (mgr.ThrowItemAt(type, preferEnemy, out atEnemy, arg)) {
                        if (type == "flare") Say(atEnemy
                                ? Pick(zh ? new[] { "行，朝它扔个信号棒。", "照它脸上扔个信号棒。" } : new[] { "Alright, flare at it.", "Flare's going at it." }, "flare_at_enemy")
                                : Pick(zh ? new[] { "行，扔个信号棒。", "信号棒出去了，照着点。", "扔了，看路。" } : new[] { "Alright, flare's out.", "Flare's out. Watch your step.", "There. Light's coming." }, "flare_ok"));
                        else Say(atEnemy
                                ? Pick(zh ? new[] { "行，烧它。", "尝尝这个！", "烧死你们！" } : new[] { "Alright, burning it.", "Try this!", "Burn, you bastards!" }, "molotov_at_enemy")
                                : Pick(zh ? new[] { "行，扔个燃烧瓶。", "燃烧瓶出去了，躲远点。", "扔了，别站火里。" } : new[] { "Alright, molotov's out.", "Molotov's out. Stay clear.", "There. Don't stand in it." }, "molotov_ok"));
} else if (mgr.LastItemFail == "beartrap") Say(zh ? "我脚还被夹着呢，腾不出手。" : "I'm stuck in a bear trap.");
                    else if (mgr.LastItemFail == "busy")
                        Say(Pick(zh ? new[] { "等一下，手还没腾出来。", "急什么，让我缓口气。", "刚扔完，手还抖着呢。" } : new[] { "Hold on, give me a second.", "Give me a second.", "Just threw one — hold on." }, "throw_busy"));
                    else if (mgr.LastItemFail == "too_close")
                        Say(Pick(zh ? new[] { "太近了，烧着自己人。", "这么近扔？你想烤了我？" } : new[] { "Too close — I'd burn us both.", "Throw it from here? You want to roast me?" }, "throw_too_close"));
                    else if (mgr.LastItemFail == "no_target")
                        Say(Pick(zh ? new[] { "往哪扔？没看见怪。", "扔谁？这儿没东西可烧。", "没目标，别糟蹋燃烧瓶。" } : new[] { "Throw at what? I don't see anything.", "No target. I'm not wasting a molotov.", "Nothing to burn." }, "molotov_no_target"));
                    else if (mgr.LastItemFail == "too_far") Say(Pick(zh ? new[] { "太远了，扔不到。", "够不着，近点再说。" } : new[] { "Too far.", "Can't reach from here." }, "throw_too_far"));
                    else Say(Pick(zh ? new[] { "扔不出去。", "挡着了，扔不过去。" } : new[] { "Can't throw it.", "Something's in the way." }, "throw_fail"));
                    break;
                }
                case "throw_off":
                    mgr.MuteAutoThrow(300f);
                    Say(Pick(zh ? new[] { "行，留着不扔。", "成，省着点。", "行，不到要紧时候不动它们。" } : new[] { "Fine, I'll save them.", "Alright, I'll hold on to them.", "Fine, I'll keep them for when it counts." }, "throw_off_ok"));
                    break;
                case "throw_on":
                    mgr.UnmuteAutoThrow();
                    Say(Pick(zh ? new[] { "行，该扔就扔。", "成，该用就用。", "好，不省了。" } : new[] { "Alright, I'll use them when it makes sense.", "Fine, I'll use them.", "Good, no more saving." }, "throw_on_ok"));
                    break;
                case "drag_stop":
                    if (mgr.IsDragging || mgr.Mode == CompanionMode.Drag) {
                        mgr.StopDrag(true);
                        mgr.SetMode(CompanionMode.Follow);
                        Say(zh ? "行，放下了。" : "Fine, let go.");
} else Say(zh ? "我没在拖东西。" : "I'm not dragging anything.");
                    break;
                case "quiet":
                    _quietUntil = Time.time + 300f;
                    Say(zh ? "行，我闭嘴。" : "Fine. I'll keep quiet.");
                    break;
                case "talk":
                    _quietUntil = 0f;
                    Say(zh ? "行，我说话了。" : "Alright, I'm talking again.");
                    break;
                case "closer":
                    ModConfig.FollowOffset.Value = Mathf.Max(40f, ModConfig.FollowOffset.Value - 25f);
                    Plugin.SaveConfig();
                    Say(zh ? "行，我走紧点。" : "Alright, I'll stick closer.");
                    break;
                case "farther":
                    ModConfig.FollowOffset.Value = Mathf.Min(200f, ModConfig.FollowOffset.Value + 25f);
                    Plugin.SaveConfig();
                    Say(zh ? "行，我离远点。" : "Fine, I'll keep my distance.");
                    break;
                case "where":
                    mgr.HighlightCompanion(10f);
                    Say(zh ? "我在这儿，看见红圈没？" : "Right here. See the red ring?");
                    break;
                case "use_bandage":
                    if (mgr.UseBandage()) Say(zh ? "好，我先裹一下。" : "Alright, patching myself up.");
                    else if (mgr.LastItemFail == "beartrap") Say(zh ? "我脚还被夹着呢，腾不出手。" : "I'm stuck in a bear trap.");
                    else if (mgr.LastItemFail == "full_hp") Say(zh ? "我没咋掉血，省着点用吧。" : "I'm fine — save the bandage.");
                    else Say(zh ? "我背包里没绷带。" : "I don't have any bandages.");
                    break;
                case "bandage":
                    if (CompanionInventory.CountType(mgr.Companion, "bandages") <= 0) Say(zh ? "我这儿没绷带了。" : "I'm out of bandages.");
                    else if (CompanionInventory.GiveOneToPlayer(mgr.Companion, "bandages")) {
                        try { CompanionInventory.Save(mgr.Companion); } catch { }
                        Say(zh ? "接着，绷带。" : "Here, bandages.");
} else Say(zh ? "你背不下了。" : "You can't carry any more.");
                    break;
            }
        }
        private static readonly Regex RenameZh1 = new Regex(
            @"^(?:我)?(?:以后|今后|从今以后|从现在起|从今天起)?(?:我)?(?:就)?(?:叫你|喊你|管你叫|给你起名叫|给你起个名叫|给你起名|改名叫|改名成|改名为|改叫|名字改成|名字改为|名字叫|名字是)\s*(.+?)(?:吧|好了|就行|就可以|好不好|行吗|好吗)?$", RegexOptions.Compiled);
        private static readonly Regex RenameZh2 = new Regex( @"^你(?:以后|今后|从今以后|从现在起)?(?:就)?(?:叫(?!我)|名字叫|名字是)\s*(.+?)(?:吧|好了|就行|就可以)?$", RegexOptions.Compiled);
        private static readonly Regex RenameEn = new Regex(
            @"^(?:i(?:'ll| will)? call you|i(?:'m| am) calling you|your name is|your name's|rename(?: you)? to|call yourself|from now on you(?:'re| are) called|you(?:'re| are) called)\s+(.+?)[.!?]*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly string[] BadNameWords = { "什么", "啥", "谁", "哪", "怎么", "为什么", "名字", "吗", "呢", "what", "who", "which", "why", "how" };
        public static bool TryParseRename(string text, out string name) {
            name = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim();
            if (t.Length > 48) return false;
            Match m = RenameZh1.Match(t);
            if (!m.Success) m = RenameZh2.Match(t);
            if (!m.Success) m = RenameEn.Match(t);
            if (!m.Success) return false;
            string cand = CleanName(m.Groups[1].Value);
            if (!IsValidName(cand)) return false;
            name = cand;
            return true;
        }
        private static string CleanName(string raw) {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            s = s.Trim('"', '\'', '“', '”', '‘', '’', '「', '」', '『', '』', '《', '》', ' ', '　', ':', '：', '，', ',', '。', '.');
            return s.Trim();
        }
        private static bool IsValidName(string name) {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Length > 16) return false;
            if (name.IndexOfAny(new[] { '?', '？', '!', '！', '。', '，', ',', '.', ';', '；', '\n', '\r', '\t' }) >= 0) return false;
            if (name.StartsWith("不") || name.StartsWith("别") || name.StartsWith("没")) return false;
            if (name.Contains("叫")) return false;
            string low = name.ToLowerInvariant();
            for (int i = 0; i < BadNameWords.Length; i++) if (low.Contains(BadNameWords[i])) return false;
            return true;
        }
        private static string ThrowArg(string c3, string lower) {
            string probe = c3 + " " + lower;
            if (Regex.IsMatch(probe, "那边|那里|那儿|到那|过去|这儿|这里|over\\s+there|\\bthere\\b|\\bspot\\b|\\bpoint\\b|\\bcursor\\b")) return "cursor";
            if (Regex.IsMatch(probe, "它|它们|他|她|怪|敌|那东西|那玩意|at\\s+(?:it|them|that|the\\s+enemy)|\\b(?:it|them)\\b")) return "enemy";
            return "";
        }
        public static bool TryParseBagCommand(string text, out string action, out string arg) {
            action = null;
            arg = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim();
            string lower = t.ToLowerInvariant();
            string compact = Regex.Replace(lower, @"[\s，。！？、,.!?~～…]+", "");
            if (Regex.IsMatch(compact, "^(?:别|不要|不用|不许|不准|停止|停下|够了|行了)(?:再)?(?:搜|搜刮|搜索|翻|翻找|找)(?:了|吧|啊|呀|嘛|啦|东西|物资|破烂|垃圾)*(?:了|吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"\b(?:stop|quit|no more|enough)\s+(?:searching|scavenging|scrounging|looking around)\b")) {
                action = "scavenge_stop";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:别|不要|不用|不许|不准|停止|停下)(?:再)?(?:捡|拾取|搜刮)(?:东西|垃圾|破烂|物资)?(?:了|吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"\b(?:stop|don'?t|do not|no)\s+(?:looting|picking(?:\s+up)?|scavenging)\b")) {
                action = "loot_off";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:去|开始|继续|帮我|记得)?(?:捡|拾取|搜刮)(?:东西|垃圾|破烂|物资|吧|啊|呀|嘛|啦|了)?$") || Regex.IsMatch(lower, @"\b(?:start|go|keep|begin)\s+(?:looting|picking(?:\s+up)?|scavenging)\b")
                || Regex.IsMatch(lower, @"^(?:loot|scavenge|pick\s+up)\b")) {
                action = "loot_on";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:打开|开)(?:你的|你)?(?:背包|包|物品栏)$") || Regex.IsMatch(lower, @"^open\s+(?:your\s+)?(?:bag|pack|inventory)$")) {
                action = "open";
                return true;
            }
            string c3 = Regex.Replace(compact, "(?:谢谢|谢了|拜托|麻烦了)(?:啦|了|啊|呀|吧|嘛)*$", "");
            if (Regex.IsMatch(c3, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:把|将)?(?:这|那|这个|那个)?(?:个|扇)?(?:门|木门|房门|大门)(?:给)?(?:打开|开开|开一下|开)(?:一下|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c3, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:打开|开开|开一下|开)(?:这|那|这个|那个)?(?:个|扇)?(?:门|木门|房门|大门)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"\b(?:open|unlock)\s+(?:the|this|that)?\s*door\b") || Regex.IsMatch(lower, @"^(?:open|open up)\s+(?:it|the door)$")) {
                action = "open_door";
                return true;
            }
            if (Regex.IsMatch(c3, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:把|将)?(?:这|那|这个|那个)?(?:个|扇)?(?:门|木门|房门|大门)(?:给)?(?:关上|关一下|关)(?:一下|上|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c3, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:关上|关一下|关)(?:这|那|这个|那个)?(?:个|扇)?(?:门|木门|房门|大门)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"\b(?:close|shut)\s+(?:the|this|that)?\s*door\b")) {
                action = "close_door";
                return true;
            }
            string c4 = Regex.Replace(c3, "^(?:嗯|呃|额|那个|喂|哎|诶|啊|哦|我让你|我叫你|叫你|让你|我说让你|不是让你)+", "");
            if (Regex.IsMatch(c4, "^(?:关|关掉|关了|关闭|收|收起|收了|收好|放下|放回|灭了|熄了)(?:一下)?(?:手电筒|手电|电筒|提灯|灯笼)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:turn\s+off|switch\s+off|put\s+away|stow|kill)\s+(?:the\s+|your\s+)?(?:flashlight|lantern)(?:\s+please)?[.!]?$")) {
                action = "torch_off";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:把)?(?:火把|火吧|活把|火靶)(?:给我)?(?:收起来|收了|收好|灭了|熄了|熄灭|放下|放回去)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:收|收起|收了|收好|灭了|熄了|熄灭|放下|放回)(?:把)?(?:火把|火吧|活把|火靶)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:不用|别用|不要用|别点|不要点|别拿|不要拿|别举|不许点|不准点|省着点?用?)(?:再)?(?:火把|火吧|活把|火靶)(?:了|吧|啊|呀)?$") || Regex.IsMatch(c4, "^(?:灭了|熄了|熄灭|把火灭了|把火把灭了|火灭了吧|收了吧)$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:put\s+away|put\s+out|douse|extinguish|stow|drop|kill)\s+(?:the\s+|your\s+)?torch(?:\s+please)?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:torch\s+(?:off|away)|no\s+torch|put\s+the\s+torch\s+away)[.!]?$")) {
                action = "torch_off";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:别|不要|不用|不许|不准|先别|省着点|省着|留着|别急着|别乱|少用)(?:再)?(?:扔|仍|放|打|用|烧|浪费)(?:信号弹|信号但|信号蛋|信号旦|信号棒|信号帮|照明弹|照明但|照明蛋|照明棒|燃烧瓶|燃烧平|燃烧屏|燃稍瓶|燃烧饼|燃烧弹|燃烧但|火瓶|火屏|莫洛托夫|它们|它|那个|了|吧|啊|呀|嘛|啦)*$")
                || Regex.IsMatch(c4, "^(?:省着点|省着点用|省着点扔|留着吧|留着|别浪费|别乱扔|别乱用|别乱烧)(?:信号弹|信号棒|照明弹|燃烧瓶|火瓶|莫洛托夫|它们|它)?(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:don'?t|do\s+not|stop|quit)\s+(?:throw(?:ing)?|wasting|using|burning|lighting)\b.*$")
                || Regex.IsMatch(lower, @"^(?:save|keep|hold)\s+(?:them|it|your\s+(?:flares?|molotovs?|stuff|throwables?))\b.*$")
                || Regex.IsMatch(lower, @"^(?:don'?t|stop)\s+(?:waste|burn)\s+(?:them|it|your\s+\w+)\b.*$")) {
                action = "throw_off";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:可以扔了|扔吧|用吧|该扔就扔|不用省了|随便扔|扔就是了|别省了|用就是了|该用就用)(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"^(?:go\s+ahead\s+and\s+throw|you\s+can\s+throw|use\s+them|throw\s+away|feel\s+free\s+to\s+throw|use\s+your\s+(?:flares?|molotovs?)|don'?t\s+save\s+them)[.!]?$")) {
                action = "throw_on";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:拿|拿个|拿一个|拿上|拿出|取出|点上|点着|点起|点个|点|举|举起|举着|电)(?:个|一个|支|根|把)?(?:火把|火吧|活把|火靶)(?:出来|出来吧|点上|点着|点起来|举起来|举着|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:把)?(?:火把|火吧|活把|火靶)(?:拿出来|点上|点着|点起来|举起来|举着|拿上|拿来)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:take\s+out|get\s+out|pull\s+out|whip\s+out|grab|equip|light|ignite)\s+(?:the\s+|a\s+|your\s+)?torch(?:\s+please)?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:torch\s+(?:on|out|please)|light\s+the\s+torch|torch\s+time)[.!]?$") || Regex.IsMatch(c4, "^(?:把)?(?:火把|火吧|活把|火靶)(?:吧|啊|呀|嘛|啦)?$")) {
                action = "torch_on";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你)?(?:拿|掏|开|打开|举|用|亮)?(?:一下)?(?:手电筒|手电|电筒)(?:拿出来|打开|开一下|点亮|亮起来|举起来|拿上|拿来)?(?:吧|啊|呀|嘛|啦|哦)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:take\s+out|get\s+out|pull\s+out|turn\s+on|switch\s+on|grab|equip|use)\s+(?:the\s+|a\s+|your\s+)?flashlight(?:\s+please)?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:flashlight\s+(?:on|out|please))[.!]?$")) {
                action = "flashlight_on";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你)?(?:拿|掏|开|打开|举|用|点|亮)?(?:一下)?(?:提灯|灯笼)(?:拿出来|打开|点亮|点上|举起来|拿上|拿来)?(?:吧|啊|呀|嘛|啦|哦)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:take\s+out|get\s+out|pull\s+out|turn\s+on|switch\s+on|grab|equip|use|light)\s+(?:the\s+|a\s+|your\s+)?lantern(?:\s+please)?[.!]?$")) {
                action = "lantern_on";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:照明|照亮|照亮一下|照个亮|点个亮|给我点光|给我照亮|弄点光|来点光|点个火|点火|生火|把火点上|开个亮|借个光)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:light\s+up|light\s+the\s+way|give\s+me\s+(?:some\s+)?light|need\s+(?:some\s+)?light|make\s+(?:some\s+)?light|light\s+something|turn\s+on\s+a\s+light)(?:\s+please)?[.!]?$")) {
                action = "light_up";
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:(?:朝|往|向|对着|冲)(?:那|这)?(?:个|只|边|儿|里)?(?:怪|怪物|敌人|东西|它|那边|那里|那|这儿|这里|这)?)?(?:用|使|拿|掏|点|扔|仍|丢|甩|放|打|发射|来一?发|来一?个|来一?瓶)(?:个|一个|一发|一支|一根|一枚|颗|支|根|枚)?(?:信号弹|信号但|信号蛋|信号旦|信号棒|信号帮|照明弹|照明但|照明蛋|照明棒|信号|照明)(?:过去|出去|出来|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:把)?(?:信号弹|信号但|信号蛋|信号旦|信号棒|信号帮|照明弹|照明但|照明蛋|照明棒)(?:给我)?(?:扔|仍|丢|甩|放|打|发射)(?:出去|过去|出来|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:throw|fire|pop|shoot|launch|toss|drop|light)\s+(?:me\s+)?(?:a\s+|the\s+|one\s+|some\s+)?(?:signal\s+)?(?:flare|flares|light\s*stick)(?:\s+(?:at\s+(?:it|them|that|the\s+enemy)|over\s+there|there|out|now|please))?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:flare|signal\s+flare)\s+(?:out|now|please)[.!]?$") || Regex.IsMatch(c4, "^(?:把)?(?:信号弹|信号棒|照明弹|照明棒)(?:吧|啊|呀|嘛|啦|了)?$")) {
                action = "throw_flare";
                arg = ThrowArg(c4, lower);
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:(?:朝|往|向|对着|冲)(?:那|这)?(?:个|只|边|儿|里)?(?:怪|怪物|敌人|东西|它|那边|那里|那|这儿|这里|这)?)?(?:用|使|拿|掏|点|扔|仍|丢|甩|放|打|来一?个|来一?瓶)(?:个|一个|一瓶|一支|一枚|颗|支|枚)?(?:燃烧瓶|燃烧平|燃烧屏|燃稍瓶|燃烧饼|燃烧弹|燃烧但|火瓶|火屏|莫洛托夫|汽油瓶)(?:过去|出去|出来|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:把)?(?:燃烧瓶|燃烧平|燃烧屏|燃稍瓶|燃烧饼|燃烧弹|燃烧但|火瓶|火屏|莫洛托夫|汽油瓶)(?:给我)?(?:扔|仍|丢|甩|放|打)(?:出去|过去|出来|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:烧|烧死|烧了|烧一下|烧一烧|点着|点死|点火烧)(?:它|它们|他|她|那个|那个怪|那怪|那东西|那玩意|死它|死它们)(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(c4, "^(?:给它|给他|给她|朝它|往它|对着它|冲它|朝那个怪|往那个怪|朝那怪|往那怪)(?:来一?瓶|来一?个|扔一?个|扔一?瓶|丢一?个|丢一?瓶|烧)(?:燃烧瓶|火瓶)?(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:throw|toss|lob|hurl|drop|chuck)\s+(?:me\s+)?(?:a\s+|the\s+|one\s+)?(?:molotov(?:\s+cocktail)?|fire\s*bomb|firebomb|bottle)(?:\s+(?:at\s+(?:it|them|that|the\s+enemy)|over\s+there|there|out|now|please))?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:molotov|burn|roast|torch|firebomb)\s+(?:it|them|that|the\s+\w+)(?:\s+(?:down|alive))?[.!]?$")
                || Regex.IsMatch(c4, "^(?:把)?(?:燃烧瓶|火瓶|莫洛托夫)(?:吧|啊|呀|嘛|啦|了)?$")) {
                action = "throw_molotov";
                arg = ThrowArg(c4, lower);
                return true;
            }
            if (Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:(?:朝|往|向|对着|冲)(?:那|这)?(?:个|只|边|儿|里)?(?:怪|怪物|敌人|东西|它|那边|那里|那|这儿|这里|这)?)?(?:扔|仍|丢|甩)(?:它|它们|他|她|那个|那东西|那玩意|过去|出去|到那|到那儿|到那边|到那里|那儿|那里|那边|这儿|这里|这)(?:去|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:扔|仍|丢|甩)(?:到|在|去)(?:那|那边|那里|这|这儿|这里)(?:去|吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(c4, "^(?:帮我|帮忙|去|快|给我|你|麻烦你|能不能|可以|请)?(?:(?:朝|往|向|对着|冲)(?:那|这)?(?:个|只|边|儿|里)?(?:怪|怪物|敌人|东西|它|那边|那里|那|这儿|这里|这)?)(?:扔|仍|丢|甩)(?:吧|啊|呀|嘛|啦|了)?$")
                || Regex.IsMatch(lower, @"^(?:please\s+)?(?:throw|toss|lob|chuck|fire)\s+(?:it|that|one|something)(?:\s+(?:there|over\s+there|at\s+it|at\s+them|at\s+that|at\s+the\s+enemy))?[.!]?$")
                || Regex.IsMatch(lower, @"^(?:throw|toss|lob|chuck)\s+(?:it\s+)?(?:over\s+there|there|at\s+it|at\s+them|at\s+the\s+enemy|at\s+that)[.!]?$")) {
                action = "throw_bare";
                arg = ThrowArg(c4, lower);
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:看看|看一下|瞧瞧)?(?:你的|你)?(?:背包|包|物品栏)(?:里有什么|里都有什么|有什么)?$")
                || compact == "你有什么" || compact == "你捡了什么" || compact == "你包里有什么" || compact == "看看你捡了什么" || compact == "你背了什么"
                || Regex.IsMatch(lower, @"^(?:show\s+(?:me\s+)?(?:your\s+)?(?:bag|pack|inventory)|what\s+do\s+you\s+have|what(?:'s|\s+is)\s+in\s+your\s+(?:bag|pack)|inventory|bag)$")) {
                action = "list";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:用|打|裹|绑)(?:个|一个|点)?(?:酒精|消毒|医用)?绷带(?:吧|啊|呀)?$") || Regex.IsMatch(compact, "^(?:你)?(?:快|赶紧|先)?(?:用|打)(?:个|一个|点)?(?:酒精|消毒|医用)?绷带(?:回血|治伤|止血)?(?:吧|啊|呀)?$")
                || Regex.IsMatch(lower, @"^(?:use\s+(?:an?\s+)?(?:alcohol\s+)?bandages?|heal\s+yourself|bandage\s+yourself)$")) {
                action = "use_bandage";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:给我|拿)(?:个|一个)?绷带(?:吧|啊|呀)?$") || Regex.IsMatch(lower, @"^(?:give\s+me\s+a\s+bandage)$")) {
                action = "bandage";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:安静|安静点|安静一会儿|安静一会|别说话|别说话了|别吵|别吵了|闭嘴|消停会|消停一会儿|别唠叨了|别说了|少说两句)(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(lower, @"^(?:be quiet|quiet|shut up|shush|stop talking|silence|hush)$")) {
                action = "quiet";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:说话吧|可以说话了|说吧|别闷着了|开口说话|能说话了)(?:啊|吧)?$") || Regex.IsMatch(lower, @"^(?:you can talk|talk again|speak up|say something|you may speak)$")) {
                action = "talk";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:靠近点|靠近一点|跟紧点|跟紧一点|近一点|离我近点|走快点|别掉队|跟紧我)(?:吧|啊)?$") || Regex.IsMatch(lower, @"^(?:come closer|stay closer|closer|keep up|stay close|stick close)$")) {
                action = "closer";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:离远点|离我远点|远一点|离远一点|别靠太近|保持距离|离我远一点)(?:吧|啊)?$")
                || Regex.IsMatch(lower, @"^(?:keep your distance|back off|stay back|farther|further away|give me space|keep back)$")) {
                action = "farther";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:你在哪|你在哪儿|你在哪里|你在哪呢|你在哪儿呢|你在哪里呢|在哪呢|在哪儿呢|你在什么地方|你人呢|你在哪啊|在哪|在哪儿)$")
                || Regex.IsMatch(lower, @"^(?:where are you|where r u|where are you now|where(?:'d| did) you go|where are you at)$")) {
                action = "where";
                return true;
            }
            if (Regex.IsMatch(compact, "^(?:把)?(?:东西|东西都|所有东西|全部|全部东西|你捡的|你捡的东西|你背的|你背的东西|包里的东西|背包里的东西)?(?:都)?给我(?:吧|啊|呀|嘛|啦)?$")
                || Regex.IsMatch(compact, "^(?:把)?(?:东西|全部|所有东西)(?:都)?(?:交|拿|递|给)给我(?:吧|啊|呀)?$")
                || Regex.IsMatch(lower, @"^(?:give\s+me\s+(?:everything|all|your\s+stuff|what\s+you\s+have)|hand\s+(?:it|them|everything)\s+over|give\s+(?:it|them)\s+(?:all\s+)?(?:to\s+me|here))$")) {
                action = "giveall";
                return true;
            }
            Match m = Regex.Match(t, @"^(?:把|将)?(.+?)(?:都)?(?:给|拿|交|递)(?:给)?我(?:吧|啊|呀|嘛|啦)?$");
            if (m.Success) {
                string what = Regex.Replace(m.Groups[1].Value.Trim(), "^(?:把|将|拿|取|递|交)+", "").Trim();
                if (what.Length > 0 && what != "东西" && what != "全部" && what != "所有东西" && what != "你" && what != "你捡的" && what != "你背的"
                    && KeywordIntent(what) == "none" && !Regex.IsMatch(what, @"^(?:一|1)?(?:个|些|点|把|件|瓶|包|盒|份|张|块|根|条|支|颗|粒)$")
                    && (CompanionManager.Instance == null || CompanionManager.Instance.Companion == null || CompanionInventory.HasMatchingItem(CompanionManager.Instance.Companion, what))) {
                    action = "givetype";
                    arg = what;
                    return true;
                }
            }
            m = Regex.Match(t, @"^给我(.+?)(?:吧|啊|呀|嘛|啦)?$");
            if (m.Success) {
                string what = m.Groups[1].Value.Trim();
                if (what.Length > 0 && what != "东西" && what != "全部" && what != "所有东西" && KeywordIntent(what) == "none" && !Regex.IsMatch(what, @"^(?:一|1)?(?:个|些|点|把|件|瓶|包|盒|份|张|块|根|条|支|颗|粒)$")
                    && (CompanionManager.Instance == null || CompanionManager.Instance.Companion == null || CompanionInventory.HasMatchingItem(CompanionManager.Instance.Companion, what))) {
                    action = "givetype";
                    arg = what;
                    return true;
                }
            }
            m = Regex.Match(lower, @"^(?:give\s+me|hand\s+me|pass\s+me)\s+(.+?)[.!]?$");
            if (m.Success) {
                string what = m.Groups[1].Value.Trim();
                if (what.Length > 0 && what != "everything" && what != "all" && what != "your stuff" && what != "what you have"
                    && KeywordIntent(what) == "none" && !Regex.IsMatch(what, @"^(?:a|an|the|one|some|any)$", RegexOptions.IgnoreCase)) {
                    action = "givetype";
                    arg = what;
                    return true;
                }
            }
            return false;
        }
        public void Update() {
            _client.Update();
            if (Emotion != "calm") {
                if (_emotionSetAt <= 0f) _emotionSetAt = Time.time;
                else if (ShouldDecayEmotion(Emotion, _emotionSetAt, Time.time, EmotionDecaySeconds)) {
                    Emotion = "calm";
                    _emotionSetAt = 0f;
                }
            }
            if (Player.Instance == null) {
                _lastPlayerHealth = -1f;
                _wasNight = false;
                _wasEnemyNear = false;
                ClearPending();
                return;
            }
            var mgr = CompanionManager.Instance;
            float now = Time.time;
            if (_snap == null || now >= _nextRead) {
                _nextRead = now + 0.2f;
                _snap = GameStateReader.Read(mgr != null ? mgr.Companion : null);
            }
            var snap = _snap;
            bool hasCompanion = mgr != null && mgr.HasCompanion;
            bool canChatter = hasCompanion && !mgr.IsDowned;
            if (canChatter) {
                if (snap.InGame) {
                    if (snap.Night && !_wasNight && QueueAmbient("night_fall", "天黑了")) _wasNight = true;
                    else if (!snap.Night && _wasNight && QueueAmbient("day_start", "天亮了")) _wasNight = false;
                    else if (snap.Night == _wasNight) _wasNight = snap.Night;
                }
                if (snap.InGame) {
                    string place = snap.Place ?? "";
                    if (place.Length > 0) {
                        if (_lastPlace.Length == 0) {
                            _lastPlace = place;
} else if (place != _lastPlace && now - _lastPlaceChangeAt > 25f) {
                            if (QueueAmbient("place_changed", PlaceName(place, Zh()))) {
                                _lastPlace = place;
                                _lastPlaceChangeAt = now;
                            }
                        }
                    }
                    if (snap.Rain != _wasRain) { if (QueueAmbient(snap.Rain ? "rain_started" : "rain_stopped", "")) _wasRain = snap.Rain; }
                    if (snap.PlayerMaxHealth > 0f && snap.PlayerHealth > 0f && snap.PlayerHealth / snap.PlayerMaxHealth < 0.3f
                        && snap.Enemies.Count == 0 && now - _lastLowHealthWarn > 90f) { if (QueueAmbient("player_low_health", "")) _lastLowHealthWarn = now; }
                    if (snap.Day > 0 && snap.Day != _lastSeenDay) {
                        int prev = _lastSeenDay;
                        _lastSeenDay = snap.Day;
                        if (prev > 0 && snap.Day > prev && IsMilestoneDay(snap.Day)) QueueAmbient("day_milestone", "第 " + snap.Day + " 天");
                    }
                }
                bool enemyNear = snap.Enemies.Count > 0 && snap.NearestEnemyDistance < 200f;
                bool enemyStillAround = snap.Enemies.Count > 0 && snap.NearestEnemyDistance < 320f;
                if (enemyNear && !_wasEnemyNear && now - _lastEnemyWarn > 12f) {
                    if (QueueAmbient("enemy_spotted", snap.Enemies[0].Name + " 距离 " + snap.Enemies[0].Distance.ToString("0") + " 米")) {
                        _lastEnemyWarn = now;
                        _wasEnemyNear = true;
                    }
} else if (!enemyStillAround) { _wasEnemyNear = false; }
                if (_lastPlayerHealth >= 0f && snap.PlayerHealth < _lastPlayerHealth - 8f && now - _lastPlayerHurt > 10f) {
                    if (QueueAmbient("player_hurt", "玩家受伤了，血量 " + snap.PlayerHealth.ToString("0") + "/" + snap.PlayerMaxHealth.ToString("0"))) {
                        _lastPlayerHurt = now;
                        _lastPlayerHealth = snap.PlayerHealth;
                        GetDayLog(snap.Day).PlayerHurts++;
                    }
} else if (snap.PlayerHealth >= _lastPlayerHealth) { _lastPlayerHealth = snap.PlayerHealth; }
} else { _lastPlayerHealth = snap.PlayerHealth; }
            if (hasCompanion && snap.InGame) TryOfferBandage(snap, mgr, now);
            if (mgr != null && mgr.HasCompanion && !mgr.IsDowned && snap.CompanionHealth > 0f && snap.CompanionMaxHealth > 0f) {
                float ratio = snap.CompanionHealth / snap.CompanionMaxHealth;
                float autoBandageRatio = ModConfig.AutoBandageHealthRatio != null ? ModConfig.AutoBandageHealthRatio.Value : 0.40f;
                if (autoBandageRatio > 0f && ratio < autoBandageRatio && now >= _nextAutoBandageAt && mgr.Companion != null && !mgr.IsInBearTrap && !mgr.IsReviving) {
                    if (mgr.UseBandage()) {
                        _nextAutoBandageAt = now + 12f;
                        bool zh = Zh();
                        Say(Pick(zh
                            ? new[] { "血掉太狠了，我先裹一卷。", "不行，得先包扎一下。", "先回口血，差点交代了。" }
                            : new[] { "Taking a beating — patching up.", "Need a bandage before I drop.", "Wrapping this up real quick." }, "auto_bandage"), false);
} else { _nextAutoBandageAt = now + 8f; }
                }
                if (ratio < ModConfig.RetreatHealthRatio.Value && mgr.Mode != CompanionMode.Retreat && now >= _autoRetreatSuppressedUntil) {
                    _autoRetreat = true;
                    mgr.SetMode(CompanionMode.Retreat);
                    GetDayLog(snap.Day).LowHealth++;
                    if (now >= _nextLowHealthWarnAt) {
                        _nextLowHealthWarnAt = now + 60f;
                        QueueAmbient("companion_low_health", "你血量很低，先撤退");
                    }
} else if (mgr.Mode == CompanionMode.Retreat &&
                    ((_autoRetreat && (ratio > ModConfig.RetreatHealthRatio.Value + 0.15f || (snap.Enemies.Count == 0 && ratio >= ModConfig.RetreatHealthRatio.Value))) ||
                     (_manualRetreat && snap.Enemies.Count == 0 && mgr.CurrentEnemy == null))) {
                    _autoRetreat = false;
                    _manualRetreat = false;
                    mgr.SetMode(CompanionMode.Follow);
                }
            }
            if (now >= _nextChatter && !_client.Busy && ModConfig.ChatterInterval.Value > 0f) {
                if (snap.InGame && canChatter && snap.Enemies.Count == 0 && snap.PlayerHealth > 0f) {
                    if (Trust >= TrustStrangerMax && QueueAmbient("idle", "周围暂时安全，你有点无聊")) _nextChatter = now + ModConfig.ChatterInterval.Value + Random.Range(0f, 20f);
                    else if (Trust < TrustStrangerMax) _nextChatter = now + ModConfig.ChatterInterval.Value + Random.Range(0f, 20f);
                }
            }
            if (_ambientFallbackAt > 0f && now >= _ambientFallbackAt && !_ambientFallbackSpoken) {
                _ambientFallbackAt = 0f;
                bool allowDownedEvt = _ambientFallbackEvt == "companion_downed" || _ambientFallbackEvt == "companion_revived";
                if (_client.Busy && _client.CurrentTag == _ambientFallbackEvt && (mgr == null || !mgr.IsDowned || allowDownedEvt)) {
                    string line = LocalAmbientLine(_ambientFallbackEvt, _ambientFallbackZh, _snap);
                    if (!string.IsNullOrEmpty(line)) {
                        Say(line);
                        _ambientFallbackSpoken = true;
                    }
                }
            }
            if (_pendingEvent != null && now >= _nextEventFlush) FlushEvent(snap);
        }
        private static bool IsMilestoneDay(int d) { return d == 2 || d == 3 || d == 5 || d == 7 || d == 10 || d == 14 || d == 21 || d == 30; }
        public static string PlaceName(string place, bool zh) {
            switch (place) {
                case "inside": return zh ? "屋里" : "indoors";
                case "underground": return zh ? "地下" : "underground";
                case "forest": return zh ? "林子里" : "the woods";
                case "dense_forest": return zh ? "密林深处" : "deep dense forest";
                case "mutated_forest": return zh ? "老林子" : "the old woods";
                case "swamp": return zh ? "沼泽" : "the swamp";
                case "meadow": return zh ? "草地" : "the meadow";
                default: return zh ? "林子里" : "the woods";
            }
        }
        private bool QueueAmbient(string type, string detail) {
            var mgrQ = CompanionManager.Instance;
            if (mgrQ != null && mgrQ.IsDowned && type != "companion_downed" && type != "companion_revived") return false;
            if (_pendingEvent != null) return false;
            bool urgent = type == "companion_downed" || type == "companion_revived" || type == "enemy_spotted"
                || type == "player_hurt" || type == "player_low_health" || type == "companion_low_health";
            if (!urgent && (ChatWindow.Visible || ChatWindow.InputFocused || Time.time - _lastPlayerChatAt < 60f)) return false;
            if (Time.time < _quietUntil && !urgent && type != "night_fall") return false;
            _pendingEvent = type;
            _pendingDetail = detail;
            _pendingIsCommand = false;
            _pendingPlayerMessage = null;
            _nextEventFlush = 0f;
            return true;
        }
        public void OnPlayerMessage(string text) {
            if (string.IsNullOrWhiteSpace(text)) return;
            var mgr = CompanionManager.Instance;
            if (Player.Instance == null || mgr == null || !mgr.HasCompanion) return;
            text = text.Trim();
            if (text.Length > 200) text = text.Substring(0, 200);
            _lastPlayerChatAt = Time.time;
            AddDialogue(true, text);
            UpdateMoodFromMessage(text);
            int day = CurrentDay();
            string pinText;
            if (MemoryStore.TryParsePin(text, out pinText)) {
                BeginLocalCommand(text);
                var pinned = MemoryStore.Pin(pinText, day);
                if (pinned != null) {
                    GetDayLog(day).PinnedAdded++;
                    Say(Zh() ? "记住了。" : "I'll remember that.");
} else { Say(Zh() ? "脑子里装不下了，先忘掉几条吧。" : "My head's full — forget a few first."); }
                return;
            }
            string order = MatchLocalOrder(text, true);
            if (order != "none") {
                BeginLocalCommand(text);
                GetDayLog(day).PlayerMessages++;
                bool ok = ApplyWorldIntent(order, text, out string failure);
                _lastActionResult = order + (ok ? " -> OK" : " -> FAIL " + failure);
                if (ok) Say(LocalLine(order, Zh()));
                else if (!string.IsNullOrEmpty(failure)) Say(failure);
                return;
            }
            if (ModConfig.UseRegexCommands != null && ModConfig.UseRegexCommands.Value && TryHandleLocalCommand(text)) return;
            var log = GetDayLog(day);
            log.PlayerMessages++;
            if (MemoryStore.IsQuestion(text)) log.PlayerQuestions++;
            if (MemoryStore.IsColdMessage(text)) log.Cold++;
            if (_pendingEvent != null && _pendingIsCommand) {
                _pendingPlayerMessage = (_pendingPlayerMessage + " / " + text);
                if (_pendingPlayerMessage.Length > 300) _pendingPlayerMessage = _pendingPlayerMessage.Substring(_pendingPlayerMessage.Length - 300);
} else {
                _pendingEvent = "player_message";
                _pendingDetail = "";
                _pendingIsCommand = true;
                _pendingPlayerMessage = text;
            }
            _nextEventFlush = 0f;
            _pendingActions.Clear();
            if (_client.Busy) _client.CancelSilent();
            _fastIntent = null;
            if (ModConfig.UseRegexCommands != null && ModConfig.UseRegexCommands.Value) {
                string fastIntent = KeywordIntent(text);
                if (fastIntent == "attack") {
                    string attackRefusal;
                    if (!CheckAttackRefusal(out attackRefusal)) {
                        ApplyIntent(fastIntent);
                        _fastIntent = fastIntent;
                    }
} else if (fastIntent != "none" && (fastIntent == "retreat" || fastIntent == "scavenge" || Trust >= TrustStrangerMax)) {
                    ApplyIntent(fastIntent);
                    _fastIntent = fastIntent;
                }
            }
        }
        private string _retryNote;
        private string _fastIntent;
        private void FlushEvent(GameSnapshot snap) {
            string evt = _pendingEvent;
            string detail = _pendingDetail;
            bool isCommand = _pendingIsCommand;
            string playerMsg = _pendingPlayerMessage;
            _pendingEvent = null;
            _pendingDetail = null;
            _pendingIsCommand = false;
            _pendingPlayerMessage = null;
            _nextEventFlush = Time.time + 6f;
            int gen = ++_eventGeneration;
            if (isCommand && !string.IsNullOrEmpty(playerMsg)) {
                _lastPlayerLang = ContainsCjk(playerMsg) ? "zh" : "en";
                Remember((_lastPlayerLang == "zh" ? "玩家说：" : "They said: ") + Truncate(playerMsg, 80));
            }
            int day = snap != null ? snap.Day : 0;
            bool memZh = Zh();
            if (evt == "day_start") {
                int today = day > 0 ? day : CurrentDay();
                int yesterday = today > 0 ? today - 1 : 0;
                MemoryStore.Expire(today);
                DayLog log;
                _dayLogs.TryGetValue(yesterday, out log);
                if (log == null) log = new DayLog { Day = yesterday };
                MemoryStore.ConsolidateDay(log, yesterday, today, memZh);
                _dayLogs.Remove(yesterday);
                var stale = new List<int>();
                foreach (var kv in _dayLogs) if (kv.Key < yesterday) stale.Add(kv.Key);
                for (int i = 0; i < stale.Count; i++) _dayLogs.Remove(stale[i]);
                _rememberDay = -1;
                _rememberCount = 0;
} else if (evt == "companion_low_health") {
                MemoryStore.Add(MemoryTypes.Event, memZh ? "我伤得很重，退了。" : "I was badly hurt and pulled back.", day, 0.6f, day > 0 ? day + 1 : (int?)null, false);
} else if (evt == "player_hurt") { MemoryStore.Add(MemoryTypes.Event, memZh ? "他挨了一下。" : "They took a hit.", day, 0.5f, day > 0 ? day + 1 : (int?)null, false); }
            if (evt == "enemy_spotted" || evt == "player_hurt" || evt == "companion_low_health" || evt == "companion_downed" || evt == "companion_revived") {
                LocalFallback(evt, false, null);
                return;
            }
            if (!ModConfig.BrainEnabled.Value || string.IsNullOrWhiteSpace(ModConfig.BaseUrl.Value)) {
                LocalFallback(evt, isCommand, playerMsg);
                return;
            }
            string lang = ModConfig.ResolveLanguage();
            if (ModConfig.ConfiguredLanguage() == "auto" && isCommand && !string.IsNullOrEmpty(_lastPlayerLang)) lang = _lastPlayerLang;
            bool ambient = !isCommand && IsAmbientEvent(evt);
            if (ambient) {
                _ambientFallbackAt = Time.time + AmbientFallbackSeconds;
                _ambientFallbackEvt = evt;
                _ambientFallbackZh = lang == "zh";
                _ambientFallbackSpoken = false;
} else {
                _ambientFallbackAt = 0f;
                _ambientFallbackEvt = null;
                _ambientFallbackSpoken = false;
            }
            string commandHint = isCommand ? _fastIntent : null;
            _retryEvt = evt;
            _retryDetail = detail;
            _retryMsg = playerMsg;
            _retryLang = lang;
            _retryHint = commandHint;
            _retryIsCommand = isCommand;
            string memory = BuildMemory(snap, evt, detail, playerMsg, lang);
            if (isCommand && !(ModConfig.UseRegexCommands != null && ModConfig.UseRegexCommands.Value) && !string.IsNullOrEmpty(playerMsg)) {
                SendRouterRequest(snap, playerMsg, lang, gen);
                return;
            }
            string lightLabel = ActiveLightLabel(lang == "zh");
            if (!isCommand) {
                SendAmbientRequest(snap, evt, detail, lang, gen, memory, lightLabel);
                return;
            }
            string sys = PromptBuilder.BuildSystemPrompt(lang, true);
            string user = PromptBuilder.BuildUserPrompt(snap, evt, detail, playerMsg, Emotion, Trust, memory, lang, BuildDialogueHistory(lang == "zh", playerMsg), commandHint, lightLabel, _lastActionResult);
            var req = new LlmRequest {
                SystemPrompt = sys, UserPrompt = user, Tag = evt, BudgetSeconds = CommandBudgetSeconds,
                OnDone = res => OnReply(res, evt, isCommand, playerMsg, gen)
            };
            if (!_client.Send(req)) LocalFallback(evt, isCommand, playerMsg);
        }
        private void SendAmbient(string evt, string lang, int gen, string user) {
            var req = new LlmRequest {
                SystemPrompt = PromptBuilder.BuildAmbientSystemPrompt(lang), UserPrompt = user, Tag = evt, BudgetSeconds = AmbientBudgetSeconds,
                Temperature = 0.65f, MaxTokens = 100, JsonMode = false, OnDone = res => OnAmbientReply(res, evt, lang, gen)
            };
            if (!_client.Send(req)) LocalFallback(evt, false, null);
        }
        private void SendAmbientRequest(GameSnapshot snap, string evt, string detail, string lang, int gen, string memory, string lightLabel) { SendAmbient(evt, lang, gen, PromptBuilder.BuildAmbientUserPrompt(snap, evt, detail, Emotion, Trust, memory, lang, BuildDialogueHistory(lang == "zh"), lightLabel)); }
        private void RetryAmbient(string evt, string lang, int gen) {
            string memory = BuildMemory(_snap, evt, _retryDetail, null, lang);
            string user = PromptBuilder.BuildAmbientUserPrompt(_snap, evt, _retryDetail, Emotion, Trust, memory, lang, BuildDialogueHistory(lang == "zh"), ActiveLightLabel(lang == "zh"));
            user += lang == "zh" ? PromptCatalog.ZhRetryRepeat : PromptCatalog.EnRetryRepeat;
            _ambientFallbackAt = Time.time + AmbientFallbackSeconds;
            _ambientFallbackEvt = evt;
            _ambientFallbackZh = lang == "zh";
            _ambientFallbackSpoken = false;
            SendAmbient(evt, lang, gen, user);
        }
        private void OnAmbientReply(LlmResult res, string evt, string lang, int gen) {
            if (gen != _eventGeneration) { return; }
            bool fallbackSpoken = _ambientFallbackSpoken;
            _ambientFallbackAt = 0f;
            _ambientFallbackEvt = null;
            _ambientFallbackSpoken = false;
            if (!res.Ok || string.IsNullOrWhiteSpace(res.Content)) {
                if (!fallbackSpoken) LocalFallback(evt, false, null);
                return;
            }
            string line = CleanSpokenLine(res.Content);
            if (ResponseParser.IsOOC(line, _recentSaid, out string oocReason)) {
                if (oocReason == "repeat" && !fallbackSpoken) { RetryAmbient(evt, lang, gen); return; }
                OocRejects++;
                Plugin.Log.LogWarning("[Companion] OOC rejected (" + oocReason + "): " + line);
                if (!fallbackSpoken) LocalFallback(evt, false, null);
                return;
            }
            if (fallbackSpoken) { return; }
            Say(line, false);
        }
        private static string CleanSpokenLine(string raw) {
            string line = (raw ?? "").Trim().Replace("\r", " ").Replace("\n", " ");
            if (line.Length >= 2 && ((line[0] == '"' && line[line.Length - 1] == '"') || (line[0] == '「' && line[line.Length - 1] == '」'))) line = line.Substring(1, line.Length - 2).Trim();
            while (line.Contains("  ")) line = line.Replace("  ", " ");
            return line;
        }
        private float _ambientFallbackAt;
        private string _ambientFallbackEvt;
        private bool _ambientFallbackZh;
        private bool _ambientFallbackSpoken;
        private string _retryEvt;
        private string _retryDetail;
        private string _retryMsg;
        private string _retryLang;
        private string _retryHint;
        private bool _retryIsCommand;
        private void RetryRequest() {
            string evt = _retryEvt;
            string detail = _retryDetail;
            string playerMsg = _retryMsg;
            string lang = _retryLang;
            string hint = _retryHint;
            bool isCommand = _retryIsCommand;
            if (string.IsNullOrEmpty(evt)) return;
            string sys = PromptBuilder.BuildSystemPrompt(lang, true);
            string memory = BuildMemory(_snap, evt, detail, playerMsg, lang);
            string user = PromptBuilder.BuildUserPrompt(_snap, evt, detail, playerMsg, Emotion, Trust, memory, lang, BuildDialogueHistory(lang == "zh", playerMsg), hint, ActiveLightLabel(lang == "zh"), _lastActionResult);
            user += _retryNote == "echo"
                ? (lang == "zh" ? PromptCatalog.ZhRetryEcho : PromptCatalog.EnRetryEcho)
                : (lang == "zh" ? PromptCatalog.ZhRetryRepeat : PromptCatalog.EnRetryRepeat);
            _retryNote = null;
            int gen = ++_eventGeneration;
            if (!isCommand) {
                _ambientFallbackAt = Time.time + AmbientFallbackSeconds;
                _ambientFallbackEvt = evt;
                _ambientFallbackZh = lang == "zh";
                _ambientFallbackSpoken = false;
            }
            var req = new LlmRequest {
                SystemPrompt = sys, UserPrompt = user, Tag = evt, BudgetSeconds = isCommand ? CommandBudgetSeconds : AmbientBudgetSeconds,
                OnDone = res => OnReply(res, evt, isCommand, playerMsg, gen, true)
            };
            if (!_client.Send(req)) LocalFallback(evt, isCommand, playerMsg);
        }
        private static bool IsGroundedRemember(string remember, string playerMsg) {
            if (string.IsNullOrEmpty(remember)) return false;
            string rem = remember.Trim();
            string msg = (playerMsg ?? "").Trim();
            if (msg.Length == 0) return false;
            string remLow = rem.ToLowerInvariant();
            string msgLow = msg.ToLowerInvariant();
            bool explicitZh = msg.Contains("记住") || msg.Contains("别忘") || msg.Contains("以后") || msg.Contains("从今天起") || msg.Contains("习惯") || msg.Contains("喜欢") || msg.Contains("讨厌") || msg.Contains("答应") || msg.Contains("保证") || msg.Contains("约好");
            bool explicitEn = msgLow.Contains("remember") || msgLow.Contains("don't forget") || msgLow.Contains("from now on") || msgLow.Contains("always") || msgLow.Contains("prefer") || msgLow.Contains("promise") || msgLow.Contains("promise me");
            if (!explicitZh && !explicitEn) return false;
            int overlap = 0;
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(remLow, "[a-z0-9]+|[\u3400-\u9FFF]")) {
                string tok = m.Value;
                if (tok.Length == 0 || seen.Contains(tok)) continue;
                seen.Add(tok);
                if (msgLow.Contains(tok)) overlap++;
                if (overlap >= 2) return true;
            }
            return overlap >= 2;
        }
        private void OnReply(LlmResult res, string evt, bool isCommand, string playerMsg, int gen, bool isRetry = false) {
            if (!isCommand && gen != _eventGeneration) { return; }
            bool fallbackSpoken = _ambientFallbackSpoken;
            _ambientFallbackAt = 0f;
            _ambientFallbackEvt = null;
            _ambientFallbackSpoken = false;
            if (!res.Ok) {
                if (!fallbackSpoken) LocalFallback(evt, isCommand, playerMsg);
                return;
            }
            var reply = ResponseParser.Parse(res.Content);
            if (string.IsNullOrEmpty(reply.Say)) {
                if (!fallbackSpoken) LocalFallback(evt, isCommand, playerMsg);
                return;
            }
            if (ResponseParser.IsOOC(reply.Say, _recentSaid, out string oocReason)) {
                bool hardReject = oocReason == "empty" || oocReason == "multiline" || oocReason == "json_leak" || oocReason == "meta";
                if (oocReason == "repeat" && !isRetry && (isCommand || !fallbackSpoken)) {
                    RetryRequest();
                    return;
                }
                if (oocReason == "repeat" && isCommand && isRetry) {
} else if (isCommand && !hardReject) {
} else {
                    OocRejects++;
                    Plugin.Log.LogWarning("[Companion] OOC rejected (" + oocReason + "): " + reply.Say);
                    if (!fallbackSpoken) LocalFallback(evt, isCommand, playerMsg);
                    return;
                }
            }
            if (isCommand && !string.IsNullOrEmpty(playerMsg) && ResponseParser.IsEcho(reply.Say, playerMsg)) {
                if (!isRetry) {
                    _retryNote = "echo";
                    RetryRequest();
                    return;
                }
                reply.Say = Zh() ? "你这话问的……我还真不知道咋答。" : "That's a hell of a question. I don't know what to tell you.";
            }
            if (isCommand && reply.Intent == "attack" && !IsSicEmActive() && CheckAttackRefusal(out string refusalReason)) {
                reply.Intent = "none";
                bool zhRefusal = ContainsCjk(reply.Say) || Zh();
                reply.Say = RefusalLine(refusalReason, zhRefusal);
            }
            if (reply.Trust >= 0f) {
                float delta = Mathf.Clamp(reply.Trust - Trust, -0.05f, 0.05f);
                Trust = Mathf.Clamp01(Trust + delta);
                CompanionPersistence.Save(CompanionManager.Instance, this);
            }
            bool speak = true;
            if (!isCommand && fallbackSpoken) speak = false;
            if (isCommand && _fastIntent == null) {
                string effectiveIntent = reply.Intent ?? "none";
                string inferred = InferPromisedIntent(reply.Say, playerMsg);
                if (effectiveIntent == "none" && inferred != "none") {
                    effectiveIntent = inferred;
} else if ((effectiveIntent == "drag_stop" || effectiveIntent == "guard" || effectiveIntent == "stay" || effectiveIntent == "follow") && (inferred == "drag_back" || inferred == "drag")) { effectiveIntent = inferred; }
                if (!string.IsNullOrEmpty(reply.RawIntent) && reply.RawIntent.ToLowerInvariant() != "none" && reply.Intent == "none") {
                    Plugin.Log.LogWarning("[Companion] MISSING_INTENT: raw='" + reply.RawIntent + "' player='" + (playerMsg ?? "") + "' (no interface implemented; suppressed say='" + reply.Say + "')");
                    speak = false;
} else if (effectiveIntent == "use_bandage" && !Regex.IsMatch((playerMsg ?? "").ToLowerInvariant(), @"绷带|包扎|止血|回血|掉血|治伤|治疗|受伤|流血|bandage|heal|patch|bleed|hurt|hp")) {
                    Plugin.Log.LogWarning("[Companion] BLOCKED hallucinated intent='use_bandage' for player='" + (playerMsg ?? "") + "' rawSay='" + reply.Say + "'");
                    speak = false;
} else if (effectiveIntent == "none" && Regex.IsMatch(reply.Say ?? "", @"手电.{0,3}(?:亮了|开了|打开了|开着呢)|flashlight.{0,6}(?:is on|turned on|lit)")) {
                    var m2 = CompanionManager.Instance;
                    string alt = m2 != null ? m2.ActiveLightType : "";
                    if (alt != "flashlight" && alt != "flashlight_02") {
                        Plugin.Log.LogWarning("[Companion] BLOCKED lie: claims flashlight on while holding '" + alt + "' player='" + (playerMsg ?? "") + "' rawSay='" + reply.Say + "'");
                        speak = false;
                    }
} else if (effectiveIntent != "none") {
                    string failLine;
                    bool ok = ApplyWorldIntent(effectiveIntent, playerMsg, out failLine, reply.Arg);
                    _lastActionResult = ok
                        ? (effectiveIntent + " -> OK (light=" + ActiveLightLabel(Zh()) + ")")
                        : (effectiveIntent + " -> FAIL (" + (failLine ?? "none") + ")");
                    if (!ok) {
                        if (!string.IsNullOrEmpty(failLine)) {
                            reply.Say = failLine;
} else {
                            Plugin.Log.LogWarning("[Companion] MISSING_INTENT: intent='" + effectiveIntent + "' player='" + (playerMsg ?? "") + "' (unhandled in ApplyWorldIntent; suppressed say='" + reply.Say + "')");
                            speak = false;
                        }
                    }
                }
            }
            if (speak) Say(reply.Say, isCommand);
            if (!string.IsNullOrEmpty(reply.Emotion) && reply.Emotion != Emotion) {
                Emotion = reply.Emotion;
                _emotionSetAt = reply.Emotion == "calm" ? 0f : Time.time;
            }
            string replyRemember = (reply.Remember ?? "").Trim();
            if (!string.IsNullOrEmpty(replyRemember) && !IsGroundedRemember(replyRemember, playerMsg)) { replyRemember = ""; }
            if (!string.IsNullOrEmpty(replyRemember)) {
                int day = _snap != null && _snap.Day > 0 ? _snap.Day : CurrentDay();
                if (day != _rememberDay) {
                    _rememberDay = day;
                    _rememberCount = 0;
                }
                if (_rememberCount < MaxRememberPerDay) {
                    MemoryEntry added;
                    if (MemoryStore.TryAddRemember(replyRemember, day, out added)) {
                        _rememberCount++;
                        GetDayLog(day).Remembered.Add(added.Text);
                    }
                }
            }
            _fastIntent = null;
        }
        public void Say(string text) { Say(text, true); }
        public void Say(string text, bool recordDialogue) {
            if (string.IsNullOrEmpty(text)) return;
            ChatWindow.AddLine(ModConfig.CompanionName.Value + ": " + text);
            ChatWindow.ShowSubtitle(ModConfig.CompanionName.Value + ": " + text);
            try { VoiceChat.Speak(text); } catch { }
            _recentSaid.Add(text);
            while (_recentSaid.Count > RecentSaidMax) _recentSaid.RemoveAt(0);
            if (recordDialogue) {
                Remember((ContainsCjk(text) ? "你说：" : "You said: ") + Truncate(text, 60));
                AddDialogue(false, text);
            }
        }
        private void AddDialogue(bool player, string text) { DialogueHistory.Add(_recentDialogue, player, text); }
        private string BuildRouterHistory(string currentPlayerMsg) { return DialogueHistory.Render(_recentDialogue, false, 4, currentPlayerMsg, true); }
        private string BuildDialogueHistory(bool zh, string currentPlayerMsg = null) { return DialogueHistory.Render(_recentDialogue, zh, 6, currentPlayerMsg); }
        public bool ApplyIntent(string intent) {
            string failLine;
            bool ok = ApplyWorldIntent(intent, "", out failLine);
            if (!ok && !string.IsNullOrEmpty(failLine)) Say(failLine);
            return ok;
        }
        private static bool IsBarricadeOrder(string text) {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string lower = text.ToLowerInvariant();
            if (Regex.IsMatch(text, "(?:堵|抵|挡|顶|塞|卡).{0,6}(?:门|门口|门缝)")) return true;
            if (Regex.IsMatch(lower, @"\b(?:block|barricade|wedge|brace|jam|prop)\b.{0,28}\bdoor(?:way)?\b")) return true;
            return false;
        }
        private static string InferPromisedIntent(string say, string playerMsg) {
            string s = (say ?? "").Trim();
            if (s.Length == 0) return "none";
            if (s.EndsWith("?") || s.EndsWith("？")) return "none";
            if (Regex.IsMatch(s, "(?:不干|不去|不想|打不开|推不开|太沉|太重|拖不动|没火把|没信号棒|没燃烧瓶|不记得|没找着|找不到|没看见)")) return "none";
            string sl = s.ToLowerInvariant();
            if (Regex.IsMatch(sl, @"\b(can'?t|cannot|won'?t|don'?t|not going|no torch|no flare|no molotov|locked|barricaded)\b")) return "none";
            if (Regex.IsMatch(s, "(?:我|这就|行|好).*?(?:挪回去|拖回去|搬回去|放回去|推回去|挪回原|拖回原|搬回原)")
                || Regex.IsMatch(sl, @"\b(moving|putting|hauling|dragging|pushing)\b.{0,20}\bback\b|\bi'?ll (move|put|haul|drag|push)\b.{0,20}\bback\b")) return "drag_back";
            if (Regex.IsMatch(s, "(?:我|这就|行|好).*?(?:松手|放手|不拖了|停手|放下了)") || Regex.IsMatch(sl, @"\b(letting go|dropping it|i'?ll let go|releasing it)\b")) return "drag_stop";
            if (Regex.IsMatch(s, "(?:我|这就|行|好|已经).*?(?:挪开|挪走|拖开|拖走|搬开|搬走|推开|推走|挪过去|拖过去|搬过去|挪一下|拖一下|搬一下|移开|移走|(?:堵|抵|挡|顶|塞|卡).*?(?:门|口|缝))")
                || Regex.IsMatch(playerMsg ?? "", "(?:用|拿|把)?.{0,6}(?:凳子|椅子|桌子|柜子|衣柜|箱子|木箱|板子|沙发|床|长凳|货架|家具).{0,6}(?:堵|抵|挡|顶|塞|卡).{0,6}(?:门|口|缝)")
                || Regex.IsMatch(sl, @"\b(i'?ll|going to|moving|hauling|dragging|pushing)\b.{0,18}\b(it|that|wardrobe|crate|table|chair|bench|shelf|furniture)\b")) return "drag";
            if (Regex.IsMatch(s, "(?:我去|这就去|行.*?去|好.*?去|我来).*?开门|我把门打开|门开了") || Regex.IsMatch(sl, @"\b(i'?ll|going to|opening)\b.{0,12}\bdoor\b")) return "door_open";
            if (Regex.IsMatch(s, "(?:我去|这就去|行.*?去|好.*?去|我来).*?(?:关门|把门关|把门带|门带上)|我把门关上|我把门带上") || Regex.IsMatch(sl, @"\b(i'?ll|going to|closing|shutting)\b.{0,12}\bdoor\b")) return "door_close";
            if (Regex.IsMatch(s, "(?:火把点上|火把点着|把火把拿出来|我点个火把|我举火把|这就点灯)") || Regex.IsMatch(sl, @"\b(lighting|taking out|pulling out)\b.{0,12}\btorch\b")) return "torch_on";
            if (Regex.IsMatch(s, "(?:火把收了|火把灭了|把火把收起来|这就熄了)") || Regex.IsMatch(sl, @"\b(putting away|dousing|extinguishing)\b.{0,12}\btorch\b")) return "torch_off";
            if (Regex.IsMatch(s, "(?:扔个信号棒|丢个信号棒|信号棒出去了|扔信号棒)") || Regex.IsMatch(sl, @"\b(throwing|tossing)\b.{0,10}\bflare\b")) return "throw_flare";
            if (Regex.IsMatch(s, "(?:扔个燃烧瓶|丢个燃烧瓶|燃烧瓶出去了|扔燃烧瓶)") || Regex.IsMatch(sl, @"\b(throwing|tossing)\b.{0,10}\bmolotov\b")) return "throw_molotov";
            if (Regex.IsMatch(s, "(?:给自己包上|这就包扎|我包扎|缠上绷带|用绷带|打个绷带)") || Regex.IsMatch(sl, @"\b(bandaging up|using a bandage|patching myself up)\b")) return "use_bandage";
            if (Regex.IsMatch(s, "(?:行|好|走|这就).*?(?:跟着你|跟你走|我跟着|跟上)") || Regex.IsMatch(sl, @"\b(on your tail|right behind you|coming with you|i'?ll follow)\b")) return "follow";
            if (Regex.IsMatch(s, "(?:行|好|我).*?(?:待这儿|待着|在这儿等|不动|留在这)") || Regex.IsMatch(sl, @"\b(staying put|i'?ll wait|holding here|not moving)\b")) return "stay";
            if (Regex.IsMatch(s, "(?:行|好|我).*?(?:守着|盯紧|看着门|放哨|把风)") || Regex.IsMatch(sl, @"\b(i'?ll guard|keeping watch|watching the door|got watch)\b")) return "guard";
            if (Regex.IsMatch(s, "(?:行|好|我).*?(?:撤|退|跑|先撤|往后退)") || Regex.IsMatch(sl, @"\b(falling back|pulling back|retreating)\b")) return "retreat";
            if (Regex.IsMatch(s, "(?:行|好|我).*?(?:搜刮|找点东西|翻翻|找物资|去搜)") || Regex.IsMatch(sl, @"\b(i'?ll look around|scavenging|searching for supplies)\b")) return "scavenge";
            if (Regex.IsMatch(s, "(?:行|好|我).*?(?:我来打|这就上|我上|干它|干他|揍它|弄死它)") || Regex.IsMatch(sl, @"\b(i'?ll take it|going in|attacking|engaging)\b")) return "attack";
            return "none";
        }
        private string _lastActionResult = "";
        private static void RefreshDoing(GameSnapshot snap) {
            if (snap == null) return;
            var mgr = CompanionManager.Instance;
            if (mgr == null) return;
            try { snap.Doing = mgr.Mode.ToString() + "|" + (mgr.State ?? ""); } catch { }
        }
        private string PlanStatus(GameSnapshot snap) {
            var mgr = CompanionManager.Instance;
            if (mgr == null) return "";
            if (mgr.IsDowned) return "downed";
            if (mgr.IsReviving) return "reviving";
            if (mgr.IsInBearTrap) return "beartrap";
            if (snap != null && snap.CompanionMaxHealth > 0f && snap.CompanionHealth / snap.CompanionMaxHealth < 0.35f) return "hurt";
            return "ok";
        }
        private void SendRouterRequest(GameSnapshot snap, string playerMsg, string lang, int gen) {
            var mgr = CompanionManager.Instance;
            string light = ActiveLightLabel(true);
            string lastLight = "";
            if (mgr != null && !string.IsNullOrEmpty(mgr.LastLightType)) {
                if (mgr.LastLightType == "flashlight" || mgr.LastLightType == "flashlight_02") lastLight = "手电筒";
                else if (mgr.LastLightType == "lantern") lastLight = "提灯";
                else if (mgr.LastLightType == "torch") lastLight = "火把";
                else lastLight = mgr.LastLightType;
            }
            string routerHistory = BuildRouterHistory(playerMsg);
            string status = PlanStatus(snap);
            var req = new LlmRequest {
                SystemPrompt = PromptBuilder.BuildRouterSystemPrompt(),
                UserPrompt = PromptBuilder.BuildPlanUserPrompt(snap, light, lastLight, playerMsg, routerHistory, Trust, status, lang == "zh"), Tag = "router",
                BudgetSeconds = CommandBudgetSeconds, Temperature = 0f, MaxTokens = 128, JsonMode = true,
                OnDone = res => OnRouterReply(res, snap, playerMsg, lang, gen)
            };
            if (!_client.Send(req)) LocalFallback("player_message", true, playerMsg);
        }
        private void OnRouterReply(LlmResult res, GameSnapshot snap, string playerMsg, string lang, int gen) {
            if (gen != _eventGeneration) return;
            bool zh = lang == "zh";
            if (!res.Ok) {
                Plugin.Log.LogWarning("[Router] failed (" + res.Error + "); falling back");
                LocalFallback("player_message", true, playerMsg);
                return;
            }
            _pendingActions.Clear();
            var actions = ResponseParser.ParseRouterActions(res.Content);
            if (actions.Count == 0) {
                string factNone = IntentCatalog.BuildFact("none", true, "", "", zh);
                _lastActionResult = "";
                SendSpeakRequest(snap, playerMsg, factNone, null, lang, gen);
                return;
            }
            var summary = new StringBuilder();
            for (int i = 0; i < actions.Count; i++) {
                if (i > 0) summary.Append(',');
                summary.Append(actions[i].Intent).Append(string.IsNullOrEmpty(actions[i].Arg) ? "" : (":" + actions[i].Arg));
            }
            var facts = new List<string>();
            string failLine = "";
            bool actedOk = true;
            string lastIntent = "none";
            string firstDoneIntent = null;
            bool blocking = false;
            for (int i = 0; i < actions.Count; i++) {
                var a = actions[i];
                string intent = a.Intent ?? "none";
                string arg = a.Arg ?? "";
                if (blocking && IntentCatalog.WaitsForBlocking(intent)) {
                    if (intent != "none") {
                        _pendingActions.Enqueue(new PendingAction { Intent = intent, Arg = arg, PlayerMsg = playerMsg });
                        facts.Add(zh ? ("还没做，接下来：" + IntentCatalog.DescribeQueued(intent, arg, true)) : ("Not done yet, next: " + IntentCatalog.DescribeQueued(intent, arg, false)));
                    }
                    continue;
                }
                lastIntent = intent;
                if (!string.IsNullOrEmpty(a.RawIntent) && a.RawIntent.ToLowerInvariant() != "none" && intent == "none" && !IntentCatalog.LooksNegated(a.RawIntent)) {
                    Plugin.Log.LogWarning("[Companion] MISSING_INTENT: raw='" + a.RawIntent + "' player='" + playerMsg + "'");
                    facts.Add(zh ? "无动作（未执行任何新操作，该指令暂不支持）。" : "No action executed (not supported).");
                    actedOk = false;
                } else if (intent == "none") {
                    facts.Add(IntentCatalog.BuildFact("none", true, "", "", zh));
                } else if (intent == "attack" && !IsSicEmActive() && CheckAttackRefusal(out string refReason)) {
                    actedOk = false;
                    failLine = RefusalLine(refReason, zh);
                    facts.Add(zh ? "拒绝攻击：" + failLine : "Refused attack: " + failLine);
                } else {
                    string stepFail;
                    bool stepOk = ApplyWorldIntent(intent, playerMsg, out stepFail, arg);
                    if (!stepOk && string.IsNullOrEmpty(failLine)) failLine = stepFail;
                    if (!stepOk) actedOk = false;
                    facts.Add(IntentCatalog.BuildFact(intent, stepOk, stepFail, arg, zh));
                    if (stepOk) {
                        if (firstDoneIntent == null) firstDoneIntent = intent;
                        if (IntentCatalog.IsBlocking(intent)) blocking = true;
                    }
                }
            }
            string fact = IntentCatalog.JoinFacts(facts, zh);
            _lastActionResult = lastIntent == "none"
                ? ""
                : (actedOk ? (summary + " -> OK (light=" + ActiveLightLabel(zh) + ")") : (summary + " -> FAIL (" + failLine + ")"));
            string fallbackLine = null;
            if (!actedOk && !string.IsNullOrEmpty(failLine)) fallbackLine = failLine;
            else if (firstDoneIntent != null) fallbackLine = LocalLine(firstDoneIntent, zh);
            RefreshDoing(snap);
            SendSpeakRequest(snap, playerMsg, fact, fallbackLine, lang, gen);
        }
        private void SendSpeakRequest(GameSnapshot snap, string playerMsg, string fact, string fallbackLine, string lang, int gen, bool isRetry = false) {
            bool zh = lang == "zh";
            string lightLabel = ActiveLightLabel(zh);
            string memory = BuildMemory(snap, "player_message", "", playerMsg, lang);
            string user = PromptBuilder.BuildSpeakUserPrompt(snap, playerMsg, fact, lightLabel, lang, BuildDialogueHistory(zh, playerMsg), Trust, memory, Emotion);
            if (isRetry) user += zh ? PromptCatalog.ZhRetrySpeak : PromptCatalog.EnRetrySpeak;
            var req = new LlmRequest {
                SystemPrompt = PromptBuilder.BuildSpeakSystemPrompt(lang), UserPrompt = user, Tag = "speak", BudgetSeconds = CommandBudgetSeconds,
                Temperature = 0.65f, MaxTokens = 100, JsonMode = false, OnDone = res => OnSpeakReply(res, snap, playerMsg, fact, fallbackLine, lang, gen, isRetry)
            };
            if (!_client.Send(req)) {
                if (!string.IsNullOrEmpty(fallbackLine)) Say(fallbackLine);
                else SayUnknown(zh);
            }
        }
        private void OnSpeakReply(LlmResult res, GameSnapshot snap, string playerMsg, string fact, string fallbackLine, string lang, int gen, bool isRetry = false) {
            if (gen != _eventGeneration) return;
            bool zh = lang == "zh";
            if (!res.Ok || string.IsNullOrWhiteSpace(res.Content)) {
                if (!string.IsNullOrEmpty(fallbackLine)) Say(fallbackLine);
                else SayUnknown(zh);
                return;
            }
            string line = CleanSpokenLine(res.Content);
            if (ResponseParser.IsOOC(line, _recentSaid, out string oocReason)) {
                bool hard = oocReason == "empty" || oocReason == "meta" || oocReason == "json_leak";
                if (hard) {
                    Plugin.Log.LogWarning("[Speak] OOC rejected (" + oocReason + "): " + line);
                    if (!string.IsNullOrEmpty(fallbackLine)) Say(fallbackLine);
                    else Say(zh ? "嗯，听见了。" : "Heard you.");
                    return;
                }
                if (oocReason == "repeat" && !isRetry) {
                    SendSpeakRequest(snap, playerMsg, fact, fallbackLine, lang, gen, true);
                    return;
                }
            }
            if (!isRetry && ResponseParser.IsEcho(line, playerMsg)) {
                SendSpeakRequest(snap, playerMsg, fact, fallbackLine, lang, gen, true);
                return;
            }
            Say(line);
        }
        internal static string ActiveLightLabel(bool zh) {
            var mgr = CompanionManager.Instance;
            if (mgr == null) return zh ? "无" : "none";
            string t = mgr.ActiveLightType;
            if (string.IsNullOrEmpty(t)) return zh ? "无" : "none";
            if (t == "flashlight") return zh ? "手电筒" : "flashlight";
            if (t == "flashlight_02") return zh ? "军用手电筒" : "military flashlight";
            if (t == "lantern") return zh ? "提灯" : "lantern";
            if (t == "torch") return zh ? "火把" : "torch";
            return t;
        }
        private bool ApplyWorldIntent(string intent, string playerText, out string failLine, string arg = "") {
            failLine = null;
            var mgr = CompanionManager.Instance;
            if (mgr == null) return false;
            bool zh = Zh();
            if (mgr.IsReviving) {
                failLine = PromptCatalog.Fail.Reviving.Get(zh);
                return false;
            }
            if (mgr.IsDowned && IntentCatalog.IsPhysical(intent)) {
                failLine = PromptCatalog.Fail.Downed.Get(zh);
                return false;
            }
            switch (intent) {
                case "follow":
                case "stay":
                case "guard":
                case "attack":
                case "retreat":
                case "scavenge":
                    if (intent == "attack" && mgr.IsInBearTrap) {
                        failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                        return false;
                    }
                    if ((intent == "follow" || intent == "retreat" || intent == "scavenge") && mgr.IsInBearTrap) {
                        failLine = PromptCatalog.Fail.BearTrapMove.Get(zh);
                        return false;
                    }
                    if (intent == "attack" && mgr.Mode == CompanionMode.SicEm) return true;
                    if (intent == "attack" && CheckAttackRefusal(out string reason)) {
                        failLine = RefusalLine(reason, zh);
                        return false;
                    }
                    _autoRetreat = false;
                    _manualRetreat = false;
                    _autoRetreatSuppressedUntil = Time.time + 20f;
                    switch (intent) {
                        case "follow": mgr.SetMode(CompanionMode.Follow); break;
                        case "stay": mgr.SetMode(CompanionMode.Stay); break;
                        case "guard": mgr.SetMode(CompanionMode.Guard); break;
                        case "attack":
                            if (mgr.Mode == CompanionMode.SicEm) break;
                            if (!mgr.SicEmAtCursor() && !mgr.SicEmNearest(playerText)) mgr.SetMode(CompanionMode.Attack);
                            break;
                        case "retreat": _manualRetreat = true; mgr.SetMode(CompanionMode.Retreat); break;
                        case "scavenge": mgr.SetMode(CompanionMode.Scavenge); break;
                    }
                    return true;
                case "drag_back": {
                    if (mgr.DragLastBack()) return true;
                    if (mgr.LastDragFail == "beartrap") { failLine = PromptCatalog.Fail.BearTrap.Get(zh); return false; }
                    string kw;
                    if (TryDragAtCursor(mgr, playerText, false, out kw, arg)) return true;
                    failLine = zh ? "我不记得刚挪过哪个东西了。" : "I don't remember moving anything to put back.";
                    return false;
                }
                case "drag": {
                    bool toDoor = IsBarricadeOrder(playerText);
                    string kw;
                    if (TryDragAtCursor(mgr, playerText, toDoor, out kw, arg)) return true;
                    if (mgr.LastDragFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastDragFail == "no_door") failLine = PromptCatalog.Fail.NoDoorToBlock.Get(zh);
                    else if (mgr.LastDragFail == "busy") failLine = PromptCatalog.Fail.DragBusy.Get(zh);
                    else if (mgr.LastDragFail == "heavy") failLine = PromptCatalog.Fail.TooHeavy.Get(zh);
                    else if (zh && !string.IsNullOrEmpty(kw) && kw != "东西" && kw != "它" && kw != "他" && kw != "她") failLine = "附近没找到" + kw + "。";
                    else failLine = PromptCatalog.Fail.NoDragTarget.Get(zh);
                    return false;
                }
                case "drag_stop":
                    if (mgr.IsDragging || mgr.Mode == CompanionMode.Drag) {
                        mgr.StopDrag(true);
                        mgr.SetMode(CompanionMode.Follow);
                        return true;
                    }
                    failLine = PromptCatalog.Fail.NotDragging.Get(zh);
                    return false;
                case "door_open":
                case "door_close": {
                    bool close = intent == "door_close";
                    if (mgr.GoOpenDoor(close)) return true;
                    if (mgr.LastDoorFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastDoorFail == "locked") failLine = PromptCatalog.Fail.DoorLocked.Get(zh);
                    else if (mgr.LastDoorFail == "blocked") failLine = PromptCatalog.Fail.DoorBlocked.Get(zh);
                    else if (mgr.LastDoorFail == "already") failLine = close ? PromptCatalog.Fail.DoorAlreadyClosed.Get(zh) : PromptCatalog.Fail.DoorAlreadyOpen.Get(zh);
                    else failLine = close ? PromptCatalog.Fail.NoOpenDoor.Get(zh) : PromptCatalog.Fail.NoDoorToOpen.Get(zh);
                    return false;
                }
                case "torch_on": {
                    string pt = (playerText ?? "").ToLowerInvariant();
                    string pref = (pt.Contains("手电") || pt.Contains("flashlight")) ? "flashlight"
                        : ((pt.Contains("提灯") || pt.Contains("灯笼") || pt.Contains("lantern")) ? "lantern"
                        : ((pt.Contains("火把") || pt.Contains("torch")) ? "torch" : ""));
                    if (mgr.TakeOutLight(pref, false)) return true;
                    if (mgr.LastItemFail == "already") failLine = pref == "flashlight" ? PromptCatalog.Fail.FlashlightAlready.Get(zh) : (pref == "lantern" ? PromptCatalog.Fail.LanternAlready.Get(zh) : PromptCatalog.Fail.TorchAlready.Get(zh));
                    else if (mgr.LastItemFail == "no_flashlight") failLine = PromptCatalog.Fail.NoFlashlight.Get(zh);
                    else if (mgr.LastItemFail == "no_lantern") failLine = PromptCatalog.Fail.NoLantern.Get(zh);
                    else if (mgr.LastItemFail == "no_light") failLine = zh ? "点不着，见鬼。" : "Can't get it lit.";
                    else failLine = PromptCatalog.Fail.NoTorchLight.Get(zh);
                    return false;
                }
                case "flashlight_on":
                    if (mgr.TakeOutLight("flashlight", false)) return true;
                    if (mgr.LastItemFail == "already") failLine = PromptCatalog.Fail.FlashlightAlready.Get(zh);
                    else if (mgr.LastItemFail == "no_flashlight") failLine = PromptCatalog.Fail.NoFlashlight.Get(zh);
                    else if (mgr.LastItemFail == "no_light") failLine = zh ? "手电打不开，见鬼。" : "Can't get the flashlight on.";
                    else failLine = PromptCatalog.Fail.NoFlashlight.Get(zh);
                    return false;
                case "lantern_on":
                    if (mgr.TakeOutLight("lantern", false)) return true;
                    if (mgr.LastItemFail == "already") failLine = PromptCatalog.Fail.LanternAlready.Get(zh);
                    else if (mgr.LastItemFail == "no_lantern") failLine = PromptCatalog.Fail.NoLantern.Get(zh);
                    else if (mgr.LastItemFail == "no_light") failLine = zh ? "提灯点不着，见鬼。" : "Can't get the lantern lit.";
                    else failLine = PromptCatalog.Fail.NoLantern.Get(zh);
                    return false;
                case "give": {
                    string itemArg = (arg ?? "").Trim();
                    if (string.IsNullOrEmpty(itemArg) || itemArg.ToLowerInvariant() == "all") {
                        int moved, left;
                        mgr.GiveAllToPlayer(out moved, out left);
                        if (moved > 0) return true;
                        failLine = left > 0 ? PromptCatalog.Fail.CantCarryMore.Get(zh) : PromptCatalog.Fail.NothingToGive.Get(zh);
                        return false;
                    }
                    int gMoved;
                    int found = mgr.GiveTypeToPlayer(itemArg, out gMoved);
                    if (gMoved > 0) return true;
                    failLine = found > 0
                        ? PromptCatalog.Fail.CantCarryMore.Get(zh)
                        : (zh ? "我这儿没有" + itemArg + "。" : "I don't have any " + itemArg + ".");
                    return false;
                }
                case "torch_off":
                    if (mgr.PutAwayTorch()) return true;
                    failLine = PromptCatalog.Fail.NoLightInHand.Get(zh);
                    return false;
                case "throw_flare": {
                    if (!mgr.HasItem("flare")) { failLine = PromptCatalog.Fail.NoFlare.Get(zh); return false; }
                    bool atEnemy;
                    if (mgr.ThrowItemAt("flare", false, out atEnemy, "")) return true;
                    failLine = mgr.LastItemFail == "busy" ? (zh ? "等一下，手还没腾出来。" : "Hold on, give me a second.") : PromptCatalog.Fail.CantThrow.Get(zh);
                    return false;
                }
                case "throw_molotov": {
                    if (!mgr.HasItem("molotov")) { failLine = PromptCatalog.Fail.NoMolotov.Get(zh); return false; }
                    bool atEnemy;
                    if (mgr.ThrowItemAt("molotov", true, out atEnemy, "")) return true;
                    if (mgr.LastItemFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastItemFail == "too_close") failLine = PromptCatalog.Fail.TooClose.Get(zh);
                    else if (mgr.LastItemFail == "no_target") failLine = zh ? "往哪扔？没看见怪。" : "Throw at what? No target.";
                    else if (mgr.LastItemFail == "too_far") failLine = PromptCatalog.Fail.TooFar.Get(zh);
                    else failLine = PromptCatalog.Fail.CantThrow.Get(zh);
                    return false;
                }
                case "equip_weapon": {
                    string q = (arg ?? "").Trim();
                    string eqType;
                    if (mgr.EquipWeapon(q, out eqType)) return true;
                    if (mgr.LastItemFail == "not_weapon") failLine = zh ? (q + "不是武器。") : (q + " isn't a weapon.");
                    else failLine = zh ? ("我包里没有" + (q.Length > 0 ? q : "合适的武器") + "。") : ("I don't have " + (q.Length > 0 ? q : "a weapon for that") + ".");
                    return false;
                }
                case "shoot": {
                    string shotType;
                    if (mgr.ShootFirearmAt((arg ?? "").Trim(), out shotType)) return true;
                    if (mgr.LastItemFail == "aiming") return true;
                    if (mgr.LastItemFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastItemFail == "no_gun") failLine = PromptCatalog.Fail.NoGun.Get(zh);
                    else if (mgr.LastItemFail == "no_ammo") failLine = PromptCatalog.Fail.NoAmmo.Get(zh);
                    else if (mgr.LastItemFail == "no_target") failLine = PromptCatalog.Fail.NoTarget.Get(zh);
                    else failLine = zh ? "这会儿开不了枪。" : "Can't shoot right now.";
                    return false;
                }
                case "throw_item": {
                    string q = (arg ?? "").Trim();
                    if (q.Length == 0) { failLine = zh ? "你要我扔什么？" : "Throw what?"; return false; }
                    bool atEnemy;
                    string ql = q.ToLowerInvariant();
                    bool isFlareLike = ql.Contains("flare") || q.Contains("信号") || q.Contains("照明");
                    if (mgr.ThrowItemAt(q, !isFlareLike, out atEnemy, "")) return true;
                    if (mgr.LastItemFail == "none") failLine = zh ? ("我包里没有" + q + "。") : ("I don't have any " + q + ".");
                    else if (mgr.LastItemFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastItemFail == "too_close") failLine = PromptCatalog.Fail.TooCloseBomb.Get(zh);
                    else if (mgr.LastItemFail == "too_far") failLine = PromptCatalog.Fail.TooFar.Get(zh);
                    else failLine = zh ? "这东西扔不出去。" : "Can't throw that.";
                    return false;
                }
                case "use_item": {
                    string q = (arg ?? "").Trim();
                    if (q.Length == 0) { failLine = zh ? "你要我用什么？" : "Use what?"; return false; }
                    string usedType;
                    if (mgr.UseAnyItem(q, out usedType)) return true;
                    if (mgr.LastItemFail == "no_item") failLine = zh ? ("我包里没有" + q + "。") : ("I don't have any " + q + ".");
                    else if (mgr.LastItemFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastItemFail == "not_useable") failLine = zh ? (q + "这东西没法直接吃或用。") : ("I can't use " + q + " directly.");
                    else if (mgr.LastItemFail == "equipment") failLine = zh ? (q + "是穿的装备，我直接带着就行。") : (q + " is gear — I'll just wear it.");
                    else failLine = zh ? ("用不了" + q + "。") : ("Can't use " + q + ".");
                    return false;
                }
                case "use_bandage": {
                    if (mgr.UseBandage()) return true;
                    if (mgr.LastItemFail == "beartrap") failLine = PromptCatalog.Fail.BearTrap.Get(zh);
                    else if (mgr.LastItemFail == "full_hp") failLine = PromptCatalog.Fail.FullHp.Get(zh);
                    else failLine = PromptCatalog.Fail.NoBandages.Get(zh);
                    return false;
                }
                case "throw_off":
                    mgr.MuteAutoThrow(300f);
                    return true;
                case "throw_on":
                    mgr.UnmuteAutoThrow();
                    return true;
                case "quiet":
                    _quietUntil = Time.time + 300f;
                    return true;
                case "talk":
                    _quietUntil = 0f;
                    return true;
                case "closer":
                    ModConfig.FollowOffset.Value = Mathf.Max(40f, ModConfig.FollowOffset.Value - 25f);
                    Plugin.SaveConfig();
                    return true;
                case "farther":
                    ModConfig.FollowOffset.Value = Mathf.Min(200f, ModConfig.FollowOffset.Value + 25f);
                    Plugin.SaveConfig();
                    return true;
                case "where":
                    mgr.HighlightCompanion(10f);
                    return true;
                case "list":
                    if (mgr.OpenCompanionInventory()) return true;
                    failLine = PromptCatalog.Fail.CantOpenBag.Get(zh);
                    return false;
                case "loot_off":
                    if (ModConfig.AutoLoot != null) ModConfig.AutoLoot.Value = false;
                    Plugin.SaveConfig();
                    mgr.CancelLoot();
                    if (mgr.Mode == CompanionMode.Scavenge) mgr.SetMode(CompanionMode.Follow);
                    return true;
                case "loot_on":
                    if (ModConfig.AutoLoot != null) ModConfig.AutoLoot.Value = true;
                    Plugin.SaveConfig();
                    return true;
                case "scavenge_stop":
                    if (mgr.Mode == CompanionMode.Scavenge) mgr.SetMode(CompanionMode.Follow);
                    return true;
                default:
                    return false;
            }
        }
        public enum TrustStage {
            Stranger, Partner, Ally
        }
        public static TrustStage GetTrustStage(float trust) {
            if (trust < TrustStrangerMax) return TrustStage.Stranger;
            if (trust <= TrustAllyMin) return TrustStage.Partner;
            return TrustStage.Ally;
        }
        public static string TrustStageLabel(TrustStage stage, bool zh) {
            switch (stage) {
                case TrustStage.Stranger: return zh ? "陌生" : "Stranger";
                case TrustStage.Ally: return zh ? "过命" : "Sworn";
                default: return zh ? "搭伙" : "Partner";
            }
        }
        public static string TrustStagePromptLine(float trust, bool zh) { return PromptCatalog.TrustStagePromptLine(trust, zh); }
        public static bool ShouldDecayEmotion(string emotion, float setAt, float now, float decaySeconds) { return emotion != "calm" && setAt > 0f && now - setAt > decaySeconds; }
        private static readonly string[] WarmWords = { "谢谢", "谢了", "多谢", "厉害", "牛逼", "牛啊", "好样的", "干得好", "漂亮", "辛苦了", "thank", "thanks", "good job", "well done", "nice", "awesome", "great" };
        private static readonly string[] PrefWords = { "我喜欢", "我爱吃", "我爱喝", "我讨厌", "我不喜欢", "我害怕", "我怕", "我习惯", "我受不了", "我最喜欢", "我最讨厌" };
        private static readonly string[] PromiseWords = { "我答应", "我保证", "我发誓", "说好了", "我以后", "从今天起", "从今以后" };
        public static float MoodTrustDelta(string text) {
            if (string.IsNullOrWhiteSpace(text)) return 0f;
            if (MemoryStore.IsColdMessage(text)) return -0.03f;
            for (int i = 0; i < WarmWords.Length; i++) if (text.IndexOf(WarmWords[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return 0.03f;
            return 0f;
        }
        public static string MoodEmotion(string text, bool enemyNear, bool playerLow, bool companionLow, string current) {
            if (MemoryStore.IsColdMessage(text)) return "angry";
            if (MoodTrustDelta(text) > 0f) return "happy";
            if (enemyNear || playerLow) return "scared";
            if (companionLow) return "tired";
            if (MemoryStore.IsQuestion(text)) return "curious";
            return current ?? "calm";
        }
        public static string MoodMemoryType(string text) {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            if (t.Length > 60 || MemoryStore.IsQuestion(t)) return null;
            for (int i = 0; i < PromiseWords.Length; i++) if (t.IndexOf(PromiseWords[i], System.StringComparison.Ordinal) >= 0) return MemoryTypes.Promise;
            for (int i = 0; i < PrefWords.Length; i++) if (t.IndexOf(PrefWords[i], System.StringComparison.Ordinal) >= 0) return MemoryTypes.Preference;
            return null;
        }
        private void UpdateMoodFromMessage(string text) {
            try {
                float delta = MoodTrustDelta(text);
                if (delta != 0f) {
                    Trust = Mathf.Clamp01(Trust + Mathf.Clamp(delta, -0.05f, 0.05f));
                    CompanionPersistence.Save(CompanionManager.Instance, this);
                }
                bool enemyNear = _snap != null && _snap.Enemies.Count > 0 && _snap.NearestEnemyDistance < 300f;
                bool playerLow = _snap != null && _snap.PlayerMaxHealth > 0f && _snap.PlayerHealth / _snap.PlayerMaxHealth < 0.3f;
                bool companionLow = _snap != null && _snap.CompanionMaxHealth > 0f && _snap.CompanionHealth / _snap.CompanionMaxHealth < 0.4f;
                string emo = MoodEmotion(text, enemyNear, playerLow, companionLow, Emotion);
                if (!string.IsNullOrEmpty(emo) && emo != Emotion) {
                    Emotion = emo;
                    _emotionSetAt = emo == "calm" ? 0f : Time.time;
                }
                string memType = MoodMemoryType(text);
                if (memType != null) MemoryStore.Add(memType, text, CurrentDay(), 0.7f, null, false);
} catch { }
        }
        public static bool ShouldRefuseAttack(float trust, bool hasHostileNearby, float healthRatio, float retreatRatio, out string reason) {
            if (trust < TrustStrangerMax) { reason = "low_trust"; return true; }
            if (healthRatio < retreatRatio) { reason = "hurt"; return true; }
            if (!hasHostileNearby) { reason = "no_target"; return true; }
            reason = null;
            return false;
        }
        public static string RefusalLine(string reason, bool zh) { return PromptCatalog.RefusalLine(reason, zh); }
        private bool CheckAttackRefusal(out string reason) {
            var mgr0 = CompanionManager.Instance;
            if (mgr0 != null && mgr0.IsDowned) { reason = "hurt"; return true; }
            float range = Mathf.Max(ModConfig.EngageRange.Value * 1.5f, 500f);
            bool hasHostileNearby = _snap != null && _snap.Enemies.Count > 0 && _snap.NearestEnemyDistance <= range;
            float healthRatio = _snap != null && _snap.CompanionMaxHealth > 0f ? _snap.CompanionHealth / _snap.CompanionMaxHealth : 1f;
            return ShouldRefuseAttack(Trust, hasHostileNearby, healthRatio, ModConfig.RetreatHealthRatio.Value, out reason);
        }
        private static bool IsSicEmActive() {
            var mgr = CompanionManager.Instance;
            return mgr != null && mgr.HasCompanion && !mgr.IsDowned && mgr.Mode == CompanionMode.SicEm;
        }
        private static readonly Dictionary<string, int> _lastPick = new Dictionary<string, int>();
        private static readonly string[] EnemySpottedZh = { "有东西过来了。抄家伙，别愣着。", "林子里有动静——在靠近。", "听见没？有东西盯上咱们了。", "别出声。它过来了。", "又是这味儿……准备打。", "它来了。站我后面，别逞能。" };
        private static readonly string[] EnemySpottedEn = { "Something's coming. Get your weapon up.", "Heard that? We're not alone.", "Something's stalking us. Stay sharp.", "Quiet. It's close.", "Company. The bad kind. Move.", "It's here. Stay behind me. Don't play hero." };
        private static readonly string[] PlayerHurtZh = { "你流血了！退后，我来挡。", "撑住！别倒在这儿。", "伤得不轻……先喘口气。", "别硬扛，躲我后面！", "又挨了一下？你就不能躲快点。", "血别滴在地上……那东西闻得到。" };
        private static readonly string[] PlayerHurtEn = { "You're bleeding! Get back, I'll cover you.", "Hold on. Don't you drop out here.", "That's a bad wound. Breathe.", "Don't push it — get behind me.", "Hit again? Then stop standing in its reach.", "Don't drip blood. It can smell it." };
        private static readonly string[] NightFallZh = { "天黑了。别乱跑，也别大声说话。", "夜里林子会听。把门关好。", "太阳没了。跟紧我，别落单。", "又熬到天黑了……省着点用火。", "天黑以后，别答应任何叫你名字的东西。", "夜来了。回屋，锁门，别往外看。", "天说黑就黑。赶紧找个能顶门的地方。", "夜里别吹口哨，别回头。记住了。", "灯呢？灯别灭。", "这黑劲儿，跟墨泼下来似的。" };
        private static readonly string[] NightFallEn = { "Dark's here. Stay close, keep your voice down.", "The forest listens at night. Shut the door.", "Sun's gone. Stick with me. Don't wander off.", "Night again. Go easy on the light.", "After dark, don't answer anything that knows your name.", "Night's here. Inside, lock it, don't look out.", "Dark comes fast out here. Find a door you can bar.", "No whistling, no looking back after dark. Remember that.", "Where's the light? Keep it burning.", "Black as spilled ink, this night." };
        private static readonly string[] DayStartZh = { "天亮了。又欠林子一条命。", "还活着……今天往哪走？", "太阳出来了，可别松劲。", "又熬过一夜。走吧，趁天亮多找点东西。", "天亮不等于安全。只是那些东西先睡了。", "一夜没死，算林子今天没胃口。", "天亮了。先看看门还顶不顶得住。", "又一天。趁亮把该办的事办了。", "太阳出来了，林子看着倒像没事人一样。", "醒了？我还以为昨晚要交代了。" };
        private static readonly string[] DayStartEn = { "Morning. Still breathing. That's something.", "Dawn. We owe the forest another day.", "Sun's up. Don't get comfortable.", "Made it through the night. Let's move while it's light.", "Daylight just means the things out there are resting.", "We lived. Guess the forest wasn't hungry.", "Morning. Check the door before anything else.", "Another day. Do what needs doing while it's light.", "Sun's up. The woods look almost innocent.", "You awake? Thought we were done for last night." };
        private static readonly string[] LowHealthZh = { "我不行了，得退！你自己当心。", "血快流干了……我撤到后面。", "撑不住了，我先躲一下。", "再打下去我就交代在这儿了，撤！", "别管我，顾好你自己。我退后喘口气。", "我这条命还不想扔在这儿。别拦我。" };
        private static readonly string[] LowHealthEn = { "I'm done for — pulling back! Watch yourself.", "Losing too much blood. I'm out of this fight.", "Can't take another hit. I'm getting clear.", "Another hit and I'm dead. Backing off!", "Don't mind me. Keep yourself alive. I'm gone.", "I'm not dying in this dirt. Don't try to stop me." };
        private static readonly string[] IdleZh = { "这林子安静得不对劲。", "你听……是不是有什么在学鸟叫？", "我总觉得树后面有东西在看咱们。", "别盯着林子深处看太久。", "要是能睡个整觉就好了。", "你说，那些搬走的村民，真搬走了吗？", "腿又开始疼了。要变天。", "这鬼地方，连鸟叫都听着不对味。", "我兜里那半包烟，早抽完了，烟盒还留着。", "走了这么久，连条像样的路都没有。" };
        private static readonly string[] IdleEn = { "Too quiet. I don't like it.", "Hear that? Something's mimicking the birds.", "I swear the trees are watching us.", "Don't stare into the woods too long.", "What I'd give for one full night's sleep.", "You think the villagers who left actually left?", "Leg's acting up again. Weather's turning.", "Godforsaken place. Even the birds sound wrong.", "Half a pack of cigarettes in my pocket. Empty for years. Still carry it.", "Walked all this way and not one decent road." };
        private static readonly string[] IdleMeadowZh = { "草长得比人还高，风一吹，沙沙的，像有人在里头走。", "干草地这头还算安生，至少没老林子里那些东西。", "脚下这草，踩上去跟踩在干草堆上一样。", "这地方太阳一晒，草味儿呛人。", "干草地……刚来那会儿，我就在这儿落的脚。", "别往草深处踩，底下有坑。" };
        private static readonly string[] IdleMeadowEn = { "Grass taller than a man. Wind gets in it and it sounds like someone walking.", "Dry Meadow's quiet enough. At least it's not the old woods.", "Ground's all dry stalks underfoot.", "Sun bakes the grass out here. Smell's enough to choke you.", "Dry Meadow... first place I landed when I got here.", "Don't step deep in the grass. There's holes under it." };
        private static readonly string[] IdleForestZh = { "寂静林……名字起得真好，静得人心里发毛。", "这儿的树比干草地那边密多了。", "听见没？前头有东西在动。……算了，风。", "寂静林里，白天也不见得安生。", "这林子里的蘑菇，长得比别处怪。", "走慢点，这儿的野狗比干草地的凶。" };
        private static readonly string[] IdleForestEn = { "Silent Forest... good name. Quiet enough to crawl under your skin.", "Trees are thicker here than back in the meadow.", "Hear that? Something moving up ahead. ...Never mind. Wind.", "Silent Forest doesn't feel so safe in daylight either.", "Mushrooms grow stranger here than anywhere else.", "Go slow. The dogs here are meaner than the meadow's." };
        private static readonly string[] IdleOldWoodsZh = { "老林子……这儿的树长得不对劲。", "你闻见没有？空气里有股甜腥味。", "老林子里的东西，天黑前得找着落脚的地方。", "这儿的树，砍了又长，跟没砍过一样。", "别碰那些长歪的树，看着就不对劲。", "老林子深处，连风都不往里吹。" };
        private static readonly string[] IdleOldWoodsEn = { "Old Woods... trees don't grow right here.", "You smell that? Sweet and rotten in the air.", "In the old woods you find a place to hole up before dark.", "Trees here grow back as fast as you cut them.", "Don't touch the crooked ones. They look wrong.", "Wind doesn't even blow into the deep old woods." };
        private static readonly string[] IdleSwampZh = { "沼泽地……脚下这泥，能把人吸进去。", "雾贴着水面，看什么都模模糊糊的。", "水里有动静。别站太靠边。", "这鬼沼泽，走一步陷半步。", "沼泽里的东西，比林子里的还邪性。", "天快黑了，沼泽里可没地方躲。" };
        private static readonly string[] IdleSwampEn = { "Swamp... this mud would suck a man right under.", "Fog sits on the water. Can't see a thing clearly.", "Something moved in the water. Don't stand too close.", "Godforsaken swamp. One step forward, half a step down.", "Things in the swamp are worse than the woods.", "Dark's coming. There's nowhere to hide out here." };
        private static readonly string[] IdleInsideZh = { "屋里总比外头强，至少头顶有片瓦。", "门闩我检查过了，顶得住。", "炉子还烧着，气没散。", "这屋子……住久了，也算个家。", "窗户外头别老看，看多了心里发毛。", "要是能烧壶热水就好了。" };
        private static readonly string[] IdleInsideEn = { "Indoors beats out there. At least there's a roof.", "Checked the bolt already. It'll hold.", "Stove's still burning. Gas hasn't thinned.", "Been here long enough... suppose it's a home.", "Don't stare out the window too long. It gets to you.", "What I'd give for a pot of hot water." };
        private static readonly string[] IdleUndergroundZh = { "这地底下，空气都是潮的。", "铁轨都锈成这样了，多少年没人走了。", "隧道里别大声说话，回音传得远。", "这地方，连老鼠都不愿意待。", "前头黑得跟墨一样，灯别灭。" };
        private static readonly string[] IdleUndergroundEn = { "Down here even the air is damp.", "Rails are rusted through. Nobody's walked these in years.", "Keep your voice down in the tunnels. Sound carries.", "Even the rats don't want this place.", "Black as ink up ahead. Keep the light on." };
        private static readonly string[] IdleNightZh = { "夜里别走远，就在火边上待着。", "你听……外头有脚步声。", "天黑以后，林子就开始收人了。", "别往黑处看，看久了它也在看你。", "灯别灭，火别熄。", "今晚这风，听着不对。" };
        private static readonly string[] IdleNightEn = { "Don't wander at night. Stay by the fire.", "Listen... footsteps out there.", "After dark the woods start collecting people.", "Don't stare into the black. It stares back.", "Keep the lamp lit. Keep the fire going.", "Wind sounds wrong tonight." };
        private static readonly string[] IdleRainZh = { "这雨下得，衣服湿了都没得换。", "下雨天，林子里的东西也不爱出来。", "雨点打在叶子上，听着倒像有人说话。", "路滑，走稳点。", "这雨一下，火可得看紧点。" };
        private static readonly string[] IdleRainEn = { "Rain like this and nothing dry left to change into.", "Even the things in the woods keep out of the rain.", "Rain on the leaves. Sounds almost like voices.", "Ground's slick. Watch your step.", "With this rain, keep an eye on the fire." };
        private static readonly string[] PlaceChangedZh = { "换地方了。这儿的树看着不太一样。", "又挪窝了……行，跟紧你。", "这地方我没来过。小心点。", "新地方。先看看四周。", "到新地界了。脚底下留神。", "又换地方……这儿的味儿都不一样。" };
        private static readonly string[] PlaceChangedEn = { "New spot. Trees look different here.", "Moving again... fine, I'm with you.", "Don't know this place. Watch your step.", "New ground. Let's have a look around first.", "New territory. Watch your feet.", "Another place... even the air smells different." };
        private static readonly string[] PlaceInsideZh = { "进屋了。把门带上。", "屋里比外头强，至少头顶有片瓦。", "进屋里了。先看看门窗。", "这屋子……能遮风就行。" };
        private static readonly string[] PlaceInsideEn = { "Inside. Shut the door behind you.", "Roof over our heads, at least.", "In the house. Check the door and windows.", "Four walls. Good enough." };
        private static readonly string[] PlaceUndergroundZh = { "下地底了……这味儿不对。", "地底下。脚底下留神。", "这地方闷得慌，别走散了。", "地底下的东西，跟地上的不一样。" };
        private static readonly string[] PlaceUndergroundEn = { "Underground... air's wrong down here.", "Below ground. Watch your step.", "Close in here. Don't wander off.", "Things down here aren't like the ones above." };
        private static readonly string[] PlaceForestZh = { "进林子了。脚下留神。", "树密起来了。别走散。", "林子里静得不对劲。", "这儿的树比干草地那边密多了。" };
        private static readonly string[] PlaceForestEn = { "Into the trees. Watch your step.", "Getting thick in here. Stay close.", "Too quiet in these woods.", "Trees are denser here than back in the meadow." };
        private static readonly string[] PlaceOldWoodsZh = { "老林子……这儿的树长得不对劲。", "老林子。天黑前得找着落脚的地方。", "你闻见没有？空气里有股甜腥味。", "这儿的树，看着就不对劲。" };
        private static readonly string[] PlaceOldWoodsEn = { "Old Woods... trees don't grow right here.", "Old woods. Find a place to hole up before dark.", "You smell that? Sweet and rotten.", "These trees look wrong." };
        private static readonly string[] PlaceSwampZh = { "沼泽地。别踩深了。", "这泥地一脚下去半条腿。", "沼泽……水底下不知道有什么。", "这地方潮得骨头疼。" };
        private static readonly string[] PlaceSwampEn = { "Swamp. Don't step in too deep.", "Mud'll swallow your boot whole.", "Swamp... who knows what's under the water.", "Damp gets into your bones here." };
        private static readonly string[] PlaceMeadowZh = { "干草地。风一吹全是草屑。", "草长得比人高，走慢点。", "干草地……风一吹草就倒。", "这草底下不知道藏着什么。" };
        private static readonly string[] PlaceMeadowEn = { "Dry Meadow. Wind's full of grass dust.", "Grass is taller than a man. Go slow.", "Dry Meadow... wind knocks the grass flat.", "No telling what's hiding under this grass." };
        private static readonly string[] RainStartZh = { "下雨了。路滑，慢点。", "雨来了。把火看紧点。", "又下雨……衣服湿了可没得换。", "听，下雨了。林子倒是安静了。", "这雨说下就下。找个地方避避。", "下雨了。火别让它灭了。" };
        private static readonly string[] RainStartEn = { "Rain's here. Watch your footing.", "It's raining. Keep an eye on the fire.", "Rain again... nothing dry left to change into.", "Hear it? Rain. The woods go quiet.", "Rain out of nowhere. Find some cover.", "It's raining. Don't let the fire die." };
        private static readonly string[] RainStopZh = { "雨停了。", "雨小了。趁这会儿多走两步。", "停了。地上全是泥。", "雨过去了。别急着松劲。", "雨停了。衣服还湿着呢。", "停了。这林子一安静，反倒让人心里发毛。" };
        private static readonly string[] RainStopEn = { "Rain's let up.", "Stopped. Ground's all mud now.", "Rain's done. Don't get careless.", "It's passed. Keep moving while it's dry.", "Rain's stopped. Clothes are still soaked.", "Stopped. The woods going quiet again puts me on edge." };
        private static readonly string[] PlayerLowZh = { "你伤得不轻，先处理一下。", "血快流干了，别硬撑。", "你这脸色不对。先包扎。", "再这么下去你要倒下的。歇口气。", "你走路都打晃了。先止血。", "别逞强了，先顾命。" };
        private static readonly string[] PlayerLowEn = { "You're in a bad way. Patch yourself up.", "You're bleeding out. Don't push it.", "You look wrong. Bandage that first.", "Keep this up and you'll drop. Take a breath.", "You're swaying on your feet. Stop the bleeding first.", "Stop playing tough. Stay alive first." };
        private static readonly string[] MilestoneZh = { "又熬过一天。这林子记着账呢。", "日子一天天过去，咱们还活着。", "数着日子呢？能数到今天就说明还没输。", "又一天。别松劲。", "又熬过一天。多活一天是一天。", "日子还长着呢。别急着松劲。" };
        private static readonly string[] MilestoneEn = { "Another day survived. The woods keep count.", "Days keep passing and we're still breathing.", "Counting days? Making it this far means we're not losing yet.", "One more day. Don't ease up.", "Another day down. One more is one more.", "Long road ahead. Don't get comfortable." };
        private static readonly string[] ScavengeZh = { "行，我去翻翻。", "我去附近看看有什么能用的。", "成，我搜一圈。你别走远。", "翻就翻。有东西我给你留着。", "行，我看看这附近有没有能捡的。" };
        private static readonly string[] ScavengeEn = { "Alright. I'll have a look around.", "I'll search the area. Stay close.", "Fine. I'll see what's worth taking.", "I'll poke around. Shout if you need me.", "On it. Anything useful, I keep for you." };
        public static string FormatFound(Dictionary<string, int> found, bool zh) {
            if (found == null || found.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var kv in found) {
                if (kv.Value <= 0) continue;
                if (sb.Length > 0) sb.Append(zh ? "、" : ", ");
                string n = CompanionInventory.DisplayName(kv.Key);
                if (string.IsNullOrEmpty(n)) n = kv.Key;
                sb.Append(n);
                if (kv.Value > 1) sb.Append(" x").Append(kv.Value);
            }
            return sb.ToString();
        }
        public void OnScavengeDone(Dictionary<string, int> found, bool bagFull = false, bool unreachable = false) {
            bool zh = Zh();
            string items = FormatFound(found, zh);
            if (string.IsNullOrEmpty(items)) {
                if (bagFull) return;
                if (unreachable) {
                    Say(zh
                        ? Pick(new[] { "那边我过不去，东西还在原地。你过来看看怎么走。", "路被堵死了，我够不着。东西还在那儿。", "我过不去，那边的东西没拿到。你看看路。" }, "zh:scav_unreach")
                        : Pick(new[] { "I can't get over there — the stuff's still where it was. Come take a look.", "The way's blocked. I couldn't reach it — it's still there.", "Can't get through. Whatever's there, I couldn't take it." }, "en:scav_unreach"));
                    return;
                }
                Say(zh
                    ? Pick(new[] { "这附近翻遍了，啥也没有。", "翻了一圈，空的。连个能用的都没有。", "啥也没有。这地方早被人翻过了。" }, "zh:scav_none")
                    : Pick(new[] { "Looked all around. Nothing worth taking.", "Searched the place. Empty. Nothing usable.", "Nothing. Someone's been through here already." }, "en:scav_none"));
} else {
                string tail = bagFull ? (zh ? " 包里满了，剩下的拿不了。" : " Pack's full — the rest stays.") : "";
                Say((zh
                    ? Pick(new[] { "翻完了，就找到这些：", "翻了一圈，找到这些：", "有收获。就这些：" }, "zh:scav_found") + items + "。"
                    : Pick(new[] { "Searched the place. Found: ", "Had a look around. Got: ", "Not empty after all: " }, "en:scav_found") + items + ".") + tail);
            }
        }
        private static readonly string[] StuckZh = { "我卡住了，过不来！你看看我在哪儿。", "这边没路……我过不去，你看一眼我在哪。", "走不动了，被什么挡住了。你看看我这边。", "过不来！路被堵死了，你看看我在哪儿。" };
        private static readonly string[] StuckEn = { "I'm stuck — can't get to you! Look where I am.", "No path through here... I can't reach you. Look for me.", "Can't move — something's blocking the way. Look where I am.", "I can't get through! Look where I am." };
        private float _nextStuckLineAt;
        public void OnCompanionStuck() {
            float now = Time.time;
            if (now < _nextStuckLineAt) return;
            _nextStuckLineAt = now + 20f;
            bool zh = Zh();
            Say(zh ? Pick(StuckZh, "zh:stuck") : Pick(StuckEn, "en:stuck"));
        }
        private static readonly string[] LootZh = { "这玩意儿我捡了。", "地上这个我拿着了。", "我捡了，回头给你。", "别浪费，我背着。", "顺手的事。" };
        private static readonly string[] LootEn = { "Picked this up.", "I'll carry it.", "Grabbed it. Yours when you want it.", "Waste not. I've got it.", "No sense leaving it." };
        private static readonly string[] FollowZh = { "好，跟着你。", "走，我就在你后头。", "好，别走太快。", "跟着可以。别把我往死路上领。", "走你的，我断后。", "你停我也停，别突然掉头。" };
        private static readonly string[] FollowEn = { "Alright. Right behind you.", "Lead on. I'm with you.", "Don't outrun me.", "I'll follow. Just don't lead me into a grave.", "Go on. I've got your back.", "You stop, I stop. No sudden turns." };
        private static readonly string[] StayZh = { "我就在这儿等着。", "好，我待着不动。", "好，我留下。你快点回来。", "我待着。你最好记得回来。", "就这儿。别让我等到天黑。", "待着可以。听见怪声我可不等你。" };
        private static readonly string[] StayEn = { "I'll wait here.", "Alright, I'm staying put.", "I'll be right here. Hurry back.", "I'll stay. You'd better remember to come back.", "Right here. Don't keep me till dark.", "I'll wait. But if I hear something wrong, I'm not waiting." };
        private static readonly string[] GuardZh = { "我守着这儿。", "有东西过来我先喊你。", "交给我，你忙你的。", "我盯着。除非我倒下，它过不来。", "守着可以。别去太久，火快灭了。", "我守。听见我吹口哨就往回跑。" };
        private static readonly string[] GuardEn = { "I'll keep watch here.", "Fine. I'll shout if something moves.", "I've got this spot.", "I'm watching. It gets past me only over my body.", "I'll guard it. Don't be long — the fire's dying.", "I'll hold. You hear me whistle, you run back." };
        private static readonly string[] AttackZh = { "上！", "好，弄死它。", "我来！", "正合我意。别挡路。", "打！你左我右。", "我上。你补刀。" };
        private static readonly string[] AttackEn = { "On it!", "Let's put it down.", "With you!", "About time. Stay out of my way.", "Hit it! You left, me right.", "I'll go first. You finish it." };
        private static readonly string[] RetreatZh = { "先撤！", "走，别回头！", "撤，保命要紧。", "跑！别管东西，命要紧。", "撤。活着才有下一回。", "走！我挡一下，别停下。" };
        private static readonly string[] RetreatEn = { "Fall back!", "Move, don't look back!", "Pull out — live to fight another day.", "Run! Forget the loot, keep your life.", "Retreat. We live, we come back.", "Go! I'll cover you, don't stop." };
        private static readonly string[] UnknownZh = { "……没听懂，再说一遍？", "你说什么？说清楚点。", "嗯？风太大，没听清。" };
        private static readonly string[] UnknownEn = { "...Didn't catch that. Say it again?", "What? Speak plainly.", "Huh. Didn't quite hear you." };
        private static string Pick(string[] lines, string key) {
            if (lines == null || lines.Length == 0) return "";
            if (lines.Length == 1) return lines[0];
            int last;
            _lastPick.TryGetValue(key, out last);
            int i = Random.Range(0, lines.Length - 1);
            if (last >= 0 && i >= last) i++;
            _lastPick[key] = i;
            return lines[i];
        }
        // Only standalone orders can bypass the router. Keep questions and compound requests intact.
        internal static string MatchLocalOrder(string text, bool immediateOnly) {
            if (string.IsNullOrWhiteSpace(text)) return "none";
            string t = text.Trim().TrimEnd('!', '！', '.', '。').TrimEnd().ToLowerInvariant();
            switch (t) {
                case "撤": case "快撤": case "撤退": case "后撤": case "往后退":
                case "retreat": case "fall back": return "retreat";
                case "跟着我": case "跟我来": case "跟上": case "过来": case "回来":
                case "follow me": case "come here": case "come back": return "follow";
                case "待着": case "待命": case "别动": case "原地待命": case "停下":
                case "stay": case "stay here": case "hold position": case "stop": return "stay";
            }
            if (immediateOnly) return "none";
            switch (t) {
                case "守住": case "守着": case "守着这儿": case "守门": case "守夜":
                case "guard": case "guard here": case "watch the door": return "guard";
                case "打它": case "打他": case "上啊": case "砍它": case "杀它": case "攻击":
                case "attack": case "attack it": case "kill it": return "attack";
                case "搜物资": case "去搜物资": case "搜刮": case "搜一下":
                case "scavenge": case "search for supplies": case "look around": return "scavenge";
                default: return "none";
            }
        }
        private void SayUnknown(bool zh) {
            Say(Pick(zh ? UnknownZh : UnknownEn, zh ? "zh:unknown" : "en:unknown"));
        }
        private void LocalFallback(string evt, bool isCommand, string playerMsg) {
            string fastIntent = _fastIntent;
            _fastIntent = null;
            string cfgLang = ModConfig.ConfiguredLanguage();
            bool zh = cfgLang == "zh" ? true : cfgLang == "en" ? false : (isCommand && !string.IsNullOrEmpty(playerMsg)
                ? ContainsCjk(playerMsg)
                : Zh());
            if (isCommand && !string.IsNullOrEmpty(playerMsg)) {
                string intent = ModConfig.UseRegexCommands != null && ModConfig.UseRegexCommands.Value
                    ? KeywordIntent(playerMsg) : MatchLocalOrder(playerMsg, false);
                if (intent != "none") {
                    if (intent == fastIntent) {
                        Say(LocalLine(intent, zh));
                        return;
                    }
                    if (ApplyIntent(intent)) Say(LocalLine(intent, zh));
                    return;
                }
                SayUnknown(zh);
                return;
            }
            string line = LocalAmbientLine(evt, zh, _snap);
            if (!string.IsNullOrEmpty(line)) Say(line, false);
        }
        private static bool IsAmbientEvent(string evt) {
            return evt == "night_fall" || evt == "day_start" || evt == "idle" || evt == "companion_downed" || evt == "companion_revived"
                || evt == "place_changed" || evt == "rain_started" || evt == "rain_stopped" || evt == "player_low_health" || evt == "day_milestone";
        }
        private static string LocalIdleLine(bool zh, GameSnapshot snap) {
            string k = zh ? "zh:" : "en:";
            if (snap != null && snap.InGame) {
                if (snap.Night) return Pick(zh ? IdleNightZh : IdleNightEn, k + "idle_night");
                if (snap.Rain) return Pick(zh ? IdleRainZh : IdleRainEn, k + "idle_rain");
                switch (snap.Place ?? "") {
                    case "inside": return Pick(zh ? IdleInsideZh : IdleInsideEn, k + "idle_inside");
                    case "underground": return Pick(zh ? IdleUndergroundZh : IdleUndergroundEn, k + "idle_underground");
                    case "swamp": return Pick(zh ? IdleSwampZh : IdleSwampEn, k + "idle_swamp");
                    case "mutated_forest": return Pick(zh ? IdleOldWoodsZh : IdleOldWoodsEn, k + "idle_oldwoods");
                    case "meadow": return Pick(zh ? IdleMeadowZh : IdleMeadowEn, k + "idle_meadow");
                    case "forest":
                    case "dense_forest": return Pick(zh ? IdleForestZh : IdleForestEn, k + "idle_forest");
                }
            }
            return Pick(zh ? IdleZh : IdleEn, k + "idle");
        }
        private static string LocalAmbientLine(string evt, bool zh, GameSnapshot snap = null) {
            string k = zh ? "zh:" : "en:";
            switch (evt) {
                case "enemy_spotted": return Pick(zh ? EnemySpottedZh : EnemySpottedEn, k + "enemy_spotted");
                case "player_hurt": return Pick(zh ? PlayerHurtZh : PlayerHurtEn, k + "player_hurt");
                case "night_fall": return Pick(zh ? NightFallZh : NightFallEn, k + "night_fall");
                case "day_start": return Pick(zh ? DayStartZh : DayStartEn, k + "day_start");
                case "companion_low_health": return Pick(zh ? LowHealthZh : LowHealthEn, k + "companion_low_health");
                case "companion_downed": return Pick(zh
                    ? new[] { "我……撑不住了。别管我，先顾你自己。", "腿不听使唤了……拉我一把。", "别过来！……算了，过来吧，我动不了了。" }
                    : new[] { "I... can't get up. Don't worry about me — save yourself.", "Legs won't move... give me a hand.", "Stay back! ...Fine. Come here. I can't move." }, k + "companion_downed");
                case "companion_revived": return Pick(zh
                    ? new[] { "咳……还死不了。走。", "谢了。这条命先记着。", "缓过来了。别磨蹭，走。" }
                    : new[] { "Cough... not dead yet. Let's go.", "Thanks. I owe you one.", "I'm up. Don't dawdle — move." }, k + "companion_revived");
                case "idle": return LocalIdleLine(zh, snap);
                case "place_changed": {
                    string place = snap != null ? (snap.Place ?? "") : "";
                    switch (place) {
                        case "inside": return Pick(zh ? PlaceInsideZh : PlaceInsideEn, k + "place_inside");
                        case "underground": return Pick(zh ? PlaceUndergroundZh : PlaceUndergroundEn, k + "place_underground");
                        case "forest":
                        case "dense_forest": return Pick(zh ? PlaceForestZh : PlaceForestEn, k + "place_forest");
                        case "mutated_forest": return Pick(zh ? PlaceOldWoodsZh : PlaceOldWoodsEn, k + "place_oldwoods");
                        case "swamp": return Pick(zh ? PlaceSwampZh : PlaceSwampEn, k + "place_swamp");
                        case "meadow": return Pick(zh ? PlaceMeadowZh : PlaceMeadowEn, k + "place_meadow");
                        default: return Pick(zh ? PlaceChangedZh : PlaceChangedEn, k + "place_changed");
                    }
                }
                case "rain_started": return Pick(zh ? RainStartZh : RainStartEn, k + "rain_started");
                case "rain_stopped": return Pick(zh ? RainStopZh : RainStopEn, k + "rain_stopped");
                case "player_low_health": return Pick(zh ? PlayerLowZh : PlayerLowEn, k + "player_low_health");
                case "day_milestone": return Pick(zh ? MilestoneZh : MilestoneEn, k + "day_milestone");
                default: return "";
            }
        }
        private static string LocalLine(string intent, bool zh) {
            string k = (zh ? "zh:" : "en:") + intent;
            switch (intent) {
                case "follow": return Pick(zh ? FollowZh : FollowEn, k);
                case "stay": return Pick(zh ? StayZh : StayEn, k);
                case "guard": return Pick(zh ? GuardZh : GuardEn, k);
                case "attack": return Pick(zh ? AttackZh : AttackEn, k);
                case "retreat": return Pick(zh ? RetreatZh : RetreatEn, k);
                case "scavenge": return Pick(zh ? ScavengeZh : ScavengeEn, k);
            }
            string done = IntentCatalog.LocalDone(intent, zh);
            return string.IsNullOrEmpty(done) ? (zh ? "嗯。" : "Mm.") : done;
        }
        private const string ZhVerb = "跟.{0,4}打|动手(?:打|攻击|杀)?|撤退|后撤|后退|退后|往后退|跟着|跟|过来|来我这|到我这|攻击|进攻|打|杀|把守|防守|看守|守候|守门|守夜|守好|守|撤|退|停|待命|原地待命|原地|待着|留下|站住|动手|走|动|跑|逃";
        private static readonly Regex NegZh = new Regex( @"(?:(?<![特区分类个性告])别想|(?<![特区分类个性告])别|不要|不用|甭|不想|不许|不准)(?:再)?(?:" + ZhVerb + ")" +
            @"|不(?:再)?(?:" + ZhVerb + ")" +
            @"|没(?:有)?(?:" + ZhVerb + ")" +
            @"|要不要(?:跟|打|撤|守|停|退|杀)|打不过|打不赢|撤退个屁" +
            @"|(?:跟|打|撤|守|停|退|杀)不(?:跟|打|撤|守|停|退|杀)", RegexOptions.Compiled);
        private static readonly Regex NegEn = new Regex(
            @"\b(?:don't|dont|do\s+not|never|no|not|won't|wont|can't|cant|cannot|shouldn't|shouldnt|doesn't|doesnt|isn't|isnt|aren't|arent|without|avoid)\s+(?:need\s+to\s+)?(?:follow\w*|come(?:\s+back|\s+here)?|stay|wait|hold|guard\w*|attack\w*|kill|fight\w*|retreat|fall\s+back|stop\w*|run(?:\s+away)?|flee|defend|watch\s+the\s+door|stand\s+still|scaveng\w*|scroung\w*|search\w*|look\s+around|loot\w*)\b|\bstop\s+(?:retreat\w*|guard\w*|follow\w*|attack\w*|fighting|running|fleeing|searching|scavenging|scrounging|looking|looting)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ZhScavenge = new Regex(
            @"^(?:你|去|快|先|来|帮我|帮忙|赶紧|给我|顺便|再|也|现在|马上|出去|到那边|去那边|四处|到处|周围|附近|这附近|四周|那边|这边)*(?:搜|搜刮|搜一搜|搜搜|搜一下|搜索|翻翻|翻一下|翻找|翻|找找|找一下|找点|找些|找|看看)(?:一下|一搜|搜|刮|点|些|个|下|看|一圈|一遍)?(?:物资|东西|破烂|垃圾|补给|材料|吃的|用的|能用的|箱子|柜子|抽屉|尸体|容器|周围|附近|这附近|四周|那边|这边)?(?:(?:有没有|有什么).{0,8})?(?:吧|啊|呀|嘛|啦|了|呗|去|回来|看看|看|快点|快)*$",
            RegexOptions.Compiled);
        private static readonly Regex EnScavenge = new Regex(
            @"^(?:(?:go|please|can\s+you|could\s+you|would\s+you|now|just)\s+)*(?:search|scavenge|scrounge|look\s+around|look\s+for|hunt\s+for|find|gather|collect|check)\b(?:\s+(?:around|nearby|the\s+area|for|some|any|the|a|an|supplies|loot|stuff|things|food|meds|medicine|containers?|crates?|chests?|bodies|corpses?|anything|useful|we\s+can\s+use))*\s*[.!?]*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex NonCombatDa = new Regex(@"打(?:开|扰|算|听|火|包|工|水|折|哈|招|瞌|牌|赌|篮|游|猎|盹|雷|颤|哆|喷|呼|滚|转|结|洞|井|铁|鱼|柴|草|谷|手(?!枪))", RegexOptions.Compiled);
        private static readonly Regex EnRetreat = new Regex(@"\b(?:retreat\w*|fall\s+back|run\s+away|run\s+for\s+it|flee)\b|^\s*run[!.]*\s*$", RegexOptions.Compiled);
        private static readonly Regex EnGuard = new Regex(@"\b(?:guard\w*|defend|watch\s+the\s+door)\b", RegexOptions.Compiled);
        private static readonly Regex EnStay = new Regex(@"\b(?:stay|wait|hold|stop\w*|stand\s+still)\b", RegexOptions.Compiled);
        private static readonly Regex EnAttack = new Regex(@"\b(?:attack\w*|kill|fight\w*|strike)\b", RegexOptions.Compiled);
        private static readonly Regex EnFollow = new Regex(@"\b(?:follow\w*|come|coming)\b|\brun\s+to\s+(?:me|us)\b", RegexOptions.Compiled);
        private static readonly Regex ZhFollowBare = new Regex(
            @"^(?:你|快|快点|快点儿|赶紧|赶紧的|赶快|给我|先|就)?(?:过来|来|回来|到这儿来|到我这来|到我这儿来|来我这儿|来我这|到我这|来这儿|来这边|来我身边|到我身边来|上这儿来|过来这边|跟上来|跟上|跟上我|跟我来|随我来|走这边|这边走|往这边走|往这走)$", RegexOptions.Compiled);
        public static string KeywordIntent(string text) {
            if (string.IsNullOrWhiteSpace(text)) return "none";
            string t = text.ToLowerInvariant();
            t = t.Replace("不得不", "得");
            t = Regex.Replace(t, "(?:不要|不许|不准)动(?!手)|(?:别|不要|不许|不准)乱动|别动(?!手)", "待命");
            string trimmed = Regex.Replace(t, @"[\s，。！？、,.!?~～…]+", "");
            if (Regex.IsMatch(trimmed, "^(?:别|不要)(?:走|跑|逃|离开)(?:了|开|远|吧|啊|呀|嘛|啦|哦|哈|咯|喽|呐|哇|呗|掉)?$")) return "stay";
            t = Regex.Replace(t, "(?:别|不要)(?:走|跑|逃|离开)(?:了|开|远|吧|啊|呀|嘛|啦|哦|哈|咯|喽|呐|哇|呗|掉)?", " ");
            t = NegZh.Replace(t, " ");
            t = NegEn.Replace(t, " ");
            t = NonCombatDa.Replace(t, " ");
            string compact2 = Regex.Replace(t, @"[\s，。！？、,.!?~～…]+", "");
            if (ZhScavenge.IsMatch(compact2) || EnScavenge.IsMatch(t.Trim())) return "scavenge";
            if (t.Contains("撤") || t.Contains("退") || t.Contains("跑") || t.Contains("逃") || EnRetreat.IsMatch(t)) return "retreat";
            if (t.Contains("守住") || t.Contains("守卫") || t.Contains("守着") || t.Contains("防守") || t.Contains("看守") || t.Contains("守门") || t.Contains("守夜") || t.Contains("守好") || t.Contains("把守") || EnGuard.IsMatch(t)) return "guard";
            if (t.Contains("守") || t.Contains("待命") || t.Contains("原地") || t.Contains("待着") || t.Contains("留下") || t.Contains("站住") || t.Contains("停") || EnStay.IsMatch(t)) return "stay";
            if (Regex.IsMatch(t, "信号弹|信号棒|照明弹|照明棒|燃烧瓶|火瓶|莫洛托夫|火把|火吧|活把")) return "none";
            if (t.Contains("打") || t.Contains("攻击") || t.Contains("进攻") || t.Contains("杀") || t.Contains("干掉") || t.Contains("弄死") || t.Contains("宰") || t.Contains("消灭") || t.Contains("动手") || t.Contains("砍") || t.Contains("劈") || t.Contains("揍") || t.Contains("干它") || t.Contains("干死") || t.Contains("开枪") || t.Contains("射它") || t.Contains("上啊") || t.Contains("上吧") || EnAttack.IsMatch(t)) return "attack";
            string bare = Regex.Replace(compact2, "(?:吧|啊|呀|嘛|啦|呗|哦|哈|咯|喽|呐|哇|一下|快点|快)+$", "");
            if (t.Contains("跟") || t.Contains("回来") || t.Contains("过来") || t.Contains("来我这") || t.Contains("到我这") || t.Contains("来这儿") || t.Contains("来这边") || t.Contains("到这儿来") || t.Contains("快来") || t.Contains("跟上") || ZhFollowBare.IsMatch(bare) || EnFollow.IsMatch(t)) return "follow";
            return "none";
        }
        private void Remember(string line) {
            _memory.Add(line);
            while (_memory.Count > 8) _memory.RemoveAt(0);
        }
        private static int CurrentProfileId() { return Core.currentProfile != null ? Core.currentProfile.id : 0; }
        private int CurrentDay() {
            if (_snap != null && _snap.Day > 0) return _snap.Day;
            try { if (Controller.Instance != null) return Controller.Instance.day; } catch { }
            return 0;
        }
        private DayLog GetDayLog(int day) {
            if (day <= 0) day = CurrentDay();
            DayLog log;
            if (!_dayLogs.TryGetValue(day, out log)) {
                log = new DayLog { Day = day };
                _dayLogs[day] = log;
            }
            return log;
        }
        private void LoadLongMemory() { MemoryStore.Load(CurrentProfileId(), CurrentDay()); }
        private string BuildMemory(GameSnapshot snap, string eventType, string eventDetail, string playerMessage, string lang) {
            int day = snap != null && snap.Day > 0 ? snap.Day : CurrentDay();
            string context = (eventType ?? "") + " " + (eventDetail ?? "") + " " + (playerMessage ?? "");
            return MemoryStore.BuildPromptBlock(context, day, lang == "zh", MemoryStore.MaxPromptEntries);
        }
        private static string CleanEnemyName(string raw) {
            if (string.IsNullOrEmpty(raw)) return "";
            string n = raw.Replace("(Clone)", "").Replace("NPC/", "").Replace('_', ' ').Trim();
            return n.Length > 24 ? n.Substring(0, 24) : n;
        }
        internal static string Truncate(string s, int n) {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }
        internal static bool ContainsCjk(string s) {
            for (int i = 0; i < s.Length; i++) {
                char c = s[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) return true;
            }
            return false;
        }
        public void ResetLanguage() { _lastPlayerLang = null; }
        private bool Zh() { return ModConfig.ResolveLanguage() == "zh"; }
    }
}