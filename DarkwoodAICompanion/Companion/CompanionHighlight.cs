using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionHighlight {
        private static GameObject _root;
        private static Transform _ring;
        private static Transform _arrow;
        private static Material _ringMat;
        private static Material _arrowMat;
        private static Texture2D _ringTex;
        private static Texture2D _arrowTex;
        private static Texture2D _guiRingTex;
        private static Texture2D _guiArrowTex;
        private static Texture2D _whiteRingTex;
        private static bool _built;
        private static bool _diagLogged;
        private static bool _fallbackLogged;
        private static float _shownAt;
        private static bool _worldVisible;
        private static bool _useGuiFallback;
        private static Vector3 _lastPos;
        private static bool _showing;
        private static Renderer _bodyRenderer;
        private static readonly System.Collections.Generic.List<Material> _bodyMats = new System.Collections.Generic.List<Material>();
        private static readonly Color Tint = new Color(0.95f, 0.36f, 0.28f, 1f);
        public static void Update(Character c, float until) {
            bool show = c != null && c.alive && Time.unscaledTime < until && !Core.mainMenu && !Core.loadingGame;
            if (!show) {
                if (_showing) RestoreBodyGlow();
                _showing = false;
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }
            if (!_built) Build();
            if (_root == null) return;
            if (!_root.activeSelf) _root.SetActive(true);
            if (!_showing) {
                _showing = true;
                _shownAt = Time.unscaledTime;
                _worldVisible = false;
                _useGuiFallback = false;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            Vector3 p = c.transform.position;
            _lastPos = p;
            Vector3 center = p;
            float bodyW = 49f, bodyTop = p.z + 46f;
            try {
                if (_bodyRenderer == null || !_bodyRenderer.gameObject.activeInHierarchy) {
                    _bodyRenderer = null;
                    foreach (var r in c.GetComponentsInChildren<Renderer>()) {
                        if (r is MeshRenderer || r is SpriteRenderer) { _bodyRenderer = r; break; }
                    }
                }
                if (_bodyRenderer != null) {
                    Bounds b = _bodyRenderer.bounds;
                    if (b.size.x > 1f || b.size.z > 1f) {
                        center = new Vector3(b.center.x, p.y, b.center.z);
                        bodyW = Mathf.Max(b.size.x, b.size.z);
                        bodyTop = Mathf.Max(b.max.z, p.z + 20f);
                    }
                }
} catch { }
            _root.transform.position = new Vector3(center.x, p.y + 1.5f, center.z);
            _lastPos = new Vector3(center.x, p.y, center.z);
            if (_ring != null) {
                float s = Mathf.Clamp(bodyW * 1.9f, 70f, 160f) + 8f * pulse;
                _ring.localScale = new Vector3(s, s, 1f);
                _ring.localRotation = Quaternion.Euler(90f, Time.unscaledTime * 40f, 0f);
                if (_ringMat != null) _ringMat.SetColor("_Color", new Color(Tint.r, Tint.g, Tint.b, 0.55f + 0.45f * pulse));
            }
            if (_arrow != null) {
                float bob = 6f * pulse;
                float az = bodyTop - center.z + 22f + bob;
                _arrow.localPosition = new Vector3(0f, 0f, az);
                float s = 34f + 4f * pulse;
                _arrow.localScale = new Vector3(s, s, 1f);
                if (_arrowMat != null) _arrowMat.SetColor("_Color", new Color(Tint.r, Tint.g, Tint.b, 0.75f + 0.25f * pulse));
            }
            ApplyBodyGlow(c, 0.12f + 0.38f * pulse);
            float elapsed = Time.unscaledTime - _shownAt;
            if (!_diagLogged) {
                _diagLogged = true;
                try {
                    Camera cam = Camera.main;
                    var rr = _ring != null ? _ring.GetComponent<Renderer>() : null;
} catch { }
} else if (!_worldVisible && elapsed > 0.35f) {
                var rr = _ring != null ? _ring.GetComponent<Renderer>() : null;
                if (rr != null && rr.isVisible) {
                    _worldVisible = true;
} else if (elapsed > 0.6f && !_useGuiFallback) {
                    _useGuiFallback = true;
                    if (!_fallbackLogged) {
                        _fallbackLogged = true;
                        try {
                            Camera cam = Camera.main;
} catch { }
                    }
                }
            }
        }
        private static void ApplyBodyGlow(Character c, float value) {
            try {
                if (_bodyMats.Count == 0 && c != null) {
                    foreach (var r in c.GetComponentsInChildren<Renderer>()) {
                        if (r == null) continue;
                        var mats = r.materials;
                        if (mats == null) continue;
                        foreach (var m in mats) { if (m != null && m.HasProperty("_selectedBrightness")) _bodyMats.Add(m); }
                    }
                }
                for (int i = 0; i < _bodyMats.Count; i++) {
                    var m = _bodyMats[i];
                    if (m != null) m.SetFloat("_selectedBrightness", value);
                }
} catch { }
        }
        private static void RestoreBodyGlow() {
            try {
                for (int i = 0; i < _bodyMats.Count; i++) {
                    var m = _bodyMats[i];
                    if (m != null) m.SetFloat("_selectedBrightness", 0f);
                }
} catch { }
            _bodyMats.Clear();
            _bodyRenderer = null;
        }
        public static void DrawGui() {
            if (!_showing || !_useGuiFallback) return;
            if (Time.unscaledTime >= _shownAt + 0.6f && _worldVisible) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(_lastPos);
            if (sp.z < 0f) return;
            float sx = sp.x;
            float sy = Screen.height - sp.y;
            float ppu = cam.orthographic ? Screen.height / (2f * cam.orthographicSize) : 1f;
            float radius = 64f * ppu;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            if (_guiRingTex == null) _guiRingTex = MakeRingTexture(128, true);
            if (_guiArrowTex == null) _guiArrowTex = MakeArrowTexture(64, true);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * pulse);
            float d = radius * 2f;
            GUI.DrawTexture(new Rect(sx - radius, sy - radius, d, d), _guiRingTex, ScaleMode.StretchToFill, true);
            float aw = 34f * ppu;
            float ay = sy - radius - aw * 1.15f - 4f * pulse;
            GUI.DrawTexture(new Rect(sx - aw * 0.5f, ay, aw, aw), _guiArrowTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
        public static void DrawWorldRing(Vector3 worldPos, Color color, float radiusPx, float alpha) {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return;
            float sx = sp.x;
            float sy = Screen.height - sp.y;
            if (sx < -radiusPx || sx > Screen.width + radiusPx || sy < -radiusPx || sy > Screen.height + radiusPx) return;
            if (_whiteRingTex == null) _whiteRingTex = MakeRingTexture(128, false);
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            float d = radiusPx * 2f;
            GUI.DrawTexture(new Rect(sx - radiusPx, sy - radiusPx, d, d), _whiteRingTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }
        public static void Destroy() {
            if (_root != null) { try { Object.Destroy(_root); } catch { } _root = null; }
            if (_ringMat != null) { try { Object.Destroy(_ringMat); } catch { } _ringMat = null; }
            if (_arrowMat != null) { try { Object.Destroy(_arrowMat); } catch { } _arrowMat = null; }
            if (_ringTex != null) { try { Object.Destroy(_ringTex); } catch { } _ringTex = null; }
            if (_arrowTex != null) { try { Object.Destroy(_arrowTex); } catch { } _arrowTex = null; }
            if (_guiRingTex != null) { try { Object.Destroy(_guiRingTex); } catch { } _guiRingTex = null; }
            if (_guiArrowTex != null) { try { Object.Destroy(_guiArrowTex); } catch { } _guiArrowTex = null; }
            if (_whiteRingTex != null) { try { Object.Destroy(_whiteRingTex); } catch { } _whiteRingTex = null; }
            _ring = null;
            _arrow = null;
            _built = false;
            _diagLogged = false;
            _fallbackLogged = false;
            _showing = false;
            _useGuiFallback = false;
            _worldVisible = false;
            _bodyMats.Clear();
            _bodyRenderer = null;
        }
        private static void Build() {
            _built = true;
            try {
                _root = new GameObject("DWAI_Highlight");
                _root.layer = 11;
                Object.DontDestroyOnLoad(_root);
                string[] names = { "Sprites/Default", "Unlit/Transparent", "Legacy Shaders/Particles/Alpha Blended", "UI/Default", "Mobile/Particles/Alpha Blended", "Legacy Shaders/Transparent/Diffuse", "Unlit/Color" };
                string avail = "";
                Shader sh = null;
                foreach (var n in names) {
                    var s = Shader.Find(n);
                    if (s != null) { avail += n + " "; if (sh == null) sh = s; }
                }
                if (sh == null) { Plugin.Log.LogWarning("[Highlight] no usable shader found"); return; }
                bool tinted = sh.name == "Sprites/Default" || sh.name == "Legacy Shaders/Particles/Alpha Blended" || sh.name == "Legacy Shaders/Transparent/Diffuse";
                _ringTex = MakeRingTexture(128, !tinted);
                _arrowTex = MakeArrowTexture(64, !tinted);
                _ringMat = new Material(sh);
                _ringMat.mainTexture = _ringTex;
                _ringMat.SetColor("_Color", new Color(Tint.r, Tint.g, Tint.b, 0.9f));
                _ringMat.SetColor("_RendererColor", Color.white);
                _ringMat.SetVector("_Flip", new Vector4(1f, 1f, 1f, 1f));
                _ringMat.SetFloat("_EnableExternalAlpha", 0f);
                _ringMat.SetColor("_TintColor", new Color(Tint.r * 0.5f, Tint.g * 0.5f, Tint.b * 0.5f, 0.5f));
                _ringMat.renderQueue = 3100;
                _arrowMat = new Material(sh);
                _arrowMat.mainTexture = _arrowTex;
                _arrowMat.SetColor("_Color", new Color(Tint.r, Tint.g, Tint.b, 0.9f));
                _arrowMat.SetColor("_RendererColor", Color.white);
                _arrowMat.SetVector("_Flip", new Vector4(1f, 1f, 1f, 1f));
                _arrowMat.SetFloat("_EnableExternalAlpha", 0f);
                _arrowMat.SetColor("_TintColor", new Color(Tint.r * 0.5f, Tint.g * 0.5f, Tint.b * 0.5f, 0.5f));
                _arrowMat.renderQueue = 3100;
                _ring = MakeQuad("ring", _ringMat, _root.transform);
                _arrow = MakeQuad("arrow", _arrowMat, _root.transform);
                _root.SetActive(false);
} catch (System.Exception e) { Plugin.Log.LogWarning("[Highlight] build failed: " + e.Message); }
        }
        private static Transform MakeQuad(string name, Material mat, Transform parent) {
            var go = new GameObject(name);
            go.layer = 11;
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildQuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;
            return go.transform;
        }
        private static Mesh BuildQuadMesh() {
            var mesh = new Mesh();
            mesh.name = "DWAI_Quad";
            mesh.vertices = new[] {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f)
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }
        private static Texture2D MakeRingTexture(int size, bool bakeColor) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float half = size * 0.5f;
            var px = new Color32[size * size];
            byte cr = (byte)(Tint.r * 255f), cg = (byte)(Tint.g * 255f), cb = (byte)(Tint.b * 255f);
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Band(r, 0.86f, 0.075f);
                    a = Mathf.Max(a, Band(r, 0.56f, 0.022f) * 0.55f);
                    if (r < 0.86f) a = Mathf.Max(a, Mathf.Pow(Mathf.Clamp01(1f - r / 0.86f), 2.2f) * 0.22f);
                    if (r > 0.97f) a *= Mathf.Clamp01((1f - r) / 0.03f);
                    byte al = (byte)(Mathf.Clamp01(a) * 255f);
                    px[y * size + x] = bakeColor ? new Color32(cr, cg, cb, al) : new Color32(255, 255, 255, al);
                }
            }
            return FinishTex(tex, px);
        }
        private static Texture2D FinishTex(Texture2D tex, Color32[] px) {
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
        private static float Band(float r, float center, float halfWidth) {
            float d = Mathf.Abs(r - center);
            if (d >= halfWidth) return 0f;
            float t = 1f - d / halfWidth;
            return t * t * (3f - 2f * t);
        }
        private static Texture2D MakeArrowTexture(int size, bool bakeColor) {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[size * size];
            byte cr = (byte)(Tint.r * 255f), cg = (byte)(Tint.g * 255f), cb = (byte)(Tint.b * 255f);
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float a = 0f;
                    if (v >= 0.08f && v <= 0.92f) {
                        float t = (v - 0.08f) / 0.84f;
                        float halfW = 0.06f + 0.40f * t;
                        float d = Mathf.Abs(u - 0.5f);
                        if (d < halfW) a = Mathf.Clamp01((halfW - d) / 0.03f);
                    }
                    if (v > 0.92f && v <= 0.99f && Mathf.Abs(u - 0.5f) < 0.07f) a = 1f;
                    byte al = (byte)(Mathf.Clamp01(a) * 255f);
                    px[y * size + x] = bakeColor ? new Color32(cr, cg, cb, al) : new Color32(255, 255, 255, al);
                }
            }
            return FinishTex(tex, px);
        }
    }
}