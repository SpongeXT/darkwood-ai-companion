using DarkwoodAICompanion.Companion;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class CompanionMarker {
        public static void Draw() {
            var mgr = CompanionManager.Instance;
            if (mgr == null) return;
            if (Core.mainMenu || Core.loadingGame) return;
            DrawDestination(mgr);
            if (Time.unscaledTime > mgr.HighlightUntil) return;
            var c = mgr.Companion;
            if (c == null || !c.alive) return;
            Camera cam = null;
            try {
                if (Singleton<CamMain>.Instance != null) cam = Singleton<CamMain>.Instance.GetComponent<Camera>();
                if (cam == null) cam = Camera.main;
} catch { }
            if (cam == null) return;
            ModTheme.EnsureInit();
            Vector3 world = c.transform.position + new Vector3(0f, 40f, 0f);
            Vector3 sp = cam.WorldToScreenPoint(world);
            bool behind = sp.z < 0f;
            float sx = sp.x;
            float sy = Screen.height - sp.y;
            if (behind) {
                sx = Screen.width - sx;
                sy = Screen.height - sy;
            }
            float margin = 80f;
            bool onScreen = !behind && sx >= margin && sx <= Screen.width - margin && sy >= margin && sy <= Screen.height - margin;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            Color col = new Color(0.85f, 0.32f, 0.28f, 0.55f + 0.45f * pulse);
            string nm = (ModConfig.CompanionName.Value ?? "").Trim();
            if (nm.Length == 0) nm = "Steve";
            float dist = Player.Instance != null ? Core.trueDistance(c.transform.position, Player.Instance.transform.position) : 0f;
            bool zh = ModConfig.ResolveLanguage() == "zh";
            if (onScreen) {
                return;
} else {
                float cx = Mathf.Clamp(sx, margin, Screen.width - margin);
                float cy = Mathf.Clamp(sy, margin, Screen.height - margin);
                float r = 13f + 3f * pulse;
                ModTheme.Dot(new Rect(cx - r, cy - r, r * 2f, r * 2f), col);
                ModTheme.Dot(new Rect(cx - r * 0.45f, cy - r * 0.45f, r * 0.9f, r * 0.9f), new Color(0.02f, 0.02f, 0.02f, 0.9f));
                string arrow = DirectionArrow(sx - cx, sy - cy);
                string label = MarkerLabel(nm, dist, zh, arrow, mgr.HighlightIsStuck);
                float lx = Mathf.Clamp(cx - 130f, 8f, Screen.width - 268f);
                float ly = cy > Screen.height * 0.5f ? cy - 36f : cy + 18f;
                DrawLabel(new Rect(lx, ly, 260f, 22f), label);
            }
        }
        private static void DrawDestination(CompanionManager mgr) {
            if (mgr.Mode != CompanionMode.GoTo) return;
            Camera cam = null;
            try {
                if (Singleton<CamMain>.Instance != null) cam = Singleton<CamMain>.Instance.GetComponent<Camera>();
                if (cam == null) cam = Camera.main;
} catch { }
            if (cam == null) return;
            Vector3 gp = mgr.GoToTarget;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            Color col = new Color(0.95f, 0.72f, 0.32f, 1f);
            CompanionHighlight.DrawWorldRing(gp + new Vector3(0f, 2f, 0f), col, 44f + 6f * pulse, 0.55f + 0.35f * pulse);
            Vector3 sp = cam.WorldToScreenPoint(gp + new Vector3(0f, 30f, 0f));
            if (sp.z < 0f) return;
            float sx = sp.x;
            float sy = Screen.height - sp.y;
            if (sx < 0f || sx > Screen.width || sy < 0f || sy > Screen.height) return;
            bool zh = ModConfig.ResolveLanguage() == "zh";
            string label = zh ? "前往" : "Go";
            float dist = mgr.Companion != null ? Core.trueDistance(mgr.Companion.transform.position, gp) : 0f;
            if (dist > 40f) label += " · " + dist.ToString("0") + "m";
            DrawLabel(new Rect(Mathf.Clamp(sx - 70f, 8f, Screen.width - 148f), Mathf.Clamp(sy - 46f, 8f, Screen.height - 30f), 140f, 22f), label, col);
        }
        private static void DrawLabel(Rect r, string text) { DrawLabel(r, text, new Color(0.85f, 0.32f, 0.28f, 0.7f)); }
        private static void DrawLabel(Rect r, string text, Color underline) {
            ModTheme.DrawRect(r, new Color(0.02f, 0.02f, 0.02f, 0.84f));
            ModTheme.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), underline);
            ModTheme.DrawLabel(r, text, ModTheme.LabelCenter);
        }
        public static string DirectionArrow(float dx, float dy) {
            float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
            if (ax < 1f && ay < 1f) return "";
            if (ax > ay * 1.6f) return dx > 0f ? ">" : "<";
            if (ay > ax * 1.6f) return dy > 0f ? "↓" : "↑";
            if (dx > 0f) return dy > 0f ? "↘" : "↗";
            return dy > 0f ? "↙" : "↖";
        }
        public static string MarkerLabel(string name, float dist, bool zh, string arrow) { return MarkerLabel(name, dist, zh, arrow, true); }
        public static string MarkerLabel(string name, float dist, bool zh, string arrow, bool stuck) {
            string d = dist.ToString("0") + "m";
            string body = stuck ? (zh ? (name + " · 卡住了 · " + d) : (name + " · stuck · " + d)) : (name + " · " + d);
            if (!string.IsNullOrEmpty(arrow)) body += " " + arrow;
            return body;
        }
    }
}