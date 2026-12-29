using System.Net;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Companion;
namespace DarkwoodAICompanion {
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)] public class Plugin : BaseUnityPlugin {
        public const string PluginGuid = "com.darkwood.aicompanion";
        public const string PluginName = "Darkwood AI Companion";
        public const string PluginVersion = "1.0.0";
        internal static ManualLogSource Log;
        internal static Plugin Instance;
        private Harmony _harmony;
        private bool _enterHeld;
        private bool _reviveKeyHeld;
        private float _reviveHold;
        private float _enterSendAt = -1f;
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        private void Awake() {
            Instance = this;
            Log = Logger;
            try {
                Config.SaveOnConfigSet = false;
                ModConfig.Init(Config);
} catch (System.Exception e) { Log.LogError("Config init failed: " + e); }
            try { ServicePointManager.Expect100Continue = false; } catch { }
            try {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11;
                ServicePointManager.DefaultConnectionLimit = 16;
} catch { }
            CompanionManager.Instance = new CompanionManager();
            CompanionBrain.Instance = new CompanionBrain();
            CompanionBrain.Instance.Init();
            try { VoiceChat.Init(); } catch (System.Exception e) { Log.LogWarning("VoiceChat init failed: " + e.Message); }
            try { SelfTest.Init(); } catch (System.Exception e) { Log.LogError("SelfTest init failed: " + e); }
            _harmony = new Harmony(PluginGuid);
            var patchTypes = new[] {
                typeof(Patches.PlayerGetHitPatch), typeof(Patches.WorldGeneratorActivatePlayerPatch), typeof(Patches.WorldGeneratorOnLoadedSavePatch),
                typeof(Patches.InputScriptLateUpdatePatch), typeof(Patches.ButtonUpdatePatch), typeof(Patches.CompanionGetHitPatch), typeof(Patches.CompanionAttackCharacterPatch),
                typeof(Patches.CompanionAttackPlayerPatch), typeof(Patches.CompanionReactToCharacterPatch), typeof(Patches.CompanionAttackPatch), typeof(Patches.CompanionMeleeSpawnPatch),
                typeof(Patches.CompanionMeleeSensorPatch), typeof(Patches.CompanionBlockAutonomyPatch), typeof(Patches.CompanionRemoveMePatch), typeof(Patches.CompanionOnPathFailedPatch),
                typeof(Patches.CompanionDiePatch), typeof(Patches.CompanionCutInHalfPatch), typeof(Patches.CompanionOnAniFinishPatch), typeof(Patches.CompanionProcessAnimsPatch),
                typeof(Patches.CompanionReviveDisarmPatch), typeof(Patches.CompanionReviveAttemptPatch), typeof(Patches.CompanionTalkToPatch), typeof(Patches.CompanionNpcAwakePatch),
                typeof(Patches.CompanionNpcOnEnablePatch), typeof(Patches.CompanionNpcInitPatch), typeof(Patches.CompanionNpcInitStatePatch), typeof(Patches.CompanionNpcWantsToTalkPatch),
                typeof(Patches.CompanionEscPatch), typeof(Patches.EnemyTargetsCompanionPatch), typeof(Patches.CompanionNativeGetTransformPatch), typeof(Patches.CompanionNativeShakePatch),
                typeof(Patches.CompanionNativeFlameSpawnPatch), typeof(Patches.CompanionFlameSelfBurnPatch),
                typeof(Patches.CompanionNativePlayerInstancePatch), typeof(Patches.CompanionNativeRefreshRecipesPatch),
                typeof(Patches.CompanionNativeDisplayMessagePatch), typeof(Patches.CompanionNativeAddItemPatch),
                typeof(Patches.CompanionNativeRefreshLivesPatch), typeof(Patches.CompanionEffectInitPatch), typeof(Patches.CompanionEffectRemovePatch), typeof(Patches.CompanionStartCoroutinePatch),
                typeof(Patches.CompanionEffectRemoveIconPatch)
            };
            for (int i = 0; i < patchTypes.Length; i++) {
                try { _harmony.PatchAll(patchTypes[i]); }
                catch (System.Exception e) { Log.LogWarning("Harmony patch failed for " + patchTypes[i].Name + ": " + e.Message); }
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            Log.LogInfo($"{PluginName} v{PluginVersion} loaded (Unity {Application.unityVersion})");
            Log.LogInfo($"API base={ModConfig.BaseUrl.Value} model={ModConfig.Model.Value} fallback={ModConfig.FallbackModel.Value} key={(string.IsNullOrEmpty(ModConfig.ResolveApiKey()) ? "missing" : "set")}");
        }
        private void Update() {
            if (Input.GetKeyDown(KeyCode.F10) && !ModMenu.CapturingKey) ModMenu.Toggle();
            HandleHotkeys();
            try { VoiceChat.Update(); } catch (System.Exception e) { Plugin.Log.LogWarning("VoiceChat update: " + e.Message); }
            try { ApiChannels.Update(); } catch { }
            CheckNoGuiFlag();
            bool rawEnter = Application.isFocused && (GetAsyncKeyState(0x0D) & 0x8000) != 0;
            bool enterDown = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || (rawEnter && !_enterHeld);
            _enterHeld = rawEnter;
            CompanionHoverMenu.Update();
            HandleDownedRescueKey();
            UpdateHardwareCursor((ModMenu.Visible && ModMenu.MouseOver) || (ChatWindow.Visible && ChatWindow.MouseOver) || CompanionHoverMenu.MouseOver || DebugOverlay.MouseOver);
            if (ChatWindow.Visible && ChatWindow.InputFocused) {
                if (enterDown) _enterSendAt = Time.unscaledTime + 0.08f;
                if (_enterSendAt > 0f && Time.unscaledTime >= _enterSendAt) {
                    _enterSendAt = -1f;
                    ChatWindow.SendCurrent();
                }
                if (Controller.Instance != null && Player.Instance != null) {
                    try { Controller.Instance.forbidInputs(0.1f); } catch { }
                    StopPlayerRunning();
                }
} else {
                _enterSendAt = -1f;
                if (ModMenu.Visible && ModMenu.NameFocused && Controller.Instance != null && Player.Instance != null) {
                    try { Controller.Instance.forbidInputs(0.1f); } catch { }
                    StopPlayerRunning();
                }
                if (Input.GetMouseButton(0) && ((ModMenu.Visible && ModMenu.MouseOver) || (ChatWindow.Visible && ChatWindow.MouseOver) || CompanionHoverMenu.MouseOver || DebugOverlay.MouseOver)) {
                    if (Controller.Instance != null && Player.Instance != null) {
                        try { Controller.Instance.forbidInputs(0.05f); } catch { }
                    }
                }
            }
            try {
                var ui = Singleton<UI>.Instance;
                bool stuck = false;
                if (ui != null && !Core.mainMenu && !Core.loadingGame && !Core.Paused) { stuck = IsOpaqueOverlay(ui.blackScreenTop) || IsOpaqueOverlay(ui.blackScreen); }
                if (stuck) {
                    if (_blackOverlaySince <= 0f) _blackOverlaySince = Time.unscaledTime;
                    else if (Time.unscaledTime - _blackOverlaySince > 3f) {
                        _blackOverlaySince = 0f;
                        if (IsOpaqueOverlay(ui.blackScreenTop)) ui.tweenBlackScreenTop(new Color(0f, 0f, 0f, 0f), 0.4f);
                        if (IsOpaqueOverlay(ui.blackScreen)) ui.tweenBlackScreen(new Color(0f, 0f, 0f, 0f), 0.4f);
                        Log.LogInfo("[Fix] cleared stuck black overlay");
                    }
} else _blackOverlaySince = 0f;
} catch { }
            try {
                var ui = Singleton<UI>.Instance;
                bool loadingStuck = ui != null && ui.loadingScreen != null && ui.loadingScreen.activeInHierarchy
                    && !Core.loadingGame && !Core.mainMenu && Time.timeScale > 0f && Player.Instance != null;
                if (loadingStuck) {
                    if (_loadingStuckSince <= 0f) _loadingStuckSince = Time.unscaledTime;
                    else if (Time.unscaledTime - _loadingStuckSince > 12f) {
                        _loadingStuckSince = 0f;
                        Core.tweenColorInChildren(ui.loadingScreen, new Color(1f, 1f, 1f, 0f), 0.4f);
                        _pendingHideLoadingAt = Time.unscaledTime + 0.6f;
                        Log.LogInfo("[Fix] cleared stuck loading screen");
                    }
} else _loadingStuckSince = 0f;
} catch { }
            if (_pendingHideLoadingAt > 0f && Time.unscaledTime >= _pendingHideLoadingAt) {
                _pendingHideLoadingAt = 0f;
                try {
                    var ui = Singleton<UI>.Instance;
                    if (ui != null && ui.loadingScreen != null) { ui.loadingScreen.SetActive(false); Log.LogInfo("[Fix] loadingScreen.SetActive(false) done, active=" + ui.loadingScreen.activeInHierarchy); }
} catch { }
            }
            if (CompanionManager.Instance != null) CompanionManager.Instance.Update();
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.Update();
            if (SelfTest.Enabled) SelfTest.Tick();
        }
        private void HandleHotkeys() {
            if (ModMenu.CapturingKey) return;
            if (Core.mainMenu || Core.loadingGame || Core.Paused) return;
            var p = Player.Instance;
            if (p == null || !p.alive || p.dying) return;
            if (p.inMenu() || (p.Inventory != null && p.Inventory.open)) return;
            if (Controller.Instance != null && Controller.Instance.playingCutscene) return;
            if (Time.timeScale <= 0f) return;
            bool typingName = ModMenu.Visible && ModMenu.NameFocused;
            bool typingChat = ChatWindow.Visible && ChatWindow.InputFocused;
            KeyCode chatKey = ModConfig.ParseKey(ModConfig.ChatKey != null ? ModConfig.ChatKey.Value : "T", KeyCode.T);
            if (Input.GetKeyDown(chatKey) && !typingName && !typingChat) {
                ChatWindow.Open();
            }
            KeyCode hlKey = ModConfig.ParseKey(ModConfig.HighlightKey != null ? ModConfig.HighlightKey.Value : "H", KeyCode.H);
            if (Input.GetKeyDown(hlKey) && !typingName && !typingChat) {
                if (CompanionManager.Instance != null && CompanionManager.Instance.HasCompanion) {
                    CompanionManager.Instance.HighlightCompanion(10f);
                    ModMenu.Toast("已高亮同伴位置");
                }
            }
            KeyCode goKey = ModConfig.ParseKey(ModConfig.GoToKey != null ? ModConfig.GoToKey.Value : "G", KeyCode.G);
            if (Input.GetKeyDown(goKey) && !typingName && !typingChat) {
                var mgr = CompanionManager.Instance;
                if (mgr == null || !mgr.HasCompanion || mgr.IsDowned) ModMenu.Toast("同伴不在场或倒地");
                else mgr.GoToCursor();
            }
        }
        private static bool _cursorForced;
        private static bool _cursorPrev;
        private static float _blackOverlaySince;
        private static float _loadingStuckSince;
        private static float _pendingHideLoadingAt;
        private static bool _noGui;
        private static float _nextNoGuiCheck;
        private static void CheckNoGuiFlag() {
            if (Time.unscaledTime < _nextNoGuiCheck) return;
            _nextNoGuiCheck = Time.unscaledTime + 1f;
            try { _noGui = System.IO.File.Exists(System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "dwai_nogui.flag")); } catch { }
        }
        private static bool IsOpaqueOverlay(GameObject go) {
            if (go == null || !go.activeInHierarchy) return false;
            var sp = go.GetComponent<tk2dBaseSprite>();
            return sp != null && sp.color.a > 0.95f;
        }
        private static void UpdateHardwareCursor(bool overUi) {
            try {
                var g = Singleton<Globals>.Instance;
                if (g == null || g.controllerMode) {
                    if (_cursorForced) { _cursorForced = false; UnityEngine.Cursor.visible = _cursorPrev; }
                    return;
                }
                if (overUi) {
                    if (!_cursorForced) { _cursorPrev = UnityEngine.Cursor.visible; _cursorForced = true; }
                    if (!UnityEngine.Cursor.visible) UnityEngine.Cursor.visible = true;
} else if (_cursorForced) {
                    _cursorForced = false;
                    UnityEngine.Cursor.visible = _cursorPrev;
                }
} catch { }
        }
        internal void SaveCfg() {
            try { Config.Save(); } catch { }
        }
        internal static void SaveConfig() {
            try { if (Instance != null) Instance.SaveCfg(); } catch { }
        }
        private void OnGUI() {
            if (_noGui) {
                if (Event.current != null && Event.current.type == EventType.Repaint) { NativeUI.Begin(); NativeText.Clear(); NativeUI.Flush(); NativeText.Flush(); }
                return;
            }
            bool repaint = Event.current != null && Event.current.type == EventType.Repaint;
            if (repaint) { NativeUI.Flush(); NativeText.Flush(); NativeUI.Begin(); NativeText.Clear(); }
            if (ModConfig.ShowOverlay != null && ModConfig.ShowOverlay.Value) { DebugOverlay.Draw(); ModTheme.ClearClip(); }
            ChatWindow.Draw(); ModTheme.ClearClip();
            CompanionHoverMenu.Draw(); ModTheme.ClearClip();
            CompanionMarker.Draw(); ModTheme.ClearClip();
            CompanionHighlight.DrawGui();
            DrawDownedRescuePrompt();
            ModMenu.Draw(); ModTheme.ClearClip();
            UpdateHardwareCursor((ModMenu.Visible && ModMenu.MouseOver) || (ChatWindow.Visible && ChatWindow.MouseOver) || CompanionHoverMenu.MouseOver || DebugOverlay.MouseOver);
        }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            if (mode != LoadSceneMode.Single) return;
            try {
                if (Log != null) Log.LogInfo("sceneLoaded: " + scene.name + " -> ResetForScene");
                if (CompanionManager.Instance != null) CompanionManager.Instance.ResetForScene();
                if (CompanionBrain.Instance != null) CompanionBrain.Instance.ResetForScene(false);
} catch (System.Exception e) { if (Log != null) Log.LogError("sceneLoaded reset failed: " + e); }
        }
        private static float CompanionDistXZ(Transform a, Transform b) {
            Vector3 pa = a.position, pb = b.position;
            return Vector2.Distance(new Vector2(pa.x, pa.z), new Vector2(pb.x, pb.z));
        }
        private void TriggerProximityRescue(CompanionManager mgr, Player p) {
            string msg;
            bool ok = mgr.TryPlayerProximityRevive(out msg);
            if (!string.IsNullOrEmpty(msg)) {
                try { p.displayMessage(msg); } catch { }
                ChatWindow.AddLine(msg);
            }
        }
        internal static void StopPlayerRunning() {
            try {
                var p = Player.Instance;
                if (p != null && p.running) p.stopRunning(false, false);
            } catch { }
        }
        private static int KeyCodeToVk(KeyCode k) {
            if (k >= KeyCode.A && k <= KeyCode.Z) return 0x41 + (k - KeyCode.A);
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return 0x30 + (k - KeyCode.Alpha0);
            if (k >= KeyCode.F1 && k <= KeyCode.F12) return 0x70 + (k - KeyCode.F1);
            if (k == KeyCode.Space) return 0x20;
            return 0;
        }
        private void HandleDownedRescueKey() {
            KeyCode rk = ModConfig.ParseKey(ModConfig.ReviveKey != null ? ModConfig.ReviveKey.Value : "E", KeyCode.E);
            int vk = KeyCodeToVk(rk);
            bool rawDown = vk != 0 && Application.isFocused && (GetAsyncKeyState(vk) & 0x8000) != 0;
            bool held = rawDown || Input.GetKey(rk);
            _reviveKeyHeld = rawDown;
            var mgr = CompanionManager.Instance;
            var p = Player.Instance;
            bool downed = mgr != null && mgr.IsDowned && mgr.Companion != null;
            float need = Mathf.Max(0.2f, ModConfig.ReviveTime != null ? ModConfig.ReviveTime.Value : 5f);
            if (!downed) {
                _reviveHold = 0f;
                return;
            }
            float dist = (p != null) ? CompanionDistXZ(p.transform, mgr.Companion.transform) : 999f;
            bool blocked = (ChatWindow.Visible && ChatWindow.InputFocused) || ModMenu.CapturingKey || ModMenu.NameFocused || Core.mainMenu || Core.loadingGame || Core.Paused
                || p == null || !p.alive || p.dying || dist > 150f;
            if (!held || blocked) {
                _reviveHold = 0f;
                return;
            }
            _reviveHold += Time.unscaledDeltaTime;
            if (_reviveHold >= need) {
                _reviveHold = 0f;
                TriggerProximityRescue(mgr, p);
            }
        }
        private void DrawDownedRescuePrompt() {
            if (Core.mainMenu || Core.loadingGame || Core.Paused) return;
            var mgr = CompanionManager.Instance;
            var p = Player.Instance;
            if (mgr == null || !mgr.IsDowned || mgr.Companion == null || p == null || !p.alive || p.dying) return;
            if (CompanionDistXZ(p.transform, mgr.Companion.transform) > 150f) return;
            string name = ModConfig.CompanionName.Value;
            string keyName = ModConfig.KeyName(ModConfig.ParseKey(ModConfig.ReviveKey != null ? ModConfig.ReviveKey.Value : "E", KeyCode.E));
            float need = Mathf.Max(0.2f, ModConfig.ReviveTime != null ? ModConfig.ReviveTime.Value : 5f);
            float hold = Mathf.Clamp(_reviveHold, 0f, need);
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(mgr.Companion.transform.position);
            if (sp.z <= 0f) return;
            int prevDepth = GUI.depth;
            GUI.depth = -100;
            string shortLbl = hold > 0.05f
                ? ("[" + keyName + Loc.T("] 救助 ", "] Revive ") + name + " " + hold.ToString("0.0") + "/" + need.ToString("0.0") + "s")
                : ("[" + keyName + Loc.T("] 按住救助 ", "] Hold to revive ") + name);
            float dw = hold > 0.05f ? 190f : 150f, dh = 24f;
            var dotRect = new Rect(sp.x + 14f, (Screen.height - sp.y) - dh * 0.5f, dw, dh);
            ModTheme.DrawBox(dotRect, ModTheme.Window);
            var dst = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold };
            dst.normal.textColor = new Color(1f, 0.90f, 0.45f);
            ModTheme.DrawLabel(dotRect, shortLbl, dst);
            GUI.depth = prevDepth;
        }
        private void OnDestroy() {
            try { if (_cursorForced) { _cursorForced = false; UnityEngine.Cursor.visible = _cursorPrev; } } catch { }
            try { SceneManager.sceneLoaded -= OnSceneLoaded; } catch { }
            try {
                if (ModConfig.PersistState != null && ModConfig.PersistState.Value) CompanionPersistence.Save(CompanionManager.Instance, CompanionBrain.Instance);
} catch { }
            try {
                if (CompanionManager.Instance != null && CompanionManager.Instance.Companion != null) Companion.CompanionInventory.Save(CompanionManager.Instance.Companion);
} catch { }
            try { VoiceChat.Shutdown(); } catch { }
            try { Config.Save(); } catch { }
            _harmony?.UnpatchSelf();
            CompanionManager.Instance = null;
            CompanionBrain.Instance = null;
        }
    }
}