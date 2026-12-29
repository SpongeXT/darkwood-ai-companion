using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Companion;
using DarkwoodAICompanion.Perception;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class DebugOverlay {
        private static Rect _window = new Rect(20f, 20f, 420f, 300f);
        private static float _fps;
        private static Vector2 _memoryScroll;
        public static bool MouseOver {
            get {
                if (ModConfig.ShowOverlay == null || !ModConfig.ShowOverlay.Value) return false;
                Vector3 m = Input.mousePosition;
                return _window.Contains(new Vector2(m.x, Screen.height - m.y));
            }
        }
        public static void Draw() {
            ModTheme.EnsureInit();
            if (Event.current != null && Event.current.type == EventType.Repaint) {
                float dt = Time.unscaledDeltaTime;
                if (dt > 0.0001f) _fps = Mathf.Lerp(_fps, 1f / dt, 0.1f);
            }
            _window = GUILayout.Window(0x0DA4C001, _window, DrawWindow, GUIContent.none, ModTheme.Window, GUILayout.Width(420f));
        }
        private static void DrawWindow(int id) {
            ModTheme.DrawWindowBg(_window);
            ModTheme.ClipScreen(_window);
            ModTheme.DrawGrain(new Rect(0f, 0f, 4000f, 4000f), 0.05f);
            Rect header = GUILayoutUtility.GetRect(0f, ModTheme.HeaderH, GUILayout.ExpandWidth(true));
            if (ModTheme.Header(header, $"{Plugin.PluginName} v{Plugin.PluginVersion}", "F10 菜单")) {
                ModConfig.ShowOverlay.Value = false;
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            ModTheme.Section("运行");
            Row("Unity", $"{Application.unityVersion}   FPS {_fps:0.0}");
            Row("场景", UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            var p = Player.Instance;
            if (p == null) Row("玩家", "未进入游戏");
            else Row("玩家", $"HP {p.health:0}/{p.maxHealth:0}   ({p.transform.position.x:0.0}, {p.transform.position.z:0.0})");
            GUILayout.Space(8f);
            ModTheme.Section("同伴");
            var mgr = CompanionManager.Instance;
            if (mgr == null) {
                Row("状态", "管理器未初始化");
} else {
                if (mgr.Companion == null) {
                    Row("状态", "未生成（F10 菜单里生成）");
} else {
                    Row("名称", mgr.Companion.gameObject.name);
                    Row("生命", $"{mgr.Companion.health:0}/{mgr.Companion.maxHealth:0}   alive={mgr.Companion.alive}");
                }
                Row("模式", $"{mgr.Mode} / {mgr.State}");
                Row("碰撞", ModConfig.CollideWithPlayer.Value ? "开" : "关");
                if (mgr.CurrentEnemy != null) Row("敌人", $"{mgr.CurrentEnemy.gameObject.name} ({mgr.CurrentEnemy.faction})");
                if (!string.IsNullOrEmpty(mgr.LastEvent)) Row("事件", mgr.LastEvent);
            }
            GUILayout.Space(8f);
            ModTheme.Section("LLM");
            var brain = CompanionBrain.Instance;
            if (brain == null) {
                Row("状态", "未初始化");
} else {
                GUILayout.BeginHorizontal();
                Rect dr = GUILayoutUtility.GetRect(10f, 20f, GUILayout.Width(10f));
                Color dot = brain.Busy ? ModTheme.Amber : (string.IsNullOrEmpty(brain.LastError) ? ModTheme.Moss : ModTheme.Rust);
                ModTheme.Dot(new Rect(dr.x, dr.y + 6f, 8f, 8f), dot);
                ModTheme.DrawLabel(brain.Busy ? "请求中…" : "空闲", brain.Busy ? ModTheme.LabelAmber : ModTheme.LabelMoss);
                GUILayout.Space(8f);
                ModTheme.DrawLabel(Loc.T("调用 ", "Calls ") + brain.Calls + Loc.T(" · 失败 ", " · failed ") + brain.Failures + Loc.T(" · 上次 ", " · last ") + brain.LastLatency.ToString("0.00") + "s", ModTheme.LabelSmallDim);
                GUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(brain.LastModel)) Row("模型", brain.LastModel);
                Row("情绪", brain.Emotion + Loc.T("   信任 ", "   trust ") + brain.Trust.ToString("0.00") + " (" + CompanionBrain.TrustStageLabel(CompanionBrain.GetTrustStage(brain.Trust), !Loc.IsEn) + ")");
                Row("OOC", brain.OocRejects + Loc.T(" 次已拦截", " blocked"));
                if (!string.IsNullOrEmpty(brain.LastError)) {
                    string err = brain.LastError.Length > 180 ? brain.LastError.Substring(0, 180) + "…" : brain.LastError;
                    GUILayout.Space(2f);
                    ModTheme.DrawLabel(Loc.T("错误  ", "Error  ") + err, ModTheme.Error);
                }
            }
            GUILayout.Space(8f);
            ModTheme.Section("记忆");
            var entries = MemoryStore.Entries;
            if (entries.Count == 0) {
                Row("状态", "还没有记忆");
} else {
                ModTheme.DrawLabel(Loc.T("共 ", "Total ") + entries.Count + Loc.T(" 条（★=记牢）", " entries (★=pinned)"), ModTheme.LabelSmallDim);
                _memoryScroll = ModTheme.BeginScroll(180f, _memoryScroll, entries.Count * 30f + 4f);
                int deleteIndex = -1;
                for (int i = 0; i < entries.Count; i++) {
                    var e = entries[i];
                    GUILayout.BeginHorizontal();
                    string tag = (e.Pinned ? "★ " : "") + MemoryTypes.Label(e.Type, !Loc.IsEn) + (e.Day > 0 ? Loc.T(" · 第", " · day ") + e.Day + Loc.T("天", "") : "");
                    ModTheme.DrawLabel(tag, ModTheme.LabelSmallDim, GUILayout.Width(112f));
                    ModTheme.DrawLabelShrink(e.Text, ModTheme.LabelSmall, GUILayout.ExpandWidth(true));
                    if (ModTheme.DrawButton("删", ModTheme.BtnSmall, GUILayout.Width(38f), GUILayout.Height(28f))) deleteIndex = i;
                    GUILayout.EndHorizontal();
                }
                ModTheme.ClipScreen(_window);
                ModTheme.EndScroll();
                if (deleteIndex >= 0) MemoryStore.DeleteAt(deleteIndex);
            }
            GUILayout.Space(8f);
            ModTheme.DrawLabel("F10 打开菜单（鼠标操作）", ModTheme.HintCenter);
            GUILayout.EndVertical();
            GUILayout.Space(ModTheme.Pad);
            GUILayout.EndHorizontal();
            GUILayout.Space(ModTheme.Pad - 2f);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, ModTheme.HeaderH));
        }
        private static void Row(string key, string value) {
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel(key, ModTheme.LabelSmallDim, GUILayout.Width(Loc.IsEn ? 58f : 40f));
            ModTheme.DrawLabel(value, ModTheme.LabelSmall, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }
    }
}