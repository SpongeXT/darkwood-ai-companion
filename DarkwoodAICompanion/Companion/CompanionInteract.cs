using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionInteract {
        public static bool Spawning;
        public static GameObject LastCompanionGo;
        private static Character _hoverOwner;
        private static SphereCollider _hoverCol;
        public static string CurrentName() {
            string name = (ModConfig.CompanionName.Value ?? "").Trim();
            if (name.Length == 0) name = "Steve";
            return name;
        }
        public static void Ensure(Character c) {
            if (c == null) return;
            try {
                var go = c.gameObject;
                LastCompanionGo = go;
                var sel = go.GetComponent<Selectable>();
                if (sel == null) sel = go.AddComponent<Selectable>();
                sel.overrideCanSeeAtCursor = true;
                sel.noCycle = false;
                sel.noHighlight = false;
                sel.onlySelectWhenUnobstructed = false;
                sel.cannotBeSelectedByIdleController = false;
                sel.inverseRequirements = false;
                if (sel.requirements != null) sel.requirements.Clear();
                var npc = go.GetComponent<NPC>();
                if (npc == null) npc = go.AddComponent<NPC>();
                npc.enabled = false;
                npc.name = CurrentName();
                npc.noHealthBar = true;
                var mgr = CompanionManager.Instance;
                npc.disabled = mgr != null && mgr.IsDowned;
                npc.trader = false;
                npc.isItem = false;
                npc.wantsToTrade = false;
                npc.standsStill = false;
                npc.characterDialogue = null;
                npc.onlyOneInstance = false;
                npc.dontRandomizeInventory = true;
                c.npc = null;
                EnsureHoverCollider(c, npc.disabled);
} catch (System.Exception e) { Plugin.Log.LogWarning("CompanionInteract.Ensure failed: " + e.Message); }
        }
        private static void EnsureHoverCollider(Character c, bool downed) {
            try {
                var go = c.gameObject;
                if (_hoverOwner == c && _hoverCol != null) {
                    _hoverCol.enabled = !downed;
                    return;
                }
                var cols = go.GetComponentsInChildren<Collider>(true);
                Bounds best = default(Bounds);
                bool found = false;
                for (int i = 0; i < cols.Length; i++) {
                    var col = cols[i];
                    if (col == null || col.gameObject == go) continue;
                    if (!col.enabled) continue;
                    var b = col.bounds;
                    if (b.size.sqrMagnitude <= 0.0001f) continue;
                    if (!found || b.extents.sqrMagnitude > best.extents.sqrMagnitude) {
                        best = b;
                        found = true;
                    }
                }
                if (!found) return;
                var sc = go.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.center = go.transform.InverseTransformPoint(best.center);
                float maxExtent = Mathf.Max(best.extents.x, Mathf.Max(best.extents.y, best.extents.z));
                float scale = Mathf.Max(Mathf.Abs(go.transform.lossyScale.x), Mathf.Max(Mathf.Abs(go.transform.lossyScale.y), Mathf.Abs(go.transform.lossyScale.z)));
                sc.radius = maxExtent / Mathf.Max(0.0001f, scale);
                sc.enabled = !downed;
                _hoverOwner = c;
                _hoverCol = sc;
} catch (System.Exception e) { Plugin.Log.LogWarning("CompanionInteract.EnsureHoverCollider failed: " + e.Message); }
        }
        public static void SyncName(Character c, string name) {
            if (c == null) return;
            try {
                if (string.IsNullOrEmpty(name)) name = CurrentName();
                var npc = c.GetComponent<NPC>();
                if (npc == null) {
                    Ensure(c);
                    npc = c.GetComponent<NPC>();
                }
                if (npc == null) return;
                npc.name = name;
} catch { }
        }
        public static void SetEnabled(Character c, bool enabled) {
            if (c == null) return;
            try {
                var npc = c.GetComponent<NPC>();
                if (npc != null) npc.disabled = !enabled;
                if (_hoverOwner == c && _hoverCol != null) _hoverCol.enabled = enabled;
} catch { }
        }
        public static bool IsCompanion(NPC npc) {
            if (npc == null) return false;
            var mgr = CompanionManager.Instance;
            return mgr != null && mgr.Companion != null && npc.gameObject == mgr.Companion.gameObject;
        }
    }
}