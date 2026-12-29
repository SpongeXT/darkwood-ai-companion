using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DarkwoodAICompanion.Perception;
namespace DarkwoodAICompanion.Brain {
    internal static class PromptBuilder {
        private static string CompanionName() {
            string name = (ModConfig.CompanionName.Value ?? "").Trim();
            return name.Length == 0 ? "Steve" : name;
        }
        public static string BuildSystemPrompt(string lang, bool forceLanguage = false) {
            string name = CompanionName();
            if (lang == "zh") {
                return PromptCatalog.PersonaZh(name) + PromptCatalog.SysZhKnowledge + PromptCatalog.SysZhTalk + PromptCatalog.SysZhRulesHeader
                    + PromptCatalog.SysZhRule1 + PromptCatalog.SysZhRule2 + PromptCatalog.SysZhRule3 + PromptCatalog.SysZhRule4 + PromptCatalog.SysZhRule5
                    + PromptCatalog.SysZhRule6 + PromptCatalog.SysZhRule7 + PromptCatalog.SysZhRule8(name) + PromptCatalog.SysZhRule9
                    + "语言：" + (forceLanguage ? PromptCatalog.SysZhLangForce : PromptCatalog.SysZhLangAuto) + "\n"
                    + PromptCatalog.SysZhExamplesHeader + PromptCatalog.SysZhExamples;
            }
            return PromptCatalog.PersonaEn(name) + PromptCatalog.SysEnKnowledge + PromptCatalog.SysEnTalk + PromptCatalog.SysEnRulesHeader
                + PromptCatalog.SysEnRule1 + PromptCatalog.SysEnRule2 + PromptCatalog.SysEnRule3 + PromptCatalog.SysEnRule4 + PromptCatalog.SysEnRule5
                + PromptCatalog.SysEnRule6 + PromptCatalog.SysEnRule7 + PromptCatalog.SysEnRule8(name) + PromptCatalog.SysEnRule9
                + "Language: " + (forceLanguage ? PromptCatalog.SysEnLangForce : PromptCatalog.SysEnLangAuto) + "\n"
                + PromptCatalog.SysEnExamplesHeader + PromptCatalog.SysEnExamples;
        }
        private static readonly Regex GuidanceZh = new Regex("指引|提示|建议|接下来|下一步|该干嘛|该干什么|该做什么|该咋办|该去哪|往哪走|往哪去|(?<![你他她])去哪(?:里|儿)?|怎么推进|卡住了|怎么办|做什么好|干点啥|干点什么|现在干嘛|现在做什么", RegexOptions.Compiled);
        private static readonly Regex GuidanceEn = new Regex(@"\b(what (?:should|do) (?:i|we) do(?: next)?|what next|what now|hint|guide me|give me a hint|where (?:should|do) (?:i|we) go|i'?m stuck|stuck)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        public static bool IsGuidanceAsk(string msg) {
            if (string.IsNullOrEmpty(msg)) return false;
            return GuidanceZh.IsMatch(msg) || GuidanceEn.IsMatch(msg);
        }
        public static string BuildUserPrompt(GameSnapshot s, string eventType, string eventDetail, string playerMessage, string emotion, float trust, string memory, string lang, string history = null, string commandHint = null, string activeLight = null, string lastActionResult = null) {
            bool zh = lang == "zh";
            if (s == null) s = new GameSnapshot();
            var sb = new StringBuilder();
            new PromptContext {
                Snap = s, Zh = zh, Emotion = emotion, Trust = trust, Memory = memory, History = history,
                ActiveLight = activeLight, LastActionResult = lastActionResult, IncludeKnowledge = true, IntentHint = true, IncludeFocus = true
            }.AppendTo(sb);
            if (zh) {
                sb.Append(PromptCatalog.ZhWhatHappened).Append(PromptCatalog.EventLine(s, eventType, eventDetail, true)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage)) sb.Append(PromptCatalog.ZhTheySay).Append(CompanionBrain.Truncate(playerMessage, 200)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage) && IsGuidanceAsk(playerMessage)) sb.Append(PromptCatalog.GuidanceLine(s, true));
                if (!string.IsNullOrEmpty(commandHint)) sb.Append(PromptCatalog.ZhOrdering).Append(CommandHintLine(commandHint, true)).Append('\n');
                sb.Append(PromptCatalog.ZhJsonOnly);
            } else {
                sb.Append(PromptCatalog.EnWhatHappened).Append(PromptCatalog.EventLine(s, eventType, eventDetail, false)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage)) sb.Append(PromptCatalog.EnTheySay).Append(CompanionBrain.Truncate(playerMessage, 200)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage) && IsGuidanceAsk(playerMessage)) sb.Append(PromptCatalog.GuidanceLine(s, false));
                if (!string.IsNullOrEmpty(commandHint)) sb.Append(PromptCatalog.EnOrdering).Append(CommandHintLine(commandHint, false)).Append('\n');
                sb.Append(PromptCatalog.EnJsonOnly);
            }
            return sb.ToString();
        }
        public static string BuildSpeakSystemPrompt(string lang) {
            string name = CompanionName();
            if (lang == "zh") {
                return PromptCatalog.PersonaZh(name) + PromptCatalog.SpeakZhDiscipline + PromptCatalog.SpeakZhStatus + PromptCatalog.SpeakZhFact
                    + PromptCatalog.SpeakZhFollowUp + PromptCatalog.SpeakZhRemember + PromptCatalog.SpeakZhBusy + PromptCatalog.SpeakZhBag
                    + PromptCatalog.SpeakZhTheirBag + PromptCatalog.SpeakZhAnswer(name) + PromptCatalog.SpeakZhWho + PromptCatalog.SpeakZhFacts
                    + PromptCatalog.SpeakZhLeg + PromptCatalog.SpeakZhTalk + PromptCatalog.SpeakZhExamplesHeader + PromptCatalog.SpeakZhExamples(name);
            }
            return PromptCatalog.PersonaEn(name) + PromptCatalog.SpeakEnDiscipline + PromptCatalog.SpeakEnStatus + PromptCatalog.SpeakEnFact
                + PromptCatalog.SpeakEnFollowUp + PromptCatalog.SpeakEnRemember + PromptCatalog.SpeakEnBusy + PromptCatalog.SpeakEnBag
                + PromptCatalog.SpeakEnAnswer(name) + PromptCatalog.SpeakEnWho + PromptCatalog.SpeakEnFacts + PromptCatalog.SpeakEnLeg
                + PromptCatalog.SpeakEnTalk + PromptCatalog.SpeakEnExamplesHeader + PromptCatalog.SpeakEnExamples(name);
        }
        public static string BuildAmbientSystemPrompt(string lang) {
            string name = CompanionName();
            if (lang == "zh") {
                return PromptCatalog.PersonaZh(name) + PromptCatalog.AmbientZhDiscipline + PromptCatalog.AmbientZhStatus + PromptCatalog.AmbientZhCarry
                    + PromptCatalog.AmbientZhRightNow + PromptCatalog.AmbientZhTalk;
            }
            return PromptCatalog.PersonaEn(name) + PromptCatalog.AmbientEnDiscipline + PromptCatalog.AmbientEnStatus + PromptCatalog.AmbientEnCarry
                + PromptCatalog.AmbientEnRightNow + PromptCatalog.AmbientEnTalk;
        }
        public static string BuildSpeakUserPrompt(GameSnapshot s, string playerMessage, string fact, string activeLight, string lang, string history = "", float trust = 0.5f, string memory = null, string emotion = null, string lastActionResult = null) {
            bool zh = lang == "zh";
            if (s == null) s = new GameSnapshot();
            var sb = new StringBuilder();
            new PromptContext {
                Snap = s, Zh = zh, Emotion = string.IsNullOrEmpty(emotion) ? "calm" : emotion, Trust = trust, Memory = memory, History = history,
                ActiveLight = activeLight, LastActionResult = lastActionResult, IncludeKnowledge = true, IntentHint = false, IncludeFocus = true
            }.AppendTo(sb);
            if (zh) {
                if (!string.IsNullOrEmpty(history)) sb.Append("（以上【最近对话】只是背景，别回答里面的旧问题；要回答的是下面【对方说】的最新一句）\n");
                if (!string.IsNullOrEmpty(playerMessage)) sb.Append(PromptCatalog.ZhTheySay).Append(CompanionBrain.Truncate(playerMessage, 200)).Append(FollowUpHint(playerMessage, history, true)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage) && IsGuidanceAsk(playerMessage)) sb.Append(PromptCatalog.GuidanceLine(s, true));
                sb.Append(PromptCatalog.ZhFact).Append(string.IsNullOrEmpty(fact) ? PromptCatalog.ZhFactNone : fact).Append('\n');
                sb.Append(PromptCatalog.ZhSpeakOnly);
            } else {
                if (!string.IsNullOrEmpty(history)) sb.Append("([Recent talk] above is background only — don't answer the old questions in it; answer the latest [They say] line below.)\n");
                if (!string.IsNullOrEmpty(playerMessage)) sb.Append(PromptCatalog.EnTheySay).Append(CompanionBrain.Truncate(playerMessage, 200)).Append(FollowUpHint(playerMessage, history, false)).Append('\n');
                if (!string.IsNullOrEmpty(playerMessage) && IsGuidanceAsk(playerMessage)) sb.Append(PromptCatalog.GuidanceLine(s, false));
                sb.Append(PromptCatalog.EnFact).Append(string.IsNullOrEmpty(fact) ? PromptCatalog.EnFactNone : fact).Append('\n');
                sb.Append(PromptCatalog.EnSpeakOnly);
            }
            return sb.ToString();
        }
        private static string FollowUpHint(string playerMessage, string history, bool zh) {
            string m = (playerMessage ?? "").Trim();
            if (m.Length == 0 || m.Length > 10 || string.IsNullOrEmpty(history)) return "";
            bool follow;
            if (zh) {
                bool cue = m.StartsWith("那") || m.StartsWith("还有") || m.StartsWith("再") || m.StartsWith("然后") || m.StartsWith("接着") || m.StartsWith("还") || m.EndsWith("呢") || m.EndsWith("呢？") || m.EndsWith("呢?");
                bool newQuestion = Regex.IsMatch(m, "几点|哪|什么|谁|为什么|怎么|多少|几个|干嘛|干啥");
                follow = cue && !newQuestion;
            } else {
                string ml = m.ToLowerInvariant();
                bool cue = ml.StartsWith("and ") || ml.StartsWith("what else") || ml.StartsWith("now ") || ml.StartsWith("then ") || ml.StartsWith("again") || (ml.EndsWith("?") && ml.Split(' ').Length <= 3);
                bool newQuestion = Regex.IsMatch(ml, @"\b(what time|where|who|why|how many|how much)\b");
                follow = cue && !newQuestion;
            }
            if (!follow) return "";
            string prefix = zh ? "对方：" : "Them: ";
            string prev = null;
            foreach (var raw in history.Split('\n')) {
                string line = raw.Trim();
                if (line.StartsWith(prefix)) prev = line.Substring(prefix.Length).Trim();
            }
            if (string.IsNullOrEmpty(prev)) return "";
            prev = CompanionBrain.Truncate(prev, 40);
            string block = zh ? "当前状态" : "the current state";
            if (zh) {
                if (Regex.IsMatch(prev, "敌人|东西|怪|有人|危险|安全|动静|情况")) block = "【附近的敌人】";
                else if (Regex.IsMatch(prev, "包|带|拿|有啥|有什么")) block = "【你包里】";
                else if (Regex.IsMatch(prev, "在干嘛|在做什么|干啥|做什么|忙")) block = "【你在做什么】";
            } else {
                if (Regex.IsMatch(prev, "enem|thing|something|danger|safe|around", RegexOptions.IgnoreCase)) block = "[Enemies nearby]";
                else if (Regex.IsMatch(prev, "bag|carry|carrying|have|holding", RegexOptions.IgnoreCase)) block = "[You carry]";
                else if (Regex.IsMatch(prev, "doing|busy", RegexOptions.IgnoreCase)) block = "[What you're doing]";
            }
            return zh ? "（接着上一句“" + prev + "”问的，照" + block + "答）" : " (follow-up to their last line \"" + prev + "\" — answer from " + block + ")";
        }
        public static string BuildAmbientUserPrompt(GameSnapshot s, string eventType, string eventDetail, string emotion, float trust, string memory, string lang, string history = null, string activeLight = null) {
            bool zh = lang == "zh";
            if (s == null) s = new GameSnapshot();
            var sb = new StringBuilder();
            new PromptContext {
                Snap = s, Zh = zh, Emotion = string.IsNullOrEmpty(emotion) ? "calm" : emotion, Trust = trust, Memory = memory, History = history,
                ActiveLight = activeLight, LastActionResult = null, IncludeKnowledge = false, IntentHint = false, IncludeFocus = false
            }.AppendTo(sb);
            if (zh) {
                sb.Append(PromptCatalog.ZhWhatHappened).Append(PromptCatalog.EventLine(s, eventType, eventDetail, true)).Append('\n');
                sb.Append(PromptCatalog.ZhAmbientSay);
            } else {
                sb.Append(PromptCatalog.EnWhatHappened).Append(PromptCatalog.EventLine(s, eventType, eventDetail, false)).Append('\n');
                sb.Append(PromptCatalog.EnAmbientSay);
            }
            return sb.ToString();
        }
        public static string BuildRouterSystemPrompt() {
            return PromptCatalog.PlanHeader + PromptCatalog.PlanGate + PromptCatalog.PlanContext + PromptCatalog.PlanIntentsHeader
                + IntentCatalog.RouterIntentLines() + PromptCatalog.PlanExamplesHeader + PromptCatalog.PlanExamples;
        }
        public static string BuildRouterUserPrompt(string activeLight, string lastLight, string bag, int enemyCount, string playerMessage, string playerHp = "", string history = "") {
            return BuildPlanUserPromptCore(activeLight, lastLight, bag, enemyCount, -1f, playerMessage, playerHp, history, null, null, null, null, null, null, -1f);
        }
        public static string BuildPlanUserPrompt(GameSnapshot snap, string activeLight, string lastLight, string playerMessage, string history, float trust, string status, bool zh = true) {
            string bag = snap != null ? (zh ? (snap.BagZh ?? "") : (snap.BagEn ?? "")) : "";
            int enemies = snap != null && snap.Enemies != null ? snap.Enemies.Count : 0;
            float nearest = -1f;
            if (enemies > 0 && snap != null) {
                nearest = snap.NearestEnemyDistance;
                if (nearest <= 0f || nearest > 9000f) nearest = snap.Enemies[0].Distance;
            }
            string playerHp = (snap != null && snap.PlayerMaxHealth > 0f)
                ? (UnityEngine.Mathf.RoundToInt(snap.PlayerHealth) + "/" + UnityEngine.Mathf.RoundToInt(snap.PlayerMaxHealth))
                : "";
            string place = snap != null ? (snap.Place ?? "") : "";
            string doing = snap != null ? (snap.Doing ?? "") : "";
            string focus = snap != null ? (zh ? (snap.FocusZh ?? "") : (snap.FocusEn ?? "")) : "";
            string locks = snap != null ? (zh ? (snap.LocksZh ?? "") : (snap.LocksEn ?? "")) : "";
            string nearby = snap != null ? (zh ? (snap.NearbyZh ?? "") : (snap.NearbyEn ?? "")) : "";
            return BuildPlanUserPromptCore(activeLight, lastLight, bag, enemies, nearest, playerMessage, playerHp, history, place, doing, status, focus, locks, nearby, trust);
        }
        private static string BuildPlanUserPromptCore(string activeLight, string lastLight, string bag, int enemyCount, float nearestEnemy, string playerMessage, string playerHp, string history, string place, string doing, string status, string focus, string locks, string nearby, float trust) {
            var sb = new StringBuilder();
            sb.Append("light_in_hand=").Append(string.IsNullOrEmpty(activeLight) ? "无" : activeLight);
            if (!string.IsNullOrEmpty(lastLight)) sb.Append(" last_light=").Append(lastLight);
            sb.Append(" bag=").Append(string.IsNullOrEmpty(bag) ? "empty" : bag);
            sb.Append(" enemies=").Append(enemyCount > 0 ? enemyCount.ToString(CultureInfo.InvariantCulture) : "0");
            if (enemyCount > 0 && nearestEnemy > 0f && nearestEnemy < 9000f) sb.Append(" nearest=").Append(nearestEnemy.ToString("0", CultureInfo.InvariantCulture)).Append("m");
            if (!string.IsNullOrEmpty(playerHp)) sb.Append(" player_hp=").Append(playerHp);
            if (trust >= 0f) sb.Append(" trust=").Append(trust.ToString("0.00", CultureInfo.InvariantCulture));
            bool hasWorld = !string.IsNullOrEmpty(place) || !string.IsNullOrEmpty(doing) || !string.IsNullOrEmpty(status) || !string.IsNullOrEmpty(focus) || !string.IsNullOrEmpty(locks) || !string.IsNullOrEmpty(nearby);
            if (hasWorld) {
                sb.Append('\n');
                bool first = true;
                AppendField(sb, ref first, "place", place);
                AppendField(sb, ref first, "doing", doing);
                AppendField(sb, ref first, "status", status);
                AppendField(sb, ref first, "focus", focus);
                AppendField(sb, ref first, "locks", locks);
                AppendField(sb, ref first, "nearby", nearby);
            }
            if (!string.IsNullOrEmpty(history)) sb.Append("\nrecent:\n").Append(history);
            sb.Append("\nplayer=\"").Append(CompanionBrain.Truncate(playerMessage ?? "", 200)).Append("\"");
            return sb.ToString();
        }
        private static void AppendField(StringBuilder sb, ref bool first, string key, string value) {
            if (string.IsNullOrEmpty(value)) return;
            if (!first) sb.Append(' ');
            first = false;
            sb.Append(key).Append('=').Append(value);
        }
        private static string CommandHintLine(string intent, bool zh) { return IntentCatalog.Hint(intent, zh); }
        public static string DescribeEnemy(string raw, bool zh) { return PromptCatalog.DescribeEnemy(raw, zh); }
    }
}
