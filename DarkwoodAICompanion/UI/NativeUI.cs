using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class NativeUI {
        public static bool Ready { get; private set; }
        private static bool _tried;
        private static Transform _root;
        private static Shader _shader;
        private static int _order;
        private static bool _hasClip;
        private static Rect _clip;
        public const int Layer = 17;
        public const float BaseY = 1900f;
        private const float DepthBase = 500f;
        private const float DepthStep = 0.02f;
        private struct QuadItem {
            public Rect rect;
            public Texture2D tex;
            public Color color;
            public Vector4 border;
            public float depth;
            public bool hasClip;
            public Rect clip;
        }
        private static readonly List<QuadItem> _quads = new List<QuadItem>();
        private static readonly List<GameObject> _pool = new List<GameObject>();
        private static readonly List<Mesh> _meshes = new List<Mesh>();
        private static readonly List<Material> _mats = new List<Material>();
        private static int _used;
        public static Transform Root { get { EnsureInit(); return _root; } }
        public static void EnsureInit() {
            if (_tried) return;
            _tried = true;
            try {
                _shader = Shader.Find("Sprites/Default");
                if (_shader == null) _shader = Shader.Find("tk2d/BlendVertexColor");
                if (_shader == null) _shader = Shader.Find("Unlit/Transparent");
                if (_shader == null && NativeText.UiFont != null && NativeText.UiFont.material != null) _shader = NativeText.UiFont.material.shader;
                var go = new GameObject("DWAI_NativeUI");
                Object.DontDestroyOnLoad(go);
                go.layer = Layer;
                go.transform.position = new Vector3(0f, BaseY, 0f);
                go.transform.rotation = Quaternion.identity;
                _root = go.transform;
                Ready = _shader != null;
                if (!Ready) Plugin.Log.LogWarning("[NativeUI] no usable shader");
            } catch (System.Exception e) {
                Plugin.Log.LogWarning("[NativeUI] init failed: " + e);
                Ready = false;
            }
        }
        public static void Begin() {
            _order = 0;
            _quads.Clear();
            _hasClip = false;
        }
        public static void SetClip(Rect screenRect) {
            _hasClip = true;
            _clip = screenRect;
        }
        public static void ClearClip() { _hasClip = false; }
        public static float NextDepth() { return DepthBase + (_order++) * DepthStep; }
        public static bool InClip(Rect screenRect) {
            if (!_hasClip) return true;
            return screenRect.xMax > _clip.x && screenRect.x < _clip.xMax && screenRect.yMax > _clip.y && screenRect.y < _clip.yMax;
        }
        public static bool InClipFull(Rect screenRect) {
            if (!_hasClip) return true;
            return screenRect.x >= _clip.x - 0.5f && screenRect.xMax <= _clip.xMax + 0.5f && screenRect.y >= _clip.y - 0.5f && screenRect.yMax <= _clip.yMax + 0.5f;
        }
        public static void Quad(Rect guiRect, Texture2D tex, Color color, Vector4 border) {
            if (!Ready || tex == null) return;
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint) return;
            if (guiRect.width <= 0f || guiRect.height <= 0f) return;
            Vector2 sp = GUIUtility.GUIToScreenPoint(new Vector2(guiRect.x, guiRect.y));
            AddQuad(new Rect(sp.x, sp.y, guiRect.width, guiRect.height), tex, color, border);
        }
        public static void Quad(Rect guiRect, Texture2D tex, Color color) { Quad(guiRect, tex, color, Vector4.zero); }
        public static void QuadScreen(Rect screenRect, Texture2D tex, Color color, Vector4 border) {
            if (!Ready || tex == null) return;
            Event e = Event.current;
            if (e == null || e.type != EventType.Repaint) return;
            if (screenRect.width <= 0f || screenRect.height <= 0f) return;
            AddQuad(screenRect, tex, color, border);
        }
        private static void AddQuad(Rect sr, Texture2D tex, Color color, Vector4 border) {
            if (!InClip(sr)) return;
            var it = new QuadItem();
            it.rect = sr;
            it.tex = tex;
            it.color = color * GUI.color;
            it.border = border;
            it.depth = NextDepth();
            it.hasClip = _hasClip;
            it.clip = _clip;
            _quads.Add(it);
        }
        public static void Flush() {
            if (!Ready) return;
            _used = 0;
            int h = Screen.height;
            for (int i = 0; i < _quads.Count; i++) {
                var it = _quads[i];
                Rect dst = it.rect;
                if (it.hasClip) {
                    float x0 = Mathf.Max(dst.x, it.clip.x), y0 = Mathf.Max(dst.y, it.clip.y);
                    float x1 = Mathf.Min(dst.xMax, it.clip.xMax), y1 = Mathf.Min(dst.yMax, it.clip.yMax);
                    if (x1 <= x0 || y1 <= y0) continue;
                    dst = new Rect(x0, y0, x1 - x0, y1 - y0);
                }
                var go = GetQuad(_used);
                if (!go.activeSelf) go.SetActive(true);
                go.transform.position = new Vector3(dst.x, BaseY + it.depth, h - dst.y);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var mesh = _meshes[_used];
                BuildQuad(mesh, it.rect, dst, it.border, it.color, it.tex.width, it.tex.height);
                var mat = _mats[_used];
                if (mat.mainTexture != it.tex) mat.mainTexture = it.tex;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr.sharedMaterial != mat) mr.sharedMaterial = mat;
                _used++;
            }
            for (int i = _used; i < _pool.Count; i++) { if (_pool[i] != null && _pool[i].activeSelf) _pool[i].SetActive(false); }
        }
        private static GameObject GetQuad(int index) {
            while (_pool.Count <= index) {
                var go = new GameObject("q" + _pool.Count);
                go.layer = Layer;
                go.transform.SetParent(_root, false);
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.sortingOrder = 0;
                var mesh = new Mesh();
                mesh.hideFlags = HideFlags.DontSave;
                mf.sharedMesh = mesh;
                var mat = new Material(_shader);
                mat.hideFlags = HideFlags.HideAndDontSave;
                mat.color = Color.white;
                _pool.Add(go);
                _meshes.Add(mesh);
                _mats.Add(mat);
            }
            return _pool[index];
        }
        private static float MapU(float x, float w, float l, float r, float u1, float u2) {
            if (x <= l) return l > 0f ? (x / l) * u1 : u1;
            if (x <= w - r) return u1 + (w - r - l > 0f ? (x - l) / (w - r - l) * (u2 - u1) : 0f);
            return u2 + (r > 0f ? (x - (w - r)) / r * (1f - u2) : 0f);
        }
        private static float MapV(float y, float h, float t, float btm, float v1, float v2) {
            if (y <= t) return t > 0f ? 1f - (y / t) * (1f - v1) : v1;
            if (y <= h - btm) return v1 + (h - btm - t > 0f ? (y - t) / (h - btm - t) * (v2 - v1) : 0f);
            return v2 + (btm > 0f ? (y - (h - btm)) / btm * (0f - v2) : 0f);
        }
        private static void BuildQuad(Mesh mesh, Rect src, Rect dst, Vector4 b, Color color, int texW, int texH) {
            mesh.Clear();
            float w = src.width, h = src.height;
            float cx0 = dst.x - src.x, cy0 = dst.y - src.y, cx1 = cx0 + dst.width, cy1 = cy0 + dst.height;
            float dw = dst.width, dh = dst.height;
            float bl = Mathf.Max(0f, b.x), br = Mathf.Max(0f, b.y), bt = Mathf.Max(0f, b.z), bb = Mathf.Max(0f, b.w);
            if (bl <= 0f && br <= 0f && bt <= 0f && bb <= 0f) {
                float tu0 = w > 0f ? cx0 / w : 0f, tu1 = w > 0f ? cx1 / w : 1f;
                float tv0 = h > 0f ? cy0 / h : 0f, tv1 = h > 0f ? cy1 / h : 1f;
                mesh.vertices = new[] {
                    new Vector3(0f, 0f, 0f), new Vector3(dw, 0f, 0f), new Vector3(0f, -dh, 0f), new Vector3(dw, -dh, 0f)
                };
                mesh.uv = new[] {
                    new Vector2(tu0, 1f - tv0), new Vector2(tu1, 1f - tv0), new Vector2(tu0, 1f - tv1), new Vector2(tu1, 1f - tv1)
                };
                mesh.colors = new[] { color, color, color, color };
                mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
                mesh.RecalculateBounds();
                return;
            }
            float l = Mathf.Min(bl, w * 0.5f);
            float r = Mathf.Min(br, w * 0.5f);
            float t = Mathf.Min(bt, h * 0.5f);
            float btm = Mathf.Min(bb, h * 0.5f);
            float ul = texW > 0 ? Mathf.Min(0.5f, bl / texW) : 0f;
            float ur = texW > 0 ? Mathf.Min(0.5f, br / texW) : 0f;
            float vt = texH > 0 ? Mathf.Min(0.5f, bt / texH) : 0f;
            float vb = texH > 0 ? Mathf.Min(0.5f, bb / texH) : 0f;
            float u1 = bl > 0f ? ul * (l / bl) : 0f;
            float u2 = br > 0f ? 1f - ur * (r / br) : 1f;
            float v1 = bt > 0f ? 1f - vt * (t / bt) : 1f;
            float v2 = bb > 0f ? vb * (btm / bb) : 0f;
            float[] xs = { cx0, Mathf.Clamp(l, cx0, cx1), Mathf.Clamp(w - r, cx0, cx1), cx1 };
            float[] ys = { cy0, Mathf.Clamp(t, cy0, cy1), Mathf.Clamp(h - btm, cy0, cy1), cy1 };
            var verts = new Vector3[16];
            var uvs = new Vector2[16];
            var cols = new Color[16];
            for (int yi = 0; yi < 4; yi++) {
                for (int xi = 0; xi < 4; xi++) {
                    int k = yi * 4 + xi;
                    verts[k] = new Vector3(xs[xi] - cx0, -(ys[yi] - cy0), 0f);
                    uvs[k] = new Vector2(MapU(xs[xi], w, l, r, u1, u2), MapV(ys[yi], h, t, btm, v1, v2));
                    cols[k] = color;
                }
            }
            var tris = new int[18 * 3];
            int ti = 0;
            for (int yi = 0; yi < 3; yi++) {
                for (int xi = 0; xi < 3; xi++) {
                    int a = yi * 4 + xi;
                    int b2 = a + 1;
                    int c = a + 4;
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b2;
                    tris[ti++] = c; tris[ti++] = d; tris[ti++] = b2;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
        }
    }
}