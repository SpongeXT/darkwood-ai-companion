using DarkwoodAICompanion.Companion;
using UnityEngine;
namespace DarkwoodAICompanion {
    internal static class CompanionHoverMenu {
        public static bool Visible;
        public static bool MouseOver;
        private const float PanelW = 288f;
        private const float PanelH = 150f;
        private const float OpenGrace = 0.15f;
        private static Rect _panel;
        private static Vector3 _anchorScreen;
        private static bool _hasAnchor;
        private static float _openedAt;
        private static float _closedAt = -10f;
        private static bool _overPanel;
        public static void OpenMenu() {
            var mgr = CompanionManager.Instance;
            var c = mgr != null ? mgr.Companion : null;
            if (c == null || !c.alive || mgr.IsDowned) return;
            if (Time.unscaledTime - _closedAt < 0.25f) return;
            try {
                var g = Singleton<Globals>.Instance;
                if (g != null && g.controllerMode) return;
} catch { }
            Visible = true;
            MouseOver = true;
            _hasAnchor = false;
            _openedAt = Time.unscaledTime;
            UpdateAnchor(c);
        }
        public static void CloseByEsc() {
            _closedAt = Time.unscaledTime;
            try {
                if (Controller.Instance != null && Player.Instance != null) Controller.Instance.forbidInputs(0.1f);
} catch { }
            Hide();
        }
        public static void Update() {
            var mgr = CompanionManager.Instance;
            var c = mgr != null ? mgr.Companion : null;
            var p = Player.Instance;
            bool blocked = c == null || !c.alive || mgr.IsDowned || Core.mainMenu || Core.loadingGame || Core.Paused || p == null || !p.alive || p.dying
                || p.inMenu() || (p.Inventory != null && p.Inventory.open) || (Controller.Instance != null && Controller.Instance.playingCutscene) || Time.timeScale <= 0f || mgr.SicEmPickArmed;
            if (blocked) {
                Hide();
                return;
            }
            if (!Visible) {
                MouseOver = false;
                _overPanel = false;
                return;
            }
            UpdateAnchor(c);
            Vector3 m = Input.mousePosition;
            Vector2 gm = new Vector2(m.x, Screen.height - m.y);
            _overPanel = _panel.Contains(gm);
            MouseOver = _overPanel;
            float now = Time.unscaledTime;
            try {
                if (!Core.forbidInputs && Controller.Instance != null && Player.Instance != null) Controller.Instance.forbidInputs(0.15f);
} catch { }
            if (now - _openedAt >= OpenGrace) {
                bool click = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
                if (click && !_overPanel) {
                    _closedAt = now;
                    try {
                        if (Controller.Instance != null && Player.Instance != null) Controller.Instance.forbidInputs(0.25f);
} catch { }
                    Hide();
                    return;
                }
            }
        }
        private static Vector2 CompanionScreenPos(Character c) {
            try {
                Camera cam = null;
                if (Singleton<CamMain>.Instance != null) cam = Singleton<CamMain>.Instance.GetComponent<Camera>();
                if (cam == null) cam = Camera.main;
                if (cam != null) {
                    Vector3 sp = cam.WorldToScreenPoint(c.transform.position + new Vector3(0f, 30f, 0f));
                    return new Vector2(sp.x, Screen.height - sp.y);
                }
} catch { }
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        }
        private static void UpdateAnchor(Character c) {
            Vector2 sp = CompanionScreenPos(c);
            if (!_hasAnchor || (sp - new Vector2(_anchorScreen.x, _anchorScreen.y)).sqrMagnitude > 90f * 90f) {
                _hasAnchor = true;
                _anchorScreen = new Vector3(sp.x, sp.y, 0f);
                float x = sp.x + 46f;
                float y = sp.y - PanelH * 0.5f;
                x = Mathf.Clamp(x, 8f, Mathf.Max(8f, Screen.width - PanelW - 8f));
                y = Mathf.Clamp(y, 8f, Mathf.Max(8f, Screen.height - PanelH - 8f));
                _panel = new Rect(x, y, PanelW, PanelH);
            }
        }
        private static string EffectLabel(CharacterEffect ef) {
            if (ef == null) return "";
            var t = ef.type;
            bool down = ef.modifier < 0.999f;
            bool up = ef.modifier > 1.001f;
            switch (t) {
                case CharacterEffectType.heal: return "回血";
                case CharacterEffectType.bleeding: return "流血";
                case CharacterEffectType.poison: return "中毒";
                case CharacterEffectType.protectionFromPoison: return "免疫中毒";
                case CharacterEffectType.gas: return "毒雾";
                case CharacterEffectType.protectionFromGas: return "防毒雾";
                case CharacterEffectType.burn:
                case CharacterEffectType.burnSpecial: return "燃烧";
                case CharacterEffectType.immobilise: return "定身";
                case CharacterEffectType.speed: return down ? "减速" : "加速";
                case CharacterEffectType.endurance: return down ? "耐力下降" : "耐力";
                case CharacterEffectType.strength: return down ? "虚弱" : "力量";
                case CharacterEffectType.nightVision: return "夜视";
                case CharacterEffectType.armor: return up ? "易伤" : "护甲+";
                case CharacterEffectType.itemArmor: return "护甲+";
                case CharacterEffectType.FOV: return down ? "视野缩小" : "视野";
                case CharacterEffectType.aim: return down ? "失准" : "精准";
                case CharacterEffectType.hunger: return "饥饿";
                case CharacterEffectType.damage: return "增伤";
                case CharacterEffectType.damageContinuous: return "持续伤害";
                case CharacterEffectType.preHunger: return "易饿";
                case CharacterEffectType.invulnerability: return "无敌";
                case CharacterEffectType.strong: return "强壮";
                case CharacterEffectType.thirdEye:
                case CharacterEffectType.thirdEyeRegen: return "第三眼";
                case CharacterEffectType.nightShadows: return "夜影";
                case CharacterEffectType.shadowWard: return "影守护";
                case CharacterEffectType.forestSpiritWard: return "森林守护";
                case CharacterEffectType.carefulStep: return "轻步";
                case CharacterEffectType.ninja: return "忍者";
                case CharacterEffectType.moth: return "蛾";
                case CharacterEffectType.runner: return "疾跑";
                case CharacterEffectType.timeFreeze: return "时停";
                case CharacterEffectType.invertControls: return "反控";
                default: return t.ToString();
            }
        }
        private struct StatusPart {
            public string label;
            public GUIStyle style;
        }
        private static System.Collections.Generic.List<StatusPart> BuildStatusParts(Character c, CompanionManager mgr) {
            var parts = new System.Collections.Generic.List<StatusPart>(6);
            if (c == null) return parts;
            if (c.inBearTrap || (mgr != null && mgr.State == "beartrap")) parts.Add(new StatusPart { label = "被夹", style = ModTheme.BadgeBlood });
            if (c.bleeding) parts.Add(new StatusPart { label = "流血", style = ModTheme.BadgeBlood });
            if (c.poisoned) parts.Add(new StatusPart { label = "中毒", style = ModTheme.BadgeBlood });
            if (c.effects != null && c.effects.activeEffects != null) {
                for (int i = 0; i < c.effects.activeEffects.Count; i++) {
                    var ef = c.effects.activeEffects[i];
                    if (ef == null) continue;
                    string lbl = EffectLabel(ef);
                    if (string.IsNullOrEmpty(lbl)) continue;
                    bool exists = false;
                    for (int k = 0; k < parts.Count; k++) if (parts[k].label == lbl) { exists = true; break; }
                    if (!exists) parts.Add(new StatusPart { label = lbl, style = ModTheme.Badge });
                }
            }
            if (mgr != null && mgr.IsReloading) parts.Add(new StatusPart { label = "换弹", style = ModTheme.BadgeAmber });
            if (mgr != null && mgr.ActiveArmorValue > 0.001f) parts.Add(new StatusPart { label = Loc.T("甲 ", "Armor ") + Mathf.RoundToInt(mgr.ActiveArmorValue * 100f) + "%", style = ModTheme.BadgeAmber });
            return parts;
        }
        private static void Hide() {
            Visible = false;
            MouseOver = false;
            _overPanel = false;
            _hasAnchor = false;
        }
        public static void Draw() {
            if (!Visible) return;
            var mgr = CompanionManager.Instance;
            var c = mgr != null ? mgr.Companion : null;
            if (c == null || !c.alive || mgr.IsDowned) {
                Hide();
                return;
            }
            ModTheme.EnsureInit();
            ModTheme.DrawBox(_panel, ModTheme.Card);
            ModTheme.ClipScreen(_panel);
            GUILayout.BeginArea(new Rect(_panel.x + 8f, _panel.y + 7f, _panel.width - 16f, _panel.height - 14f));
            string nm = (ModConfig.CompanionName.Value ?? "").Trim();
            if (nm.Length == 0) nm = "Steve";
            float maxHp = c.maxHealth > 0f ? c.maxHealth : 100f;
            float hp = Mathf.Clamp(c.health, 0f, maxHp);
            float ratio = Mathf.Clamp01(hp / maxHp);
            GUILayout.BeginHorizontal();
            ModTheme.DrawLabel(nm, ModTheme.Label, GUILayout.Height(22f));
            GUILayout.FlexibleSpace();
            ModTheme.DrawLabel(Mathf.RoundToInt(hp) + " / " + Mathf.RoundToInt(maxHp), ModTheme.Value, GUILayout.Height(22f));
            GUILayout.EndHorizontal();
            Rect barBg = GUILayoutUtility.GetRect(1f, 10f, GUILayout.ExpandWidth(true));
            ModTheme.HealthBar(barBg, ratio);
            GUILayout.Space(4f);
            var parts = BuildStatusParts(c, mgr);
            GUILayout.BeginHorizontal();
            if (parts.Count == 0) {
                ModTheme.DrawLabel("状态正常", ModTheme.BadgeMoss);
            } else {
                for (int i = 0; i < parts.Count; i++) {
                    if (i > 0) GUILayout.Space(4f);
                    ModTheme.DrawLabel(parts[i].label, parts[i].style);
                }
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            Rect div = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            ModTheme.DrawRect(div, ModTheme.HairlineSoft);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            bool follow = mgr.Mode == CompanionMode.Follow;
            if (ModTheme.DrawToggle(follow, "跟随", ModTheme.Seg, GUILayout.Height(32f), GUILayout.ExpandWidth(true)) && !follow) {
                mgr.SetMode(CompanionMode.Follow);
                Hide();
            }
            GUILayout.Space(4f);
            bool stay = mgr.Mode == CompanionMode.Stay;
            if (ModTheme.DrawToggle(stay, "待命", ModTheme.Seg, GUILayout.Height(32f), GUILayout.ExpandWidth(true)) && !stay) {
                mgr.SetMode(CompanionMode.Stay);
                Hide();
            }
            GUILayout.Space(4f);
            bool scav = mgr.Mode == CompanionMode.Scavenge;
            if (ModTheme.DrawToggle(scav, "搜物资", ModTheme.Seg, GUILayout.Height(32f), GUILayout.ExpandWidth(true)) && !scav) {
                mgr.SetMode(scav ? CompanionMode.Follow : CompanionMode.Scavenge);
                Hide();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (ModTheme.DrawButton("打开背包", ModTheme.BtnSmall, GUILayout.Height(32f), GUILayout.ExpandWidth(true))) {
                Hide();
                if (!mgr.OpenCompanionInventory()) ModMenu.Toast("现在打不开背包");
            }
            GUILayout.Space(4f);
            if (ModTheme.DrawButton("对话", ModTheme.BtnSmall, GUILayout.Height(32f), GUILayout.ExpandWidth(true))) {
                Hide();
                ChatWindow.Open();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            ModTheme.ClearClip();
        }
    }
}