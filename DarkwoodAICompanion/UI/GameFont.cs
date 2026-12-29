using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class GameFont {
        private static bool _tried;
        private static Font _body, _small, _title;
        public static Font Body { get { Ensure(); return _body; } }
        public static Font Small { get { Ensure(); return _small; } }
        public static Font Title { get { Ensure(); return _title; } }
        public static int BodyAscent, SmallAscent, TitleAscent;
        public static int BodyLineHeight, SmallLineHeight, TitleLineHeight;
        private static int _lastAscent, _lastLineHeight;
        private static void Ensure() {
            if (_tried) return;
            _tried = true;
            try {
                tk2dFontData zh = null, latin = null, title = null;
                foreach (var f in Resources.FindObjectsOfTypeAll<tk2dFontData>()) {
                    if (f == null) continue;
                    string tn = f.material != null && f.material.mainTexture != null ? f.material.mainTexture.name : "";
                    if (f.fontType == tk2dFontData.FontType.tahoma_11px_light_aa_zh || tn == "tahoma_11px_light_AA_zh") zh = f;
                    else if (f.fontType == tk2dFontData.FontType.tahoma_11px_light_aa || tn == "tahoma_11px_light_AA_C") latin = f;
                    else if (tn == "bebas_30px_zh" || tn == "bebasWhite_0_styled") title = f;
                }
                tk2dFontData body = zh ?? latin;
                if (body != null) {
                    _body = Build(body, 2f, 22); BodyAscent = _lastAscent; BodyLineHeight = _lastLineHeight;
                    _small = Build(body, 1f, 11); SmallAscent = _lastAscent; SmallLineHeight = _lastLineHeight;
                }
                if (title != null) { _title = Build(title, 1f, 30); TitleAscent = _lastAscent; TitleLineHeight = _lastLineHeight; }
            } catch (Exception e) { Plugin.Log.LogWarning("[Font] build failed: " + e); }
        }
        private static Font Build(tk2dFontData data, float scale, int styleSize) {
            if (data == null) return null;
            data.InitDictionary();
            var dict = data.charDict;
            if (dict == null || dict.Count == 0) return null;
            Texture tex = data.material != null ? data.material.mainTexture : null;
            if (tex == null) return null;
            var infos = new List<CharacterInfo>(dict.Count);
            int maxTop = 0, minBottom = 0;
            foreach (var kv in dict) {
                var c = kv.Value;
                if (c == null) continue;
                int x0 = Mathf.RoundToInt(c.p0.x * scale);
                int x1 = Mathf.RoundToInt(c.p1.x * scale);
                int yTop = Mathf.RoundToInt(c.p0.y * scale);
                int yBot = Mathf.RoundToInt(c.p1.y * scale);
                if (x1 <= x0 || yTop <= yBot) continue;
                float u0 = Mathf.Min(c.uv0.x, c.uv1.x), u1 = Mathf.Max(c.uv0.x, c.uv1.x);
                float v0 = Mathf.Min(c.uv0.y, c.uv1.y), v1 = Mathf.Max(c.uv0.y, c.uv1.y);
                var ci = new CharacterInfo();
                ci.index = kv.Key;
                ci.advance = Mathf.RoundToInt(c.advance * scale);
                ci.minX = x0;
                ci.maxX = x1;
                ci.minY = yBot;
                ci.maxY = yTop;
                ci.uvBottomLeft = new Vector2(u0, v0);
                ci.uvBottomRight = new Vector2(u1, v0);
                ci.uvTopLeft = new Vector2(u0, v1);
                ci.uvTopRight = new Vector2(u1, v1);
                ci.size = styleSize;
                ci.style = FontStyle.Normal;
                infos.Add(ci);
                if (yTop > maxTop) maxTop = yTop;
                if (yBot < minBottom) minBottom = yBot;
            }
            if (infos.Count == 0) return null;
            int ascent = maxTop;
            int lineH = maxTop - minBottom;
            _lastAscent = ascent;
            _lastLineHeight = lineH;
            var font = new Font();
            font.name = data.name + "_" + scale.ToString("0.#");
            var mat = new Material(Shader.Find("GUI/Text Shader"));
            mat.mainTexture = tex;
            font.material = mat;
            ApplyMetrics(font, styleSize, lineH, ascent);
            font.characterInfo = infos.ToArray();
            CharacterInfo probe;
            bool okEn = font.GetCharacterInfo('A', out probe, 0, FontStyle.Normal);
            if (!okEn) return null;
            return font;
        }
        private static readonly FieldInfo CachedPtrField = typeof(UnityEngine.Object).GetField("m_CachedPtr", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _probed;
        private static int _offSize = -1, _offLine = -1, _offAscent = -1;
        private static bool _sizeFloat;
        private static IntPtr Ptr(UnityEngine.Object o) {
            if (o == null || CachedPtrField == null) return IntPtr.Zero;
            try { return (IntPtr)CachedPtrField.GetValue(o); } catch { return IntPtr.Zero; }
        }
        private static void Probe() {
            if (_probed) return;
            _probed = true;
            try {
                Font a = Font.CreateDynamicFontFromOSFont("Arial", 37);
                Font b = Font.CreateDynamicFontFromOSFont("Arial", 41);
                Font c = Font.CreateDynamicFontFromOSFont("Arial", 43);
                IntPtr pa = Ptr(a), pb = Ptr(b), pc = Ptr(c);
                if (pa == IntPtr.Zero || pb == IntPtr.Zero || pc == IntPtr.Zero) return;
                int la = a.lineHeight, lb = b.lineHeight, lc = c.lineHeight;
                int aa = a.ascent, ab = b.ascent, ac = c.ascent;
                for (int off = 0; off < 0x200; off += 4) {
                    int ia = Marshal.ReadInt32(pa, off), ib = Marshal.ReadInt32(pb, off), ic = Marshal.ReadInt32(pc, off);
                    float fa = BitConverter.ToSingle(BitConverter.GetBytes(ia), 0);
                    float fb = BitConverter.ToSingle(BitConverter.GetBytes(ib), 0);
                    float fc = BitConverter.ToSingle(BitConverter.GetBytes(ic), 0);
                    if (_offSize < 0) {
                        if (ia == 37 && ib == 41 && ic == 43) { _offSize = off; _sizeFloat = false; }
                        else if (Mathf.Abs(fa - 37f) < 0.01f && Mathf.Abs(fb - 41f) < 0.01f && Mathf.Abs(fc - 43f) < 0.01f) { _offSize = off; _sizeFloat = true; }
                    }
                    if (_offLine < 0 && la > 0 && la != lb && lb != lc) {
                        if (ia == la && ib == lb && ic == lc) { _offLine = off; }
                        else if (ia == la - 37 && ib == lb - 41 && ic == lc - 43) { _offLine = off; }
                        else if (Mathf.Abs(fa - la) < 0.01f && Mathf.Abs(fb - lb) < 0.01f && Mathf.Abs(fc - lc) < 0.01f) { _offLine = off; }
                    }
                    if (_offAscent < 0 && aa > 0 && aa != ab && ab != ac) {
                        if (ia == aa && ib == ab && ic == ac) { _offAscent = off; }
                        else if (Mathf.Abs(fa - aa) < 0.01f && Mathf.Abs(fb - ab) < 0.01f && Mathf.Abs(fc - ac) < 0.01f) { _offAscent = off; }
                    }
                }
                UnityEngine.Object.Destroy(a);
                UnityEngine.Object.Destroy(b);
                UnityEngine.Object.Destroy(c);
            } catch (Exception e) { Plugin.Log.LogWarning("[Font] probe failed: " + e.Message); }
        }
        private static void Write(IntPtr p, int off, bool isFloat, float v) {
            if (isFloat) Marshal.WriteInt32(p, off, BitConverter.ToInt32(BitConverter.GetBytes(v), 0));
            else Marshal.WriteInt32(p, off, Mathf.RoundToInt(v));
        }
        private static void ApplyMetrics(Font font, int fontSize, int lineHeight, int ascent) {
            Probe();
            IntPtr p = Ptr(font);
            if (p == IntPtr.Zero) return;
            try {
                if (_offSize >= 0) Write(p, _offSize, _sizeFloat, fontSize);
                if (_offLine < 0 || _offAscent < 0) FindMetricFields(font, p, fontSize);
                if (_offLine >= 0) {
                    if (_lineMode == 1) Write(p, _offLine, true, lineHeight);
                    else if (_lineMode == 2) Write(p, _offLine, true, (float)lineHeight / Mathf.Max(1, fontSize));
                    else if (_lineMode == 3) Write(p, _offLine, true, lineHeight - fontSize);
                    else Write(p, _offLine, false, lineHeight);
                }
                if (_offAscent >= 0) {
                    if (_ascentMode == 1) Write(p, _offAscent, true, ascent);
                    else if (_ascentMode == 2) Write(p, _offAscent, true, (float)ascent / Mathf.Max(1, fontSize));
                    else Write(p, _offAscent, false, ascent);
                }
            } catch (Exception e) { Plugin.Log.LogWarning("[Font] metrics write failed: " + e.Message); }
        }
        private static int _lineMode, _ascentMode;
        private static void FindMetricFields(Font font, IntPtr p, int fontSize) {
            int origLine = font.lineHeight, origAsc = font.ascent;
            for (int off = 56; off < 0x100; off += 4) {
                if (off == _offSize) continue;
                int lo = Marshal.ReadInt32(p, off), hi = Marshal.ReadInt32(p, off + 4);
                int prev = off >= 4 ? Marshal.ReadInt32(p, off - 4) : 0;
                bool ptrLo = lo != 0 && hi >= 0x100 && hi <= 0x7FFF;
                bool ptrHi = prev != 0 && lo >= 0x100 && lo <= 0x7FFF;
                if (ptrLo || ptrHi) continue;
                Marshal.WriteInt32(p, off, 0x41D00000);
                int lhF = font.lineHeight, ascF = font.ascent;
                Marshal.WriteInt32(p, off, 26);
                int lhI = font.lineHeight, ascI = font.ascent;
                Marshal.WriteInt32(p, off, lo);
                if (lhF != origLine) {
                    if (_offLine < 0) {
                        _offLine = off;
                        _lineMode = lhF == 26 ? 1 : (lhF == 26 * fontSize ? 2 : (lhF == fontSize + 26 ? 3 : 1));
                    }
                } else if (lhI != origLine) {
                    if (_offLine < 0) { _offLine = off; _lineMode = 0; }
                }
                if (ascF != origAsc) {
                    if (_offAscent < 0) { _offAscent = off; _ascentMode = ascF == 26 ? 1 : (ascF == 26 * fontSize ? 2 : 1); }
                } else if (ascI != origAsc) {
                    if (_offAscent < 0) { _offAscent = off; _ascentMode = 0; }
                }
            }
        }
    }
}