using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
namespace DarkwoodAICompanion.Brain {
    public class BrainReply {
        public string Say = "";
        public string Intent = "none";
        public string RawIntent = "";
        public string Arg = "";
        public string Emotion = "";
        public float Trust = -1f;
        public string Remember = "";
        public bool Parsed;
    }
    internal static class ResponseParser {
        private static readonly Regex SayRegex = new Regex("\"say\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);
        private const int MaxZhChars = 120;
        private const int MaxEnWords = 60;
        private const int RepeatGramZh = 8;
        private const int RepeatGramEn = 6;
        private static readonly Regex OocLatin = new Regex( @"(?<![A-Za-z])(?:AI|API|GPT|LLM|JSON|NPCs?|DeepSeek|OpenAI|chatbots?|walkthroughs?|tutorials?|gameplay|roleplay|OOC)(?![A-Za-z])" +
            @"|(?<![A-Za-z])(?:video\s+games?|(?:this|the|that)\s+games?(?!\s+(?:ain't|isn't|wasn't|not)\s+worth|\s+is\s+rigged|\s+out\s+here)|game\s+(?:mechanics?|rules?|world|engine))(?![A-Za-z])" +
            @"|(?<![A-Za-z])(?:as\s+an?\s+AI|language\s+models?|system\s+prompts?|out\s+of\s+character|according\s+to\s+the\s+rules|(?:the|my|your|this|that)\s+model\b|models?\s+(?:says?|said|output|response|answer|training|weights|settings|prompt)|(?:the|this|that|my|your)\s+system\s+(?:prompt|message|instruction|says|won't|doesn't|allows?|rules?)|the\s+players?\b|player\s+(?:character|input|message|says|wants|is|can|will|should)|(?:the|my|your|this|that|system|initial)\s+prompt\b|prompt\s+(?:says?|said|is|was|tells?|asks?|instructions?)|(?:AI|computer|chatbot|virtual|the|this)\s+program\b|program\s+(?:says?|is|was|running)|(?:AI|virtual|personal|your)\s+assistant\b|assistant\s+(?:mode|says?|is)|break\s+character|in\s+character|role[-\s]?play)(?![A-Za-z])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OocZh = new Regex(
            @"人工智能|大模型|语言模型|提示词|(?<!消化)(?<!神经)(?<!免疫)(?<!生态)(?<!太阳)系统|玩家|程序(?:员|代码|设计|开发|运行|错误|崩溃|接口|逻辑|出错|坏)|(?:写|编|改|运行|调试)程序|(?:AI|智能|语音|虚拟)助手|助手模式|我是助手|作为助手|客服|机器人|算法|代码|游戏机制|游戏规则|游戏世界|游戏引擎|游戏攻略|游戏里|游戏中的|这个游戏|这游戏|那游戏|(?<!拿来)玩游戏|打游戏|电子游戏|网络游戏|游戏角色|游戏设定|游戏剧情|游戏开发者|游戏公司|游戏画面|游戏音效|游戏存档|游戏菜单|游戏界面|游戏提示|游戏教程|游戏主播|游戏玩家|我的模型|你的模型|模型(?:不允许|说|回答|输出|设定|训练|权重|参数)|你的设定|角色设定|人物设定|背景设定|世界观设定|系统设定|初始设定|设定里|设定是|改.*设定|忘掉.*设定|系统指令|提示词指令|输出指令|执行指令|遵循指令|按照指令|按指令|指令格式|指令集|你的指令|攻略|教程|角色扮演|剧本里|按剧本|剧本设定|输出格式|根据规则|按规则|规则里|按照规则|依照规则|遵循规则|规则说|规则是|作为\s*AI",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WordRegex = new Regex(@"[A-Za-z0-9]+(?:['’\-][A-Za-z0-9]+)*", RegexOptions.Compiled);
        private static readonly Regex TokenRegex = new Regex("[A-Za-z0-9]+(?:['’][A-Za-z0-9]+)*|[\u3400-\u4DBF\u4E00-\u9FFF]", RegexOptions.Compiled);
        public static bool IsOOC(string say, IList<string> recentLines, out string reason) {
            reason = null;
            say = (say ?? "").Trim();
            if (say.Length == 0) { reason = "empty"; return true; }
            if (say.IndexOf('\n') >= 0 || say.IndexOf('\r') >= 0) { reason = "multiline"; return true; }
            if (say.IndexOf('{') >= 0 || say.IndexOf('}') >= 0 || say.Contains("```") || say.Contains("\"say\"") || say.Contains("\"intent\"") || say.Contains("\"emotion\"")
                || say.Contains("\"trust\"") || say.Contains("\"remember\"")) {
                reason = "json_leak";
                return true;
            }
            if (OocZh.IsMatch(say) || OocLatin.IsMatch(say)) { reason = "meta"; return true; }
            if (CountCjk(say) > MaxZhChars) { reason = "too_long_zh"; return true; }
            if (CountWords(say) > MaxEnWords) { reason = "too_long_en"; return true; }
            if (IsSameLine(say, recentLines) || HasSixGramOverlap(say, recentLines)) { reason = "repeat"; return true; }
            return false;
        }
        private static bool IsSameLine(string say, IList<string> recentLines) {
            if (recentLines == null || recentLines.Count == 0) return false;
            string a = NormalizeLine(say);
            if (a.Length == 0) return false;
            for (int i = 0; i < recentLines.Count; i++) {
                string b = NormalizeLine(recentLines[i]);
                if (b.Length == 0) continue;
                if (a == b) return true;
                if (a.Length >= 3 && b.Length >= 3) {
                    string shorter = a.Length <= b.Length ? a : b;
                    string longer = a.Length <= b.Length ? b : a;
                    if (longer.Length <= shorter.Length + 4 && longer.Contains(shorter)) return true;
                }
            }
            return false;
        }
        public static bool IsEcho(string say, string playerMsg) {
            string a = NormalizeLine(say);
            string b = NormalizeLine(playerMsg);
            if (a.Length < 3 || b.Length < 3) return false;
            if (a == b) return true;
            if (a.Length >= 4 && b.Length >= 4) {
                string shorter = a.Length <= b.Length ? a : b;
                string longer = a.Length <= b.Length ? b : a;
                if (longer.Length <= shorter.Length + 3 && longer.Contains(shorter)) return true;
            }
            if (b.Length >= 3 && a.Length > b.Length && a.StartsWith(b)) return true;
            if (a.Length <= b.Length + 2) {
                bool allIn = true;
                for (int i = 0; i < a.Length && allIn; i++) { if (b.IndexOf(a[i]) < 0) allIn = false; }
                if (allIn) return true;
            }
            return false;
        }
        private static string NormalizeLine(string s) {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++) {
                char c = s[i];
                if (char.IsWhiteSpace(c)) continue;
                if (c == '，' || c == '。' || c == '！' || c == '？' || c == '、' || c == ',' || c == '.' || c == '!' || c == '?' || c == '…' || c == '~' || c == '～' || c == '“' || c == '”' || c == '"' || c == '\'' || c == '‘' || c == '’' || c == '；' || c == ';' || c == '：' || c == ':') continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }
        private static int CountCjk(string s) {
            int n = 0;
            for (int i = 0; i < s.Length; i++) {
                char c = s[i];
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) n++;
            }
            return n;
        }
        private static int CountWords(string s) { return WordRegex.Matches(s).Count; }
        private static bool HasSixGramOverlap(string say, IList<string> recentLines) {
            if (recentLines == null || recentLines.Count == 0) return false;
            int gram = CountCjk(say) > 0 ? RepeatGramZh : RepeatGramEn;
            var sayTokens = Tokenize(say);
            if (sayTokens.Count < gram) return false;
            var sayGrams = new HashSet<string>();
            for (int i = 0; i + gram <= sayTokens.Count; i++) sayGrams.Add(string.Join(" ", sayTokens.GetRange(i, gram)));
            for (int r = 0; r < recentLines.Count; r++) {
                var other = Tokenize(recentLines[r]);
                if (other.Count < gram) continue;
                for (int i = 0; i + gram <= other.Count; i++) { if (sayGrams.Contains(string.Join(" ", other.GetRange(i, gram)))) return true; }
            }
            return false;
        }
        private static List<string> Tokenize(string s) {
            var list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (Match m in TokenRegex.Matches(s.ToLowerInvariant())) list.Add(m.Value);
            return list;
        }
        private static BrainReply ParseSingleRouterObj(JObject jo) {
            var r = new BrainReply { Intent = "none", RawIntent = "", Arg = "", Parsed = false };
            if (jo == null) return r;
            r.RawIntent = AsString(jo["intent"]).Trim();
            r.Arg = AsString(jo["arg"]).Trim();
            string norm = NormalizeIntent(r.RawIntent);
            if (norm == "light_on") {
                string argLow = (r.Arg ?? "").ToLowerInvariant();
                if (argLow.Contains("flash") || argLow.Contains("手电")) r.Intent = "flashlight_on";
                else if (argLow.Contains("lantern") || argLow.Contains("提灯") || argLow.Contains("灯笼")) r.Intent = "lantern_on";
                else if (argLow.Contains("torch") || argLow.Contains("火把")) r.Intent = "torch_on";
                else r.Intent = "torch_on";
            } else { r.Intent = norm; }
            r.Parsed = true;
            return r;
        }
        public static List<BrainReply> ParseRouterActions(string raw) {
            var list = new List<BrainReply>();
            if (string.IsNullOrEmpty(raw)) return list;
            string s = raw.Trim();
            int a = s.IndexOf('{');
            int b = s.LastIndexOf('}');
            if (a >= 0 && b > a) s = s.Substring(a, b - a + 1);
            try {
                var jo = JObject.Parse(s);
                var arr = jo["actions"] as JArray;
                if (arr != null) {
                    for (int i = 0; i < arr.Count && list.Count < IntentCatalog.MaxActions; i++) {
                        var item = arr[i] as JObject;
                        if (item == null) continue;
                        var parsed = ParseSingleRouterObj(item);
                        if (!string.IsNullOrEmpty(parsed.RawIntent) && parsed.RawIntent.ToLowerInvariant() == "none") continue;
                        list.Add(parsed);
                    }
                    return list;
                }
                var single = ParseSingleRouterObj(jo);
                if (single.Parsed) list.Add(single);
            } catch { }
            return list;
        }
        public static BrainReply Parse(string raw) {
            var r = new BrainReply();
            if (string.IsNullOrEmpty(raw)) return r;
            string text = raw.Trim();
            if (text.StartsWith("```")) {
                int nl = text.IndexOf('\n');
                if (nl >= 0) text = text.Substring(nl + 1);
                if (text.EndsWith("```")) text = text.Substring(0, text.Length - 3);
                text = text.Trim();
            }
            JObject jo = TryParseObject(text);
            if (jo == null) {
                int start = text.IndexOf('{');
                while (start >= 0) {
                    int depth = 0;
                    bool inStr = false;
                    bool esc = false;
                    for (int i = start; i < text.Length; i++) {
                        char c = text[i];
                        if (inStr) {
                            if (esc) esc = false;
                            else if (c == '\\') esc = true;
                            else if (c == '"') inStr = false;
                            continue;
                        }
                        if (c == '"') inStr = true;
                        else if (c == '{') depth++;
                        else if (c == '}') {
                            depth--;
                            if (depth == 0) {
                                jo = TryParseObject(text.Substring(start, i - start + 1));
                                break;
                            }
                        }
                    }
                    if (jo != null) break;
                    start = text.IndexOf('{', start + 1);
                }
            }
            if (jo != null) {
                r.Say = AsString(jo["say"]).Trim();
                r.RawIntent = AsString(jo["intent"]).Trim();
                r.Arg = AsString(jo["arg"]).Trim();
                r.Intent = NormalizeIntent(r.RawIntent);
                r.Emotion = NormalizeEmotion(AsString(jo["emotion"]));
                var t = jo["trust"];
                if (t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float || t.Type == JTokenType.String)) {
                    float v;
                    if (float.TryParse(t.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) r.Trust = v;
                }
                r.Parsed = true;
                string rem = AsString(jo["remember"]).Replace("\r", " ").Replace("\n", " ").Trim();
                if (rem.Length > 60) rem = rem.Substring(0, 60);
                r.Remember = rem;
                if (string.IsNullOrEmpty(r.Say)) {
                    var m = SayRegex.Match(text);
                    if (m.Success) r.Say = SafeUnescape(m.Groups[1].Value).Trim();
                }
                return r;
            }
            var sm = SayRegex.Match(text);
            if (sm.Success) {
                r.Say = SafeUnescape(sm.Groups[1].Value).Trim();
                r.Parsed = true;
                return r;
            }
            if (text.StartsWith("{") || text.StartsWith("[")) return r;
            r.Say = text;
            r.Intent = "none";
            r.Emotion = "";
            r.Parsed = false;
            return r;
        }
        private static string SafeUnescape(string s) {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Regex.Unescape(s); }
            catch {
                var sb = new StringBuilder(s.Length);
                for (int i = 0; i < s.Length; i++) {
                    char c = s[i];
                    if (c == '\\' && i + 1 < s.Length) {
                        char n = s[i + 1];
                        if (n == '"') { sb.Append('"'); i++; continue; }
                        if (n == 'n') { sb.Append('\n'); i++; continue; }
                        if (n == 'r') { sb.Append('\r'); i++; continue; }
                        if (n == 't') { sb.Append('\t'); i++; continue; }
                        if (n == '\\') { sb.Append('\\'); i++; continue; }
                    }
                    sb.Append(c);
                }
                return sb.ToString();
            }
        }
        private static JObject TryParseObject(string json) {
            try { return JObject.Parse(json); } catch {
                return null;
            }
        }
        private static string AsString(JToken t) {
            if (t == null) return "";
            if (t.Type == JTokenType.String || t.Type == JTokenType.Integer || t.Type == JTokenType.Float) return t.ToString();
            return "";
        }
        public static string NormalizeIntent(string s) { return IntentCatalog.Normalize(s); }
        public static string NormalizeEmotion(string s) {
            s = (s ?? "").Trim().ToLowerInvariant();
            switch (s) {
                case "calm":
                case "scared":
                case "angry":
                case "happy":
                case "tired":
                case "curious":
                case "sad":
                    return s;
            }
            if (s.Length == 0) return "";
            if (s.Contains("不") || s.Contains("没") || s.Contains("not ") || s.StartsWith("not")) return "";
            if (s.Contains("害怕") || s.Contains("恐惧") || s.Contains("scared") || s.Contains("afraid")) return "scared";
            if (s.Contains("生气") || s.Contains("愤怒") || s.Contains("angry")) return "angry";
            if (s.Contains("开心") || s.Contains("高兴") || s.Contains("happy")) return "happy";
            if (s.Contains("累") || s.Contains("疲惫") || s.Contains("tired")) return "tired";
            if (s.Contains("好奇") || s.Contains("curious")) return "curious";
            if (s.Contains("难过") || s.Contains("悲伤") || s.Contains("sad")) return "sad";
            if (s.Contains("平静") || s.Contains("冷静") || s.Contains("calm")) return "calm";
            return "";
        }
    }
}