using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    [HarmonyPatch(typeof(InputScript), "LateUpdate")] internal static class InputScriptLateUpdatePatch {
        private static bool _forced;
        [HarmonyPrefix] private static void Prefix() {
            if (!Core.ForbidInputs && ((ModMenu.Visible && ModMenu.MouseOver) || (ChatWindow.Visible && ChatWindow.MouseOver) || CompanionHoverMenu.MouseOver)) {
                Core.ForbidInputs = true;
                _forced = true;
                Plugin.StopPlayerRunning();
            }
        }
        [HarmonyPostfix] private static void Postfix() {
            if (_forced) {
                Core.ForbidInputs = false;
                _forced = false;
            }
        }
    }
    [HarmonyPatch(typeof(Button), "Update")] internal static class ButtonUpdatePatch {
        [HarmonyPrefix] private static bool Prefix(Button __instance) {
            if (!((ModMenu.Visible && ModMenu.MouseOver) || (ChatWindow.Visible && ChatWindow.MouseOver) || CompanionHoverMenu.MouseOver)) return true;
            try {
                var col = __instance.GetComponent<Collider>();
                if (col == null) return true;
                var cam = Core.CamUI != null ? Core.CamUI.GetComponent<Camera>() : null;
                if (cam == null) return false;
                Ray ray = cam.ScreenPointToRay(Input.mousePosition);
                RaycastHit hit;
                if (col.Raycast(ray, out hit, 2000f)) return false;
} catch { }
            return true;
        }
    }
}