using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class ModTheme {
        public static readonly Color Inset = new Color32(0x05, 0x05, 0x05, 0xe6);
        public static readonly Color Hairline = new Color32(0x21, 0x21, 0x21, 0xff);
        public static readonly Color HairlineSoft = new Color32(0x1a, 0x1a, 0x1a, 0xff);
        public static readonly Color Bone = new Color32(0xd8, 0xd8, 0xd8, 0xff);
        public static readonly Color BoneDim = new Color32(0x9a, 0x9a, 0x9a, 0xff);
        public static readonly Color BoneFaint = new Color32(0x5e, 0x5e, 0x5e, 0xff);
        public static readonly Color Blood = new Color32(0x95, 0x21, 0x21, 0xff);
        public static readonly Color BloodBright = new Color32(0xb2, 0x3a, 0x32, 0xff);
        public static readonly Color BloodDark = new Color32(0x41, 0x18, 0x18, 0xff);
        public static readonly Color Amber = new Color32(0xc9, 0x8a, 0x3c, 0xff);
        public static readonly Color Moss = new Color32(0x6f, 0x8a, 0x5a, 0xff);
        public static readonly Color Rust = new Color32(0xb2, 0x3a, 0x32, 0xff);
        public const int FontSize = 15;
        public const int FontSizeSmall = 11;
        public const int FontSizeTitle = 20;
        public const int FontSizeSection = 17;
        public const int FontSizeSubtitle = 15;
        public const float Pad = 14f;
        public const float HeaderH = 44f;
        private static bool _ready;
        private static Texture2D _white, _circle, _ring, _grain, _diamond, _barFull, _barEmpty, _knob;
        private static Font _fontBody, _fontMono, _fontNote, _fontTitle;
        public sealed class StyleLook {
            public Texture2D bgNormal, bgHover, bgActive, bgOn;
            public Color textNormal, textHover, textActive, textOn;
            public Vector4 border;
        }
        private static readonly System.Collections.Generic.Dictionary<GUIStyle, StyleLook> _looks = new System.Collections.Generic.Dictionary<GUIStyle, StyleLook>();
        private static bool _native;
        public static bool Native { get { return _native; } }
        public static StyleLook Look(GUIStyle s) {
            StyleLook l;
            if (s != null && _looks.TryGetValue(s, out l)) return l;
            return null;
        }
        private static void HideImGui(params GUIStyle[] styles) {
            foreach (var s in styles) {
                if (s == null) continue;
                var l = new StyleLook();
                l.bgNormal = s.normal.background;
                l.bgHover = s.hover.background;
                l.bgActive = s.active.background;
                l.bgOn = s.onNormal.background;
                l.textNormal = s.normal.textColor;
                l.textHover = s.hover.textColor;
                l.textActive = s.active.textColor;
                l.textOn = s.onNormal.textColor;
                l.border = new Vector4(s.border.left, s.border.right, s.border.top, s.border.bottom);
                _looks[s] = l;
                s.normal.background = null;
                s.hover.background = null;
                s.active.background = null;
                s.focused.background = null;
                s.onNormal.background = null;
                s.onHover.background = null;
                s.onActive.background = null;
                s.onFocused.background = null;
                s.normal.textColor = Color.clear;
                s.hover.textColor = Color.clear;
                s.active.textColor = Color.clear;
                s.focused.textColor = Color.clear;
                s.onNormal.textColor = Color.clear;
                s.onHover.textColor = Color.clear;
                s.onActive.textColor = Color.clear;
                s.onFocused.textColor = Color.clear;
            }
        }
        public static GUIStyle Window, Title, TitleSub, CloseBtn, SectionTitle;
        public static GUIStyle Label, LabelDim, LabelSmall, LabelSmallDim, LabelSmallDimWrap, LabelCenter, LabelAmber, LabelMoss, Value, Hint, HintCenter, Error, EmptyHint, SystemLine, InputPlaceholder;
        public static GUIStyle Btn, BtnSmall, BtnPrimary, BtnOn, Seg;
        public static GUIStyle SwitchLabel, SwitchLabelHover, SliderLabel, SliderValue, Input;
        public static GUIStyle Card, LogBg, PillOn, PillOff, Badge, BadgeBlood, BadgeAmber, BadgeMoss, ToastBg;
        public static GUIStyle BubbleComp, BubblePlayer, SpeakerComp, SpeakerPlayer, BubbleBody;
        public static GUIStyle SubtitleBg, SubtitleSpeaker, SubtitleBody;
        public static void EnsureInit() {
            if (_ready && _white != null) return;
            _ready = true;
            NativeText.EnsureInit();
            _white = Solid(Color.white);
            _circle = Rounded(20, 10, Color.white, Color.clear, 0f);
            _ring = MakeRing(64);
            _grain = MakeGrain(128, 1337);
            _diamond = MakeDiamond(16);
            _fontBody = GameFont.Body ?? MakeFont(new[] { "Tahoma", "SimSun", "NSimSun", "Microsoft YaHei", "Arial" }, FontSize);
            _fontMono = GameFont.Small ?? MakeFont(new[] { "Tahoma", "SimSun", "NSimSun", "Consolas" }, FontSizeSmall);
            _fontNote = _fontBody;
            _fontTitle = GameFont.Title ?? MakeFont(new[] { "Impact", "SimHei", "Microsoft YaHei", "Tahoma" }, FontSizeTitle);
            Texture2D gBtn = GameArt.Get("dw_trade_ui_button", true);
            Texture2D gBtnRed = GameArt.Get("dw_trade_ui_button_red", true);
            Texture2D gKnob = GameArt.Get("slider_button");
            _barFull = GameArt.Get("healthBar_full");
            _barEmpty = GameArt.Get("healthBar_empty");
            _knob = gKnob;
            Texture2D panel = PanelTex(16, new Color(0.024f, 0.024f, 0.024f, 0.97f), new Color(0.129f, 0.129f, 0.129f, 1f), false, false, 11);
            Texture2D card = PanelTex(16, new Color(0.071f, 0.071f, 0.071f, 0.94f), new Color(0.149f, 0.149f, 0.149f, 1f), false, false, 23);
            Texture2D logBg = PanelTex(16, new Color(0.02f, 0.02f, 0.02f, 0.92f), new Color(0.102f, 0.102f, 0.102f, 1f), false, false, 31);
            Texture2D bubbleComp = SideBarTex(new Color(0.071f, 0.071f, 0.071f, 0.95f), new Color(0.72f, 0.72f, 0.72f, 0.95f), true);
            Texture2D bubblePlayer = SideBarTex(new Color(0.10f, 0.063f, 0.063f, 0.95f), new Color(0.584f, 0.129f, 0.129f, 0.95f), false);
            Texture2D subtitleBg = SubtitleStrip(64, 32);
            Texture2D btn = gBtn ?? BtnTex(new Color(0.129f, 0.129f, 0.129f, 0.98f), new Color(0.20f, 0.20f, 0.20f, 1f), true);
            Texture2D btnHover = (gBtn != null ? GameArt.Tint(gBtn, 1.55f) : null) ?? BtnTex(new Color(0.20f, 0.20f, 0.20f, 0.99f), new Color(0.35f, 0.35f, 0.35f, 1f), true);
            Texture2D btnActive = (gBtn != null ? GameArt.Tint(gBtn, 0.8f) : null) ?? BtnTex(new Color(0.09f, 0.09f, 0.09f, 0.99f), new Color(0.35f, 0.35f, 0.35f, 1f), true);
            Texture2D btnPrimary = gBtnRed ?? BtnTex(new Color(0.255f, 0.094f, 0.094f, 0.98f), new Color(0.43f, 0.14f, 0.14f, 1f), true);
            Texture2D btnPrimaryHover = (gBtnRed != null ? GameArt.Tint(gBtnRed, 1.55f) : null) ?? BtnTex(new Color(0.35f, 0.12f, 0.12f, 1f), new Color(0.55f, 0.18f, 0.18f, 1f), true);
            Texture2D btnPrimaryActive = (gBtnRed != null ? GameArt.Tint(gBtnRed, 0.8f) : null) ?? BtnTex(new Color(0.18f, 0.06f, 0.06f, 1f), new Color(0.35f, 0.12f, 0.12f, 1f), true);
            Texture2D segOff = gBtn ?? BtnTex(new Color(0.08f, 0.08f, 0.08f, 0.94f), new Color(0.16f, 0.16f, 0.16f, 1f), false);
            Texture2D segOffHover = (gBtn != null ? GameArt.Tint(gBtn, 1.3f) : null) ?? BtnTex(new Color(0.15f, 0.15f, 0.15f, 0.97f), new Color(0.35f, 0.35f, 0.35f, 1f), false);
            Texture2D inputBg = PanelTex(16, new Color(0.02f, 0.02f, 0.02f, 0.95f), new Color(0.129f, 0.129f, 0.129f, 1f), false, false, 51);
            Texture2D inputFocus = PanelTex(16, new Color(0.03f, 0.03f, 0.03f, 0.97f), new Color(0.584f, 0.129f, 0.129f, 1f), false, false, 53);
            Texture2D closeHover = gBtnRed ?? BtnTex(new Color(0.255f, 0.094f, 0.094f, 0.92f), new Color(0.43f, 0.14f, 0.14f, 1f), false);
            Texture2D badgeNeutral = PanelTex(12, new Color(0.10f, 0.10f, 0.10f, 0.95f), new Color(0.20f, 0.20f, 0.20f, 1f), false, false, 61);
            Texture2D badgeBlood = PanelTex(12, new Color(0.255f, 0.094f, 0.094f, 0.95f), new Color(0.584f, 0.129f, 0.129f, 1f), false, false, 62);
            Texture2D badgeAmber = PanelTex(12, new Color(0.23f, 0.16f, 0.08f, 0.95f), new Color(0.79f, 0.54f, 0.24f, 1f), false, false, 63);
            Texture2D badgeMoss = PanelTex(12, new Color(0.12f, 0.16f, 0.10f, 0.95f), new Color(0.44f, 0.54f, 0.35f, 1f), false, false, 64);
            bool pill = gBtn != null;
            int btnL = pill ? 10 : 4, btnR = pill ? 10 : 4, btnT = pill ? 6 : 4, btnB = pill ? 6 : 4;
            Window = Sliced(panel, 5, new RectOffset(0, 0, 0, 0));
            Window.fontSize = FontSize;
            Window.normal.textColor = Bone;
            Title = Text(FontSizeTitle, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            TitleSub = Text(FontSizeSmall, BoneFaint, FontStyle.Normal, TextAnchor.MiddleRight, _fontMono);
            CloseBtn = ButtonStyle(null, closeHover, closeHover, FontSize, 0, 0, _fontBody, 4, 4, 4, 4);
            CloseBtn.normal.textColor = BoneDim;
            CloseBtn.hover.textColor = Bone;
            CloseBtn.active.textColor = Bone;
            CloseBtn.focused.background = null;
            CloseBtn.padding = new RectOffset(0, 0, 0, 0);
            SectionTitle = Text(FontSizeSection, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            Label = Text(FontSize, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            LabelDim = Text(FontSize, BoneDim, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            LabelSmall = Text(FontSizeSmall, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontMono);
            LabelSmallDim = Text(FontSizeSmall, BoneDim, FontStyle.Normal, TextAnchor.MiddleLeft, _fontMono);
            LabelSmallDimWrap = Text(FontSizeSmall, BoneDim, FontStyle.Normal, TextAnchor.UpperLeft, _fontMono);
            LabelSmallDimWrap.wordWrap = true;
            LabelCenter = Text(FontSizeSmall, Bone, FontStyle.Normal, TextAnchor.MiddleCenter, _fontMono);
            LabelCenter.clipping = TextClipping.Clip;
            LabelAmber = Text(FontSize, Amber, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            LabelMoss = Text(FontSize, Moss, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            Value = Text(FontSizeSmall, Amber, FontStyle.Normal, TextAnchor.MiddleRight, _fontMono);
            Hint = Text(FontSizeSmall, BoneFaint, FontStyle.Normal, TextAnchor.MiddleLeft, _fontMono);
            Hint.wordWrap = true;
            HintCenter = Text(11, BoneFaint, FontStyle.Normal, TextAnchor.MiddleCenter, _fontMono);
            Error = Text(FontSizeSmall, Rust, FontStyle.Normal, TextAnchor.UpperLeft, _fontMono);
            Error.wordWrap = true;
            EmptyHint = Text(FontSizeSmall, BoneFaint, FontStyle.Normal, TextAnchor.UpperCenter, _fontMono);
            EmptyHint.wordWrap = true;
            SystemLine = Text(FontSizeSmall, BoneFaint, FontStyle.Normal, TextAnchor.UpperCenter, _fontMono);
            SystemLine.wordWrap = true;
            InputPlaceholder = Text(FontSize, BoneFaint, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            Btn = ButtonStyle(btn, btnHover, btnActive, FontSize, 10, 5, _fontBody, btnL, btnR, btnT, btnB);
            BtnSmall = ButtonStyle(btn, btnHover, btnActive, FontSize, 8, 4, _fontBody, btnL, btnR, btnT, btnB);
            BtnPrimary = ButtonStyle(btnPrimary, btnPrimaryHover, btnPrimaryActive, FontSize, 12, 5, _fontBody, btnL, btnR, btnT, btnB);
            BtnOn = ButtonStyle(btnPrimary, btnPrimaryHover, btnPrimaryActive, FontSize, 10, 5, _fontBody, btnL, btnR, btnT, btnB);
            Seg = ButtonStyle(segOff, segOffHover, btnActive, FontSize, 8, 4, _fontBody, btnL, btnR, btnT, btnB);
            Seg.normal.textColor = BoneDim;
            Seg.hover.textColor = Bone;
            Seg.onNormal.background = btnPrimary;
            Seg.onNormal.textColor = Bone;
            Seg.onHover.background = btnPrimaryHover;
            Seg.onHover.textColor = Color.white;
            Seg.onActive.background = btnPrimaryActive;
            Seg.onActive.textColor = Bone;
            SwitchLabel = Text(FontSize, BoneDim, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            SwitchLabelHover = Text(FontSize, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            SliderLabel = Text(FontSize, BoneDim, FontStyle.Normal, TextAnchor.MiddleLeft, _fontBody);
            SliderValue = Text(FontSize, Amber, FontStyle.Normal, TextAnchor.MiddleRight, _fontBody);
            Input = new GUIStyle(GUI.skin.textField);
            Input.normal.background = inputBg;
            Input.normal.textColor = Bone;
            Input.hover.background = inputBg;
            Input.hover.textColor = Bone;
            Input.focused.background = inputFocus;
            Input.focused.textColor = Bone;
            Input.active.background = inputFocus;
            Input.active.textColor = Bone;
            Input.border = new RectOffset(4, 4, 4, 4);
            Input.padding = new RectOffset(10, 10, 6, 6);
            Input.margin = new RectOffset(0, 0, 0, 0);
            Input.fontSize = FontSize;
            Input.font = _fontBody;
            Input.contentOffset = ContentOffsetFor(Input);
            Input.alignment = TextAnchor.MiddleLeft;
            Input.clipping = TextClipping.Clip;
            Card = Sliced(card, 5, new RectOffset(10, 10, 8, 8));
            LogBg = Sliced(logBg, 5, new RectOffset(8, 8, 8, 8));
            ToastBg = Sliced(panel, 5, new RectOffset(0, 0, 0, 0));
            PillOn = Sliced(btnPrimary, btnL, new RectOffset(0, 0, 0, 0));
            PillOff = Sliced(segOff, btnL, new RectOffset(0, 0, 0, 0));
            Badge = BadgeStyle(badgeNeutral, BoneDim);
            BadgeBlood = BadgeStyle(badgeBlood, BloodBright);
            BadgeAmber = BadgeStyle(badgeAmber, Amber);
            BadgeMoss = BadgeStyle(badgeMoss, Moss);
            BubbleComp = Sliced(bubbleComp, 6, new RectOffset(13, 10, 7, 7));
            BubblePlayer = Sliced(bubblePlayer, 6, new RectOffset(10, 13, 7, 7));
            SpeakerComp = Text(FontSizeSmall, Bone, FontStyle.Normal, TextAnchor.MiddleLeft, _fontMono);
            SpeakerPlayer = Text(FontSizeSmall, BloodBright, FontStyle.Normal, TextAnchor.MiddleLeft, _fontMono);
            BubbleBody = Text(FontSize, Bone, FontStyle.Normal, TextAnchor.UpperLeft, _fontBody);
            BubbleBody.wordWrap = true;
            BubbleBody.clipping = TextClipping.Clip;
            SubtitleBg = Sliced(subtitleBg, 12, new RectOffset(22, 22, 12, 12));
            SubtitleSpeaker = Text(FontSizeSmall, BoneDim, FontStyle.Normal, TextAnchor.MiddleCenter, _fontMono);
            SubtitleBody = Text(FontSizeSubtitle, Bone, FontStyle.Normal, TextAnchor.UpperCenter, _fontBody);
            SubtitleBody.wordWrap = true;
            _native = NativeText.Available && NativeUI.Ready;
            if (_native) {
                HideImGui(Window, Title, TitleSub, CloseBtn, SectionTitle, Label, LabelDim, LabelSmall, LabelSmallDim, LabelSmallDimWrap,
                    LabelCenter, LabelAmber, LabelMoss, Value, Hint, HintCenter, Error, EmptyHint, SystemLine, InputPlaceholder,
                    Btn, BtnSmall, BtnPrimary, BtnOn, Seg, SwitchLabel, SwitchLabelHover, SliderLabel, SliderValue, Input,
                    Card, LogBg, PillOn, PillOff, Badge, BadgeBlood, BadgeAmber, BadgeMoss, ToastBg,
                    BubbleComp, BubblePlayer, SpeakerComp, SpeakerPlayer, BubbleBody, SubtitleBg, SubtitleSpeaker, SubtitleBody);
            }
            ApplyTextSizes();
        }
        public static void ApplyTextSizes() {
            if (BubbleBody == null) return;
            int chat = Mathf.Clamp(ModConfig.ChatFontSize != null ? ModConfig.ChatFontSize.Value : FontSize, 11, 30);
            int sub = Mathf.Clamp(ModConfig.SubtitleFontSize != null ? ModConfig.SubtitleFontSize.Value : FontSizeSubtitle, 11, 40);
            BubbleBody.fontSize = chat;
            SubtitleBody.fontSize = sub;
        }
        private static Color TextColor(GUIStyle s) {
            var l = Look(s);
            return l != null ? l.textNormal : (s != null ? s.normal.textColor : Color.white);
        }
        public static void DrawRect(Rect r, Color c) {
            if (_native) { NativeUI.Quad(r, _white, c); return; }
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }
        public static void Dot(Rect r, Color c) {
            if (_native) { NativeUI.Quad(r, _circle, c); return; }
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _circle);
            GUI.color = old;
        }
        public static bool MouseOver(Rect window, bool visible) {
            if (!visible) return false;
            Vector3 m = UnityEngine.Input.mousePosition;
            return window.Contains(new Vector2(m.x, Screen.height - m.y));
        }
        public static void DrawGrain(Rect r, float alpha) {
            if (_native || _grain == null) return;
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(r, _grain, new Rect(0f, 0f, r.width / 128f, r.height / 128f), true);
            GUI.color = old;
        }
        public static void ShadowedLabel(Rect r, string text, GUIStyle style) {
            if (style != SubtitleBody && style != SubtitleSpeaker) text = Loc.Tr(text);
            if (NativeText.Available) { NativeText.Label(r, text, style, true, style != null && style.wordWrap ? r.width : 0f, TextColor(style)); return; }
            Color old = GUI.color;
            Color c = style.normal.textColor;
            var shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.85f * c.a);
            GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, shadow);
            GUI.color = old;
            GUI.Label(r, text, style);
        }
        public static float NativeScale(GUIStyle s) { return s != null && s.fontSize > 0 ? s.fontSize / 11f : 2f; }
        public static float NativeBoxH(GUIStyle s) { return 14f * NativeScale(s); }
        public static float MeasureW(string text, GUIStyle style) {
            if (string.IsNullOrEmpty(text)) return 0f;
            if (NativeText.Available) return NativeText.MeasureWidth(text, NativeScale(style), NativeText.UiFont);
            return style.CalcSize(new GUIContent(text)).x;
        }
        public static float MeasureH(string text, GUIStyle style, float width) {
            if (string.IsNullOrEmpty(text)) return 0f;
            if (NativeText.Available) return NativeText.MeasureWrapped(text, width, NativeScale(style), NativeText.UiFont);
            return style.CalcHeight(new GUIContent(text), width);
        }
        public static void DrawLabel(Rect r, string text, GUIStyle style) {
            if (string.IsNullOrEmpty(text)) return;
            if (style != BubbleBody && style != SubtitleBody && style != SubtitleSpeaker && style != SystemLine && style != SpeakerComp && style != SpeakerPlayer) text = Loc.Tr(text);
            if (NativeText.Available) NativeText.Label(r, text, style, false, style != null && style.wordWrap ? r.width : 0f, TextColor(style));
            else GUI.Label(r, text, style);
        }
        public static void DrawLabel(string text, GUIStyle style, params GUILayoutOption[] options) {
            if (string.IsNullOrEmpty(text)) return;
            text = Loc.Tr(text);
            if (!NativeText.Available) { GUILayout.Label(text, style, options); return; }
            float w = NativeText.MeasureWidth(text, NativeScale(style), NativeText.UiFont) + style.padding.left + style.padding.right;
            float h = style.fixedHeight > 0f ? style.fixedHeight : NativeBoxH(style);
            Rect r = GUILayoutUtility.GetRect(w, h, style, options);
            if (_native) {
                var look = Look(style);
                if (look != null && look.bgNormal != null) NativeUI.Quad(r, look.bgNormal, Color.white, look.border);
            } else if (style.normal.background != null) { style.Draw(r, GUIContent.none, false, false, false, false); }
            NativeText.Label(r, text, style, false, 0f, TextColor(style));
        }
        public static void DrawLabelShrink(string text, GUIStyle style, params GUILayoutOption[] options) {
            if (string.IsNullOrEmpty(text)) return;
            text = Loc.Tr(text);
            if (!NativeText.Available) { GUILayout.Label(text, style, options); return; }
            float pad = style.padding.left + style.padding.right;
            float w = NativeText.MeasureWidth(text, NativeScale(style), NativeText.UiFont) + pad;
            float h = style.fixedHeight > 0f ? style.fixedHeight : NativeBoxH(style);
            Rect r = GUILayoutUtility.GetRect(0f, w, h, h, style, options);
            NativeText.Label(r, Ellipsize(text, Mathf.Max(0f, r.width - pad), style), style, false, 0f, TextColor(style));
        }
        public static void DrawLabelWrap(string text, GUIStyle style, float width, params GUILayoutOption[] options) {
            if (string.IsNullOrEmpty(text)) return;
            text = Loc.Tr(text);
            if (!NativeText.Available) { GUILayout.Label(text, style, options); return; }
            float h = NativeText.MeasureWrapped(text, width, NativeScale(style), NativeText.UiFont);
            Rect r = GUILayoutUtility.GetRect(width, h, style, options);
            NativeText.Label(r, text, style, false, width, TextColor(style));
        }
        private static GUILayoutOption[] WithDefaultHeight(GUIStyle style, GUILayoutOption[] options) {
            float h = NativeBoxH(style) + style.padding.top + style.padding.bottom;
            var res = new GUILayoutOption[(options != null ? options.Length : 0) + 1];
            res[0] = GUILayout.Height(h);
            if (options != null) System.Array.Copy(options, 0, res, 1, options.Length);
            return res;
        }
        private static void DrawButtonVisual(Rect r, string text, GUIStyle style) {
            var look = Look(style);
            Event e = Event.current;
            bool hover = e != null && r.Contains(e.mousePosition);
            bool down = hover && UnityEngine.Input.GetMouseButton(0);
            if (look != null) {
                Texture2D bg = down ? look.bgActive : (hover ? look.bgHover : look.bgNormal);
                if (bg != null) NativeUI.Quad(r, bg, Color.white, look.border);
                NativeText.Label(r, text, style, false, 0f, down ? look.textActive : (hover ? look.textHover : look.textNormal));
            } else { NativeText.Label(r, text, style, false, 0f, TextColor(style)); }
        }
        public static bool DrawButton(Rect r, string text, GUIStyle style) {
            text = Loc.Tr(text);
            if (!NativeText.Available) return GUI.Button(r, text, style);
            bool clicked = GUI.Button(r, "", style);
            DrawButtonVisual(r, text, style);
            return clicked;
        }
        public static bool DrawButton(string text, GUIStyle style, params GUILayoutOption[] options) {
            text = Loc.Tr(text);
            if (!NativeText.Available) return GUILayout.Button(text, style, options);
            bool clicked = GUILayout.Button("", style, WithDefaultHeight(style, options));
            Rect r = GUILayoutUtility.GetLastRect();
            DrawButtonVisual(r, text, style);
            return clicked;
        }
        public static bool DrawToggle(bool value, string text, GUIStyle style, params GUILayoutOption[] options) {
            text = Loc.Tr(text);
            if (!NativeText.Available) return GUILayout.Toggle(value, text, style, options);
            bool v = GUILayout.Toggle(value, "", style, WithDefaultHeight(style, options));
            Rect r = GUILayoutUtility.GetLastRect();
            var look = Look(style);
            Event e = Event.current;
            bool hover = e != null && r.Contains(e.mousePosition);
            float wrap = Mathf.Max(0f, r.width - 6f);
            if (look != null) {
                Texture2D bg = value ? look.bgOn : (hover ? look.bgHover : look.bgNormal);
                if (bg != null) NativeUI.Quad(r, bg, Color.white, look.border);
                NativeText.Label(r, text, style, false, wrap, value ? look.textOn : (hover ? look.textHover : look.textNormal));
            } else { NativeText.Label(r, text, style, false, wrap, value ? style.onNormal.textColor : style.normal.textColor); }
            return v;
        }
        public static bool DrawToggleDefault(bool value, string text, float width, params GUILayoutOption[] options) {
            text = Loc.Tr(text);
            if (!NativeText.Available || !_native) return GUILayout.Toggle(value, text, options);
            float textW = Mathf.Max(60f, width - 20f);
            float h = Mathf.Max(NativeBoxH(Label) + 2f, MeasureH(text, LabelDim, textW) + 2f);
            bool v = GUILayout.Toggle(value, "", GUIStyle.none, GUILayout.Height(h), GUILayout.Width(width));
            Rect r = GUILayoutUtility.GetLastRect();
            if (_native) {
                float box = 16f;
                float by = r.y + (Mathf.Min(r.height, NativeBoxH(Label)) - box) * 0.5f;
                DrawRect(new Rect(r.x, by, box, box), value ? BloodBright : BoneFaint);
                DrawRect(new Rect(r.x + 1f, by + 1f, box - 2f, box - 2f), Inset);
                if (value) DrawRect(new Rect(r.x + 4f, by + 4f, box - 8f, box - 8f), Bone);
            }
            NativeText.Label(new Rect(r.x + 20f, r.y, textW, r.height), text, LabelDim, false, textW, TextColor(LabelDim));
            return v;
        }
        public static string Ellipsize(string text, float maxWidth, GUIStyle style) {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return text;
            float scale = NativeScale(style);
            if (NativeText.MeasureWidth(text, scale, NativeText.UiFont) <= maxWidth) return text;
            string s = text;
            while (s.Length > 1 && NativeText.MeasureWidth(s + "…", scale, NativeText.UiFont) > maxWidth) s = s.Substring(0, s.Length - 1);
            return s + "…";
        }
        public struct NativeTextSettings { public Color cursor; public Color selection; }
        public static NativeTextSettings HideNativeCaret() {
            var old = new NativeTextSettings();
            try {
                old.cursor = GUI.skin.settings.cursorColor;
                old.selection = GUI.skin.settings.selectionColor;
                GUI.skin.settings.cursorColor = new Color(0f, 0f, 0f, 0f);
                GUI.skin.settings.selectionColor = new Color(0f, 0f, 0f, 0f);
            } catch { }
            return old;
        }
        public static void RestoreNativeCaret(NativeTextSettings old) {
            try { GUI.skin.settings.cursorColor = old.cursor; GUI.skin.settings.selectionColor = old.selection; } catch { }
        }
        public static void DrawInput(Rect r, string text, bool focused) {
            if (!_native) return;
            var look = Look(Input);
            if (look != null) {
                Texture2D bg = focused ? look.bgActive : look.bgNormal;
                if (bg != null) NativeUI.Quad(r, bg, Color.white, look.border);
            }
            float padX = 10f;
            float maxW = Mathf.Max(0f, r.width - padX * 2f);
            string full = text ?? "";
            string shown = FitText(full, maxW, Input);
            Rect tr = new Rect(r.x + padX, r.y, maxW, r.height);
            float scale = NativeScale(Input);
            int cursor = shown.Length, select = shown.Length;
            if (focused && shown.Length == full.Length) {
                try {
                    var ed = GUIUtility.QueryStateObject(typeof(TextEditor), GUIUtility.keyboardControl) as TextEditor;
                    if (ed != null) {
                        cursor = Mathf.Clamp(ed.cursorIndex, 0, full.Length);
                        select = Mathf.Clamp(ed.selectIndex, 0, full.Length);
                    }
                } catch { }
            }
            if (focused && select != cursor) {
                int a = Mathf.Min(cursor, select), b = Mathf.Max(cursor, select);
                float x0 = r.x + padX + NativeText.MeasureWidth(full.Substring(0, a), scale, NativeText.UiFont);
                float x1 = r.x + padX + NativeText.MeasureWidth(full.Substring(0, b), scale, NativeText.UiFont);
                float sx0 = Mathf.Clamp(x0, r.x + padX, r.xMax - padX);
                float sx1 = Mathf.Clamp(x1, r.x + padX, r.xMax - padX);
                if (sx1 > sx0) DrawRect(new Rect(sx0, r.y + 5f, sx1 - sx0, Mathf.Max(8f, r.height - 10f)), new Color(0.584f, 0.129f, 0.129f, 0.55f));
            }
            NativeText.Label(tr, shown, Input, false, 0f, TextColor(Input));
            if (focused && Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f) {
                float tw = NativeText.MeasureWidth(shown.Substring(0, Mathf.Clamp(cursor, 0, shown.Length)), scale, NativeText.UiFont);
                float cx = Mathf.Min(r.x + padX + tw + 1f, r.xMax - padX - 1f);
                DrawRect(new Rect(cx, r.y + 7f, 1f, Mathf.Max(8f, r.height - 14f)), Bone);
            }
        }
        private static string FitText(string text, float maxWidth, GUIStyle style) {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return text;
            float scale = NativeScale(style);
            if (NativeText.MeasureWidth(text, scale, NativeText.UiFont) <= maxWidth) return text;
            int start = 0;
            while (start < text.Length - 1 && NativeText.MeasureWidth(text.Substring(start), scale, NativeText.UiFont) > maxWidth) start++;
            return text.Substring(start);
        }
        public static void DrawBox(Rect r, GUIStyle style) { DrawBox(r, style, Color.white); }
        public static void DrawBox(Rect r, GUIStyle style, Color tint) {
            if (_native) {
                var look = Look(style);
                if (look != null && look.bgNormal != null) NativeUI.Quad(r, look.bgNormal, tint, look.border);
            } else {
                Color old = GUI.color;
                GUI.color = tint;
                GUI.Box(r, GUIContent.none, style);
                GUI.color = old;
            }
        }
        public static void DrawWindowBg(Rect screenRect) { DrawWindowBg(screenRect, Color.white); }
        public static void DrawWindowBg(Rect screenRect, Color tint) {
            if (!_native) return;
            var look = Look(Window);
            if (look != null && look.bgNormal != null) NativeUI.QuadScreen(screenRect, look.bgNormal, tint, look.border);
        }
        public static void DrawScrollbar(Rect guiRect, float scrollY, float contentH, float viewH) {
            if (!_native || contentH <= viewH + 1f) return;
            DrawRect(guiRect, new Color(0.03f, 0.03f, 0.03f, 0.85f));
            float th = Mathf.Max(24f, guiRect.height * viewH / contentH);
            float ty = guiRect.y + (guiRect.height - th) * Mathf.Clamp01(scrollY / Mathf.Max(1f, contentH - viewH));
            DrawRect(new Rect(guiRect.x + 1f, ty, guiRect.width - 2f, th), new Color(0.38f, 0.38f, 0.38f, 0.95f));
        }
        public static Rect ScreenRect(Rect guiRect) {
            Vector2 sp = GUIUtility.GUIToScreenPoint(new Vector2(guiRect.x, guiRect.y));
            return new Rect(sp.x, sp.y, guiRect.width, guiRect.height);
        }
        public static Vector2 BeginScroll(float height, Vector2 scroll, float contentHeight) {
            Vector2 v = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, GUIStyle.none, GUIStyle.none, GUILayout.Height(height), GUILayout.ExpandWidth(true));
            Rect probe = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true));
            Vector2 sp = GUIUtility.GUIToScreenPoint(new Vector2(probe.x, probe.y));
            ClipScreen(new Rect(sp.x + v.x, sp.y + v.y, probe.width, height));
            GUILayout.BeginVertical(GUILayout.Height(Mathf.Max(1f, contentHeight)), GUILayout.ExpandWidth(true));
            return v;
        }
        public static void EndScroll() {
            GUILayout.EndVertical();
            GUILayout.EndScrollView();
        }
        public static void ClipScreen(Rect screenRect) { if (_native) NativeUI.SetClip(screenRect); }
        public static void ClearClip() { if (_native) NativeUI.ClearClip(); }
        public static bool Header(Rect r, string title, string subtitle) {
            DrawRect(new Rect(r.x + Pad, r.y + 14f, 3f, 16f), Blood);
            DrawLabel(new Rect(r.x + Pad + 11f, r.y + 4f, r.width - Pad * 2f - 48f, 36f), title, Title);
            if (!string.IsNullOrEmpty(subtitle)) DrawLabel(new Rect(r.x + Pad, r.y + 4f, r.width - Pad * 2f - 48f, 36f), subtitle, TitleSub);
            DrawRect(new Rect(r.x + Pad, r.yMax - 1f, r.width - Pad * 2f, 1f), HairlineSoft);
            Rect close = new Rect(r.xMax - Pad - 28f, r.y + 8f, 28f, 28f);
            return DrawButton(close, "X", CloseBtn);
        }
        public static void Section(string title) {
            Rect r = GUILayoutUtility.GetRect(0f, 32f, GUILayout.ExpandWidth(true));
            DrawRect(new Rect(r.x, r.y + 9f, 3f, 15f), Blood);
            DrawLabel(new Rect(r.x + 10f, r.y + 2f, r.width - 10f, 28f), title, SectionTitle);
            DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), HairlineSoft);
        }
        public static bool Switch(Rect r, bool value, string label) {
            Event e = Event.current;
            bool hover = r.Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && e.button == 0 && hover) {
                value = !value;
                e.Use();
            }
            const float trackW = 38f, trackH = 18f, knob = 12f;
            Rect track = new Rect(r.x, r.y + (r.height - trackH) * 0.5f, trackW, trackH);
            DrawRect(track, value ? Blood : new Color(0.098f, 0.098f, 0.098f, 0.97f));
            DrawRect(new Rect(track.x, track.y, track.width, 1f), value ? BloodBright : Hairline);
            DrawRect(new Rect(track.x, track.yMax - 1f, track.width, 1f), value ? BloodDark : new Color(0.03f, 0.03f, 0.03f, 1f));
            DrawRect(new Rect(track.x, track.y, 1f, track.height), value ? BloodBright : Hairline);
            DrawRect(new Rect(track.xMax - 1f, track.y, 1f, track.height), value ? BloodBright : Hairline);
            Rect knobRect = new Rect(value ? track.xMax - knob - 3f : track.x + 3f, track.y + 3f, knob, knob);
            DrawRect(knobRect, value ? Bone : BoneDim);
            DrawRect(new Rect(knobRect.x, knobRect.yMax - 1f, knobRect.width, 1f), new Color(0f, 0f, 0f, 0.45f));
            if (!string.IsNullOrEmpty(label)) DrawLabel(new Rect(track.xMax + 8f, r.y, Mathf.Max(0f, r.xMax - track.xMax - 8f), r.height), label, hover ? SwitchLabelHover : SwitchLabel);
            return value;
        }
        public static float SliderCell(string label, float value, float min, float max, string format) {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.BeginHorizontal();
            DrawLabel(label, SliderLabel);
            GUILayout.FlexibleSpace();
            DrawLabel(value.ToString(format), SliderValue);
            GUILayout.EndHorizontal();
            Rect r = GUILayoutUtility.GetRect(0f, 18f, GUILayout.ExpandWidth(true));
            value = Slider(r, value, min, max);
            GUILayout.EndVertical();
            return value;
        }
        public static float Slider(Rect r, float value, float min, float max) {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            Event e = Event.current;
            const float pad = 8f;
            float usable = Mathf.Max(1f, r.width - pad * 2f);
            switch (e.GetTypeForControl(id)) {
                case EventType.MouseDown:
                    if (e.button == 0 && r.Contains(e.mousePosition)) {
                        GUIUtility.hotControl = id;
                        value = min + Mathf.Clamp01((e.mousePosition.x - r.x - pad) / usable) * (max - min);
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) {
                        value = min + Mathf.Clamp01((e.mousePosition.x - r.x - pad) / usable) * (max - min);
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
            }
            float t = Mathf.Clamp01(Mathf.InverseLerp(min, max, value));
            float cy = r.y + r.height * 0.5f;
            Rect track = new Rect(r.x, cy - 3f, r.width, 6f);
            DrawRect(track, new Color(0.039f, 0.039f, 0.039f, 1f));
            DrawRect(new Rect(track.x, track.y, track.width, 1f), Hairline);
            DrawRect(new Rect(track.x, track.yMax - 1f, track.width, 1f), Hairline);
            DrawRect(new Rect(track.x, track.y, 1f, track.height), Hairline);
            DrawRect(new Rect(track.xMax - 1f, track.y, 1f, track.height), Hairline);
            float fillW = t * usable;
            if (fillW > 1f) {
                DrawRect(new Rect(r.x + pad, cy - 2f, fillW, 4f), Blood);
                DrawRect(new Rect(r.x + pad, cy - 2f, fillW, 1f), new Color(1f, 1f, 1f, 0.12f));
            }
            float kx = r.x + pad + t * usable;
            bool hot = GUIUtility.hotControl == id || r.Contains(e.mousePosition);
            Rect kr = new Rect(kx - 7f, cy - 7f, 14f, 14f);
            if (_native) {
                if (_knob != null) NativeUI.Quad(kr, _knob, hot ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f));
                else NativeUI.Quad(kr, _diamond, hot ? Color.white : Bone);
            } else if (_knob != null) {
                Color old = GUI.color;
                GUI.color = hot ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f);
                GUI.DrawTexture(kr, _knob, ScaleMode.StretchToFill, true);
                GUI.color = old;
            } else {
                Color old = GUI.color;
                GUI.color = hot ? Color.white : Bone;
                GUI.DrawTexture(kr, _diamond, ScaleMode.StretchToFill, true);
                GUI.color = old;
            }
            return value;
        }
        public static void HealthBar(float hp, float maxHp) {
            Rect r = GUILayoutUtility.GetRect(0f, 10f, GUILayout.ExpandWidth(true));
            HealthBar(r, maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f);
        }
        public static void HealthBar(Rect r, float ratio) {
            if (_barEmpty != null) {
                if (_native) NativeUI.Quad(r, _barEmpty, Color.white);
                else GUI.DrawTexture(r, _barEmpty, ScaleMode.StretchToFill, true);
            } else {
                DrawRect(r, new Color(0.078f, 0.078f, 0.078f, 1f));
                DrawRect(new Rect(r.x, r.y, r.width, 1f), new Color(0.035f, 0.035f, 0.035f, 1f));
                DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), new Color(0.035f, 0.035f, 0.035f, 1f));
            }
            float t = Mathf.Clamp01(ratio);
            if (t > 0f) {
                Rect fr = new Rect(r.x, r.y, Mathf.Max(2f, r.width * t), r.height);
                if (_barFull != null) {
                    if (_native) NativeUI.Quad(fr, _barFull, Color.white);
                    else GUI.DrawTexture(fr, _barFull, ScaleMode.StretchToFill, true);
                } else {
                    DrawRect(fr, Blood);
                    DrawRect(new Rect(fr.x, fr.y, fr.width, 1f), new Color(1f, 1f, 1f, 0.14f));
                }
            }
        }
        private static Font MakeFont(string[] names, int size) {
            try {
                var f = Font.CreateDynamicFontFromOSFont(names, size);
                if (f != null) return f;
} catch { }
            return null;
        }
        private static Texture2D Solid(Color c) {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
        private static Texture2D NewTex(int w, int h, FilterMode fm, TextureWrapMode wm) {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.hideFlags = HideFlags.HideAndDontSave;
            t.filterMode = fm;
            t.wrapMode = wm;
            return t;
        }
        private static Texture2D MakeRing(int size) {
            var t = NewTex(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((0.94f - d) * size * 0.5f) * Mathf.Clamp01((d - 0.62f) * size * 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
        private static Texture2D MakeDiamond(int size) {
            var t = NewTex(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Abs(x + 0.5f - half) / half;
                    float dy = Mathf.Abs(y + 0.5f - half) / half;
                    float a = Mathf.Clamp01((0.92f - (dx + dy)) * half * 0.9f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static Texture2D MakeGrain(int size, int seed) {
            var t = NewTex(size, size, FilterMode.Bilinear, TextureWrapMode.Repeat);
            var rnd = new System.Random(seed);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) {
                float g = (float)rnd.NextDouble();
                byte v = (byte)(g * 255f);
                px[i] = new Color32(v, v, v, 255);
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
        private static Texture2D PanelTex(int size, Color fill, Color border, bool topHighlight, bool bottomShadow, int seed) {
            var t = NewTex(size, size, FilterMode.Point, TextureWrapMode.Clamp);
            var rnd = new System.Random(seed);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    Color c = fill;
                    float n = ((float)rnd.NextDouble() - 0.5f) * 0.014f;
                    c.r = Mathf.Clamp01(c.r + n);
                    c.g = Mathf.Clamp01(c.g + n);
                    c.b = Mathf.Clamp01(c.b + n);
                    bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (edge) c = border;
                    else if (topHighlight && y == size - 1) c = new Color(1f, 1f, 1f, 0.07f);
                    else if (bottomShadow && y == 0) c = new Color(0f, 0f, 0f, 0.35f);
                    px[y * size + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static Texture2D BtnTex(Color fill, Color border, bool bevel) {
            const int size = 16;
            var t = NewTex(size, size, FilterMode.Point, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    Color c = fill;
                    bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (edge) c = border;
                    else if (bevel && y == size - 2) c = new Color(1f, 1f, 1f, 0.10f);
                    else if (bevel && y == 1) c = new Color(0f, 0f, 0f, 0.32f);
                    px[y * size + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static Texture2D SideBarTex(Color fill, Color bar, bool left) {
            const int size = 16;
            var t = NewTex(size, size, FilterMode.Point, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    Color c = fill;
                    bool edge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    if (edge) c = new Color(0.85f, 0.85f, 0.85f, 0.10f);
                    if (left && (x == 1 || x == 2)) c = bar;
                    if (!left && (x == size - 2 || x == size - 3)) c = bar;
                    px[y * size + x] = c;
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static Texture2D SubtitleStrip(int w, int h) {
            var t = NewTex(w, h, FilterMode.Bilinear, TextureWrapMode.Clamp);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) {
                float v = (y + 0.5f) / h;
                float vy = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < w; x++) {
                    float u = (x + 0.5f) / w;
                    float ux = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f);
                    float a = 0.62f * vy * ux;
                    px[y * w + x] = new Color(0.012f, 0.012f, 0.012f, a);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static Texture2D Rounded(int size, int radius, Color fill, Color border, float borderWidth) {
            var t = NewTex(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp);
            var px = new Color[size * size];
            float half = size * 0.5f;
            float r = Mathf.Min(radius, half);
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float dx = Mathf.Abs(x + 0.5f - half) - (half - r);
                    float dy = Mathf.Abs(y + 0.5f - half) - (half - r);
                    float d = Mathf.Min(Mathf.Max(dx, dy), 0f) + new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude - r;
                    float outer = Mathf.Clamp01(0.5f - d);
                    float inner = borderWidth > 0f ? Mathf.Clamp01(0.5f - (d + borderWidth)) : outer;
                    float aBorder = borderWidth > 0f ? (outer - inner) * border.a : 0f;
                    float aFill = inner * fill.a;
                    float a = aBorder + aFill;
                    px[y * size + x] = a > 0.0001f
                        ? new Color((border.r * aBorder + fill.r * aFill) / a, (border.g * aBorder + fill.g * aFill) / a, (border.b * aBorder + fill.b * aFill) / a, a)
                        : new Color(fill.r, fill.g, fill.b, 0f);
                }
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
        private static GUIStyle Sliced(Texture2D tex, int border, RectOffset padding) { return Sliced(tex, border, border, border, border, padding); }
        private static GUIStyle Sliced(Texture2D tex, int l, int r, int t, int b, RectOffset padding) {
            var s = new GUIStyle(GUI.skin.box);
            s.normal.background = tex;
            s.hover.background = tex;
            s.active.background = tex;
            s.focused.background = tex;
            s.onNormal.background = tex;
            s.onHover.background = tex;
            s.onActive.background = tex;
            s.onFocused.background = tex;
            s.border = new RectOffset(l, r, t, b);
            s.padding = padding ?? new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            s.stretchWidth = true;
            s.stretchHeight = true;
            return s;
        }
        private static GUIStyle Text(int size, Color color, FontStyle fontStyle, TextAnchor anchor, Font font = null) {
            var s = new GUIStyle(GUI.skin.label);
            s.fontSize = size;
            s.fontStyle = fontStyle;
            s.alignment = anchor;
            s.wordWrap = false;
            s.richText = false;
            s.clipping = TextClipping.Overflow;
            s.normal.textColor = color;
            s.hover.textColor = color;
            s.active.textColor = color;
            s.focused.textColor = color;
            s.normal.background = null;
            s.border = new RectOffset(0, 0, 0, 0);
            s.padding = new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            if (font != null) s.font = font;
            s.contentOffset = ContentOffsetFor(s);
            return s;
        }
        private static GUIStyle ButtonStyle(Texture2D normal, Texture2D hover, Texture2D active, int fontSize, int padX, int padY, Font font = null, int bl = 4, int br = 4, int bt = 4, int bb = 4) {
            var s = new GUIStyle(GUI.skin.button);
            s.normal.background = normal;
            s.normal.textColor = Bone;
            s.hover.background = hover;
            s.hover.textColor = Color.white;
            s.active.background = active;
            s.active.textColor = Bone;
            s.focused.background = normal;
            s.focused.textColor = Bone;
            s.onNormal.background = active;
            s.onNormal.textColor = Bone;
            s.onHover.background = active;
            s.onHover.textColor = Color.white;
            s.onActive.background = active;
            s.onActive.textColor = Bone;
            s.border = new RectOffset(bl, br, bt, bb);
            s.padding = new RectOffset(padX, padX, padY, padY);
            s.margin = new RectOffset(0, 0, 0, 0);
            s.fontSize = fontSize;
            s.fontStyle = FontStyle.Normal;
            s.alignment = TextAnchor.MiddleCenter;
            s.wordWrap = false;
            s.clipping = TextClipping.Clip;
            s.richText = false;
            if (font != null) s.font = font;
            s.contentOffset = ContentOffsetFor(s);
            return s;
        }
        private static float AscentOf(Font f) {
            if (f == null) return 0f;
            if (f == _fontBody) return GameFont.BodyAscent;
            if (f == _fontMono) return GameFont.SmallAscent;
            if (f == _fontTitle) return GameFont.TitleAscent;
            return 0f;
        }
        private static float LineHeightOf(Font f) {
            if (f == null) return 0f;
            if (f == _fontBody) return GameFont.BodyLineHeight;
            if (f == _fontMono) return GameFont.SmallLineHeight;
            if (f == _fontTitle) return GameFont.TitleLineHeight;
            return 0f;
        }
        private static Vector2 ContentOffsetFor(GUIStyle s) {
            float asc = AscentOf(s.font);
            if (asc <= 0f) return Vector2.zero;
            float lh = LineHeightOf(s.font);
            switch (s.alignment) {
                case TextAnchor.UpperLeft:
                case TextAnchor.UpperCenter:
                case TextAnchor.UpperRight:
                    return new Vector2(0f, asc);
                case TextAnchor.MiddleLeft:
                case TextAnchor.MiddleCenter:
                case TextAnchor.MiddleRight:
                    return new Vector2(0f, asc - lh * 0.5f);
                default:
                    return new Vector2(0f, asc - lh);
            }
        }
        private static GUIStyle BadgeStyle(Texture2D tex, Color text) {
            var s = Sliced(tex, 3, new RectOffset(8, 8, 2, 2));
            s.fontSize = FontSizeSmall;
            s.font = _fontMono;
            s.alignment = TextAnchor.MiddleCenter;
            s.fixedHeight = 20f;
            s.stretchWidth = false;
            s.stretchHeight = false;
            s.normal.textColor = text;
            s.contentOffset = ContentOffsetFor(s);
            return s;
        }
    }
}