using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
namespace DarkwoodAICompanion.Brain {
    public static class MemoryTypes {
        public const string Fact = "fact";
        public const string Preference = "preference";
        public const string Event = "event";
        public const string Promise = "promise";
        public const string Insight = "insight";
        public static string Normalize(string type) {
            switch ((type ?? "").Trim().ToLowerInvariant()) {
                case Preference: return Preference;
                case Event: return Event;
                case Promise: return Promise;
                case Insight: return Insight;
                default: return Fact;
            }
        }
        public static string Label(string type, bool zh) {
            switch (Normalize(type)) {
                case Preference: return zh ? "偏好" : "preference";
                case Event: return zh ? "事件" : "event";
                case Promise: return zh ? "约定" : "promise";
                case Insight: return zh ? "看法" : "insight";
                default: return zh ? "事实" : "fact";
            }
        }
    }
    public class MemoryEntry {
        [JsonProperty("type")] public string Type { get; set; } = MemoryTypes.Fact;
        [JsonProperty("text")] public string Text { get; set; } = "";
        [JsonProperty("day")] public int Day { get; set; }
        [JsonProperty("importance")] public float Importance { get; set; } = 0.5f;
        [JsonProperty("expiresDay", NullValueHandling = NullValueHandling.Ignore)] public int? ExpiresDay { get; set; }
        [JsonProperty("pinned")] public bool Pinned { get; set; }
        public bool IsExpired(int currentDay) { return !Pinned && ExpiresDay.HasValue && currentDay > 0 && ExpiresDay.Value <= currentDay; }
    }
    internal static class MemoryStore {
        public const string KeyPrefix = "dwai.mem2.";
        public const int MaxEntries = 80;
        public const int MaxPromptEntries = 8;
        public const int MaxCoreEntries = 4;
        public const int MaxRecentEntries = 3;
        public const int MaxRelevantEntries = 3;
        public const int RecentWindowDays = 3;
        public const int MaxPinLength = 100;
        public const int MaxRememberLength = 60;
        public const int MaxTextLength = 120;
        public static readonly List<MemoryEntry> Entries = new List<MemoryEntry>();
        public static int ProfileId { get; private set; } = -1;
        public static bool Loaded { get; private set; }
        private static readonly string[] PinPrefixes = {
            "帮我记住", "你要记住", "别忘了：", "别忘了:", "别忘记：", "别忘记:", "记住：", "记住:", "记住，", "记住,", "记住 ", "记住　",
            "别忘了", "别忘记", "remember that ", "remember:", "don't forget:", "don't forget ", "dont forget:", "dont forget "
        };
        private static readonly string[] PlayerSaidPrefixes = {
            "玩家说", "玩家說", "对方说", "對方說", "你说", "你說", "player said", "they said", "you said"
        };
        private static readonly string[] PreferenceWords = {
            "喜欢", "讨厌", "怕", "害怕", "不喜欢", "爱吃", "不爱吃", "习惯", "受不了", "迷上", "依赖", "信任", "不信", "疑心", "宝贝", "珍惜",
            "like", "love", "hate", "afraid", "scared", "prefer", "can't stand", "favorite", "favourite"
        };
        private static readonly string[] PromiseWords = {
            "答应", "保证", "说好", "承诺", "欠", "会还", "会带", "会来", "会护", "约好", "发誓", "promised", "swore", "swear", "owe", "deal", "agreed"
        };
        private static readonly string[] InsightWords = {
            "我看他", "我看她", "我觉得他", "我觉得她", "他其实", "她其实", "他好像", "她好像", "他这人", "她这人", "他嘴上", "她嘴上", "他心里", "她心里",
            "i think he", "i think she", "he seems", "she seems", "he's actually", "she's actually", "he acts", "she acts", "he pretends", "she pretends"
        };
        private static readonly string[] FirstWords = {
            "第一次", "头一回", "头一次", "从没见过", "从没见", "第一次见", "first time", "never seen before", "never saw"
        };
        private static readonly string[] EmotionalWords = {
            "救", "挡", "护", "拉", "背", "抱", "哭", "笑", "谢", "欠", "死", "活", "一起", "陪", "守", "舍", "冲", "护着", "挡在",
            "saved", "covered", "protected", "pulled", "thank", "thanks", "cried", "laughed", "died", "lived", "together", "stayed", "stood by", "got me"
        };
        private static readonly string[] CommandWords = {
            "命令", "下令", "吩咐", "command", "ordered", "order me"
        };
        private static readonly string[] ToldWords = {
            "让我", "叫我", "told me", "asked me", "told to", "asked to"
        };
        private static readonly string[] CommandVerbs = {
            "跟", "守", "打", "撤", "待", "停", "走", "来", "去", "follow", "stay", "guard", "attack", "retreat", "wait", "come", "go"
        };
        private static readonly string[] ColdMessageWords = {
            "滚", "闭嘴", "废物", "蠢", "别烦", "烦人", "没用的", "去死", "离我远点", "shut up", "idiot", "useless", "leave me alone", "get lost", "stupid"
        };
        private static readonly string[] ColdMemoryWords = {
            "冷", "骂", "凶", "吼", "侮辱", "insult", "yelled", "cold", "harsh", "snapped"
        };
        private static readonly string[] HurtWords = {
            "伤", "挨", "血", "疼", "hurt", "hit", "bleed", "wound", "pain"
        };
        private static readonly string[] DownWords = {
            "倒下", "倒地", "昏迷", "down", "collapsed", "unconscious"
        };
        private static readonly string[] ReviveWords = {
            "救", "拉", "背", "抱", "缓过来", "revive", "saved", "pulled", "back up"
        };
        private static readonly string[] QuestionWords = {
            "吗", "怎么", "为什么", "什么", "哪", "谁", "几", "what", "why", "how", "where", "who", "when"
        };
        private static readonly string[] StopCjk = { "他", "她", "我", "你", "的", "了", "是", "在", "有", "和", "就", "不", "也", "都", "还", "又", "很", "这", "那", "个", "一", "上", "下", "里", "说", "看", "天", "今", "日", "时", "点", "么", "吗", "呢", "吧", "啊" };
        public static string Key(int profileId) { return KeyPrefix + profileId; }
        public static void Load(int profileId, int currentDay) {
            ProfileId = profileId;
            string raw = ReadPrefs(Key(profileId));
            LoadFromJson(raw, currentDay);
            Loaded = true;
            Save();
        }
        public static int LoadFromJson(string json, int currentDay) {
            Entries.Clear();
            if (string.IsNullOrWhiteSpace(json)) return 0;
            try {
                var list = JsonConvert.DeserializeObject<List<MemoryEntry>>(json);
                if (list != null) {
                    for (int i = 0; i < list.Count; i++) {
                        var e = Sanitize(list[i]);
                        if (e != null) Entries.Add(e);
                    }
                }
} catch (Exception e) { if (Plugin.Log != null) Plugin.Log.LogWarning("[Memory] parse failed: " + e.Message); }
            Expire(currentDay);
            TrimToMax(MaxEntries);
            SortEntries();
            return Entries.Count;
        }
        public static string ToJson() {
            try { return JsonConvert.SerializeObject(Entries, Formatting.None); }
            catch { return "[]"; }
        }
        public static void Save() {
            if (ProfileId < 0) return;
            WritePrefs(ProfileId, ToJson());
        }
        public static void ResetForNewGame(int profileId) {
            ProfileId = profileId;
            Entries.Clear();
            Loaded = true;
            ResetPrefs(profileId);
        }
        private static string ReadPrefs(string key) {
            try { return PlayerPrefs.GetString(key, ""); } catch { return ""; }
        }
        private static void WritePrefs(int profileId, string json) {
            try {
                PlayerPrefs.SetString(Key(profileId), json);
                PlayerPrefs.Save();
} catch (Exception e) { if (Plugin.Log != null) Plugin.Log.LogWarning("[Memory] save failed: " + e.Message); }
        }
        private static void ResetPrefs(int profileId) {
            try {
                PlayerPrefs.SetString(Key(profileId), "[]");
                PlayerPrefs.Save();
} catch (Exception e) { if (Plugin.Log != null) Plugin.Log.LogWarning("[Memory] reset failed: " + e.Message); }
        }
        public static int Expire(int currentDay) {
            if (currentDay <= 0) return 0;
            int removed = 0;
            for (int i = Entries.Count - 1; i >= 0; i--) {
                if (Entries[i] != null && Entries[i].IsExpired(currentDay)) {
                    Entries.RemoveAt(i);
                    removed++;
                }
            }
            return removed;
        }
        public static MemoryEntry Add(string type, string rawText, int day, float importance, int? expiresDay, bool pinned) {
            var e = new MemoryEntry {
                Type = MemoryTypes.Normalize(type), Text = NormalizeText(rawText, MaxTextLength), Day = Math.Max(0, day), Importance = Clamp01(importance),
                ExpiresDay = pinned ? null : expiresDay, Pinned = pinned
            };
            var added = AddEntry(e, MaxEntries, false);
            if (added != null) Save();
            return added;
        }
        public static MemoryEntry Pin(string rawText, int day) {
            string text = NormalizeText(rawText, MaxPinLength);
            if (text.Length == 0) return null;
            var existing = FindDuplicate(text);
            if (existing != null) {
                existing.Pinned = true;
                existing.Importance = Math.Max(existing.Importance, 1f);
                existing.ExpiresDay = null;
                if (existing.Day <= 0) existing.Day = Math.Max(0, day);
                SortEntries();
                Save();
                return existing;
            }
            var e = new MemoryEntry {
                Type = ClassifyPin(text), Text = text, Day = Math.Max(0, day), Importance = 1f,
                ExpiresDay = null, Pinned = true
            };
            var added = AddEntry(e, MaxEntries, false);
            if (added == null) return null;
            SortEntries();
            Save();
            return added;
        }
        public static bool TryAddRemember(string rawText, int day, out MemoryEntry added) {
            added = null;
            string text = NormalizeText(rawText, MaxRememberLength);
            if (text.Length == 0) return false;
            if (!IsRememberWorthy(text)) return false;
            string type = ClassifyRemember(text);
            if (type == null) return false;
            int? expires = null;
            if (type == MemoryTypes.Event) {
                if (ContainsAny(text, ColdMemoryWords)) expires = day > 0 ? day + 7 : (int?)null;
                else if (ContainsAny(text, HurtWords)) expires = day > 0 ? day + 1 : (int?)null;
            }
            float importance = type == MemoryTypes.Promise ? 0.9f
                : type == MemoryTypes.Preference ? 0.7f
                : type == MemoryTypes.Insight ? 0.7f
                : 0.75f;
            added = AddEntry(new MemoryEntry {
                Type = type, Text = text, Day = Math.Max(0, day), Importance = importance,
                ExpiresDay = expires, Pinned = false
            }, MaxEntries, false);
            if (added != null) Save();
            return added != null;
        }
        public static bool DeleteAt(int index) {
            if (index < 0 || index >= Entries.Count) return false;
            Entries.RemoveAt(index);
            Save();
            return true;
        }
        public static bool Delete(MemoryEntry entry) {
            if (entry == null) return false;
            int index = Entries.IndexOf(entry);
            if (index < 0) return false;
            Entries.RemoveAt(index);
            Save();
            return true;
        }
        public static bool TryParsePin(string text, out string content) {
            content = "";
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim();
            for (int i = 0; i < PinPrefixes.Length; i++) {
                string p = PinPrefixes[i];
                if (t.Length <= p.Length) continue;
                if (!t.StartsWith(p, StringComparison.OrdinalIgnoreCase)) continue;
                string rest = t.Substring(p.Length).Trim().TrimStart('：', ':', '，', ',', ' ', '　');
                if (rest.Length == 0) continue;
                content = rest.Length > MaxPinLength ? rest.Substring(0, MaxPinLength).TrimEnd() + "…" : rest;
                return true;
            }
            return false;
        }
        public static bool IsColdMessage(string text) { return ContainsAny(text, ColdMessageWords); }
        public static bool IsQuestion(string text) {
            if (string.IsNullOrEmpty(text)) return false;
            if (text.IndexOf('?') >= 0 || text.IndexOf('？') >= 0) return true;
            return ContainsAny(text, QuestionWords);
        }
        public static List<MemoryEntry> Rank(string context, int currentDay, int maxEntries) {
            var result = new List<MemoryEntry>();
            if (Entries.Count == 0 || maxEntries <= 0) return result;
            var used = new HashSet<MemoryEntry>();
            var contextTokens = Tokenize(context);
            string ctx = (context ?? "").ToLowerInvariant();
            var core = new List<MemoryEntry>();
            for (int i = 0; i < Entries.Count; i++) {
                var e = Entries[i];
                if (e == null || e.IsExpired(currentDay) || used.Contains(e)) continue;
                if (e.Pinned || e.Type == MemoryTypes.Promise || e.Importance >= 0.85f) core.Add(e);
            }
            core.Sort(CompareCore);
            int coreCap = Math.Min(MaxCoreEntries, maxEntries);
            for (int i = 0; i < core.Count && i < coreCap; i++) {
                result.Add(core[i]);
                used.Add(core[i]);
            }
            var recent = new List<MemoryEntry>();
            for (int i = 0; i < Entries.Count; i++) {
                var e = Entries[i];
                if (e == null || e.IsExpired(currentDay) || used.Contains(e)) continue;
                if (IsRecent(e, currentDay)) recent.Add(e);
            }
            recent.Sort(CompareRecent);
            int recentCap = Math.Min(MaxRecentEntries, maxEntries - result.Count);
            for (int i = 0; i < recent.Count && i < recentCap; i++) {
                result.Add(recent[i]);
                used.Add(recent[i]);
            }
            var relevant = new List<ScoredEntry>();
            for (int i = 0; i < Entries.Count; i++) {
                var e = Entries[i];
                if (e == null || e.IsExpired(currentDay) || used.Contains(e)) continue;
                float score = RelevanceScore(e, contextTokens, ctx);
                if (score > 0f) relevant.Add(new ScoredEntry { Entry = e, Score = score });
            }
            relevant.Sort(CompareScored);
            int relevantCap = Math.Min(MaxRelevantEntries, maxEntries - result.Count);
            for (int i = 0; i < relevant.Count && i < relevantCap; i++) {
                result.Add(relevant[i].Entry);
                used.Add(relevant[i].Entry);
            }
            if (result.Count < maxEntries) {
                var rest = new List<MemoryEntry>();
                for (int i = 0; i < Entries.Count; i++) {
                    var e = Entries[i];
                    if (e == null || e.IsExpired(currentDay) || used.Contains(e)) continue;
                    rest.Add(e);
                }
                rest.Sort(CompareRest);
                for (int i = 0; i < rest.Count && result.Count < maxEntries; i++) {
                    result.Add(rest[i]);
                    used.Add(rest[i]);
                }
            }
            return result;
        }
        public static string BuildPromptBlock(string context, int currentDay, bool zh, int maxEntries = MaxPromptEntries) {
            var ranked = Rank(context, currentDay, maxEntries);
            if (ranked.Count == 0) return "";
            var core = new List<MemoryEntry>();
            var recent = new List<MemoryEntry>();
            var relevant = new List<MemoryEntry>();
            for (int i = 0; i < ranked.Count; i++) {
                var e = ranked[i];
                if (e.Pinned || e.Type == MemoryTypes.Promise || e.Importance >= 0.85f) core.Add(e);
                else if (IsRecent(e, currentDay)) recent.Add(e);
                else relevant.Add(e);
            }
            var sb = new StringBuilder();
            AppendGroup(sb, zh ? "记牢" : "Core", core, zh);
            AppendGroup(sb, zh ? "近几天" : "Recent", recent, zh);
            AppendGroup(sb, zh ? "相关" : "Relevant", relevant, zh);
            return sb.ToString();
        }
        public static int ConsolidateDay(DayLog log, int yesterdayDay, int todayDay, bool zh) {
            var entries = DayConsolidator.Build(log, yesterdayDay, todayDay, zh);
            int added = 0;
            for (int i = 0; i < entries.Count; i++) { if (AddEntry(entries[i], MaxEntries, false) != null) added++; }
            Save();
            return added;
        }
        private static void AppendGroup(StringBuilder sb, string label, List<MemoryEntry> list, bool zh) {
            if (list.Count == 0) return;
            if (sb.Length > 0) sb.Append(zh ? "；" : "; ");
            sb.Append(zh ? "【" + label + "】" : "[" + label + "] ");
            for (int i = 0; i < list.Count; i++) {
                if (i > 0) sb.Append(zh ? "；" : "; ");
                var e = list[i];
                sb.Append("[").Append(MemoryTypes.Label(e.Type, zh)).Append("] ");
                if (e.Day > 0) sb.Append(zh ? "第" + e.Day + "天：" : "Day " + e.Day + ": ");
                sb.Append(e.Text);
            }
        }
        private static bool IsRecent(MemoryEntry e, int currentDay) {
            if (currentDay <= 0) return true;
            return e.Day >= currentDay - (RecentWindowDays - 1);
        }
        private static float RelevanceScore(MemoryEntry e, HashSet<string> contextTokens, string ctxLower) {
            float score = 0f;
            if (contextTokens.Count > 0) {
                var tokens = Tokenize(e.Text);
                foreach (var token in tokens) {
                    if (!contextTokens.Contains(token)) continue;
                    if (token.StartsWith("b:")) score += 2f;
                    else if (token.StartsWith("w:")) score += 1.5f;
                    else score += 0.5f;
                }
            }
            score += AffinityBoost(e, ctxLower);
            if (score <= 0f) return 0f;
            score += e.Importance * 0.25f;
            if (e.Type == MemoryTypes.Promise || e.Type == MemoryTypes.Preference) score += 0.25f;
            return score;
        }
        private static float AffinityBoost(MemoryEntry e, string ctxLower) {
            float boost = 0f;
            if (ctxLower.Contains("hurt") || ctxLower.Contains("受伤") || ctxLower.Contains("挨")) { if (ContainsAny(e.Text, HurtWords)) boost += 2f; }
            if (ctxLower.Contains("downed") || ctxLower.Contains("revived") || ctxLower.Contains("倒下") || ctxLower.Contains("救")) { if (ContainsAny(e.Text, DownWords) || ContainsAny(e.Text, ReviveWords)) boost += 2f; }
            if (ctxLower.Contains("enemy_spotted") || ctxLower.Contains("有东西") || ctxLower.Contains("靠近")) { if (e.Type == MemoryTypes.Event && (ContainsAny(e.Text, HurtWords) || ContainsAny(e.Text, DownWords) || ContainsAny(e.Text, ReviveWords))) boost += 1.5f; }
            if (ctxLower.Contains("day_start") || ctxLower.Contains("天亮")) { if (e.Type == MemoryTypes.Insight || e.Type == MemoryTypes.Fact) boost += 1f; }
            if (ctxLower.Contains("player_message") || ctxLower.Contains("对方在跟你说话")) { if (e.Type == MemoryTypes.Preference || e.Type == MemoryTypes.Promise) boost += 1f; }
            return boost;
        }
        private static HashSet<string> Tokenize(string text) {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(text)) return set;
            text = text.ToLowerInvariant();
            var word = new StringBuilder();
            var cjk = new StringBuilder();
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (IsCjk(c)) {
                    FlushWord(word, set);
                    cjk.Append(c);
} else if (char.IsLetterOrDigit(c)) {
                    FlushCjk(cjk, set);
                    word.Append(c);
} else {
                    FlushWord(word, set);
                    FlushCjk(cjk, set);
                }
            }
            FlushWord(word, set);
            FlushCjk(cjk, set);
            return set;
        }
        private static void FlushWord(StringBuilder word, HashSet<string> set) {
            if (word.Length >= 2) set.Add("w:" + word.ToString());
            word.Length = 0;
        }
        private static void FlushCjk(StringBuilder cjk, HashSet<string> set) {
            if (cjk.Length == 0) return;
            string s = cjk.ToString();
            if (s.Length == 1) {
                if (!IsStopCjk(s[0])) set.Add("c:" + s);
} else {
                for (int i = 0; i + 1 < s.Length; i++) set.Add("b:" + s.Substring(i, 2));
                for (int i = 0; i < s.Length; i++) { if (!IsStopCjk(s[i])) set.Add("c:" + s[i]); }
            }
            cjk.Length = 0;
        }
        private static bool IsCjk(char c) { return (c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF); }
        private static bool IsStopCjk(char c) {
            for (int i = 0; i < StopCjk.Length; i++) if (StopCjk[i][0] == c) return true;
            return false;
        }
        private static int CompareCore(MemoryEntry a, MemoryEntry b) {
            int c = b.Pinned.CompareTo(a.Pinned);
            if (c != 0) return c;
            c = (b.Type == MemoryTypes.Promise ? 1 : 0).CompareTo(a.Type == MemoryTypes.Promise ? 1 : 0);
            if (c != 0) return c;
            c = b.Importance.CompareTo(a.Importance);
            if (c != 0) return c;
            return b.Day.CompareTo(a.Day);
        }
        private static int CompareRecent(MemoryEntry a, MemoryEntry b) {
            int c = b.Day.CompareTo(a.Day);
            if (c != 0) return c;
            return b.Importance.CompareTo(a.Importance);
        }
        private static int CompareRest(MemoryEntry a, MemoryEntry b) {
            int c = b.Importance.CompareTo(a.Importance);
            if (c != 0) return c;
            return b.Day.CompareTo(a.Day);
        }
        private static int CompareScored(ScoredEntry a, ScoredEntry b) {
            int c = b.Score.CompareTo(a.Score);
            if (c != 0) return c;
            return CompareRest(a.Entry, b.Entry);
        }
        private static void SortEntries() {
            Entries.Sort((a, b) => {
                if (a == null) return b == null ? 0 : 1;
                if (b == null) return -1;
                int c = b.Pinned.CompareTo(a.Pinned);
                if (c != 0) return c;
                c = b.Day.CompareTo(a.Day);
                if (c != 0) return c;
                return b.Importance.CompareTo(a.Importance);
            });
        }
        private static void TrimToMax(int maxEntries) {
            while (Entries.Count > maxEntries) {
                int remove = -1;
                for (int i = Entries.Count - 1; i >= 0; i--) {
                    if (!Entries[i].Pinned) { remove = i; break; }
                }
                if (remove < 0) remove = Entries.Count - 1;
                Entries.RemoveAt(remove);
            }
        }
        private static MemoryEntry AddEntry(MemoryEntry e, int maxEntries, bool save) {
            e = Sanitize(e);
            if (e == null) return null;
            if (FindDuplicate(e.Text) != null) return null;
            Entries.Add(e);
            SortEntries();
            TrimToMax(maxEntries);
            if (!Entries.Contains(e)) return null;
            if (save) Save();
            return e;
        }
        private static MemoryEntry FindDuplicate(string text) {
            string key = DedupeKey(text);
            if (key.Length == 0) return null;
            for (int i = 0; i < Entries.Count; i++) {
                string other = DedupeKey(Entries[i].Text);
                if (other.Length == 0) continue;
                if (other == key) return Entries[i];
                if (IsSubstringDuplicate(key, other)) return Entries[i];
            }
            return null;
        }
        private static bool IsSubstringDuplicate(string key, string other) {
            if (key.Length < 3 || other.Length < 3) return false;
            if (!(other.Contains(key) || key.Contains(other))) return false;
            if (CompanionBrain.ContainsCjk(key) || CompanionBrain.ContainsCjk(other)) return true;
            return key.Length >= 8 && other.Length >= 8;
        }
        private static MemoryEntry Sanitize(MemoryEntry e) {
            if (e == null) return null;
            string text = NormalizeText(e.Text, MaxTextLength);
            if (text.Length == 0) return null;
            e.Text = text;
            e.Type = MemoryTypes.Normalize(e.Type);
            e.Day = Math.Max(0, e.Day);
            e.Importance = Clamp01(e.Importance);
            if (e.Pinned) e.ExpiresDay = null;
            if (e.ExpiresDay.HasValue && e.ExpiresDay.Value <= 0) e.ExpiresDay = null;
            return e;
        }
        private static string NormalizeText(string text, int maxLen) {
            if (string.IsNullOrEmpty(text)) return "";
            text = text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            while (text.Contains("  ")) text = text.Replace("  ", " ");
            if (maxLen > 0 && text.Length > maxLen) text = text.Substring(0, maxLen).TrimEnd() + "…";
            return text;
        }
        private static string DedupeKey(string text) {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c)) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
        private static string ClassifyPin(string text) {
            if (ContainsAny(text, PreferenceWords)) return MemoryTypes.Preference;
            if (ContainsAny(text, PromiseWords)) return MemoryTypes.Promise;
            return MemoryTypes.Fact;
        }
        private static string ClassifyRemember(string text) {
            if (ContainsAny(text, PreferenceWords)) return MemoryTypes.Preference;
            if (ContainsAny(text, PromiseWords)) return MemoryTypes.Promise;
            if (ContainsAny(text, InsightWords)) return MemoryTypes.Insight;
            if (ContainsAny(text, FirstWords) || ContainsAny(text, EmotionalWords) || ContainsAny(text, HurtWords) || ContainsAny(text, ColdMemoryWords)) return MemoryTypes.Event;
            return null;
        }
        private static bool IsRememberWorthy(string text) {
            if (IsPlayerSaid(text)) return false;
            if (IsCommandLike(text)) return false;
            return ClassifyRemember(text) != null;
        }
        private static bool IsPlayerSaid(string text) {
            string t = (text ?? "").TrimStart();
            for (int i = 0; i < PlayerSaidPrefixes.Length; i++) { if (t.StartsWith(PlayerSaidPrefixes[i], StringComparison.OrdinalIgnoreCase)) return true; }
            return false;
        }
        private static bool IsCommandLike(string text) {
            if (ContainsAny(text, CommandWords)) return true;
            if (!ContainsAny(text, ToldWords)) return false;
            return ContainsAny(text, CommandVerbs);
        }
        private static bool ContainsAny(string text, string[] words) {
            if (string.IsNullOrEmpty(text) || words == null) return false;
            for (int i = 0; i < words.Length; i++) { if (text.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true; }
            return false;
        }
        private static float Clamp01(float v) {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
        private sealed class ScoredEntry {
            public MemoryEntry Entry;
            public float Score;
        }
    }
}