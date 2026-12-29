using System.Collections.Generic;
namespace DarkwoodAICompanion.Brain {
    public sealed class DayLog {
        public int Day;
        public int Kills;
        public int PlayerHurts;
        public int LowHealth;
        public int Downs;
        public int Revives;
        public int RevivedByPlayer;
        public int Deaths;
        public int PlayerMessages;
        public int PlayerQuestions;
        public int Cold;
        public int PinnedAdded;
        public readonly List<string> KillNames = new List<string>();
        public readonly List<string> Remembered = new List<string>();
    }
    internal static class DayConsolidator {
        private static readonly string[] ReviveWords = { "救", "拉", "背", "抱", "缓过来", "revive", "saved", "pulled", "back up" };
        public static List<MemoryEntry> Build(DayLog log, int yesterdayDay, int todayDay, bool zh) {
            var result = new List<MemoryEntry>();
            if (log == null) log = new DayLog { Day = yesterdayDay };
            int y = yesterdayDay > 0 ? yesterdayDay : log.Day;
            int t = todayDay > 0 ? todayDay : y + 1;
            var facts = new List<MemoryEntry>();
            if (log.Revives > 0) {
                string text = log.RevivedByPlayer > 0
                    ? (zh ? "他把我拉了起来。" : "They got me back on my feet.")
                    : (zh ? "天亮时我缓过来了。" : "I came round at dawn.");
                facts.Add(New(MemoryTypes.Event, text, y, 0.85f, t + 7));
            }
            if (log.Downs > 0) {
                string text = zh ? "我倒下了" + log.Downs + "次。" : "I went down " + log.Downs + " time(s).";
                facts.Add(New(MemoryTypes.Event, text, y, 0.8f, t + 7));
            }
            if (log.LowHealth > 0) {
                string text = zh ? "我伤得很重，退了。" : "I was badly hurt and pulled back.";
                facts.Add(New(MemoryTypes.Event, text, y, 0.6f, t + 1));
            }
            if (log.PlayerHurts > 0) {
                string text = zh ? "他挨了" + log.PlayerHurts + "下。" : "They took " + log.PlayerHurts + " hit(s).";
                facts.Add(New(MemoryTypes.Event, text, y, 0.5f, t + 1));
            }
            if (log.Kills > 0) {
                string names = "";
                if (log.KillNames != null && log.KillNames.Count > 0) {
                    int n = log.KillNames.Count > 3 ? 3 : log.KillNames.Count;
                    names = string.Join(zh ? "、" : ", ", log.KillNames.GetRange(0, n).ToArray());
                }
                string text = zh
                    ? "我们打死了" + log.Kills + "只东西" + (names.Length > 0 ? "（" + names + "）" : "") + "。"
                    : "We put down " + log.Kills + " thing(s)" + (names.Length > 0 ? " (" + names + ")" : "") + ".";
                facts.Add(New(MemoryTypes.Event, text, y, 0.55f, t + 3));
            }
            if (log.Cold > 0) {
                string text = zh ? "他今天说话很冷。" : "They spoke coldly today.";
                facts.Add(New(MemoryTypes.Event, text, y, 0.6f, t + 7));
            }
            if (log.PlayerMessages > 0) {
                string text = zh
                    ? "他跟我说了" + log.PlayerMessages + "回话" + (log.PlayerQuestions > 0 ? "，问了我" + log.PlayerQuestions + "个问题" : "") + "。"
                    : "They talked to me " + log.PlayerMessages + " time(s)" + (log.PlayerQuestions > 0 ? ", asking " + log.PlayerQuestions + " question(s)" : "") + ".";
                facts.Add(New(MemoryTypes.Event, text, y, 0.35f, t + 3));
            }
            facts.Add(New(MemoryTypes.Fact, zh ? "又熬过一夜。" : "Made it through another night.", y, 0.35f, t + 3));
            int factCap = facts.Count > 3 ? 3 : facts.Count;
            for (int i = 0; i < factCap; i++) result.Add(facts[i]);
            result.Add(New(MemoryTypes.Insight, BuildInsight(log, zh), y, 0.7f, null));
            return result;
        }
        private static string BuildInsight(DayLog log, bool zh) {
            bool saved = log.RevivedByPlayer > 0 || log.Revives > 0 || RememberedContains(log, ReviveWords);
            if (saved) return zh ? "他今天把我从地上拉起来，我看他靠得住。" : "They pulled me off the ground today; I think they've got my back.";
            if (log.Cold > 0) return zh ? "他今天说话带刺，我看他心里也憋着事。" : "They were sharp with me today; I think something's eating at them.";
            if (log.PlayerHurts > 0) return zh ? "他今天挨了打，我看他嘴硬，其实也怕。" : "They took a beating today; I think they act tough but they're scared.";
            if (log.Kills > 0) return zh ? "他今天跟着我打了一场，我看他还没怂。" : "They stood with me in a fight today; I think they're not craven.";
            if (log.PlayerMessages > 0) return zh ? "他今天跟我说了不少话，我看他还没被林子逼疯。" : "They talked to me a fair bit today; I think the woods haven't broken them yet.";
            return zh ? "他今天没出什么事，我看他还在撑着。" : "Nothing much happened to them today; I think they're still holding on.";
        }
        private static bool RememberedContains(DayLog log, string[] words) {
            if (log.Remembered == null) return false;
            for (int i = 0; i < log.Remembered.Count; i++) {
                string text = log.Remembered[i] ?? "";
                for (int j = 0; j < words.Length; j++) { if (text.IndexOf(words[j], System.StringComparison.OrdinalIgnoreCase) >= 0) return true; }
            }
            return false;
        }
        private static MemoryEntry New(string type, string text, int day, float importance, int? expiresDay) {
            return new MemoryEntry { Type = type, Text = text, Day = day, Importance = importance, ExpiresDay = expiresDay, Pinned = false };
        }
    }
}