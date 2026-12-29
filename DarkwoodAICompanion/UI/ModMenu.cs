using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Companion;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class ModMenu {
        public static bool Visible;
        private static Rect _window = new Rect(460f, 56f, 640f, 620f);
        private static bool _positioned;
        private const float MinWinW = 430f;
        private const float MinWinH = 240f;
        private const float CompactMinW = 200f;
        private const float CompactMinH = 56f;
        private const string PrefWinW = "dwai.menu.w";
        private const string PrefWinH = "dwai.menu.h";
        private static bool _compact;
        private static int _resizeMode;
        private static Vector2 _resizeStartMouse;
        private static Vector2 _resizeStartSize;
        private static bool _dragging;
        private static Vector2 _dragOffset;
        private static string _apiTab = "chat";
        public static readonly string[] PrefabCandidates = {
            "NPC/Doctor_follower", "NPC/Wolfman_att", "Villager", "Redneck"
        };
        private static string _toast;
        private static float _toastUntil;
        private static GUIStyle _toastStyle;
        private static string _nameDraft;
        private static string _nameDraftFor;
        private static bool _releaseNameFocus;
        private static Vector2 _bagScroll;
        private static Vector2 _bodyScroll;
        private static Vector2 _itemPickerScroll;
        private static bool _showItemPicker;
        private static string _itemPickerQuery = "";
        private static string _itemPickerCat = "all";
        private static List<string> _cachedItemIds;
        private static string _page = "main";
        public static bool NameFocused;
        public static bool CapturingKey;
        private static string _captureTarget = "";
        private static void BeginCapture(string target) {
            CapturingKey = true;
            _captureTarget = target;
            Toast("按任意键绑定…（Esc 取消）");
        }
        private static void HandleKeyCapture() {
            if (!CapturingKey) return;
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown) return;
            KeyCode k = e.keyCode;
            if (k == KeyCode.Escape) {
                CapturingKey = false;
                _captureTarget = "";
                Toast("已取消改键");
                e.Use();
                return;
            }
            if (k == KeyCode.None) return;
            string name = ModConfig.KeyName(k);
            if (_captureTarget == "chat") ModConfig.ChatKey.Value = name;
            else if (_captureTarget == "highlight") ModConfig.HighlightKey.Value = name;
            else if (_captureTarget == "goto") ModConfig.GoToKey.Value = name;
            else if (_captureTarget == "revive") ModConfig.ReviveKey.Value = name;
            else if (_captureTarget == "voice") ModConfig.VoiceKey.Value = name;
            Plugin.SaveConfig();
            CapturingKey = false;
            _captureTarget = "";
            Toast(Loc.T("已绑定 ", "Bound ") + name);
            e.Use();
        }
        public static void Toast(string msg) {
            _toast = msg;
            _toastUntil = Time.unscaledTime + 2.5f;
        }
        private static string LabeledInput(string label, string name, string value) {
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel(label, ModTheme.LabelSmallDim, GUILayout.Width(60f));
            string v = InputField(name, value, GUILayout.Height(32f), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            return v;
        }
        private static string InputField(string name, string value, params GUILayoutOption[] options) {
            if (!string.IsNullOrEmpty(name)) GUI.SetNextControlName(name);
            Color oldCursor = ModTheme.HideNativeCaret();
            string v = GUILayout.TextField(value ?? "", ModTheme.Input, options);
            ModTheme.RestoreNativeCaret(oldCursor);
            Rect r = GUILayoutUtility.GetLastRect();
            bool focused = !string.IsNullOrEmpty(name) ? GUI.GetNameOfFocusedControl() == name : GUIUtility.keyboardControl != 0;
            ModTheme.DrawInput(r, v, focused);
            return v;
        }
        public static void DrawToast() {
            if (string.IsNullOrEmpty(_toast) || Time.unscaledTime >= _toastUntil) return;
            ModTheme.EnsureInit();
            if (_toastStyle == null) {
                _toastStyle = new GUIStyle(ModTheme.Label);
                _toastStyle.alignment = TextAnchor.MiddleCenter;
                _toastStyle.fontStyle = FontStyle.Normal;
                _toastStyle.normal.textColor = ModTheme.Bone;
            }
            float alpha = Mathf.Clamp01((_toastUntil - Time.unscaledTime) / 0.35f);
            float w = Mathf.Min(Screen.width - 40f, ModTheme.MeasureW(_toast, _toastStyle) + 52f);
            Rect r = new Rect((Screen.width - w) * 0.5f, 58f, w, 34f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (ModTheme.Native) {
                var look = ModTheme.Look(ModTheme.ToastBg);
                if (look != null && look.bgNormal != null) NativeUI.Quad(r, look.bgNormal, Color.white, look.border);
            } else { GUI.Box(r, GUIContent.none, ModTheme.ToastBg); }
            ModTheme.DrawRect(new Rect(r.x + 1f, r.y + 1f, 3f, r.height - 2f), new Color(ModTheme.Blood.r, ModTheme.Blood.g, ModTheme.Blood.b, alpha));
            ModTheme.DrawLabel(new Rect(r.x + 16f, r.y, w - 24f, r.height), _toast, _toastStyle);
            GUI.color = old;
        }
        public static void Toggle() {
            Visible = !Visible;
            _dragging = false;
            _resizeMode = 0;
            if (Visible) {
                _page = "main";
                _bodyScroll = Vector2.zero;
            }
        }
        public static bool MouseOver => ModTheme.MouseOver(_window, Visible);
        public static void Draw() {
            HandleKeyCapture();
            DrawToast();
            if (Visible && !Core.loadingGame) {
                var mm = Singleton<MainMenu>.Instance;
                if (mm != null && mm.gameObject.activeInHierarchy && mm.ResumeBtn != null && mm.ResumeBtn.gameObject.activeInHierarchy) {
                    Visible = false;
                    _dragging = false;
                    _resizeMode = 0;
                    _releaseNameFocus = true;
                }
            }
            if (!Visible) {
                if (NameFocused || _releaseNameFocus) {
                    NameFocused = false;
                    _releaseNameFocus = false;
                    GUI.FocusControl(null);
                }
                return;
            }
            ModTheme.EnsureInit();
            float maxW = Mathf.Max(MinWinW, Screen.width - 24f);
            float maxH = Mathf.Max(MinWinH, Screen.height - 24f);
            if (!_positioned) {
                _positioned = true;
                float savedW = PlayerPrefs.GetFloat(PrefWinW, 640f);
                float savedH = PlayerPrefs.GetFloat(PrefWinH, 620f);
                bool valid = savedW >= MinWinW && savedH >= MinWinH && !float.IsNaN(savedW) && !float.IsNaN(savedH);
                if (!valid) { savedW = 640f; savedH = 620f; }
                savedH = Mathf.Min(savedH, 640f);
                _compact = false;
                float w = Mathf.Clamp(savedW, MinWinW, maxW);
                float h = Mathf.Clamp(savedH, MinWinH, maxH);
                _window = new Rect(Mathf.Max(16f, Screen.width - w - 24f), 64f, w, h);
            }
            HandleWindowInput(maxW, maxH);
            if (_compact) {
                _window.width = Mathf.Clamp(_window.width, CompactMinW, maxW);
                _window.height = Mathf.Clamp(_window.height, CompactMinH, maxH);
            } else {
                _window.width = Mathf.Clamp(_window.width, MinWinW, maxW);
                _window.height = Mathf.Clamp(_window.height, MinWinH, maxH);
            }
            if (_window.width < MinWinW || _window.height < MinWinH) _compact = true;
            _window.x = Mathf.Clamp(_window.x, 0f, Mathf.Max(0f, Screen.width - _window.width));
            _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, Screen.height - 48f));
            GUILayout.Window(0x0DA4C003, _window, _compact ? (GUI.WindowFunction)DrawCompactWindow : DrawWindow, GUIContent.none, ModTheme.Window, GUILayout.Width(_window.width), GUILayout.Height(_window.height));
        }
        private static void HandleWindowInput(float maxW, float maxH) {
            Event e = Event.current;
            if (e == null) return;
            Vector2 mp = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            const float edge = 10f;
            const float corner = 20f;
            float topInset = _compact ? 0f : ModTheme.HeaderH;
            Rect rCorner = new Rect(_window.xMax - corner, _window.yMax - corner, corner, corner);
            Rect rRight = new Rect(_window.xMax - edge, _window.y + topInset, edge, Mathf.Max(0f, _window.height - topInset - corner));
            Rect rBottom = new Rect(_window.x + 8f, _window.yMax - edge, Mathf.Max(0f, _window.width - 8f - corner), edge);
            Rect rDrag = _compact
                ? new Rect(_window.x, _window.y, _window.width, _window.height)
                : new Rect(_window.x, _window.y, Mathf.Max(0f, _window.width - 46f), ModTheme.HeaderH);
            if (e.type == EventType.MouseDown && e.button == 0) {
                _dragging = false;
                if (rCorner.Contains(mp)) _resizeMode = 3;
                else if (rRight.Contains(mp)) _resizeMode = 1;
                else if (rBottom.Contains(mp)) _resizeMode = 2;
                if (_resizeMode != 0) {
                    _resizeStartMouse = mp;
                    _resizeStartSize = new Vector2(_window.width, _window.height);
                    e.Use();
                } else if (rDrag.Contains(mp)) {
                    _dragging = true;
                    _dragOffset = mp - new Vector2(_window.x, _window.y);
                }
} else if (_resizeMode != 0 && (e.type == EventType.MouseDrag || (e.type == EventType.Repaint && Input.GetMouseButton(0)))) {
                Vector2 delta = mp - _resizeStartMouse;
                float w = _resizeStartSize.x, h = _resizeStartSize.y;
                if (_resizeMode == 1 || _resizeMode == 3) w = _resizeStartSize.x + delta.x;
                if (_resizeMode == 2 || _resizeMode == 3) h = _resizeStartSize.y + delta.y;
                float nw = Mathf.Clamp(w, CompactMinW, maxW);
                float nh = Mathf.Clamp(h, CompactMinH, maxH);
                _window.width = nw;
                _window.height = nh;
                bool wasCompact = _compact;
                _compact = nw < MinWinW || nh < MinWinH;
                if (e.type == EventType.MouseDrag) e.Use();
} else if (_resizeMode != 0 && (e.type == EventType.MouseUp || !Input.GetMouseButton(0))) {
                _resizeMode = 0;
                if (!_compact && _window.width >= MinWinW && _window.height >= MinWinH) {
                    PlayerPrefs.SetFloat(PrefWinW, _window.width);
                    PlayerPrefs.SetFloat(PrefWinH, _window.height);
                    PlayerPrefs.Save();
                }
                if (e.type == EventType.MouseUp) e.Use();
} else if (_dragging) {
                if (e.type == EventType.MouseUp || !Input.GetMouseButton(0)) {
                    _dragging = false;
                    if (e.type == EventType.MouseUp) e.Use();
                } else {
                    _window.x = mp.x - _dragOffset.x;
                    _window.y = mp.y - _dragOffset.y;
                    if (e.type == EventType.MouseDrag) e.Use();
                }
            }
        }
        private static void DrawResizeGrip() {
            Color gc = _resizeMode != 0 ? ModTheme.BloodBright : new Color(0.55f, 0.55f, 0.55f, 0.55f);
            for (int k = 0; k < 3; k++) {
                float off = 5f + k * 4f;
                ModTheme.DrawRect(new Rect(_window.width - off - 2f, _window.height - 6f, 2f, 2f), gc);
                ModTheme.DrawRect(new Rect(_window.width - 6f, _window.height - off - 2f, 2f, 2f), gc);
            }
        }
        private static void DrawCompactWindow(int id) {
            ModTheme.DrawWindowBg(_window);
            ModTheme.ClipScreen(_window);
            ModTheme.DrawGrain(new Rect(0f, 0f, 4000f, 4000f), 0.05f);
            var mgr = CompanionManager.Instance;
            var c = mgr != null ? mgr.Companion : null;
            bool has = c != null && c.alive && mgr != null && !mgr.IsDowned;
            string nm = (ModConfig.CompanionName.Value ?? "").Trim();
            if (nm.Length == 0) nm = "Steve";
            float maxHp = c != null && c.maxHealth > 0f ? c.maxHealth : 100f;
            float hp = c != null ? Mathf.Clamp(c.health, 0f, maxHp) : 0f;
            float ratio = c != null ? Mathf.Clamp01(hp / maxHp) : 0f;
            float w = _window.width, h = _window.height;
            const float pad = 8f;
            const float rowH = 16f;
            bool showStatus = h >= 66f;
            float barH = Mathf.Clamp(h - 4f - rowH - 4f - (showStatus ? 18f : 0f) - 4f, 8f, 28f);
            float nameW = Mathf.Max(0f, w - pad * 2f - 78f);
            ModTheme.DrawLabel(new Rect(pad, 4f, nameW, rowH), ModTheme.Ellipsize(nm, nameW, ModTheme.LabelSmall), ModTheme.LabelSmall);
            string hpText = c == null ? "未生成" : (has ? (Mathf.RoundToInt(hp) + " / " + Mathf.RoundToInt(maxHp)) : "倒地");
            ModTheme.DrawLabel(new Rect(w - pad - 78f, 4f, 78f, rowH), hpText, ModTheme.Value);
            Rect bar = new Rect(pad, 4f + rowH + 4f, w - pad * 2f, barH);
            ModTheme.HealthBar(bar, ratio);
            if (showStatus) {
                string st = has ? (mgr.Mode == CompanionMode.Follow ? "跟随" : mgr.Mode == CompanionMode.Stay ? "待命" : mgr.Mode == CompanionMode.Scavenge ? "搜物资" : mgr.Mode.ToString()) : "";
                if (!string.IsNullOrEmpty(st)) ModTheme.DrawLabel(new Rect(pad, bar.yMax + 2f, w - pad * 2f, 16f), st, ModTheme.Hint);
            }
            DrawResizeGrip();
        }
        private static string PageTitle(string page) {
            switch (page) {
                case "companion": return "同伴设置";
                case "bag": return "同伴背包";
                case "voice": return "语音";
                case "language": return "语言 / Language";
                case "api": return "API";
                case "debug": return "调试";
                default: return "AI 同伴";
            }
        }
        private static void GoPage(string page) {
            _page = page;
            _bodyScroll = Vector2.zero;
            if (page != "companion") {
                NameFocused = false;
                GUI.FocusControl(null);
            }
        }
        private static void DrawWindow(int id) {
            ModTheme.DrawWindowBg(_window);
            ModTheme.ClipScreen(_window);
            ModTheme.DrawGrain(new Rect(0f, 0f, 4000f, 4000f), 0.05f);
            Rect header = GUILayoutUtility.GetRect(0f, ModTheme.HeaderH, GUILayout.ExpandWidth(true));
            if (ModTheme.Header(header, PageTitle(_page), "F10 开关")) {
                Visible = false;
                _releaseNameFocus = true;
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            float bodyH = Mathf.Max(120f, _window.height - ModTheme.HeaderH - 76f);
            Rect svRect = new Rect(ModTheme.Pad, ModTheme.HeaderH, _window.width - ModTheme.Pad * 2f, bodyH);
            Rect svScreen = ModTheme.ScreenRect(svRect);
            _bodyScroll = GUILayout.BeginScrollView(_bodyScroll, false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none, GUILayout.Height(bodyH), GUILayout.ExpandWidth(true));
            ModTheme.ClipScreen(svScreen);
            var mgr = CompanionManager.Instance;
            var brain = CompanionBrain.Instance;
            if (_page == "main") {
                DrawMainPage(mgr, brain);
} else {
                if (ModTheme.DrawButton("< 返回", ModTheme.BtnSmall, GUILayout.Width(100f), GUILayout.Height(32f))) GoPage("main");
                GUILayout.Space(6f);
                switch (_page) {
                    case "companion": DrawCompanionPage(mgr); break;
                    case "bag": DrawBagPage(mgr); break;
                    case "voice": DrawVoicePage(); break;
                    case "language": DrawLanguagePage(); break;
                    case "api": DrawApiPage(brain); break;
                    case "debug": DrawDebugPage(mgr); break;
                    default: GoPage("main"); break;
                }
            }
            Rect lastContent = GUILayoutUtility.GetLastRect();
            GUILayout.EndScrollView();
            ModTheme.ClipScreen(_window);
            float contentH = _bodyScroll.y + Mathf.Max(lastContent.yMax, 0f) + 10f;
            ModTheme.DrawScrollbar(new Rect(svRect.xMax - 8f, svRect.y, 8f, svRect.height), _bodyScroll.y, contentH, svRect.height);
            GUILayout.Space(4f);
            ModTheme.DrawLabel("F10 开关 · 拖动边缘/右下角调整大小，缩到最小只显示同伴血量", ModTheme.HintCenter);
            GUILayout.EndVertical();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.EndHorizontal();
            GUILayout.Space(ModTheme.Pad - 2f);
            DrawResizeGrip();
        }
        private static void DrawMainPage(CompanionManager mgr, CompanionBrain brain) {
            ModTheme.Section("状态");
            if (mgr == null) {
                ModTheme.DrawLabel("同伴管理器未初始化", ModTheme.LabelDim);
} else {
                DrawCompanionCard(mgr);
                string eqW = !string.IsNullOrEmpty(mgr.ActiveWeaponType)
                    ? (CompanionInventory.DisplayName(mgr.ActiveWeaponType) + (mgr.ActiveWeaponIsFirearm ? Loc.T(" [枪械]", " [firearm]") : Loc.T(" [近战]", " [melee]")))
                    : Loc.T("空手", "Unarmed");
                string eqA = mgr.ActiveArmorValue > 0.001f
                    ? (CompanionInventory.DisplayName(mgr.ActiveArmorType) + Loc.T(" (减伤 ", " (reduction ") + Mathf.RoundToInt(mgr.ActiveArmorValue * 100f) + "%)")
                    : Loc.T("无", "None");
                WrappedLabel(Loc.T("装备: 武器=", "Gear: weapon=") + eqW + Loc.T("  |  护甲=", "  |  armor=") + eqA, ModTheme.Hint);
            }
            GUILayout.Space(10f);
            ModTheme.Section("自定义按键");
            GUILayout.BeginHorizontal();
            DrawKeyCell("聊天键", "chat", ModConfig.ChatKey, KeyCode.T);
            GUILayout.Space(10f);
            DrawKeyCell("定位键", "highlight", ModConfig.HighlightKey, KeyCode.H);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            DrawKeyCell("前往键", "goto", ModConfig.GoToKey, KeyCode.G);
            GUILayout.Space(10f);
            DrawKeyCell("语音键", "voice", ModConfig.VoiceKey, KeyCode.V);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            DrawKeyCell("救助键", "revive", ModConfig.ReviveKey, KeyCode.E);
            GUILayout.Space(10f);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            WrappedLabel("前往键：鼠标指到哪，按一下它就寻路走过去（打怪 / 搜刮，完事回来）。改键立即生效。", ModTheme.Hint);
            GUILayout.Space(4f);
            bool autoRev = ModConfig.AutoReviveByTimer.Value;
            bool newAutoRev = ModTheme.DrawToggleDefault(autoRev, " 允许倒地后超时自动起身（默认关，需手动救助或等天亮）", ContentWidth);
            if (newAutoRev != autoRev) { ModConfig.AutoReviveByTimer.Value = newAutoRev; Plugin.SaveConfig(); }
            bool useRx = ModConfig.UseRegexCommands.Value;
            bool newUseRx = ModTheme.DrawToggleDefault(useRx, " 启用本地正则快捷指令（默认关，离线玩家可开启）", ContentWidth);
            if (newUseRx != useRx) { ModConfig.UseRegexCommands.Value = newUseRx; Plugin.SaveConfig(); }
            GUILayout.Space(10f);
            ModTheme.Section("设置");
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("同伴", ModTheme.Btn, GUILayout.Height(40f))) GoPage("companion");
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("同伴背包", ModTheme.Btn, GUILayout.Height(40f))) GoPage("bag");
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("语音", ModTheme.Btn, GUILayout.Height(40f))) GoPage("voice");
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("语言 / Language", ModTheme.Btn, GUILayout.Height(40f))) GoPage("language");
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("API", ModTheme.Btn, GUILayout.Height(40f))) GoPage("api");
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("调试", ModTheme.Btn, GUILayout.Height(40f))) GoPage("debug");
            GUILayout.EndHorizontal();
        }
        private static void DrawKeyCell(string label, string target, ConfigEntry<string> entry, KeyCode fallback) {
            GUILayout.BeginHorizontal(GUILayout.ExpandWidth(true));
            ModTheme.DrawLabel(label, ModTheme.LabelSmallDim, GUILayout.Width(Loc.IsEn ? 52f : 46f), GUILayout.Height(32f));
            string key = CapturingKey && _captureTarget == target ? "按任意键…" : ModConfig.KeyName(ModConfig.ParseKey(entry != null ? entry.Value : "", fallback));
            ModTheme.DrawLabel(key, ModTheme.LabelSmall, GUILayout.Width(64f), GUILayout.Height(32f));
            if (ModTheme.DrawButton("改键", ModTheme.BtnSmall, GUILayout.Width(64f), GUILayout.Height(30f))) BeginCapture(target);
            GUILayout.EndHorizontal();
        }
        private static void DrawCompanionPage(CompanionManager mgr) {
            if (mgr == null) {
                ModTheme.DrawLabel("同伴管理器未初始化", ModTheme.LabelDim);
                return;
            }
            DrawCompanionCard(mgr);
            GUILayout.Space(6f);
            DrawNameRow();
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (mgr.HasCompanion) {
                if (ModTheme.DrawButton("收回同伴", ModTheme.Btn, GUILayout.Height(36f))) mgr.Despawn();
                GUILayout.Space(6f);
                if (ModTheme.DrawButton("召唤(调试传送)", ModTheme.BtnPrimary, GUILayout.Height(36f))) Toast(mgr.CallCompanion() ? "已传送同伴到身边（调试）" : "无法传送：同伴不在场");
} else { if (ModTheme.DrawButton("生成同伴", ModTheme.BtnPrimary, GUILayout.Height(36f))) mgr.Spawn(ModConfig.CompanionPrefab.Value); }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            bool follow = mgr.Mode == CompanionMode.Follow;
            bool stay = mgr.Mode == CompanionMode.Stay;
            if (ModTheme.DrawToggle(follow, "跟随", ModTheme.Seg, GUILayout.Width(70f), GUILayout.Height(36f)) && !follow) mgr.SetMode(CompanionMode.Follow);
            if (ModTheme.DrawToggle(stay, "待命", ModTheme.Seg, GUILayout.Width(70f), GUILayout.Height(36f)) && !stay) mgr.SetMode(CompanionMode.Stay);
            bool scav = mgr.Mode == CompanionMode.Scavenge;
            if (ModTheme.DrawToggle(scav, "搜物资", ModTheme.Seg, GUILayout.Width(84f), GUILayout.Height(36f)) && !scav) mgr.SetMode(CompanionMode.Scavenge);
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            bool armed = mgr.SicEmPickArmed;
            bool canSic = mgr.HasCompanion && !mgr.IsDowned;
            if (ModTheme.DrawButton(armed ? "打鼠标指的怪（点怪…）" : "打鼠标指的怪", armed ? ModTheme.BtnOn : ModTheme.Btn, GUILayout.Height(36f))) {
                if (!canSic) Toast("同伴不在场或倒地，无法下令");
                else if (mgr.ArmSicEmPick()) Visible = false;
            }
            if (mgr.Mode == CompanionMode.SicEm && ModTheme.DrawButton("停手", ModTheme.BtnSmall, GUILayout.Width(68f), GUILayout.Height(36f))) mgr.CancelSicEm("player cancelled");
            GUILayout.Space(6f);
            if (ModTheme.DrawButton(ChatWindow.Visible ? "关闭聊天" : "打开聊天", ChatWindow.Visible ? ModTheme.BtnOn : ModTheme.Btn, GUILayout.Width(104f), GUILayout.Height(36f))) ChatWindow.Toggle();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            bool goArmed = mgr.GoToPickArmed;
            if (ModTheme.DrawButton(goArmed ? "前往鼠标位置（点地面…）" : "前往鼠标位置", goArmed ? ModTheme.BtnOn : ModTheme.Btn, GUILayout.Height(36f))) {
                if (!canSic) Toast("同伴不在场或倒地，无法下令");
                else if (mgr.ArmGoToPick()) Visible = false;
            }
            if (mgr.Mode == CompanionMode.GoTo && ModTheme.DrawButton("叫回", ModTheme.BtnSmall, GUILayout.Width(68f), GUILayout.Height(36f))) mgr.SetMode(CompanionMode.Follow);
            GUILayout.EndHorizontal();
            WrappedLabel("也可以直接按“前往键”（默认 G）：鼠标指到哪，它就寻路走过去，顺手打怪 / 搜刮，完事回来。", ModTheme.Hint);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("<", ModTheme.BtnSmall, GUILayout.Width(38f), GUILayout.Height(34f))) CyclePrefab(-1);
            ModTheme.DrawLabel(ModConfig.CompanionPrefab.Value, ModTheme.LabelCenter, GUILayout.ExpandWidth(true), GUILayout.Height(34f));
            if (ModTheme.DrawButton(">", ModTheme.BtnSmall, GUILayout.Width(38f), GUILayout.Height(34f))) CyclePrefab(1);
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("重生", ModTheme.BtnSmall, GUILayout.Width(68f), GUILayout.Height(34f))) mgr.Spawn(ModConfig.CompanionPrefab.Value);
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            float oldOffset = ModConfig.FollowOffset.Value;
            float oldDist = ModConfig.FollowDistance.Value;
            float oldRun = ModConfig.FollowRunSpeed.Value;
            float oldWalk = ModConfig.FollowWalkSpeed.Value;
            GUILayout.BeginHorizontal();
            ModConfig.FollowOffset.Value = ModTheme.SliderCell("跟随距离", ModConfig.FollowOffset.Value, 30f, 160f, "0");
            GUILayout.Space(14f);
            ModConfig.FollowDistance.Value = ModTheme.SliderCell("开始跟随距离", ModConfig.FollowDistance.Value, 60f, 220f, "0");
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            ModConfig.FollowRunSpeed.Value = ModTheme.SliderCell("跑速", ModConfig.FollowRunSpeed.Value, 0f, 30f, "0.0");
            GUILayout.Space(14f);
            ModConfig.FollowWalkSpeed.Value = ModTheme.SliderCell("走速", ModConfig.FollowWalkSpeed.Value, 0f, 16f, "0.0");
            GUILayout.EndHorizontal();
            if (oldOffset != ModConfig.FollowOffset.Value || oldDist != ModConfig.FollowDistance.Value || oldRun != ModConfig.FollowRunSpeed.Value || oldWalk != ModConfig.FollowWalkSpeed.Value) {
                mgr.Configure();
                Plugin.SaveConfig();
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            float oldDmg = ModConfig.DamageScale.Value;
            ModConfig.DamageScale.Value = ModTheme.SliderCell("伤害倍率", ModConfig.DamageScale.Value, 0.25f, 3f, "0.00");
            GUILayout.Space(14f);
            ModTheme.DrawLabel("空手伤害 = 主角拳头伤害 * 倍率", ModTheme.LabelSmallDim, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            if (oldDmg != ModConfig.DamageScale.Value) { mgr.RefreshDamage(); Plugin.SaveConfig(); }
        }
        private static void DrawBagPage(CompanionManager mgr) {
            if (mgr == null) {
                ModTheme.DrawLabel("同伴管理器未初始化", ModTheme.LabelDim);
                return;
            }
            DrawBagSection(mgr);
        }
        private static float ContentWidth {
            get { return Mathf.Max(120f, _window.width - ModTheme.Pad * 2f - 36f); }
        }
        private static void WrappedLabel(string text, GUIStyle style, float minHeight = 0f) {
            float w = ContentWidth;
            float h = Mathf.Max(minHeight, ModTheme.MeasureH(text, style, w) + 2f);
            ModTheme.DrawLabelWrap(text, style, w, GUILayout.Width(w), GUILayout.Height(h));
        }
        private static string VoiceStatusText(string st) {
            switch (st ?? "off") {
                case "off": return "关";
                case "no mic": return "没找到麦克风";
                case "listening": return "监听中";
                case "hearing…": return "听到声音…";
                case "recognizing…": return "识别中…";
                case "speaking…": return "朗读中…";
                case "paused": return "暂停（正在朗读或说话）";
                case "push-to-talk": return "按住说话（未按）";
                case "listening (hold)": return "按住说话中…";
                default: return st;
            }
        }
        private static void DrawVoicePage() {
            Rect swVoice = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool newVoice = ModTheme.Switch(swVoice, ModConfig.VoiceEnabled.Value, "语音聊天（麦克风常驻监听）");
            if (newVoice != ModConfig.VoiceEnabled.Value) { ModConfig.VoiceEnabled.Value = newVoice; Plugin.SaveConfig(); }
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            Rect swPtt = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool newPtt = ModTheme.Switch(swPtt, ModConfig.VoicePushToTalk.Value, "按住说话");
            if (newPtt != ModConfig.VoicePushToTalk.Value) { ModConfig.VoicePushToTalk.Value = newPtt; Plugin.SaveConfig(); }
            GUILayout.Space(8f);
            ModTheme.DrawLabel("语音键", ModTheme.LabelSmallDim, GUILayout.Width(60f));
            ModTheme.DrawLabel(CapturingKey && _captureTarget == "voice" ? "按任意键…" : ModConfig.KeyName(ModConfig.ParseKey(ModConfig.VoiceKey.Value, KeyCode.V)), ModTheme.LabelSmall, GUILayout.Width(64f));
            if (ModTheme.DrawButton("改键", ModTheme.BtnSmall, GUILayout.Width(64f), GUILayout.Height(30f))) BeginCapture("voice");
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            Rect swTts = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool newTts = ModTheme.Switch(swTts, ModConfig.VoiceTts.Value, "朗读回复（TTS）");
            if (newTts != ModConfig.VoiceTts.Value) { ModConfig.VoiceTts.Value = newTts; Plugin.SaveConfig(); }
            GUILayout.Space(8f);
            if (ModTheme.DrawButton("试听", ModTheme.BtnSmall, GUILayout.Width(64f), GUILayout.Height(30f))) VoiceChat.TestSpeak();
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
            ModTheme.Section("状态");
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel("语音状态", ModTheme.LabelSmallDim, GUILayout.Width(Loc.IsEn ? 88f : 72f));
            ModTheme.DrawLabel(VoiceStatusText(VoiceChat.Status), ModTheme.LabelSmall, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            GUILayout.Space(2f);
            ModTheme.DrawLabel(Loc.T("识别 ", "Recognized ") + VoiceChat.Recognitions + Loc.T(" 次 · 失败 ", " · failed ") + VoiceChat.Failures + Loc.T(" 次", ""), ModTheme.Hint);
            if (!string.IsNullOrEmpty(VoiceChat.LastError)) {
                GUILayout.Space(4f);
                WrappedLabel(Loc.T("错误  ", "Error  ") + VoiceChat.LastError, ModTheme.Error);
            }
            if (!string.IsNullOrEmpty(VoiceChat.LastHeard)) {
                GUILayout.Space(4f);
                WrappedLabel(Loc.T("听到  ", "Heard  ") + VoiceChat.LastHeard, ModTheme.LabelSmallDimWrap);
            }
            GUILayout.Space(8f);
            WrappedLabel("打开「语音聊天」后直接对着麦克风说话（按住语音键也可以）；只开「按住说话」时按住语音键说。识别结果会发进聊天框，和打字一样。", ModTheme.Hint);
        }
        private static void DrawLanguagePage() {
            string curLang = ModConfig.ConfiguredLanguage();
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawToggle(curLang == "auto", "自动", ModTheme.Seg, GUILayout.Width(84f), GUILayout.Height(36f)) && curLang != "auto") SetLanguage("auto");
            if (ModTheme.DrawToggle(curLang == "zh", "中文", ModTheme.Seg, GUILayout.Width(84f), GUILayout.Height(36f)) && curLang != "zh") SetLanguage("zh");
            if (ModTheme.DrawToggle(curLang == "en", "English", ModTheme.Seg, GUILayout.Width(104f), GUILayout.Height(36f)) && curLang != "en") SetLanguage("en");
            GUILayout.EndHorizontal();
            ModTheme.DrawLabel(curLang == "auto"
                ? Loc.T("自动：跟随游戏语言（当前 ", "Auto: follow game language (current: ") + (ModConfig.ResolveLanguage() == "zh" ? "中文" : "English") + Loc.T("）", ")")
                : (curLang == "zh" ? Loc.T("固定中文：整个 mod 界面和同伴对话都用中文", "Fixed Chinese: the whole mod UI and companion speech use Chinese") : Loc.T("固定英文：整个 mod 界面和同伴对话都用英文", "Fixed English: the whole mod UI and companion speech use English")), ModTheme.Hint);
        }
        private static ApiChannel _apiEdit;
        private static bool _apiEditIsNew;
        private static string _apiEditOrigName;
        private static Vector2 _apiModelsScroll;
        private static Vector2 _apiVoiceScroll;
        private static string HostOf(string url) {
            try { return new Uri((url ?? "").Trim()).Host; } catch { return url ?? ""; }
        }
        private static ApiChannel NewChannel() {
            return new ApiChannel { Name = ApiChannels.UniqueName("渠道"), Reasoning = "auto" };
        }
        private static void BeginEditChannel(ApiChannel c, bool isNew) {
            _apiEdit = ApiChannels.Clone(c);
            _apiEditIsNew = isNew;
            _apiEditOrigName = isNew ? "" : c.Name;
            ApiChannels.FetchError = "";
            ApiChannels.FetchedModels = new List<string>();
            ApiChannels.FetchedFor = "";
            _apiModelsScroll = Vector2.zero;
            _apiVoiceScroll = Vector2.zero;
        }
        private static List<string> VoiceSorted(List<string> models) {
            var voice = new List<string>();
            var rest = new List<string>();
            for (int i = 0; i < models.Count; i++) {
                string m = models[i];
                string l = (m ?? "").ToLowerInvariant();
                if (l.Contains("whisper") || l.Contains("asr") || l.Contains("audio") || l.Contains("speech") || l.Contains("tts")) voice.Add(m);
                else rest.Add(m);
            }
            voice.AddRange(rest);
            return voice;
        }
        private static void DrawApiPage(CompanionBrain brain) {
            ApiChannels.Update();
            bool isVoiceTab = _apiTab == "voice";
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawToggle(!isVoiceTab, "回复 API（对话）", ModTheme.Seg, GUILayout.Height(34f), GUILayout.ExpandWidth(true)) && isVoiceTab) {
                _apiTab = "chat";
                _apiEdit = null;
                isVoiceTab = false;
            }
            GUILayout.Space(6f);
            if (ModTheme.DrawToggle(isVoiceTab, "语音 API（识别/合成）", ModTheme.Seg, GUILayout.Height(34f), GUILayout.ExpandWidth(true)) && !isVoiceTab) {
                _apiTab = "voice";
                _apiEdit = null;
                isVoiceTab = true;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            string curChatName = ApiChannels.Active != null ? ApiChannels.Active.Name : "—";
            string curVoiceName = ApiChannels.ActiveVoice != null ? ApiChannels.ActiveVoice.Name : "—";
            WrappedLabel(Loc.T("当前回复：", "Current reply: ") + curChatName + Loc.T("   ·   当前语音：", "   ·   current voice: ") + curVoiceName, ModTheme.Hint);
            GUILayout.Space(4f);
            ModTheme.Section(isVoiceTab ? "语音渠道" : "回复渠道");
            for (int i = 0; i < ApiChannels.List.Count; i++) {
                var c = ApiChannels.List[i];
                bool active = isVoiceTab ? (c.Name == ApiChannels.ActiveVoiceName) : (c.Name == ApiChannels.ActiveName);
                GUILayout.BeginHorizontal();
                ModTheme.DrawLabel(active ? "*" : "·", active ? ModTheme.LabelMoss : ModTheme.LabelSmallDim, GUILayout.Width(24f));
                GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
                ModTheme.DrawLabel(c.Name + (active ? Loc.T(isVoiceTab ? "  （语音）" : "  （回复）", isVoiceTab ? "  (voice)" : "  (reply)") : ""), active ? ModTheme.LabelSmall : ModTheme.LabelSmallDim);
                string modelSummary = isVoiceTab
                    ? (string.IsNullOrEmpty(c.AsrModel) ? "未选语音模型" : c.AsrModel)
                    : (string.IsNullOrEmpty(c.Model) ? "未选对话模型" : c.Model);
                ModTheme.DrawLabel(modelSummary + "  ·  " + HostOf(c.BaseUrl), ModTheme.Hint);
                GUILayout.EndVertical();
                if (!active && ModTheme.DrawButton("使用", ModTheme.BtnSmall, GUILayout.Width(60f), GUILayout.Height(30f))) {
                    if (isVoiceTab) {
                        ApiChannels.ActivateVoice(c.Name);
                        Toast(Loc.T("语音已切到 ", "Voice switched to ") + c.Name);
} else {
                        ApiChannels.Activate(c.Name);
                        Toast(Loc.T("回复已切到 ", "Reply switched to ") + c.Name);
                    }
                }
                if (ModTheme.DrawButton("编辑", ModTheme.BtnSmall, GUILayout.Width(60f), GUILayout.Height(30f))) BeginEditChannel(c, false);
                if (ApiChannels.List.Count > 1 && ModTheme.DrawButton("删", ModTheme.BtnSmall, GUILayout.Width(38f), GUILayout.Height(30f))) {
                    string nm = c.Name;
                    ApiChannels.List.RemoveAt(i);
                    if (ApiChannels.ActiveName == nm) ApiChannels.ActiveName = ApiChannels.List[0].Name;
                    if (ApiChannels.ActiveVoiceName == nm) ApiChannels.ActiveVoiceName = ApiChannels.ActiveName;
                    ApiChannels.Apply(ApiChannels.Active);
                    Toast(Loc.T("已删除 ", "Deleted ") + nm);
                    break;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(6f);
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton(isVoiceTab ? "+ 新建语音渠道" : "+ 新建回复渠道", ModTheme.BtnSmall, GUILayout.Height(32f))) BeginEditChannel(NewChannel(), true);
            GUILayout.EndHorizontal();
            if (_apiEdit != null) DrawChannelEditor(isVoiceTab);
            if (brain != null) {
                GUILayout.Space(8f);
                ModTheme.Section("状态");
                GUILayout.BeginHorizontal();
                Rect dr = GUILayoutUtility.GetRect(10f, 20f, GUILayout.Width(10f));
                Color dot = brain.Busy ? ModTheme.Amber : (string.IsNullOrEmpty(brain.LastError) ? ModTheme.Moss : ModTheme.Rust);
                ModTheme.Dot(new Rect(dr.x, dr.y + 6f, 8f, 8f), dot);
                ModTheme.DrawLabel(brain.Busy ? "请求中…" : "空闲", brain.Busy ? ModTheme.LabelAmber : ModTheme.LabelMoss);
                GUILayout.Space(8f);
                ModTheme.DrawLabel($"调用 {brain.Calls} · 失败 {brain.Failures} · 上次 {brain.LastLatency:0.00}s", ModTheme.LabelSmallDim);
                GUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(brain.LastModel)) ModTheme.DrawLabel(Loc.T("上次响应模型  ", "Last response model  ") + brain.LastModel, ModTheme.LabelSmallDim);
                if (!string.IsNullOrEmpty(brain.LastError)) {
                    string err = brain.LastError.Length > 180 ? brain.LastError.Substring(0, 180) + "…" : brain.LastError;
                    GUILayout.Space(2f);
                    WrappedLabel(Loc.T("错误  ", "Error  ") + err, ModTheme.Error);
                }
            }
        }
        private static void DrawChannelEditor(bool isVoiceTab) {
            GUILayout.Space(8f);
            ModTheme.Section(_apiEditIsNew ? (isVoiceTab ? "新建语音渠道" : "新建回复渠道") : (isVoiceTab ? "编辑语音渠道" : "编辑回复渠道"));
            _apiEdit.Name = LabeledInput("名称", "apiName", _apiEdit.Name);
            GUILayout.Space(4f);
            _apiEdit.BaseUrl = LabeledInput("地址", "apiUrl", _apiEdit.BaseUrl);
            GUILayout.Space(4f);
            _apiEdit.ApiKey = LabeledInput("Key", "apiKey", _apiEdit.ApiKey);
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton(ApiChannels.Fetching ? "获取中…" : "获取模型", ModTheme.Btn, GUILayout.Height(32f)) && !ApiChannels.Fetching) ApiChannels.FetchModels(_apiEdit);
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(ApiChannels.FetchError))
                WrappedLabel(Loc.T("获取失败：", "Fetch failed: ") + (ApiChannels.FetchError.Length > 140 ? ApiChannels.FetchError.Substring(0, 140) : ApiChannels.FetchError), ModTheme.Error);
            GUILayout.Space(8f);
            if (!isVoiceTab) {
                ModTheme.DrawLabel(Loc.T("对话模型  ", "Chat model  ") + (string.IsNullOrEmpty(_apiEdit.Model) ? Loc.T("未选", "Not selected") : _apiEdit.Model), ModTheme.LabelSmall);
                GUILayout.Space(4f);
                _apiEdit.Model = LabeledInput("手动填", "apiModel", _apiEdit.Model);
                if (ApiChannels.FetchedModels.Count > 0 && !ApiChannels.Fetching) {
                    GUILayout.Space(4f);
                    ModTheme.DrawLabel("对话模型（单选）：", ModTheme.Hint);
                    float listH = Mathf.Min(220f, ApiChannels.FetchedModels.Count * 22f + 4f);
                    _apiModelsScroll = ModTheme.BeginScroll(listH, _apiModelsScroll, ApiChannels.FetchedModels.Count * 30f + 4f);
                    for (int i = 0; i < ApiChannels.FetchedModels.Count; i++) {
                        string m = ApiChannels.FetchedModels[i];
                        bool sel = m == _apiEdit.Model;
                        if (ModTheme.DrawButton((sel ? "* " : "   ") + m, sel ? ModTheme.BtnOn : ModTheme.BtnSmall, GUILayout.Height(28f), GUILayout.ExpandWidth(true))) {
                            _apiEdit.Model = sel ? "" : m;
                            _apiEdit.FallbackModel = "";
                            _apiEdit.FallbackModel2 = "";
                        }
                    }
                    ModTheme.ClipScreen(_window);
                    ModTheme.EndScroll();
                }
                GUILayout.Space(10f);
                ModTheme.DrawLabel("思考强度", ModTheme.LabelSmallDim);
                GUILayout.Space(2f);
                GUILayout.BeginHorizontal();
                string[] rvals = { "auto", "off", "low", "medium", "high" };
                string[] rlabels = { "自动", "关", "低", "中", "高" };
                for (int i = 0; i < rvals.Length; i++) {
                    bool sel = (_apiEdit.Reasoning ?? "auto") == rvals[i];
                    if (ModTheme.DrawToggle(sel, rlabels[i], ModTheme.Seg, GUILayout.Height(32f), GUILayout.ExpandWidth(true)) && !sel) _apiEdit.Reasoning = rvals[i];
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4f);
                WrappedLabel("自动 = 模型默认（gpt-oss 用 low 保持快）；关 = 尽量不思考（gpt-oss 最低 low，qwen3 用 none，GLM 思考模型关 thinking）；低/中/高 = 对应思考强度。", ModTheme.Hint);
} else {
                ModTheme.DrawLabel(Loc.T("语音识别模型（ASR）  ", "Speech recognition model (ASR)  ") + (string.IsNullOrEmpty(_apiEdit.AsrModel) ? Loc.T("未选", "Not selected") : _apiEdit.AsrModel), ModTheme.LabelSmall);
                GUILayout.Space(4f);
                _apiEdit.AsrModel = LabeledInput("手动填", "apiAsr", _apiEdit.AsrModel);
                if (ApiChannels.FetchedModels.Count > 0 && !ApiChannels.Fetching) {
                    GUILayout.Space(4f);
                    ModTheme.DrawLabel("语音模型（单选，whisper/asr 排前面）：", ModTheme.Hint);
                    var voiceModels = VoiceSorted(ApiChannels.FetchedModels);
                    float listH = Mathf.Min(220f, voiceModels.Count * 22f + 4f);
                    _apiVoiceScroll = ModTheme.BeginScroll(listH, _apiVoiceScroll, voiceModels.Count * 30f + 4f);
                    for (int i = 0; i < voiceModels.Count; i++) {
                        string m = voiceModels[i];
                        bool sel = m == _apiEdit.AsrModel;
                        if (ModTheme.DrawButton((sel ? "* " : "   ") + m, sel ? ModTheme.BtnOn : ModTheme.BtnSmall, GUILayout.Height(28f), GUILayout.ExpandWidth(true)))
                            _apiEdit.AsrModel = sel ? "" : m;
                    }
                    ModTheme.ClipScreen(_window);
                    ModTheme.EndScroll();
                }
                GUILayout.Space(4f);
                WrappedLabel("说明：语音识别（ASR）和语音合成（TTS）将优先使用此处选中的“语音渠道”地址与 Key，与对话回复渠道完全独立。", ModTheme.Hint);
            }
            GUILayout.Space(8f);
            Rect swProxy = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool np = ModTheme.Switch(swProxy, _apiEdit.UseProxy, "走系统代理 / VPN（关闭 = 直连）");
            if (np != _apiEdit.UseProxy) _apiEdit.UseProxy = np;
            GUILayout.Space(10f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("保存渠道", ModTheme.BtnPrimary, GUILayout.Height(36f), GUILayout.ExpandWidth(true))) {
                string name = (_apiEdit.Name ?? "").Trim();
                if (name.Length == 0) name = ApiChannels.DefaultNameFor(_apiEdit.BaseUrl);
                if (_apiEditIsNew && ApiChannels.List.Exists(x => x.Name == name)) name = ApiChannels.UniqueName(name);
                if (!_apiEditIsNew && name != _apiEditOrigName && ApiChannels.List.Exists(x => x.Name == name)) name = ApiChannels.UniqueName(name);
                _apiEdit.Name = name;
                if (!isVoiceTab) {
                    _apiEdit.FallbackModel = "";
                    _apiEdit.FallbackModel2 = "";
                }
                if (_apiEditIsNew) {
                    ApiChannels.List.Add(_apiEdit);
                    if (isVoiceTab) ApiChannels.ApplyVoice(_apiEdit);
                    else ApiChannels.Apply(_apiEdit);
} else {
                    for (int i = 0; i < ApiChannels.List.Count; i++) {
                        if (ApiChannels.List[i].Name == _apiEditOrigName) {
                            ApiChannels.List[i] = _apiEdit;
                            break;
                        }
                    }
                    bool wasChat = ApiChannels.ActiveName == _apiEditOrigName || ApiChannels.ActiveName == _apiEdit.Name;
                    bool wasVoice = ApiChannels.ActiveVoiceName == _apiEditOrigName || ApiChannels.ActiveVoiceName == _apiEdit.Name;
                    if (wasChat) ApiChannels.ActiveName = _apiEdit.Name;
                    if (wasVoice) ApiChannels.ActiveVoiceName = _apiEdit.Name;
                    if (wasChat) ApiChannels.Apply(_apiEdit);
                    if (wasVoice) ApiChannels.ApplyVoice(_apiEdit);
                    if (!wasChat && !wasVoice) ApiChannels.Save();
                }
                _apiEdit = null;
                Toast("渠道已保存");
            }
            GUILayout.Space(8f);
            if (ModTheme.DrawButton("取消", ModTheme.Btn, GUILayout.Width(120f), GUILayout.Height(36f))) _apiEdit = null;
            GUILayout.EndHorizontal();
        }
        private static void DrawDebugPage(CompanionManager mgr) {
            GUILayout.BeginHorizontal();
            Rect swCollide = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool collide = ModTheme.Switch(swCollide, ModConfig.CollideWithPlayer.Value, "与主角碰撞");
            if (collide != ModConfig.CollideWithPlayer.Value) {
                ModConfig.CollideWithPlayer.Value = collide;
                Plugin.SaveConfig();
                if (mgr != null) mgr.Configure();
            }
            GUILayout.Space(8f);
            Rect swOverlay = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool newOverlay = ModTheme.Switch(swOverlay, ModConfig.ShowOverlay.Value, "显示调试信息");
            if (newOverlay != ModConfig.ShowOverlay.Value) { ModConfig.ShowOverlay.Value = newOverlay; Plugin.SaveConfig(); }
            GUILayout.EndHorizontal();
            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("生成测试敌人 (村民)", ModTheme.BtnSmall, GUILayout.Height(34f))) SpawnTestEnemy();
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("跳过开场 / 卡白屏", ModTheme.BtnSmall, GUILayout.Height(34f))) SkipIntro();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("测试倒地", ModTheme.BtnSmall, GUILayout.Height(34f))) {
                var tc = mgr != null ? mgr.Companion : null;
                if (tc == null || !tc.alive || tc.dying) Toast("同伴不在场或已死亡");
                else if (mgr.IsDowned) Toast("同伴已经倒地");
                else { tc.getHit(99999f, null, false, false, false, false, false, true); Toast("已触发倒地（真实伤害路径）"); }
            }
            if (mgr != null && mgr.IsDowned && ModTheme.DrawButton("立即救起", ModTheme.BtnSmall, GUILayout.Height(34f))) mgr.Revive("debug");
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("丢测试物品", ModTheme.BtnSmall, GUILayout.Height(34f))) SpawnTestLoot();
            GUILayout.Space(6f);
            if (ModTheme.DrawButton(_showItemPicker ? "收起物品列表" : "物品列表", ModTheme.BtnSmall, GUILayout.Height(34f))) {
                _showItemPicker = !_showItemPicker;
                if (_showItemPicker) _cachedItemIds = CompanionItemUse.GetAllSpawnableItemIds();
            }
            GUILayout.EndHorizontal();
            if (_showItemPicker) DrawItemPicker(mgr);
            GUILayout.Space(6f);
            ModTheme.DrawLabel("状态动画测试（无需找陷阱/毒雾）", ModTheme.Label);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("测燃烧", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "burn");
            if (ModTheme.DrawButton("测中毒", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "poison");
            if (ModTheme.DrawButton("测毒雾", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "gas");
            if (ModTheme.DrawButton("测流血", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "bleeding");
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("测捕兽夹", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "beartrap");
            if (ModTheme.DrawButton("清除状态", ModTheme.BtnSmall, GUILayout.Height(32f))) TestStatusEffect(mgr, "clear");
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            if (ModTheme.DrawButton("清除黑屏遮罩（卡黑屏时用）", ModTheme.BtnSmall, GUILayout.Height(32f))) ClearBlackOverlay();
            GUILayout.Space(10f);
            ModTheme.Section("界面");
            GUILayout.BeginHorizontal();
            int oldChatSize = ModConfig.ChatFontSize.Value;
            int newChatSize = Mathf.RoundToInt(ModTheme.SliderCell("对话文字大小", oldChatSize, 11f, 28f, "0"));
            GUILayout.Space(14f);
            int oldSubSize = ModConfig.SubtitleFontSize.Value;
            int newSubSize = Mathf.RoundToInt(ModTheme.SliderCell("字幕大小", oldSubSize, 11f, 36f, "0"));
            GUILayout.EndHorizontal();
            if (newChatSize != oldChatSize || newSubSize != oldSubSize) {
                ModConfig.ChatFontSize.Value = newChatSize;
                ModConfig.SubtitleFontSize.Value = newSubSize;
                ModTheme.ApplyTextSizes();
                Plugin.SaveConfig();
            }
        }
        private static void TestStatusEffect(CompanionManager mgr, string kind) {
            var c = mgr != null ? mgr.Companion : null;
            if (c == null || !c.alive || c.dying) {
                Toast("同伴不在场或已死亡");
                return;
            }
            if (kind == "clear") {
                try { if (c.effects != null) c.effects.removeAllEffects(); } catch { }
                c.poisoned = false;
                c.bleeding = false;
                c.immobilised = false;
                c.inBearTrap = false;
                c.startingInBearTrap = false;
                c.endingInBearTrap = false;
                Toast("已清除同伴所有状态");
                return;
            }
            if (mgr.IsDowned) {
                Toast("同伴倒地中，请先救起");
                return;
            }
            try {
                if (kind == "beartrap") {
                    if (!c.inBearTrap) {
                        c.diesOnBeartrap = false;
                        c.inBearTrap = true;
                        c.startingInBearTrap = true;
                        c.endingInBearTrap = false;
                        c.immobilised = true;
                        var trb = c.GetComponent<Rigidbody>();
                        if (trb != null) { trb.velocity = Vector3.zero; trb.angularVelocity = Vector3.zero; }
                        c.getHit(10f, null, false, false, false, false, false, false, false);
                        Toast("已触发捕兽夹状态（再点一次释放）");
} else {
                        c.startingInBearTrap = false;
                        c.endingInBearTrap = true;
                        c.inBearTrap = false;
                        c.immobilised = false;
                        Toast("已解除捕兽夹状态");
                    }
                    return;
                }
                if (c.effects == null) {
                    Toast("同伴缺少 CharacterEffects 组件");
                    return;
                }
                switch (kind) {
                    case "burn":
                        c.effects.activate(CharacterEffectType.burn, 5f, 3f, 0.8f, 0f);
                        Toast("已触发燃烧（5秒）");
                        break;
                    case "poison":
                        c.effects.activate(CharacterEffectType.poison, 6f, 2f, 1f, 0f);
                        Toast("已触发中毒（6秒）");
                        break;
                    case "gas":
                        c.effects.activate(CharacterEffectType.gas, 6f, 2f, 1f, 0f);
                        Toast("已触发毒雾（6秒）");
                        break;
                    case "bleeding":
                        c.effects.activate(CharacterEffectType.bleeding, 6f, 2f, 1f, 0f);
                        Toast("已触发流血（6秒）");
                        break;
                }
} catch (System.Exception e) { Toast(Loc.T("测试状态失败: ", "Status test failed: ") + e.Message); }
        }
        private static void SetLanguage(string lang) {
            ModConfig.Language.Value = lang;
            ModConfig.VoiceLanguage.Value = lang;
            Plugin.SaveConfig();
            var brain = CompanionBrain.Instance;
            if (brain != null) brain.ResetLanguage();
            Toast(lang == "zh" ? "语言：中文" : (lang == "en" ? "Language: English" : "语言：自动"));
        }
        private static void ClearBlackOverlay() {
            try {
                var ui = Singleton<UI>.Instance;
                if (ui != null && (ui.blackScreenTop != null || ui.blackScreen != null)) {
                    if (ui.blackScreenTop != null) ui.tweenBlackScreenTop(new Color(0f, 0f, 0f, 0f), 0.3f);
                    if (ui.blackScreen != null) ui.tweenBlackScreen(new Color(0f, 0f, 0f, 0f), 0.3f);
                    Toast("已清除黑屏遮罩");
} else Toast("找不到黑屏遮罩");
                try {
                    if (ui != null && ui.loadingScreen != null && ui.loadingScreen.activeInHierarchy) {
                        Core.tweenColorInChildren(ui.loadingScreen, new Color(1f, 1f, 1f, 0f), 0.3f);
                        ui.loadingScreen.SetActive(false);
                        Toast("已清除加载遮罩");
                    }
} catch (System.Exception e) { Plugin.Log.LogWarning("[Fix] " + e.Message); }
} catch (System.Exception e) { Toast(Loc.T("清除失败: ", "Clear failed: ") + e.Message); }
        }
        private static void DrawCompanionCard(CompanionManager mgr) {
            GUILayout.BeginVertical(ModTheme.Card);
            if (mgr.Companion == null) {
                GUILayout.BeginHorizontal();
                ModTheme.DrawLabel("状态", ModTheme.LabelDim);
                GUILayout.Space(8f);
                ModTheme.DrawLabel("未生成", ModTheme.Label);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                ModTheme.DrawLabel("按“生成同伴”召唤同伴", ModTheme.Hint);
} else {
                GUILayout.BeginHorizontal();
                string compName = (ModConfig.CompanionName.Value ?? "").Trim();
                if (compName.Length == 0) compName = "Steve";
                ModTheme.DrawLabel(compName, ModTheme.Label, GUILayout.ExpandWidth(true));
                ModTheme.DrawLabel($"{mgr.Companion.health:0} / {mgr.Companion.maxHealth:0}", ModTheme.Value);
                GUILayout.EndHorizontal();
                GUILayout.Space(4f);
                ModTheme.HealthBar(mgr.Companion.health, mgr.Companion.maxHealth);
                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                ModTheme.DrawLabel(mgr.Mode.ToString(), ModTheme.BadgeBlood);
                GUILayout.Space(6f);
                ModTheme.DrawLabel(string.IsNullOrEmpty(mgr.State) ? "-" : mgr.State, ModTheme.Badge);
                GUILayout.FlexibleSpace();
                if (ModTheme.DrawButton("定位", ModTheme.BtnSmall, GUILayout.Width(60f), GUILayout.Height(28f))) {
                    mgr.HighlightCompanion(10f);
                    Toast("已高亮同伴位置");
                }
                GUILayout.Space(6f);
                var brain = CompanionBrain.Instance;
                if (brain != null) {
                    var stage = CompanionBrain.GetTrustStage(brain.Trust);
                    GUIStyle badge = stage == CompanionBrain.TrustStage.Ally ? ModTheme.BadgeMoss
                        : stage == CompanionBrain.TrustStage.Stranger ? ModTheme.BadgeAmber : ModTheme.Badge;
                    ModTheme.DrawLabel(CompanionBrain.TrustStageLabel(stage, !Loc.IsEn) + " " + brain.Trust.ToString("0.00"), badge);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
        private static void DrawNameRow() {
            string cur = (ModConfig.CompanionName.Value ?? "").Trim();
            if (_nameDraft == null || _nameDraftFor != cur) {
                _nameDraft = cur;
                _nameDraftFor = cur;
            }
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel("名字", ModTheme.LabelSmallDim, GUILayout.Width(34f), GUILayout.Height(32f));
            Event e = Event.current;
            bool enter = NameFocused && e != null && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && string.IsNullOrEmpty(Input.compositionString);
            if (enter) e.Use();
            _nameDraft = InputField("compName", _nameDraft, GUILayout.Height(32f), GUILayout.ExpandWidth(true));
            Rect nameRect = GUILayoutUtility.GetLastRect();
            NameFocused = GUI.GetNameOfFocusedControl() == "compName";
            if (NameFocused && e != null && e.type == EventType.MouseDown && !nameRect.Contains(e.mousePosition)) {
                GUI.FocusControl(null);
                NameFocused = false;
            }
            if (ModTheme.DrawButton("改名", ModTheme.BtnSmall, GUILayout.Width(60f), GUILayout.Height(32f)) || enter) {
                ApplyName();
                GUI.FocusControl(null);
                NameFocused = false;
            }
            GUILayout.EndHorizontal();
        }
        private static void ApplyName() {
            string name = (_nameDraft ?? "").Trim();
            if (name.Length == 0) { Toast("名字不能为空"); return; }
            if (name.Length > 16) name = name.Substring(0, 16);
            if (name == (ModConfig.CompanionName.Value ?? "").Trim()) { Toast("名字没变"); return; }
            var brain = CompanionBrain.Instance;
            if (brain != null) {
                if (!brain.Rename(name)) { Toast("这个名字不行"); return; }
} else {
                ModConfig.CompanionName.Value = name;
                Plugin.SaveConfig();
                try {
                    var mgr = CompanionManager.Instance;
                    if (mgr != null && mgr.Companion != null) CompanionInteract.SyncName(mgr.Companion, name);
} catch { }
            }
            _nameDraft = name;
            _nameDraftFor = name;
            Toast(Loc.T("名字已改为 ", "Name changed to ") + name);
        }
        private static void DrawBagSection(CompanionManager mgr) {
            var inv = mgr.CompanionBag;
            GUILayout.BeginHorizontal();
            Rect swLoot = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
            bool loot = ModConfig.AutoLoot != null && ModConfig.AutoLoot.Value;
            bool newLoot = ModTheme.Switch(swLoot, loot, "自动捡东西");
            if (newLoot != loot && ModConfig.AutoLoot != null) {
                ModConfig.AutoLoot.Value = newLoot;
                Plugin.SaveConfig();
                if (!newLoot) mgr.CancelLoot();
            }
            GUILayout.Space(8f);
            if (ModTheme.DrawButton("打开背包", ModTheme.BtnSmall, GUILayout.Width(104f), GUILayout.Height(32f))) {
                Visible = false;
                mgr.OpenCompanionInventory();
            }
            GUILayout.EndHorizontal();
            if (inv == null) {
                ModTheme.DrawLabel("同伴不在场", ModTheme.Hint);
                return;
            }
            int shown = 0;
            for (int i = 0; i < inv.slots.Count; i++) {
                var s = inv.slots[i];
                if (s != null && !InvItemClass.isNull(s.invItem)) shown++;
            }
            bool any = shown > 0;
            bool scroll = shown > 8;
            if (scroll) _bagScroll = ModTheme.BeginScroll(8 * 28f, _bagScroll, inv.slots.Count * 30f + 4f);
            for (int i = 0; i < inv.slots.Count; i++) {
                var slot = inv.slots[i];
                var it = slot != null ? slot.invItem : null;
                if (InvItemClass.isNull(it)) continue;
                GUILayout.BeginHorizontal();
                string nm = CompanionInventory.DisplayName(it.type);
                if (it.baseClass != null && it.baseClass.hasAmmo) {
                    if (it.ammo > 0) nm += " x" + it.ammo;
} else if (it.amount > 1) nm += " x" + it.amount;
                ModTheme.DrawLabel(nm, ModTheme.LabelSmall, GUILayout.ExpandWidth(true), GUILayout.Height(30f));
                if (ModTheme.DrawButton("拿", ModTheme.BtnSmall, GUILayout.Width(40f), GUILayout.Height(30f))) {
                    if (mgr.GiveSlotToPlayer(i)) Toast(Loc.T("已拿取 ", "Took ") + nm);
                    else Toast("背包满了");
                }
                GUILayout.EndHorizontal();
            }
            if (scroll) { ModTheme.ClipScreen(_window); ModTheme.EndScroll(); }
            if (!any) {
                WrappedLabel("背包是空的（它会自动捡地上的东西；让它搜物资会去翻箱子）", ModTheme.Hint);
} else {
                GUILayout.Space(4f);
                if (ModTheme.DrawButton("全部给我", ModTheme.BtnSmall, GUILayout.Height(32f))) {
                    int moved, left;
                    mgr.GiveAllToPlayer(out moved, out left);
                    Toast(moved <= 0 ? Loc.T("没有可拿的东西", "Nothing to take") : (left > 0 ? Loc.T("给了你 ", "Gave you ") + moved + Loc.T(" 件，剩下 ", " items, remaining ") + left + Loc.T(" 件背不下", " items don't fit") : Loc.T("全部拿走了", "Took everything")));
                }
            }
        }
        private static void CyclePrefab(int dir) {
            string cur = ModConfig.CompanionPrefab.Value;
            int idx = System.Array.IndexOf(PrefabCandidates, cur);
            if (idx < 0) idx = 0;
            else idx = (idx + dir + PrefabCandidates.Length) % PrefabCandidates.Length;
            ModConfig.CompanionPrefab.Value = PrefabCandidates[idx];
            CompanionPersistence.Save(CompanionManager.Instance, CompanionBrain.Instance);
        }
        public static void SkipIntro() {
            try {
                if (WorldGenerator.Instance != null && WorldGenerator.Instance.playingIntro) { WorldGenerator.Instance.activatePlayer(); }
} catch (System.Exception e) { Plugin.Log.LogWarning("skip intro failed: " + e.Message); }
            try {
                if (Dreams.Instance != null && Dreams.Instance.currentTransition != null) { Dreams.Instance.currentTransition.skip(); }
} catch (System.Exception e) { Plugin.Log.LogWarning("skip dream failed: " + e.Message); }
        }
        public static void SpawnTestLoot() {
            var p = Player.Instance;
            if (p == null) return;
            var items = new (string id, int amt)[] {
                ("bandages", 2), ("bandages_alcohol", 1), ("wood", 5), ("torch", 1),
                ("flare", 2), ("molotov", 2), ("flashlight", 1), ("flashlight_02", 1),
                ("lantern", 1),
            };
            int ok = 0;
            foreach (var it in items) {
                try {
                    p.spawnDroppedInvItem(new InvItemClass(it.id, 1f, it.amt));
                    ok++;
} catch (System.Exception e) { Plugin.Log.LogWarning("SpawnTestLoot item failed (" + it.id + "): " + e.Message); }
            }
            Toast(Loc.T("已在脚边丢下测试物资 (", "Dropped test supplies at your feet (") + ok + "/" + items.Length + ")");
        }
        private static void DrawItemPicker(CompanionManager mgr) {
            if (_cachedItemIds == null || _cachedItemIds.Count == 0) _cachedItemIds = CompanionItemUse.GetAllSpawnableItemIds();
            var db = Singleton<ItemsDatabase>.Instance;
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel("搜索:", ModTheme.Label, GUILayout.Width(70f));
            _itemPickerQuery = InputField("itemQuery", _itemPickerQuery, GUILayout.Height(28f));
            GUILayout.EndHorizontal();
            GUILayout.Space(3f);
            string[] catKeys = { "all", "use", "throw", "melee", "gun", "light", "other" };
            string[] catLabels = { "全部", "消耗", "投掷", "近战", "枪械", "照明", "其他" };
            GUILayout.BeginHorizontal();
            for (int i = 0; i < catKeys.Length; i++) {
                GUIStyle st = _itemPickerCat == catKeys[i] ? ModTheme.BtnPrimary : ModTheme.BtnSmall;
                if (ModTheme.DrawButton(catLabels[i], st, GUILayout.Height(28f))) _itemPickerCat = catKeys[i];
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            string q = (_itemPickerQuery ?? "").Trim().ToLowerInvariant();
            _itemPickerScroll = ModTheme.BeginScroll(240f, _itemPickerScroll, _cachedItemIds.Count * 30f + 4f);
            int shown = 0;
            for (int i = 0; i < _cachedItemIds.Count; i++) {
                string id = _cachedItemIds[i];
                var bc = db != null ? db.getItem(id, false) : null;
                if (bc == null) continue;
                bool isLight = bc.isFlashlight || bc.lightEmitter != null || bc.lightRadius > 0f;
                string cat = bc.isFirearm ? "gun"
                    : bc.isThrowable ? "throw"
                    : bc.isMelee ? "melee"
                    : isLight ? "light"
                    : bc.useable ? "use"
                    : "other";
                if (_itemPickerCat != "all" && cat != _itemPickerCat) continue;
                string dn = CompanionInventory.DisplayName(id);
                if (q.Length > 0 && !id.ToLowerInvariant().Contains(q) && !dn.ToLowerInvariant().Contains(q)) continue;
                shown++;
                GUILayout.BeginHorizontal();
                string label = dn != id ? (dn + " (" + id + ")") : id;
                ModTheme.DrawLabelShrink(label, ModTheme.Label, GUILayout.ExpandWidth(true));
                if (ModTheme.DrawButton("丢脚边", ModTheme.BtnSmall, GUILayout.Width(64f), GUILayout.Height(28f))) SpawnSingleItem(id, bc, false, mgr);
                if (ModTheme.DrawButton("给同伴", ModTheme.BtnSmall, GUILayout.Width(64f), GUILayout.Height(28f))) SpawnSingleItem(id, bc, true, mgr);
                GUILayout.EndHorizontal();
                if (shown >= 80) {
                    ModTheme.DrawLabel("（仅显示前 80 项，请用搜索或分类缩小范围）", ModTheme.Label);
                    break;
                }
            }
            if (shown == 0) ModTheme.DrawLabel("没有匹配的物品", ModTheme.Label);
                    ModTheme.ClipScreen(_window);
            ModTheme.EndScroll();
        }
        private static void SpawnSingleItem(string id, InvItem bc, bool toCompanion, CompanionManager mgr) {
            try {
                int amt = (bc != null && bc.stackable && bc.maxAmount >= 2) ? Mathf.Min(2, bc.maxAmount) : 1;
                var item = new InvItemClass(id, 1f, amt);
                if (bc != null && bc.isFirearm && bc.hasAmmo) item.ammo = Mathf.Clamp(bc.clipSize > 0 ? bc.clipSize : 2, 0, 99);
                if (toCompanion) {
                    var c = mgr != null ? mgr.Companion : null;
                    if (c == null || c.inventory == null) { Toast("同伴不在场"); return; }
                    bool fit = CompanionInventory.AddItemSafe(c, item, true);
                    try { CompanionInventory.Save(c); } catch { }
                    if (fit) Toast(Loc.T("已给同伴: ", "Gave to companion: ") + CompanionInventory.DisplayName(id));
                    else Toast(Loc.T("同伴背包已满，已掉在同伴脚边: ", "Companion bag is full — dropped at companion's feet: ") + CompanionInventory.DisplayName(id));
} else {
                    var p = Player.Instance;
                    if (p == null) return;
                    p.spawnDroppedInvItem(item);
                    Toast(Loc.T("已丢脚边: ", "Dropped at feet: ") + CompanionInventory.DisplayName(id));
                }
} catch (System.Exception e) {
                Plugin.Log.LogWarning("SpawnSingleItem failed (" + id + "): " + e.Message);
                Toast(Loc.T("生成失败: ", "Spawn failed: ") + id);
            }
        }
        public static void SpawnTestEnemy() {
            if (Player.Instance == null) return;
            try {
                Vector3 ppos = Player.Instance.transform.position;
                Vector3 pos = ppos + new Vector3(3f, 0f, 0f);
                var go = Core.AddPrefab("Characters/Villager", pos, Quaternion.Euler(90f, 0f, 0f), null, true);
                var c = go != null ? go.GetComponent<Character>() : null;
                if (c != null) {
                    c.faction = Faction.villagerPsycho;
                    c.attackPlayer();
                }
} catch (System.Exception e) { Plugin.Log.LogWarning("SpawnTestEnemy failed: " + e.Message); }
        }
    }
}