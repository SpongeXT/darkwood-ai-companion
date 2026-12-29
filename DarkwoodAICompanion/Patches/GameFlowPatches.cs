using HarmonyLib;
using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Companion;
namespace DarkwoodAICompanion.Patches {
    [HarmonyPatch(typeof(WorldGenerator), "activatePlayer")] internal static class WorldGeneratorActivatePlayerPatch {
        [HarmonyPrefix] private static void Prefix(out bool __state) { __state = Core.forbidInputs; }
        [HarmonyPostfix] private static void Postfix(bool __state) {
            if (!__state) return;
            try { if (CompanionManager.Instance != null) CompanionManager.Instance.OnPlayerActivated(); } catch (System.Exception e) {
                Plugin.Log.LogError("activatePlayer postfix failed: " + e);
            }
        }
    }
    [HarmonyPatch(typeof(WorldGenerator), "onLoadedSave")] internal static class WorldGeneratorOnLoadedSavePatch {
        [HarmonyPostfix] private static void Postfix() {
            try {
                if (CompanionManager.Instance != null) CompanionManager.Instance.ResetForScene();
                if (CompanionBrain.Instance != null) CompanionBrain.Instance.ResetForScene(false);
} catch (System.Exception e) { Plugin.Log.LogError("onLoadedSave postfix failed: " + e); }
        }
    }
}