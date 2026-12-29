using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkwoodAICompanion.Perception;
namespace DarkwoodAICompanion.Brain {
    internal struct DialogueTurn {
        public bool Player;
        public string Text;
    }
    internal static class DialogueHistory {
        public const int MaxTurns = 10;
        public const int MaxTurnChars = 80;
        public static void Add(List<DialogueTurn> turns, bool player, string text) {
            if (turns == null || string.IsNullOrWhiteSpace(text)) return;
            text = text.Trim();
            if (text.Length > MaxTurnChars) text = text.Substring(0, MaxTurnChars);
            turns.Add(new DialogueTurn { Player = player, Text = text });
            while (turns.Count > MaxTurns) turns.RemoveAt(0);
        }
        public static int EndIndex(IList<DialogueTurn> turns, string currentPlayerMsg) {
            int end = turns.Count;
            if (end > 0 && !string.IsNullOrEmpty(currentPlayerMsg)) {
                string trimmed = currentPlayerMsg.Trim();
                if (trimmed.Length > MaxTurnChars) trimmed = trimmed.Substring(0, MaxTurnChars);
                var last = turns[end - 1];
                if (last.Player && (last.Text == trimmed || (trimmed.Length > last.Text.Length && trimmed.EndsWith(" / " + last.Text)))) end--;
            }
            return end;
        }
        public static string Render(IList<DialogueTurn> turns, bool zh, int max, string currentPlayerMsg, bool routerStyle = false) {
            if (turns == null || turns.Count == 0) return "";
            int end = EndIndex(turns, currentPlayerMsg);
            if (end <= 0) return "";
            int start = end - max;
            if (start < 0) start = 0;
            var sb = new StringBuilder();
            for (int i = start; i < end; i++) {
                var t = turns[i];
                if (string.IsNullOrEmpty(t.Text)) continue;
                if (sb.Length > 0) sb.Append('\n');
                if (routerStyle) sb.Append(t.Player ? "player: " : "you: ");
                else sb.Append(t.Player ? (zh ? "对方：" : "Them: ") : (zh ? "你：" : "You: "));
                sb.Append(t.Text);
            }
            return sb.ToString();
        }
    }
    internal sealed class PromptContext {
        public GameSnapshot Snap;
        public bool Zh;
        public string Emotion = "calm";
        public float Trust = 0.5f;
        public string Memory;
        public string History;
        public string ActiveLight;
        public string LastActionResult;
        public bool IncludeKnowledge = true;
        public bool IntentHint;
        public bool IncludeFocus = true;
        public void AppendTo(StringBuilder sb) {
            var s = Snap ?? new GameSnapshot();
            var L = PromptCatalog.Labels(Zh);
            string hhmm = string.IsNullOrEmpty(s.ClockTime) ? s.TimeMinutes.ToString("00", CultureInfo.InvariantCulture) + ":00" : s.ClockTime;
            sb.Append(L.Now);
            if (s.InGame) {
                sb.Append(PromptCatalog.NowLine(Zh, s, hhmm));
                sb.Append(L.Place).Append(PromptCatalog.PlaceLine(s, Zh)).Append('\n');
                sb.Append(L.Doing).Append(PromptCatalog.DoingLine(s, Zh));
                if (s.CompanionDistance > 0f) sb.Append(L.DoingDistancePrefix).Append(s.CompanionDistance.ToString("0", CultureInfo.InvariantCulture)).Append(L.DoingDistanceSuffix);
                sb.Append('\n');
                sb.Append(L.YourCondition).Append(PromptCatalog.HealthLine(s.CompanionHealth, s.CompanionMaxHealth, true, Zh)).Append(L.Period).Append('\n');
                string status = Zh ? s.CompanionStatusZh : s.CompanionStatusEn;
                if (!string.IsNullOrEmpty(status)) sb.Append(L.YourStatus).Append(status).Append('\n');
                sb.Append(L.TheirCondition).Append(PromptCatalog.HealthLine(s.PlayerHealth, s.PlayerMaxHealth, false, Zh)).Append(PromptCatalog.PlayerStateLine(s, Zh)).Append(L.Period).Append('\n');
                string hold = Zh ? s.PlayerItemZh : s.PlayerItemEn;
                if (!string.IsNullOrEmpty(hold)) sb.Append(L.TheyHold).Append(hold).Append(L.Period).Append('\n');
                string carry = Zh ? s.PlayerBagZh : s.PlayerBagEn;
                if (!string.IsNullOrEmpty(carry)) {
                    if (carry.Length > 120) carry = carry.Substring(0, 120) + "…";
                    sb.Append(L.TheyCarry).Append(carry).Append(L.TheyCarryTail).Append('\n');
                }
                string weapon = Zh ? s.CompanionWeaponZh : s.CompanionWeaponEn;
                if (!string.IsNullOrEmpty(weapon)) sb.Append(L.YourWeapon).Append(weapon).Append(L.YourWeaponTail).Append('\n');
                string bag = Zh ? s.BagZh : s.BagEn;
                if (!string.IsNullOrEmpty(bag)) sb.Append(L.YouCarry).Append(bag).Append(L.YouCarryTail).Append('\n');
                string focus = Zh ? s.FocusZh : s.FocusEn;
                if (IncludeFocus && !string.IsNullOrEmpty(focus)) sb.Append(L.TheyLookAt).Append(focus).Append(L.Period).Append('\n');
                string locks = Zh ? s.LocksZh : s.LocksEn;
                if (IncludeFocus && !string.IsNullOrEmpty(locks)) sb.Append(L.Nearby).Append(locks).Append(L.Period).Append('\n');
                string nearby = Zh ? s.NearbyZh : s.NearbyEn;
                if (!string.IsNullOrEmpty(nearby)) sb.Append(L.Searchable).Append(nearby).Append(L.Period).Append('\n');
                if (s.Enemies.Count > 0) {
                    sb.Append(L.Enemies);
                    for (int i = 0; i < s.Enemies.Count && i < 3; i++) {
                        if (i > 0) sb.Append(L.EnemySep);
                        sb.Append(PromptCatalog.DescribeEnemy(s.Enemies[i].Name, Zh)).Append(L.EnemyDistPrefix).Append(s.Enemies[i].Distance.ToString("0", CultureInfo.InvariantCulture)).Append(L.EnemyDistSuffix);
                    }
                    sb.Append(L.EnemiesTail);
                } else {
                    sb.Append(L.EnemiesNone);
                }
            } else {
                sb.Append(L.NotWithYou);
            }
            sb.Append(L.YourState).Append(Emotion).Append(L.TrustMid).Append(Trust.ToString("0.00", CultureInfo.InvariantCulture)).Append(L.TrustTail);
            sb.Append(PromptCatalog.TrustStagePromptLine(Trust, Zh)).Append('\n');
            if (!string.IsNullOrEmpty(Memory)) sb.Append(L.Remember).Append(Memory).Append('\n');
            if (IncludeKnowledge) {
                string know = Zh ? s.KnowledgeZh : s.KnowledgeEn;
                sb.Append(L.Knowledge).Append(string.IsNullOrEmpty(know) ? L.KnowledgeEmpty : know).Append('\n');
            }
            if (!string.IsNullOrEmpty(History)) sb.Append(L.RecentTalk).Append(History).Append('\n');
            if (!string.IsNullOrEmpty(ActiveLight)) sb.Append(L.Light).Append(ActiveLight).Append(IntentHint ? L.LightTailHint : L.LightTail);
            if (!string.IsNullOrEmpty(LastActionResult)) sb.Append(L.LastAction).Append(LastActionResult).Append(L.Period).Append('\n');
        }
    }
}
