using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class NativeText {
        private struct Item {
            public string text;
            public Rect rect;
            public Color color;
            public TextAnchor anchor;
            public float scale;
            public bool outline;
            public float wrapWidth;
            public float depth;
        }
        public static bool Available { get; private set; }
        private static bool _tried;
        private static tk2dFontData _fontUi, _fontOutline;
        private static readonly List<Item> _items = new List<Item>();
        private static readonly List<tk2dTextMesh> _pool = new List<tk2dTextMesh>();
        private static readonly List<string> _poolText = new List<string>();
        private static readonly List<Color> _poolColor = new List<Color>();
        private static readonly List<float> _poolScale = new List<float>();
        private static readonly List<TextAnchor> _poolAnchor = new List<TextAnchor>();
        private static readonly List<bool> _poolOutline = new List<bool>();
        private static readonly List<int> _poolMax = new List<int>();
        private static int _used;
        public static tk2dFontData UiFont { get { EnsureInit(); return _fontUi; } }
        public static void EnsureInit() {
            if (_tried) return;
            _tried = true;
            try {
                foreach (var f in Resources.FindObjectsOfTypeAll<tk2dFontData>()) {
                    if (f == null) continue;
                    string tn = f.material != null && f.material.mainTexture != null ? f.material.mainTexture.name : "";
                    if (f.fontType == tk2dFontData.FontType.tahoma_11px_light_aa_zh || tn == "tahoma_11px_light_AA_zh") _fontUi = f;
                    else if (tn == "tahoma_11px_outline_bw_0_zh") _fontOutline = f;
                }
                if (_fontUi == null) {
                    Plugin.Log.LogWarning("[NativeText] UI font (tahoma_11px_light_AA_zh) not found");
                    return;
                }
                if (_fontOutline == null) _fontOutline = _fontUi;
                NativeUI.EnsureInit();
                Available = NativeUI.Ready;
            } catch (System.Exception e) {
                Plugin.Log.LogWarning("[NativeText] init failed: " + e);
                Available = false;
            }
        }
        public static void Label(Rect r, string text, GUIStyle style) { Label(r, text, style, false, 0f, style != null ? style.normal.textColor : Color.white); }
        public static void Label(Rect r, string text, GUIStyle style, Color color) { Label(r, text, style, false, 0f, color); }
        public static void Label(Rect r, string text, GUIStyle style, bool outline, float wrapWidth) { Label(r, text, style, outline, wrapWidth, style != null ? style.normal.textColor : Color.white); }
        public static void Label(Rect r, string text, GUIStyle style, bool outline, float wrapWidth, Color color) {
            if (!Available || string.IsNullOrEmpty(text) || style == null) return;
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint) return;
            Vector2 sp = GUIUtility.GUIToScreenPoint(new Vector2(r.x, r.y));
            var sr = new Rect(sp.x, sp.y, r.width, r.height);
            float scale = style.fontSize > 0 ? style.fontSize / 11f : 2f;
            var font = outline ? _fontOutline : _fontUi;
            string shown = wrapWidth > 0f ? Wrap(text, wrapWidth, scale, font) : text;
            if (!NativeUI.InClipFull(TextBounds(sr, shown, scale, font, style.alignment))) return;
            var it = new Item();
            it.text = text;
            it.rect = sr;
            it.color = color * GUI.color;
            it.anchor = style.alignment;
            it.scale = scale;
            it.outline = outline;
            it.wrapWidth = wrapWidth;
            it.depth = NativeUI.NextDepth();
            _items.Add(it);
        }
        private static Rect TextBounds(Rect r, string text, float scale, tk2dFontData font, TextAnchor anchor) {
            float w = MeasureWidth(text, scale, font);
            int lines = 1;
            for (int i = 0; i < text.Length; i++) if (text[i] == '\n') lines++;
            float h = lines * 11f * scale + 3f * scale;
            float x;
            switch (anchor) {
                case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter:
                    x = r.x + (r.width - w) * 0.5f; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight:
                    x = r.xMax - w; break;
                default:
                    x = r.x; break;
            }
            float y;
            switch (anchor) {
                case TextAnchor.MiddleLeft: case TextAnchor.MiddleCenter: case TextAnchor.MiddleRight:
                    y = r.y + (r.height - h) * 0.5f; break;
                case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight:
                    y = r.yMax - h; break;
                default:
                    y = r.y; break;
            }
            return new Rect(x, y, w, h);
        }
        public static void Clear() { _items.Clear(); }
        private static float Advance(char c, float scale, tk2dFontData font) {
            if (font != null) {
                font.InitDictionary();
                if (font.charDict != null) {
                    tk2dFontChar fc;
                    if (font.charDict.TryGetValue(c, out fc) && fc != null) return fc.advance * scale;
                }
            }
            return 12f * scale;
        }
        public static string Wrap(string text, float maxWidth, float scale, tk2dFontData font) {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return text;
            var sb = new System.Text.StringBuilder(text.Length + 8);
            float x = 0f;
            int lastBreak = -1;
            for (int i = 0; i < text.Length; i++) {
                char c = text[i];
                if (c == '\n') { sb.Append(c); x = 0f; lastBreak = -1; continue; }
                float adv = Advance(c, scale, font);
                if (x + adv > maxWidth && x > 0f) {
                    if (c == ' ' || c == '\u3000') { sb.Append('\n'); x = 0f; lastBreak = -1; continue; }
                    if (lastBreak >= 0 && lastBreak < sb.Length - 1 && c < 0x2E80) {
                        sb.Insert(lastBreak + 1, '\n');
                        x = 0f;
                        for (int k = lastBreak + 2; k < sb.Length; k++) x += Advance(sb[k], scale, font);
                        lastBreak = -1;
                    } else {
                        sb.Append('\n');
                        x = 0f;
                        lastBreak = -1;
                    }
                }
                sb.Append(c);
                x += adv;
                if (c == ' ') lastBreak = sb.Length - 1;
            }
            return sb.ToString();
        }
        public static float MeasureWrapped(string text, float maxWidth, float scale, tk2dFontData font) {
            if (string.IsNullOrEmpty(text)) return 0f;
            string w = Wrap(text, maxWidth, scale, font);
            int lines = 1;
            for (int i = 0; i < w.Length; i++) if (w[i] == '\n') lines++;
            return lines * 11f * scale + 3f * scale;
        }
        public static float MeasureWidth(string text, float scale, tk2dFontData font) {
            if (string.IsNullOrEmpty(text)) return 0f;
            float w = 0f, max = 0f;
            for (int i = 0; i < text.Length; i++) {
                if (text[i] == '\n') { if (w > max) max = w; w = 0f; continue; }
                w += Advance(text[i], scale, font);
            }
            return Mathf.Max(w, max);
        }
        private static tk2dTextMesh GetMesh(int index) {
            while (_pool.Count <= index) {
                var go = new GameObject("t" + _pool.Count);
                go.layer = NativeUI.Layer;
                go.transform.SetParent(NativeUI.Root, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var tm = go.AddComponent<tk2dTextMesh>();
                tm.formatting = false;
                tm.wordWrapWidth = 0;
                tm.inlineStyling = false;
                tm.kerning = false;
                tm.maxChars = 8;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) {
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.sortingOrder = 0;
                }
                _pool.Add(tm);
                _poolText.Add(null);
                _poolColor.Add(new Color(-1f, -1f, -1f, -1f));
                _poolScale.Add(-1f);
                _poolAnchor.Add(TextAnchor.UpperLeft);
                _poolOutline.Add(false);
                _poolMax.Add(0);
            }
            return _pool[index];
        }
        public static void Flush() {
            if (!Available) return;
            if (NativeUI.Root == null) { Available = false; return; }
            int w = Screen.width, h = Screen.height;
            _used = 0;
            for (int i = 0; i < _items.Count; i++) {
                var it = _items[i];
                if (string.IsNullOrEmpty(it.text)) continue;
                var font = it.outline ? _fontOutline : _fontUi;
                string text = it.wrapWidth > 0f ? Wrap(it.text, it.wrapWidth, it.scale, font) : it.text;
                var tm = GetMesh(_used);
                var go = tm.gameObject;
                if (!go.activeSelf) go.SetActive(true);
                bool dirty = false;
                if (_poolText[_used] != text) { _poolText[_used] = text; dirty = true; }
                if (_poolColor[_used] != it.color) { _poolColor[_used] = it.color; dirty = true; }
                if (_poolScale[_used] != it.scale) { _poolScale[_used] = it.scale; dirty = true; }
                if (_poolAnchor[_used] != it.anchor) { _poolAnchor[_used] = it.anchor; dirty = true; }
                if (_poolOutline[_used] != it.outline) { _poolOutline[_used] = it.outline; dirty = true; }
                int need = text.Length + 2;
                if (_poolMax[_used] < need) { _poolMax[_used] = need; dirty = true; }
                if (dirty) {
                    tm.font = font;
                    tm.maxChars = _poolMax[_used];
                    tm.text = text;
                    tm.color = it.color;
                    tm.anchor = it.anchor;
                    tm.scale = new Vector3(it.scale, it.scale, it.scale);
                    tm.ForceBuild();
                }
                float px, py;
                switch (it.anchor) {
                    case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter:
                        px = it.rect.x + it.rect.width * 0.5f; break;
                    case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight:
                        px = it.rect.xMax; break;
                    default:
                        px = it.rect.x; break;
                }
                switch (it.anchor) {
                    case TextAnchor.MiddleLeft: case TextAnchor.MiddleCenter: case TextAnchor.MiddleRight:
                        py = it.rect.y + it.rect.height * 0.5f; break;
                    case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight:
                        py = it.rect.yMax; break;
                    default:
                        py = it.rect.y; break;
                }
                go.transform.position = new Vector3(px, NativeUI.BaseY + it.depth, h - py);
                _used++;
            }
            for (int i = _used; i < _pool.Count; i++) { if (_pool[i] != null && _pool[i].gameObject.activeSelf) _pool[i].gameObject.SetActive(false); }
            _items.Clear();
        }
    }
}