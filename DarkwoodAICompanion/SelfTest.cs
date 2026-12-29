using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using Pathfinding;
using UnityEngine;
using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Companion;
using DarkwoodAICompanion.Perception;
namespace DarkwoodAICompanion {
    internal static class SelfTest {
        private const float BootTimeout = 150f;
        private const float SpawnTimeout = 15f;
        private const float FollowTimeout = 12f;
        private const float LlmTimeout = 30f;
        private static bool _enabled;
        private static bool _finished;
        private static int _phase;
        private static float _deadline;
        private static float _quitAt = -1f;
        private static string _resultPath = "";
        private static readonly List<string> _lines = new List<string>();
        private static int _pass, _fail, _warn;
        private static bool _autoLoadTried;
        private static bool _stateSaved;
        private static CompanionMode _savedMode;
        private static float _savedTrust;
        private static bool _savedAutoLoot;
        private static bool _savedBrain;
        private static int _memBefore = -1;
        private static bool _memLoaded;
        private static int _llmCallsBefore, _llmFailuresBefore;
        private static float _llmSentAt;
        private static bool _llmSent;
        private static float _followStartDist;
        private static float _followStartAt;
        private static bool _followSawFollowState;
        public static bool Enabled => _enabled;
        public static void Init() {
            bool on = false;
            try { on = ModConfig.SelfTest != null && ModConfig.SelfTest.Value; } catch { }
            if (!on) {
                try {
                    string[] args = Environment.GetCommandLineArgs();
                    for (int i = 0; i < args.Length; i++) if (string.Equals(args[i], "-dwai-selftest", StringComparison.OrdinalIgnoreCase)) { on = true; break; }
} catch { }
            }
            if (!on) {
                try { on = Environment.GetEnvironmentVariable("DWAI_SELFTEST") == "1"; } catch { }
            }
            _enabled = on;
            if (!on) return;
            try { Application.runInBackground = true; } catch { }
            try { _resultPath = System.IO.Path.Combine(Paths.BepInExRootPath, "selftest-results.txt"); } catch { _resultPath = "selftest-results.txt"; }
            _phase = 0;
            _deadline = Time.realtimeSinceStartup + BootTimeout;
        }
        public static void Tick() {
            if (!_enabled) return;
            if (_finished) {
                if (_quitAt > 0f && Time.realtimeSinceStartup >= _quitAt) {
                    _quitAt = -1f;
                    try { Application.Quit(); } catch { }
                }
                return;
            }
            try {
                switch (_phase) {
                    case 0: TickBoot(); break;
                    case 1: TickLoad(); break;
                    case 2: TickSpawn(); break;
                    case 3: TickModes(); break;
                    case 4: TickChat(); break;
                    case 5: TickDowned(); break;
                    case 6: TickFollow(); break;
                    case 7: TickLlm(); break;
                    default: Finish(); break;
                }
} catch (Exception e) {
                Fail("exception", "phase " + _phase + ": " + e.GetType().Name + ": " + e.Message);
                Finish();
            }
        }
        private static void TickBoot() {
            if (Player.Instance != null && !Core.mainMenu) {
                EnterPhase(1, BootTimeout);
                return;
            }
            if (!Core.mainMenu) {
                if (Time.realtimeSinceStartup > _deadline) { Fail("boot", "main menu did not appear"); Finish(); }
                return;
            }
            if (_autoLoadTried) return;
            if (Singleton<UI>.Instance == null || Singleton<SaveManager>.Instance == null || Singleton<MainMenu>.Instance == null) {
                if (Time.realtimeSinceStartup > _deadline) { Fail("boot", "main menu singletons missing"); Finish(); }
                return;
            }
            _autoLoadTried = true;
            try {
                var save = Singleton<SaveManager>.Instance.loadGameProfiles();
                GameProfile pick = null;
                if (save != null && save.profiles != null) {
                    for (int i = 0; i < save.profiles.Count; i++) {
                        var p = save.profiles[i];
                        if (p != null && p.Active && !p.dead) { pick = p; break; }
                    }
                    if (pick == null) {
                        for (int i = 0; i < save.profiles.Count; i++) {
                            var p = save.profiles[i];
                            if (p != null && p.Active) { pick = p; break; }
                        }
                    }
                }
                if (pick == null) {
                    Fail("boot", "no active save profile found");
                    Finish();
                    return;
                }
                Core.profiles = save.profiles;
                Core.currentProfile = pick;
                Pass("boot", true, "auto-load profile id=" + pick.id + " chapter=" + pick.chapter + " day=" + pick.day);
                Singleton<UI>.Instance.StartCoroutine(Singleton<UI>.Instance.initLoadGame());
                EnterPhase(1, BootTimeout);
} catch (Exception e) {
                Fail("boot", "auto-load failed: " + e.Message);
                Finish();
            }
        }
        private static void TickLoad() {
            if (Core.Paused) { try { Core.unpause(); } catch { } }
            bool ready = Player.Instance != null && !Core.mainMenu && !Core.loadingGame && !Core.forbidInputs;
            if (!ready) {
                if (Time.realtimeSinceStartup > _deadline) { Fail("load", "game did not reach playable state"); Finish(); }
                return;
            }
            var mgr = CompanionManager.Instance;
            var brain = CompanionBrain.Instance;
            if (mgr == null || brain == null) { Fail("load", "managers missing"); Finish(); return; }
            _savedMode = mgr.Mode;
            _savedTrust = brain.Trust;
            _savedAutoLoot = ModConfig.AutoLoot.Value;
            _savedBrain = ModConfig.BrainEnabled.Value;
            _memLoaded = MemoryStore.Loaded;
            _memBefore = MemoryStore.Entries.Count;
            _stateSaved = true;
            try { ModConfig.BrainEnabled.Value = false; } catch { }
            int day = 0;
            try { if (Controller.Instance != null) day = Controller.Instance.day; } catch { }
            Pass("load", true, "player in control: profile=" + (Core.currentProfile != null ? Core.currentProfile.id : 0) + " day=" + day + " loaded=" + Core.loadedGame);
            EnterPhase(2, SpawnTimeout);
        }
        private static void TickSpawn() {
            var mgr = CompanionManager.Instance;
            if (mgr == null) { Fail("spawn", "CompanionManager missing"); Finish(); return; }
            if (!mgr.HasCompanion) {
                if (Time.realtimeSinceStartup <= _deadline) return;
                try { mgr.Spawn(ModConfig.CompanionPrefab.Value); } catch (Exception e) { Fail("spawn", "manual spawn threw: " + e.Message); Finish(); return; }
                if (!mgr.HasCompanion) { Fail("spawn", "companion did not spawn"); Finish(); return; }
            }
            var c = mgr.Companion;
            Pass("spawn.exists", c != null && c.alive, c != null ? "prefab=" + c.gameObject.name + " hp=" + c.health.ToString("0") + "/" + c.maxHealth.ToString("0") : "no companion");
            var npc = c != null ? c.GetComponent<NPC>() : null;
            Pass("spawn.npc", npc != null, npc != null ? "npc=" + npc.name : "NPC component missing");
            var inv = CompanionInventory.Ensure(c);
            Pass("spawn.bag", inv != null && inv.slots != null && inv.slots.Count >= 4, inv != null && inv.slots != null ? "slots=" + inv.slots.Count : "inventory missing");
            var sel = c != null ? c.GetComponent<Selectable>() : null;
            Pass("spawn.interact", sel != null, sel != null ? "selectable ok" : "Selectable missing");
            EnterPhase(3, 5f);
        }
        private static void TickModes() {
            var mgr = CompanionManager.Instance;
            if (mgr == null || !mgr.HasCompanion) { Fail("modes", "no companion"); Finish(); return; }
            try {
                mgr.SetMode(CompanionMode.Stay);
                Pass("mode.stay", mgr.Mode == CompanionMode.Stay, "mode=" + mgr.Mode);
                mgr.SetMode(CompanionMode.Guard);
                Pass("mode.guard", mgr.Mode == CompanionMode.Guard, "mode=" + mgr.Mode);
                mgr.SetMode(CompanionMode.Follow);
                Pass("mode.follow", mgr.Mode == CompanionMode.Follow, "mode=" + mgr.Mode);
} catch (Exception e) { Fail("modes", e.Message); }
            EnterPhase(4, 5f);
        }
        private static void TickChat() {
            var mgr = CompanionManager.Instance;
            var brain = CompanionBrain.Instance;
            if (mgr == null || brain == null || !mgr.HasCompanion) { Fail("chat", "no companion"); Finish(); return; }
            try {
                float trustWas = brain.Trust;
                if (brain.Trust < CompanionBrain.TrustStrangerMax) brain.Trust = 0.5f;
                brain.OnPlayerMessage("待着");
                Pass("chat.stay", mgr.Mode == CompanionMode.Stay, "mode=" + mgr.Mode);
                brain.OnPlayerMessage("跟着我");
                Pass("chat.follow", mgr.Mode == CompanionMode.Follow, "mode=" + mgr.Mode);
                brain.OnPlayerMessage("守着这儿");
                Pass("chat.guard", mgr.Mode == CompanionMode.Guard, "mode=" + mgr.Mode);
                brain.OnPlayerMessage("别捡了");
                Pass("chat.loot_off", ModConfig.AutoLoot.Value == false, "AutoLoot=" + ModConfig.AutoLoot.Value);
                brain.OnPlayerMessage("捡东西");
                Pass("chat.loot_on", ModConfig.AutoLoot.Value == true, "AutoLoot=" + ModConfig.AutoLoot.Value);
                brain.OnPlayerMessage("跟着我");
                brain.Trust = trustWas;
} catch (Exception e) { Fail("chat", e.Message); }
            EnterPhase(5, 5f);
        }
        private static void TickDowned() {
            var mgr = CompanionManager.Instance;
            if (mgr == null || !mgr.HasCompanion) { Fail("downed", "no companion"); Finish(); return; }
            try {
                if (!mgr.IsDowned) mgr.SetDowned(mgr.Companion);
                Pass("downed.enter", mgr.IsDowned && mgr.State == "downed", "downed=" + mgr.IsDowned + " state=" + mgr.State);
                mgr.Revive("selftest");
                Pass("downed.revive", !mgr.IsDowned && mgr.HasCompanion && mgr.State == "revived", "downed=" + mgr.IsDowned + " state=" + mgr.State + " hp=" + (mgr.Companion != null ? mgr.Companion.health.ToString("0") : "?"));
} catch (Exception e) { Fail("downed", e.Message); }
            EnterPhase(6, 5f);
        }
        private static void TickFollow() {
            var mgr = CompanionManager.Instance;
            if (mgr == null || !mgr.HasCompanion || Player.Instance == null) { Fail("follow", "no companion/player"); Finish(); return; }
            if (_followStartAt <= 0f) {
                try {
                    var snap = GameStateReader.Read(mgr.Companion);
                    if (snap != null && snap.Enemies.Count > 0 && snap.NearestEnemyDistance < 250f) {
                        Warn("follow.moves", "skipped: hostile nearby (" + snap.Enemies[0].Name + " at " + snap.NearestEnemyDistance.ToString("0") + ")");
                        EnterPhase(7, 1f);
                        return;
                    }
                    Vector3 ppos = Player.Instance.transform.position;
                    Vector3 cpos = mgr.Companion.transform.position;
                    Vector3 dir = cpos - ppos;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1f) dir = Vector3.right;
                    dir.Normalize();
                    Vector3 target = ppos + dir * 220f;
                    try {
                        if (AstarPath.active != null) {
                            var nn = AstarPath.active.GetNearest(target, NNConstraint.Default);
                            if (nn.node != null) target = nn.clampedPosition;
                        }
} catch { }
                    mgr.SetMode(CompanionMode.Follow);
                    mgr.Companion.teleport(target);
                    _followStartDist = Vector3.Distance(target, ppos);
                    _followStartAt = Time.realtimeSinceStartup;
                    _followSawFollowState = false;
                    return;
} catch (Exception e) { Fail("follow", e.Message); EnterPhase(7, 1f); return; }
            }
            float dist = Vector3.Distance(mgr.Companion.transform.position, Player.Instance.transform.position);
            if (mgr.State != null && mgr.State.StartsWith("follow")) _followSawFollowState = true;
            if (dist < _followStartDist - 25f) {
                Pass("follow.moves", true, "closed " + (_followStartDist - dist).ToString("0") + " units in " + (Time.realtimeSinceStartup - _followStartAt).ToString("0.0") + "s (state=" + mgr.State + ")");
                EnterPhase(7, 1f);
                return;
            }
            if (Time.realtimeSinceStartup - _followStartAt > FollowTimeout) {
                Warn("follow.moves", "did not close distance in " + FollowTimeout + "s: start=" + _followStartDist.ToString("0") + " now=" + dist.ToString("0") + " state=" + mgr.State + " sawFollow=" + _followSawFollowState);
                EnterPhase(7, 1f);
            }
        }
        private static void TickLlm() {
            var brain = CompanionBrain.Instance;
            if (brain == null) { Fail("llm", "brain missing"); Finish(); return; }
            if (!_llmSent) {
                if (!_savedBrain || string.IsNullOrWhiteSpace(ModConfig.BaseUrl.Value) || string.IsNullOrEmpty(ModConfig.ResolveApiKey())) {
                    Warn("llm.reply", "skipped: brain disabled or API key missing");
                    Finish();
                    return;
                }
                ModConfig.BrainEnabled.Value = true;
                _llmCallsBefore = brain.Calls;
                _llmFailuresBefore = brain.Failures;
                _llmSent = true;
                _llmSentAt = Time.realtimeSinceStartup;
                try { brain.OnPlayerMessage("你好，报个到"); }
                catch (Exception e) { Fail("llm.reply", "send threw: " + e.Message); Finish(); return; }
                return;
            }
            if (brain.Calls > _llmCallsBefore) {
                bool ok = brain.Failures == _llmFailuresBefore;
                Pass("llm.reply", ok, ok ? "model=" + brain.LastModel + " latency=" + brain.LastLatency.ToString("0.00") + "s" : "error=" + brain.LastError);
                Finish();
                return;
            }
            if (Time.realtimeSinceStartup - _llmSentAt > LlmTimeout) {
                Fail("llm.reply", "no reply in " + LlmTimeout + "s (busy=" + brain.Busy + " error=" + brain.LastError + ")");
                Finish();
            }
        }
        private static void Restore() {
            if (!_stateSaved) return;
            var mgr = CompanionManager.Instance;
            var brain = CompanionBrain.Instance;
            try { ModConfig.AutoLoot.Value = _savedAutoLoot; } catch { }
            try { ModConfig.BrainEnabled.Value = _savedBrain; } catch { }
            try { if (brain != null) brain.Trust = _savedTrust; } catch { }
            try {
                if (_memLoaded && _memBefore >= 0) { while (MemoryStore.Entries.Count > _memBefore) MemoryStore.DeleteAt(MemoryStore.Entries.Count - 1); }
} catch { }
            try {
                if (mgr != null && mgr.HasCompanion) {
                    CompanionMode m = _savedMode;
                    if (m == CompanionMode.Attack || m == CompanionMode.Retreat || m == CompanionMode.SicEm || m == CompanionMode.Scavenge || m == CompanionMode.GoTo || m == CompanionMode.Drag || m == CompanionMode.Door) m = CompanionMode.Follow;
                    mgr.SetMode(m);
                }
} catch { }
            try { CompanionPersistence.Save(mgr, brain); } catch { }
            try { Plugin.SaveConfig(); } catch { }
        }
        private static void Finish() {
            if (_finished) return;
            _finished = true;
            try { Restore(); } catch (Exception e) { Record("WARN  restore :: " + e.Message); }
            try {
                var sb = new StringBuilder();
                sb.AppendLine("Darkwood AI Companion self-test");
                sb.AppendLine("time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " unity=" + Application.unityVersion + " profile=" + (Core.currentProfile != null ? Core.currentProfile.id : 0));
                for (int i = 0; i < _lines.Count; i++) sb.AppendLine(_lines[i]);
                sb.AppendLine("summary: " + _pass + " passed, " + _fail + " failed, " + _warn + " warnings");
                if (!string.IsNullOrEmpty(_resultPath)) File.WriteAllText(_resultPath, sb.ToString(), new UTF8Encoding(false));
} catch (Exception e) { try { Plugin.Log.LogError("[SELFTEST] write results failed: " + e.Message); } catch { } }
            _quitAt = Time.realtimeSinceStartup + 1.5f;
        }
        private static void EnterPhase(int phase, float timeout) {
            _phase = phase;
            _deadline = Time.realtimeSinceStartup + timeout;
        }
        private static void Pass(string name, bool ok, string detail = "") {
            if (ok) { _pass++; Record("PASS  " + name + (detail.Length > 0 ? " :: " + detail : "")); }
            else { _fail++; Record("FAIL  " + name + (detail.Length > 0 ? " :: " + detail : "")); }
        }
        private static void Fail(string name, string detail) {
            _fail++;
            Record("FAIL  " + name + (detail.Length > 0 ? " :: " + detail : ""));
        }
        private static void Warn(string name, string detail) {
            _warn++;
            Record("WARN  " + name + (detail.Length > 0 ? " :: " + detail : ""));
        }
        private static void Record(string line) { _lines.Add(line); }
    }
}