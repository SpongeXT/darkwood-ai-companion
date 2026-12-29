using System;
using System.Collections.Generic;
using System.Text;
namespace DarkwoodAICompanion.Brain {
    internal sealed class IntentSpec {
        public string Id;
        public string Desc;
        public bool Blocking;
        public bool WaitsForBlocking;
        public Func<string, string> QueuedZh;
        public Func<string, string, string> FactZh;
        public Func<string, string, string> FactEn;
        public string LocalDoneZh;
        public string LocalDoneEn;
        public string HintZh;
        public string HintEn;
        public string[] Aliases;
    }
    internal static class IntentCatalog {
        public const int MaxActions = 4;
        private static readonly List<IntentSpec> _all = new List<IntentSpec>();
        private static readonly Dictionary<string, IntentSpec> _byId = new Dictionary<string, IntentSpec>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        static IntentCatalog() { Build(); }
        private static void Add(IntentSpec s) {
            _all.Add(s);
            _byId[s.Id] = s;
            _aliases[s.Id] = s.Id;
            if (s.Aliases != null) {
                for (int i = 0; i < s.Aliases.Length; i++) _aliases[s.Aliases[i]] = s.Id;
            }
        }
        private static IntentSpec Spec(string id, string desc, string queuedZh, string factZh, string factEn, string localZh, string localEn, string[] aliases = null, bool blocking = false, bool waits = false, string hintZh = null, string hintEn = null) {
            return new IntentSpec {
                Id = id, Desc = desc, Blocking = blocking, WaitsForBlocking = waits,
                QueuedZh = a => queuedZh, FactZh = (a, light) => factZh, FactEn = (a, light) => factEn,
                LocalDoneZh = localZh, LocalDoneEn = localEn, HintZh = hintZh, HintEn = hintEn, Aliases = aliases
            };
        }
        private static void Build() {
            Add(new IntentSpec {
                Id = "flashlight_on", Desc = "turn on / switch to flashlight (手电/手电筒/开手电). When switching lights, output this ONLY (not torch_off).",
                QueuedZh = a => "开手电",
                FactZh = (a, light) => "成功：已打开并拿着" + light + "。",
                FactEn = (a, light) => "Succeeded: turned on and holding " + light + ".",
                LocalDoneZh = "手电打开了。", LocalDoneEn = "Flashlight's on.",
                Aliases = new[] { "flashlight", "use_flashlight", "turn_on_flashlight", "light_flashlight" }
            });
            Add(new IntentSpec {
                Id = "lantern_on", Desc = "turn on / switch to lantern (提灯/灯笼/开提灯).",
                QueuedZh = a => "开提灯",
                FactZh = (a, light) => "成功：已点亮并拿着" + light + "。",
                FactEn = (a, light) => "Succeeded: lit and holding " + light + ".",
                LocalDoneZh = "提灯点上了。", LocalDoneEn = "Lantern's lit.",
                Aliases = new[] { "lantern", "use_lantern", "turn_on_lantern", "light_lantern" }
            });
            Add(new IntentSpec {
                Id = "torch_on", Desc = "turn on / switch to torch (火把/点火把/拿火把), or turn on light when no light type is named (照明/照亮).",
                QueuedZh = a => "点火把",
                FactZh = (a, light) => "成功：已掏出并拿着" + light + "。",
                FactEn = (a, light) => "Succeeded: took out and holding " + light + ".",
                LocalDoneZh = "火把点上了。", LocalDoneEn = "Torch is lit.",
                Aliases = new[] { "light_torch", "torch" }
            });
            Add(Spec("torch_off", "turn off/stow light so hands have NO light (关灯/关了/收火把/灭了/收起来).",
                "关灯", "成功：已关掉/收起照明，当前手里无照明。", "Succeeded: turned off/stowed the light — hands are empty now.", "灯收了。", "Light's off.",
                new[] { "douse_torch", "extinguish_torch", "torch_out", "light_off", "turn_off_light", "turn_off_flashlight", "flashlight_off", "lantern_off" }));
            Add(Spec("throw_molotov", "throw a molotov / burning bottle (燃烧瓶/扔燃烧瓶/烧它/烧死它们/给它来一瓶).",
                "扔燃烧瓶", "成功：已扔出燃烧瓶。", "Succeeded: threw a molotov.", "燃烧瓶扔出去了。", "Molotov's out.",
                new[] { "molotov" }, false, true));
            Add(Spec("throw_flare", "throw a flare / signal stick (信号弹/信号棒/扔信号棒/照明弹).",
                "扔信号棒", "成功：已扔出信号棒。", "Succeeded: threw a flare.", "信号棒扔出去了。", "Flare's out.",
                new[] { "flare" }, false, true));
            Add(new IntentSpec {
                Id = "throw_item", Desc = "throw any other throwable item (e.g. 瓶子/玻璃瓶). arg=item name.", WaitsForBlocking = true,
                QueuedZh = a => a.Length > 0 ? "扔" + a : "扔东西",
                FactZh = (a, light) => a.Length == 0 ? "成功：已扔出物品。" : "成功：已扔出" + a + "。",
                FactEn = (a, light) => a.Length == 0 ? "Succeeded: threw an item." : "Succeeded: threw " + a + ".",
                LocalDoneZh = "扔出去了。", LocalDoneEn = "Thrown.", Aliases = new[] { "throw" }
            });
            Add(new IntentSpec {
                Id = "equip_weapon", Desc = "switch to/hold/equip a weapon WITHOUT attacking (切近战/换近战/换斧头/拿木板/切远程/拿枪/换手枪/换霰弹枪/掏枪). arg=weapon name, or \"melee\" for melee, or \"gun\" for firearm. NEVER for lights: 火把/手电/提灯 are lights -> torch_on/flashlight_on/lantern_on.",
                QueuedZh = a => a.Length > 0 ? "换" + a : "换武器",
                FactZh = (a, light) => a.Length == 0 ? "成功：已切换武器。" : (a == "melee" ? "成功：已换成近战武器。" : (a == "gun" ? "成功：已换成枪。" : "成功：已切换到" + a + "。")),
                FactEn = (a, light) => a.Length == 0 ? "Succeeded: switched weapon." : (a == "melee" ? "Succeeded: switched to a melee weapon." : (a == "gun" ? "Succeeded: switched to a gun." : "Succeeded: switched to " + a + ".")),
                LocalDoneZh = "换好了。", LocalDoneEn = "Switched.",
                Aliases = new[] { "equip", "switch_weapon", "hold_weapon", "take_weapon", "draw_weapon", "wield" }
            });
            Add(new IntentSpec {
                Id = "shoot", Desc = "fire a gun/firearm at the nearest enemy (开枪/射击/用枪打). arg=optional weapon name.", WaitsForBlocking = true,
                QueuedZh = a => a.Length > 0 ? "用" + a + "开枪" : "开枪",
                FactZh = (a, light) => a.Length == 0 ? "成功：已开枪射击。" : "成功：已用" + a + "开枪。",
                FactEn = (a, light) => a.Length == 0 ? "Succeeded: fired a shot." : "Succeeded: fired the " + a + ".",
                LocalDoneZh = "开枪了。", LocalDoneEn = "Fired.",
                Aliases = new[] { "fire", "shoot_gun", "use_gun" }
            });
            Add(Spec("use_bandage", "heal/bandage yourself (回血/补血/加血/包扎/止血/治伤/奶自己/用绷带).",
                "用绷带回血", "成功：已用绷带包扎。", "Succeeded: bandaged myself up.", "绷带缠上了。", "Bandaged.",
                new[] { "heal", "bandage", "use_bandages", "patch_up" }));
            Add(new IntentSpec {
                Id = "use_item", Desc = "eat/drink/consume a consumable in your bag (吃/喝/服用，如酒/酒精/面包/肉/蘑菇/药/罐头). arg=item name. NEVER pick clothes/armor/gasmask/watch/weapons/tools here — those are worn or equipped, not eaten.",
                QueuedZh = a => a.Length > 0 ? "使用" + a : "用东西",
                FactZh = (a, light) => a.Length == 0 ? "成功：已使用物品。" : "成功：已使用" + a + "。",
                FactEn = (a, light) => a.Length == 0 ? "Succeeded: used an item." : "Succeeded: used " + a + ".",
                LocalDoneZh = "用了。", LocalDoneEn = "Used it.",
                Aliases = new[] { "drink", "eat", "consume", "use" }
            });
            Add(new IntentSpec {
                Id = "give", Desc = "positive command asking YOU to hand ANY item to the speaker (materials, tools, bandages, throwables — e.g. 给我X / X给我 / 把X给我). arg=item name or \"all\".",
                QueuedZh = a => a.Length > 0 ? "给你" + a : "给你东西",
                FactZh = (a, light) => "成功：已把物品" + (a.Length == 0 ? "" : "（" + a + "）") + "交给对方。",
                FactEn = (a, light) => a.Length == 0 ? "Succeeded: handed the item over to them." : "Succeeded: handed over " + a + ".",
                LocalDoneZh = "给你。", LocalDoneEn = "Here.",
                Aliases = new[] { "give_item", "hand_over", "drop_item" }
            });
            Add(Spec("follow", "come to the speaker / follow them (过来/来/快来/跟着我/跟上/回来).",
                "跟你走", "成功：已开始跟上对方。", "Succeeded: started following them.", "来了。", "Coming.",
                null, false, true,
                "对方让你过去、跟着他（intent 填 follow）。你已经动身了——回一句“来了/这就来/跟着呢”这类答应的话，别反问，别反过来命令对方。",
                "They're telling you to come over and follow them (intent: follow). You're already on your way — answer with a line that agrees ('Coming.' / 'Right behind you.'), don't question it and don't order them around."));
            Add(Spec("stay", "hold position and do not move (别动/别乱动/站住/停下/待着/原地待命/别走).",
                "原地等着", "成功：已停下在原地待命。", "Succeeded: stopped and staying put.", "行，不动。", "Not moving.",
                new[] { "hold", "wait", "stop" }, false, true,
                "对方让你待在原地别动（intent 填 stay）。你已经停下了——回一句“行，不动/就这儿等着”这类答应的话，别反问。",
                "They're telling you to stay put (intent: stay). You've stopped — answer with a line that agrees ('Fine. Not moving.'), don't question it."));
            Add(Spec("guard", "keep watch / defend this spot (守着/守住/警戒/望风/看门).",
                "警戒望风", "成功：已开始守着这儿警戒。", "Succeeded: started guarding this spot.", "行，我守着。", "I'll keep watch.",
                new[] { "defend", "watch" }, false, true,
                "对方让你守着这儿（intent 填 guard）。你已经守着了——回一句答应的话。",
                "They're telling you to guard this spot (intent: guard). You're on it — answer with a line that agrees."));
            Add(Spec("attack", "fight an enemy (去打它/上/弄死它/干掉它/攻击).",
                "攻击", "成功：已开始冲上去攻击目标。", "Succeeded: charging in to attack.", "上！", "On it!",
                new[] { "fight", "kill" }, false, true,
                "对方让你动手打（intent 填 attack）。你已经抄家伙上了——回一句答应的话，别反问。",
                "They're telling you to attack (intent: attack). You're going in — answer with a line that agrees, don't question it."));
            Add(Spec("retreat", "pull back / flee (撤/退/跑/逃).",
                "撤退", "成功：已开始往后撤退。", "Succeeded: falling back.", "先撤！", "Fall back!",
                new[] { "flee", "fall_back", "run" }, false, true,
                "对方让你往后撤（intent 填 retreat）。你已经在撤了——回一句答应的话。",
                "They're telling you to fall back (intent: retreat). You're pulling back — answer with a line that agrees."));
            Add(Spec("scavenge", "search containers / loot (搜一下/去搜/翻翻/找找/搜刮).",
                "搜刮", "成功：已开始在附近搜寻物资。", "Succeeded: started searching the area for supplies.", "行，我去翻翻。", "Alright. I'll have a look around.",
                new[] { "loot", "search", "scrounge" }, false, true,
                "对方让你去附近翻物资（intent 填 scavenge）。你已经动身去翻了——回一句答应的话，别反问。",
                "They're telling you to go search the area for supplies (intent: scavenge). You're on your way — answer with a line that agrees, don't question it."));
            Add(Spec("door_open", "swing a door open (开门/打开门; hinge only).",
                "开门", "成功：已打开门。", "Succeeded: opened the door.", "门开了。", "Door's open.",
                new[] { "open_door", "door" }, true, true));
            Add(Spec("door_close", "swing a door shut (关门/带上/关上; hinge only, NOT blocking with furniture).",
                "关门", "成功：已关上门。", "Succeeded: closed the door.", "门关上了。", "Door's shut.",
                new[] { "close_door", "shut_door" }, true, true));
            Add(new IntentSpec {
                Id = "drag", Desc = "move/haul/push furniture (拖/挪/搬) OR block/barricade a door with furniture (堵门/堵住). arg=furniture type if named (NEVER copy light_in_hand/last_light).",
                Blocking = true, WaitsForBlocking = true,
                QueuedZh = a => a.Length > 0 ? "拖" + a : "拖家具",
                FactZh = (a, light) => "成功：已开始拖拽旁边的家具堵门。",
                FactEn = (a, light) => "Succeeded: started dragging furniture to block the door.",
                LocalDoneZh = "挪过去了。", LocalDoneEn = "Moved it.",
                Aliases = new[] { "move", "push", "pull", "haul", "barricade", "barricade_door", "block", "block_door", "wedge", "drag_to_door" }
            });
            Add(Spec("drag_back", "return moved furniture (挪回去/拖回去/搬回去).",
                "把家具拖回去", "成功：已开始把家具挪回原位。", "Succeeded: started moving the furniture back.", "挪回去了。", "Put it back.",
                new[] { "move_back", "put_back", "dragback", "return_item" }, true, true));
            Add(Spec("drag_stop", "let go of dragged furniture (别拖了/松手/放手/停手).",
                "松开家具", "成功：已松手停止拖拽。", "Succeeded: let go and stopped dragging.", "松手了。", "Let go.",
                new[] { "stop_drag", "release", "let_go" }, false, true));
            Add(Spec("throw_off", "stop/save throwables — ONLY for negative orders (别扔了/别扔/省着点/留着/别浪费). NOT for 可以扔了/扔吧.",
                "省着不扔", "成功：已答应先省着不扔信号棒/燃烧瓶（5 分钟内不自动扔）。", "Succeeded: I'll hold on to the flares/molotovs (no auto-throw for 5 minutes).", "行，先省着不扔。", "Fine, saving them.",
                new[] { "stop_throwing", "save_throwables", "dont_throw" }));
            Add(Spec("throw_on", "allow throwing throwables again — positive permission (可以扔了/扔吧/不用省了/该扔就扔).",
                "恢复扔投掷物", "成功：已恢复自动扔信号棒/燃烧瓶。", "Succeeded: auto-throwing flares/molotovs again.", "行，可以扔了。", "Alright, throwing again.",
                new[] { "allow_throwing", "resume_throwing" }));
            Add(Spec("quiet", "stop talking for a while (安静点/闭嘴/别说话/少说两句).",
                "闭嘴", "成功：已闭嘴 5 分钟（不主动搭话）。", "Succeeded: keeping quiet for 5 minutes.", "行，我闭嘴。", "Fine. Quiet.",
                new[] { "shut_up", "be_quiet", "silence" }));
            Add(Spec("talk", "start talking again (说话吧/可以说话了).",
                "恢复说话", "成功：已恢复说话。", "Succeeded: talking again.", "行，我说话。", "Alright, talking.",
                new[] { "speak", "resume_talk" }));
            Add(Spec("closer", "follow closer (跟紧点/靠近点/走紧点).",
                "跟紧点", "成功：已跟紧一点。", "Succeeded: following closer.", "行，跟紧点。", "Alright, closer.",
                new[] { "follow_closer", "come_closer" }));
            Add(Spec("farther", "keep more distance (离远点/走远点/别跟太紧).",
                "离远点", "成功：已离远一点。", "Succeeded: keeping more distance.", "行，离远点。", "Alright, keeping back.",
                new[] { "follow_farther", "keep_distance" }));
            Add(Spec("where", "tell/show where you are (你在哪/你在哪儿).",
                "标位置", "成功：已高亮自己的位置（红圈）。", "Succeeded: highlighted my position (red ring).", "我在这儿。", "Over here.",
                new[] { "where_are_you", "locate" }));
            Add(Spec("list", "open/show YOUR bag (打开背包/看看你包里有什么/你有什么/你包里有什么 — asking YOU to show your bag; NOT questions about their own bag like 我包里有什么/我拿的啥).",
                "打开背包", "成功：已打开背包给对方看。", "Succeeded: opened my bag for them to see.", "包打开了。", "Bag's open.",
                new[] { "open_bag", "show_bag", "inventory" }));
            Add(Spec("loot_off", "stop picking up items automatically (别捡了/别捡东西).",
                "不捡东西", "成功：已停止自动捡东西。", "Succeeded: stopped auto-picking items up.", "行，不捡了。", "Alright, not picking anything up.",
                new[] { "stop_looting", "dont_loot" }));
            Add(Spec("loot_on", "pick up items again (捡东西/可以捡了).",
                "恢复捡东西", "成功：已恢复自动捡东西。", "Succeeded: auto-picking items up again.", "行，捡着。", "Alright, picking things up again.",
                new[] { "start_looting" }));
            Add(Spec("scavenge_stop", "stop searching right now (别搜了/不搜了/停下别搜).",
                "停止搜刮", "成功：已停止搜物资。", "Succeeded: stopped searching.", "行，不搜了。", "Alright, stopping.",
                new[] { "stop_scavenging", "stop_search" }));
            Add(new IntentSpec {
                Id = "none", Desc = "no direct positive command.",
                QueuedZh = a => "none", FactZh = (a, light) => "无动作（未执行任何新操作，纯粹对话）。", FactEn = (a, light) => "No action was executed (casual chat).",
                LocalDoneZh = "嗯。", LocalDoneEn = "Mm."
            });
        }
        public static IList<IntentSpec> All { get { return _all; } }
        public static int ActionCount { get { return _all.Count - 1; } }
        public static IntentSpec Find(string id) {
            if (string.IsNullOrEmpty(id)) return null;
            IntentSpec s;
            return _byId.TryGetValue(id, out s) ? s : null;
        }
        public static bool IsBlocking(string intent) {
            var s = Find(intent);
            return s != null && s.Blocking;
        }
        public static bool WaitsForBlocking(string intent) {
            var s = Find(intent);
            return s != null && s.WaitsForBlocking;
        }
        public static bool IsPhysical(string intent) {
            switch (intent) {
                case "quiet":
                case "talk":
                case "closer":
                case "farther":
                case "where":
                case "loot_off":
                case "loot_on":
                case "scavenge_stop":
                case "throw_off":
                case "throw_on":
                    return false;
                default:
                    return true;
            }
        }
        public static string RouterIntentLines() {
            var sb = new StringBuilder();
            for (int i = 0; i < _all.Count; i++) {
                var s = _all[i];
                sb.Append("- ").Append(s.Id).Append(": ").Append(s.Desc).Append('\n');
            }
            return sb.ToString();
        }
        public static string DescribeQueued(string intent, string arg, bool zh) {
            string a = arg ?? "";
            var spec = Find(intent);
            if (!zh) return intent + (a.Length > 0 ? "(" + a + ")" : "");
            if (spec != null && spec.QueuedZh != null) return spec.QueuedZh(a);
            return intent;
        }
        public static string BuildFact(string intent, bool ok, string failLine, string arg, bool zh) {
            string lightNow = CompanionBrain.ActiveLightLabel(zh);
            if (!ok) {
                if (zh) return "失败：" + (string.IsNullOrEmpty(failLine) ? "没做成。" : failLine) + "（当前手里照明：" + lightNow + "）。";
                return "Failed: " + (string.IsNullOrEmpty(failLine) ? "could not do it." : failLine) + " (light in hand: " + lightNow + ").";
            }
            var spec = Find(intent);
            string a = arg ?? "";
            if (spec != null && spec.FactZh != null) return zh ? spec.FactZh(a, lightNow) : spec.FactEn(a, lightNow);
            if (zh) return "成功：已执行 " + intent + "。";
            return "Succeeded: " + intent + " (light in hand: " + lightNow + ").";
        }
        public static string JoinFacts(IList<string> facts, bool zh) {
            if (facts == null || facts.Count == 0) return "";
            if (facts.Count == 1) return facts[0] ?? "";
            var sb = new StringBuilder();
            for (int i = 0; i < facts.Count; i++) {
                string f = (facts[i] ?? "").Trim();
                while (f.Length > 0 && (f[f.Length - 1] == '。' || f[f.Length - 1] == '.' || f[f.Length - 1] == '；' || f[f.Length - 1] == ';')) f = f.Substring(0, f.Length - 1);
                if (f.Length == 0) continue;
                if (sb.Length > 0) sb.Append(zh ? "；" : "; ");
                sb.Append(f);
            }
            if (sb.Length == 0) return "";
            sb.Append(zh ? "。" : ".");
            return sb.ToString();
        }
        public static string Hint(string intent, bool zh) {
            var spec = Find(intent);
            if (spec == null) return "";
            return zh ? (spec.HintZh ?? "") : (spec.HintEn ?? "");
        }
        public static string LocalDone(string intent, bool zh) {
            var spec = Find(intent);
            if (spec == null) return null;
            return zh ? spec.LocalDoneZh : spec.LocalDoneEn;
        }
        public static bool LooksNegated(string raw) {
            string s = (raw ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return false;
            if (_aliases.ContainsKey(s)) return false;
            return IsNegated(s);
        }
        private static bool IsNegated(string s) {
            return s.Contains("don't") || s.Contains("dont") || s.Contains("do not") || s.Contains("never") || s.Contains("not") || s.Contains("won't") || s.Contains("can't") || s.Contains("cannot") || s.Contains("without") || s.Contains("avoid") || s.Contains("别") || s.Contains("不要") || s.Contains("不想") || s.Contains("不") || s.Contains("没");
        }
        public static string Normalize(string s) {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) return "none";
            if (s == "light_on") return "light_on";
            string mapped;
            if (_aliases.TryGetValue(s, out mapped)) return mapped;
            if (IsNegated(s)) return "none";
            if (s.Contains("scavenge") || s.Contains("scrounge") || s.Contains("搜刮") || s.Contains("搜物资") || s.Contains("搜索") || s.Contains("搜一下") || s.Contains("找物资") || s.Contains("找点东西") || s.Contains("翻找")) return "scavenge";
            return CompanionBrain.KeywordIntent(s);
        }
    }
}
