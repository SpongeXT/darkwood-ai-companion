using UnityEngine;
using DarkwoodAICompanion.Brain;
namespace DarkwoodAICompanion.Companion {
    internal static class CompanionPersistence {
        private const string Prefix = "dwai.companion.";
        private static string Key(string name) {
            int id = Core.currentProfile != null ? Core.currentProfile.id : 0;
            return Prefix + id + "." + name;
        }
        public static void Save(CompanionManager mgr, CompanionBrain brain) {
            if (mgr == null || !ModConfig.PersistState.Value) return;
            try {
                CompanionMode mode = mgr.Mode;
                if (mode == CompanionMode.Attack || mode == CompanionMode.Retreat || mode == CompanionMode.SicEm || mode == CompanionMode.Scavenge || mode == CompanionMode.GoTo || mode == CompanionMode.Drag || mode == CompanionMode.Door) mode = CompanionMode.Follow;
                PlayerPrefs.SetInt(Key("mode"), (int)mode);
                PlayerPrefs.SetString(Key("prefab"), ModConfig.CompanionPrefab.Value ?? "");
                if (brain != null) PlayerPrefs.SetFloat(Key("trust"), brain.Trust);
                PlayerPrefs.Save();
} catch (System.Exception e) { Plugin.Log.LogWarning("Companion persist save failed: " + e.Message); }
        }
        public static bool Load(out CompanionMode mode, out string prefab, out float trust) {
            mode = CompanionMode.Follow;
            prefab = "";
            trust = -1f;
            try {
                string km = Key("mode");
                string kp = Key("prefab");
                string kt = Key("trust");
                if (!PlayerPrefs.HasKey(km) && !PlayerPrefs.HasKey(kp) && !PlayerPrefs.HasKey(kt)) return false;
                int m = PlayerPrefs.GetInt(km, (int)CompanionMode.Follow);
                if (m < (int)CompanionMode.Follow || m > (int)CompanionMode.Retreat) m = (int)CompanionMode.Follow;
                mode = (CompanionMode)m;
                prefab = PlayerPrefs.GetString(kp, "");
                trust = PlayerPrefs.GetFloat(kt, -1f);
                return true;
} catch (System.Exception e) {
                Plugin.Log.LogWarning("Companion persist load failed: " + e.Message);
                return false;
            }
        }
    }
}