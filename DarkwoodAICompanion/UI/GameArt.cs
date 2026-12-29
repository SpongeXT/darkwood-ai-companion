using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class GameArt {
        private static readonly Dictionary<string, Texture2D> _cache = new Dictionary<string, Texture2D>();
        private static readonly HashSet<string> _missing = new HashSet<string>();
        private static List<tk2dSpriteCollectionData> _collections;
        private static bool _scanned;
        public static Texture2D Get(string spriteName, bool rotate90 = false) {
            string key = rotate90 ? spriteName + "@90" : spriteName;
            Texture2D cached;
            if (_cache.TryGetValue(key, out cached)) return cached;
            if (_missing.Contains(key)) return null;
            Texture2D tex = Extract(spriteName, rotate90);
            if (tex != null) _cache[key] = tex;
            else _missing.Add(key);
            return tex;
        }
        public static Texture2D Tint(Texture2D src, float mul) {
            if (src == null) return null;
            try {
                Color[] px = src.GetPixels();
                for (int i = 0; i < px.Length; i++) {
                    Color c = px[i];
                    c.r = Mathf.Clamp01(c.r * mul);
                    c.g = Mathf.Clamp01(c.g * mul);
                    c.b = Mathf.Clamp01(c.b * mul);
                    px[i] = c;
                }
                var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                t.hideFlags = HideFlags.HideAndDontSave;
                t.filterMode = src.filterMode;
                t.wrapMode = TextureWrapMode.Clamp;
                t.SetPixels(px);
                t.Apply();
                return t;
            } catch { return null; }
        }
        private static void EnsureCollections() {
            if (_scanned) return;
            _scanned = true;
            _collections = new List<tk2dSpriteCollectionData>();
            try {
                foreach (var c in Resources.FindObjectsOfTypeAll<tk2dSpriteCollectionData>()) {
                    if (c != null && c.spriteDefinitions != null && c.spriteDefinitions.Length > 0 && !_collections.Contains(c)) _collections.Add(c);
                }
            } catch { }
            if (_collections.Count > 0) return;
            string[] prefabs = { "prefabs/core/ui", "prefabs/ui/invslot", "prefabs/ui/invitem", "prefabs/ui/popupbottom", "prefabs/ui/craftingbutton", "prefabs/ui/hotbarempty", "prefabs/core/mainmenu" };
            foreach (string p in prefabs) {
                try {
                    var go = Resources.Load<GameObject>(p);
                    if (go == null) continue;
                    foreach (var sp in go.GetComponentsInChildren<tk2dBaseSprite>(true)) {
                        var col = sp != null ? sp.Collection : null;
                        if (col != null && col.spriteDefinitions != null && col.spriteDefinitions.Length > 0 && !_collections.Contains(col)) _collections.Add(col);
                    }
                } catch { }
            }
        }
        private static Texture2D Extract(string spriteName, bool rotate90) {
            if (string.IsNullOrEmpty(spriteName)) return null;
            try {
                EnsureCollections();
                for (int ci = 0; ci < _collections.Count; ci++) {
                    var col = _collections[ci];
                    if (col == null) continue;
                    int id = col.GetSpriteIdByName(spriteName, -1);
                    if (id < 0 || id >= col.spriteDefinitions.Length) continue;
                    var def = col.spriteDefinitions[id];
                    if (def == null || def.uvs == null || def.uvs.Length < 4) continue;
                    Texture tex = null;
                    if (col.textures != null && col.textures.Length > 0) tex = col.textures[0];
                    if (tex == null && col.materials != null && col.materials.Length > 0 && col.materials[0] != null) tex = col.materials[0].mainTexture;
                    if (tex == null) continue;
                    float u0 = Mathf.Min(Mathf.Min(def.uvs[0].x, def.uvs[1].x), Mathf.Min(def.uvs[2].x, def.uvs[3].x));
                    float u1 = Mathf.Max(Mathf.Max(def.uvs[0].x, def.uvs[1].x), Mathf.Max(def.uvs[2].x, def.uvs[3].x));
                    float v0 = Mathf.Min(Mathf.Min(def.uvs[0].y, def.uvs[1].y), Mathf.Min(def.uvs[2].y, def.uvs[3].y));
                    float v1 = Mathf.Max(Mathf.Max(def.uvs[0].y, def.uvs[1].y), Mathf.Max(def.uvs[2].y, def.uvs[3].y));
                    int w = Mathf.Max(1, Mathf.RoundToInt((u1 - u0) * tex.width));
                    int h = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) * tex.height));
                    Texture2D cropped = Crop(tex, u0, v0, u1 - u0, v1 - v0, w, h);
                    if (cropped == null) continue;
                    if (rotate90) cropped = Rotate90(cropped);
                    cropped.name = spriteName;
                    return cropped;
                }
            } catch { }
            return null;
        }
        private static Texture2D Crop(Texture src, float u, float v, float uw, float vh, int w, int h) {
            RenderTexture rt = null;
            RenderTexture prev = RenderTexture.active;
            try {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                rt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(src, rt, new Vector2(uw, vh), new Vector2(u, v));
                RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.hideFlags = HideFlags.HideAndDontSave;
                t.filterMode = FilterMode.Bilinear;
                t.wrapMode = TextureWrapMode.Clamp;
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                t.Apply(false, false);
                return t;
            } catch {
                return null;
            } finally {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
            }
        }
        private static Texture2D Rotate90(Texture2D src) {
            try {
                int w = src.width, h = src.height;
                Color[] s = src.GetPixels();
                Color[] d = new Color[s.Length];
                for (int y = 0; y < h; y++) {
                    for (int x = 0; x < w; x++) {
                        int dx = h - 1 - y;
                        int dy = x;
                        d[dy * h + dx] = s[y * w + x];
                    }
                }
                var t = new Texture2D(h, w, TextureFormat.RGBA32, false);
                t.hideFlags = HideFlags.HideAndDontSave;
                t.filterMode = src.filterMode;
                t.wrapMode = TextureWrapMode.Clamp;
                t.SetPixels(d);
                t.Apply();
                Object.Destroy(src);
                return t;
            } catch { return src; }
        }
    }
}