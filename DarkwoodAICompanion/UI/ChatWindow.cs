using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class ChatWindow {
        private enum Speaker { Player, Companion, System }
        private struct Message {
            public Speaker Who;
            public string Name;
            public string Text;
        }
        private const float WindowW = 460f;
        private const float LogPad = 6f;
        private const float LogH = 210f;
        private const float WindowH = 320f;
        public static bool Visible;
        public static bool InputFocused;
        private static string _input = "";
        private static Vector2 _scroll;
        private static bool _stickBottom = true;
        private static Rect _window = new Rect(24f, 300f, WindowW, WindowH);
        private static bool _positioned;
        private static float _openedAt;
        private static string _subtitle = "";
        private static float _subtitleUntil;
        private static bool _focusRequested;
        private static bool _releaseFocus;
        private static Rect _fieldRect;
        private static readonly List<Message> _messages = new List<Message>();
        public static bool MouseOver => ModTheme.MouseOver(_window, Visible);
        internal static void ResetHistory() {
            _messages.Clear();
            _input = _subtitle = "";
            _subtitleUntil = 0f;
            _focusRequested = false;
            _releaseFocus = Visible || InputFocused;
            Visible = InputFocused = false;
            _stickBottom = true;
            _scroll = default;
        }
        public static void ShowSubtitle(string text) {
            _subtitle = text;
            _subtitleUntil = Time.unscaledTime + 6f;
        }
        public static void AddLine(string line) {
            Speaker who;
            string name, text;
            ParseLine(line, out who, out name, out text);
            _messages.Add(new Message { Who = who, Name = name, Text = text });
            while (_messages.Count > 60) _messages.RemoveAt(0);
            _stickBottom = true;
            _scroll.y = float.MaxValue;
        }
        public static void SendCurrent() {
            if (string.IsNullOrWhiteSpace(_input)) return;
            string text = _input.Trim();
            _input = "";
            AddLine("你: " + text);
            if (Brain.CompanionBrain.Instance != null) Brain.CompanionBrain.Instance.OnPlayerMessage(text);
            if (VoiceChat.PushToTalkMode) _releaseFocus = true;
            else _focusRequested = true;
        }
        public static void Toggle() {
            Visible = !Visible;
            if (Visible) {
                _openedAt = Time.unscaledTime;
                _focusRequested = !VoiceChat.PushToTalkMode;
                _stickBottom = true;
                _scroll.y = float.MaxValue;
} else {
                InputFocused = false;
                _releaseFocus = true;
            }
        }
        public static void Open() {
            if (!Visible) Toggle();
            else {
                _openedAt = Time.unscaledTime;
                _focusRequested = !VoiceChat.PushToTalkMode;
                _stickBottom = true;
                _scroll.y = float.MaxValue;
            }
        }
        public static void Close() {
            if (!Visible) return;
            Visible = false;
            InputFocused = false;
            _releaseFocus = true;
            try {
                if (Controller.Instance != null && Player.Instance != null) Controller.Instance.forbidInputs(0.12f);
} catch { }
        }
        public static void Draw() {
            ModTheme.EnsureInit();
            DrawSubtitle();
            if (!Visible) {
                if (InputFocused || _releaseFocus) {
                    InputFocused = false;
                    _releaseFocus = false;
                    GUI.FocusControl(null);
                }
                return;
            }
            if (!_positioned) {
                _positioned = true;
                _window = new Rect(24f, Mathf.Max(24f, Screen.height - WindowH - 24f), WindowW, WindowH);
            }
            _window.x = Mathf.Clamp(_window.x, 0f, Mathf.Max(0f, Screen.width - _window.width));
            _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, Screen.height - 48f));
            if (Time.unscaledTime - _openedAt > 0.15f && Input.GetMouseButtonDown(0)) {
                Vector3 m = Input.mousePosition;
                Vector2 gm = new Vector2(m.x, Screen.height - m.y);
                if (!_window.Contains(gm)) {
                    Close();
                    return;
                }
            }
            _window = GUILayout.Window(0x0DA4C002, _window, DrawWindow, GUIContent.none, ModTheme.Window, GUILayout.Width(WindowW));
        }
        private static void ParseLine(string line, out Speaker who, out string name, out string text) {
            who = Speaker.System;
            name = "";
            text = line ?? "";
            int idx = text.IndexOf(": ", System.StringComparison.Ordinal);
            if (idx < 0) idx = text.IndexOf('：');
            if (idx <= 0) return;
            string sp = text.Substring(0, idx).Trim();
            string body = text.Substring(idx + 1).TrimStart(' ', '：');
            if (sp == "你" || sp == "玩家" || string.Equals(sp, "You", System.StringComparison.OrdinalIgnoreCase) || string.Equals(sp, "Player", System.StringComparison.OrdinalIgnoreCase)) {
                who = Speaker.Player;
                name = "你";
                text = body;
} else {
                who = Speaker.Companion;
                name = sp;
                text = body;
            }
        }
        private static void DrawSubtitle() {
            if (Time.unscaledTime >= _subtitleUntil || string.IsNullOrEmpty(_subtitle)) return;
            Speaker who;
            string name, text;
            ParseLine(_subtitle, out who, out name, out text);
            if (string.IsNullOrEmpty(text)) return;
            const float padX = 22f, padY = 12f;
            float maxW = Mathf.Min(760f, Screen.width - 80f);
            float maxTextW = maxW - padX * 2f;
            float natural = ModTheme.MeasureW(text, ModTheme.SubtitleBody);
            float nameW = string.IsNullOrEmpty(name) ? 0f : ModTheme.MeasureW(name, ModTheme.SubtitleSpeaker);
            float textW = Mathf.Clamp(Mathf.Max(natural, nameW) + 2f, 60f, maxTextW);
            float bodyH = ModTheme.MeasureH(text, ModTheme.SubtitleBody, textW) + 2f;
            float nameH = string.IsNullOrEmpty(name) ? 0f : Mathf.Max(20f, ModTheme.NativeBoxH(ModTheme.SubtitleSpeaker) + 4f);
            float boxW = textW + padX * 2f;
            float boxH = bodyH + nameH + padY * 2f;
            float x = (Screen.width - boxW) * 0.5f;
            float y = Screen.height - 96f - boxH;
            float alpha = Mathf.Clamp01((_subtitleUntil - Time.unscaledTime) / 0.7f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            ModTheme.DrawBox(new Rect(x, y, boxW, boxH), ModTheme.SubtitleBg);
            float ty = y + padY;
            if (nameH > 0f) {
                ModTheme.ShadowedLabel(new Rect(x + padX, ty, textW, nameH), name, ModTheme.SubtitleSpeaker);
                ty += nameH;
            }
            ModTheme.ShadowedLabel(new Rect(x + padX, ty, textW, bodyH), text, ModTheme.SubtitleBody);
            GUI.color = old;
        }
        private static void DrawWindow(int id) {
            ModTheme.DrawWindowBg(_window, new Color(1f, 1f, 1f, 0.3f));
            ModTheme.ClipScreen(_window);
            var openEv = Event.current;
            if (openEv != null && Time.unscaledTime - _openedAt < 0.12f && (openEv.type == EventType.KeyDown || openEv.type == EventType.KeyUp)) { openEv.Use(); }
            ModTheme.DrawGrain(new Rect(0f, 0f, 4000f, 4000f), 0.05f);
            Rect header = GUILayoutUtility.GetRect(0f, ModTheme.HeaderH, GUILayout.ExpandWidth(true));
            var brain = Brain.CompanionBrain.Instance;
            string sub = brain != null && brain.WillSpeak ? "思考中…" : "Enter 发送";
            if (ModTheme.Header(header, "AI 同伴 · 对话", sub)) {
                Visible = false;
                return;
            }
            float innerW = _window.width - ModTheme.Pad * 2f;
            float sendW = 64f;
            float gap = 6f;
            float inputY = _window.height - (ModTheme.Pad - 2f) - 34f;
            Rect fieldRect = new Rect(ModTheme.Pad, inputY, innerW - sendW - gap, 34f);
            Rect sendRect = new Rect(fieldRect.xMax + gap, inputY, sendW, 34f);
            _fieldRect = fieldRect;
            GUI.SetNextControlName("chatInput");
            var oldCursor = ModTheme.HideNativeCaret();
            _input = GUI.TextField(fieldRect, _input, ModTheme.Input);
            ModTheme.RestoreNativeCaret(oldCursor);
            InputFocused = GUI.GetNameOfFocusedControl() == "chatInput";
            ModTheme.DrawInput(fieldRect, _input, InputFocused);
            if (string.IsNullOrEmpty(_input) && !InputFocused)
                ModTheme.DrawLabel(new Rect(fieldRect.x + 10f, fieldRect.y, fieldRect.width - 20f, fieldRect.height), "说点什么…（Enter 发送）", ModTheme.InputPlaceholder);
            bool send = ModTheme.DrawButton(sendRect, "发送", ModTheme.BtnPrimary);
            GUILayout.BeginHorizontal();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            Rect logRect = new Rect(ModTheme.Pad, ModTheme.HeaderH, _window.width - ModTheme.Pad * 2f, LogH);
            Rect logScreen = ModTheme.ScreenRect(logRect);
            GUILayout.BeginVertical(ModTheme.LogBg, GUILayout.Height(LogH));
            var se = Event.current;
            if (se != null && se.type == EventType.ScrollWheel && logRect.Contains(se.mousePosition)) {
                if (se.delta.y < 0f) _stickBottom = false;
                else if (se.delta.y > 0f) _stickBottom = true;
            }
            if (_stickBottom) _scroll.y = float.MaxValue;
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none, GUILayout.ExpandHeight(true));
            ModTheme.ClipScreen(logScreen);
            DrawMessages();
            GUILayout.EndScrollView();
            ModTheme.ClipScreen(_window);
            GUILayout.EndVertical();
            GUILayout.Space(5f);
            DrawVoiceRow();
            GUILayout.Space(39f);
            var e = Event.current;
            if (_focusRequested && e != null && e.type == EventType.Repaint) {
                GUI.FocusControl("chatInput");
                _focusRequested = false;
            }
            if (_releaseFocus && e != null && e.type == EventType.Repaint) {
                GUI.FocusControl(null);
                _releaseFocus = false;
            }
            if (send) SendCurrent();
            if (e != null && e.type == EventType.MouseDown) {
                Vector2 mp = new Vector2(e.mousePosition.x, e.mousePosition.y);
                if (_fieldRect.Contains(mp)) {
                    _focusRequested = true;
} else if (logRect.Contains(mp)) { _releaseFocus = true;
} else if (!new Rect(0f, 0f, _window.width, _window.height).Contains(mp)) { Close(); }
            }
            GUILayout.EndVertical();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.EndHorizontal();
            GUILayout.Space(ModTheme.Pad - 2f);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, ModTheme.HeaderH));
        }
        private static void DrawVoiceRow() {
            string st = VoiceChat.Status ?? "off";
            bool enabled = ModConfig.VoiceEnabled != null && ModConfig.VoiceEnabled.Value;
            bool ptt = ModConfig.VoicePushToTalk != null && ModConfig.VoicePushToTalk.Value;
            string label;
            Color dot;
            if (!enabled && !ptt) {
                label = "语音：关";
                dot = ModTheme.BoneFaint;
} else if (st == "no mic") {
                label = "语音：没找到麦克风";
                dot = ModTheme.Rust;
} else if (st == "hearing…") {
                label = "语音：听到声音…";
                dot = ModTheme.Amber;
} else if (st == "recognizing…") {
                label = "语音：识别中…";
                dot = ModTheme.Amber;
} else if (st == "speaking…") {
                label = "语音：朗读中…";
                dot = ModTheme.BoneDim;
} else if (st == "paused") {
                label = "语音：暂停";
                dot = ModTheme.BoneFaint;
} else if (st == "listening (hold)") {
                label = "语音：正在听…";
                dot = ModTheme.Moss;
} else if (st == "push-to-talk") {
                label = Loc.T("语音：按住 ", "Voice: hold ") + (ModConfig.VoiceKey != null ? ModConfig.VoiceKey.Value : "V") + Loc.T(" 说话", " to talk");
                dot = ModTheme.BoneFaint;
} else if (st == "listening") {
                label = "语音：监听中";
                dot = ModTheme.Moss;
} else {
                label = "语音：" + st;
                dot = ModTheme.BoneFaint;
            }
            Rect r = GUILayoutUtility.GetRect(0f, 16f, GUILayout.ExpandWidth(true));
            bool live = st == "hearing…" || st == "listening (hold)";
            float pulse = live ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            ModTheme.DrawRect(new Rect(r.x + 2f, r.y + 5f, 6f, 6f), new Color(dot.r, dot.g, dot.b, dot.a * pulse));
            ModTheme.DrawLabel(new Rect(r.x + 14f, r.y, r.width - 14f, 16f), label, ModTheme.Hint);
        }
        private static void DrawMessages() {
            if (_messages.Count == 0) {
                GUILayout.Space(14f);
                ModTheme.DrawLabelWrap("还没有对话。\n按 Enter 发送，或等同伴先开口。", ModTheme.EmptyHint, WindowW - ModTheme.Pad * 2f - LogPad * 2f, GUILayout.ExpandWidth(true));
                return;
            }
            float innerW = WindowW - ModTheme.Pad * 2f - LogPad * 2f;
            float maxBubbleW = Mathf.Min(360f, innerW * 0.86f);
            for (int i = 0; i < _messages.Count; i++) DrawMessage(_messages[i], innerW, maxBubbleW);
            var brain = Brain.CompanionBrain.Instance;
            if (brain != null && brain.WillSpeak) {
                string nm = (ModConfig.CompanionName.Value ?? "").Trim();
                if (nm.Length == 0) nm = "Steve";
                float w = innerW - 24f;
                Rect r = GUILayoutUtility.GetRect(0f, 26f, GUILayout.ExpandWidth(true));
                ModTheme.DrawLabel(new Rect(r.x + 12f, r.y + 4f, w, 20f), nm + Loc.T(" 正在琢磨…", " is thinking…"), ModTheme.SystemLine);
            }
            GUILayout.Space(4f);
        }
        private static void DrawMessage(Message m, float innerW, float maxBubbleW) {
            if (m.Who == Speaker.System) {
                float w = innerW - 24f;
                float h = ModTheme.MeasureH(m.Text, ModTheme.SystemLine, w) + 2f;
                Rect r = GUILayoutUtility.GetRect(0f, h + 10f, GUILayout.ExpandWidth(true));
                ModTheme.DrawLabel(new Rect(r.x + 12f, r.y + 4f, w, h), m.Text, ModTheme.SystemLine);
                return;
            }
            bool player = m.Who == Speaker.Player;
            const float padX = 9f, padY = 6f;
            float nameH = Mathf.Max(16f, ModTheme.NativeBoxH(ModTheme.SpeakerComp) + 2f);
            float maxTextW = maxBubbleW - padX * 2f;
            float natural = ModTheme.MeasureW(m.Text, ModTheme.BubbleBody);
            float textW = Mathf.Clamp(natural + 2f, 24f, maxTextW);
            float textH = ModTheme.MeasureH(m.Text, ModTheme.BubbleBody, textW) + 2f;
            float bubbleW = textW + padX * 2f;
            float bubbleH = nameH + textH + padY * 2f + 1f;
            Rect row = GUILayoutUtility.GetRect(0f, bubbleH + 8f, GUILayout.ExpandWidth(true));
            float bx = player ? row.xMax - bubbleW : row.x;
            ModTheme.DrawBox(new Rect(bx, row.y, bubbleW, bubbleH), player ? ModTheme.BubblePlayer : ModTheme.BubbleComp);
            ModTheme.DrawLabel(new Rect(bx + padX, row.y + padY - 2f, bubbleW - padX * 2f, nameH), m.Name, player ? ModTheme.SpeakerPlayer : ModTheme.SpeakerComp);
            ModTheme.DrawLabel(new Rect(bx + padX, row.y + padY + nameH - 1f, textW, textH), m.Text, ModTheme.BubbleBody);
        }
    }
}