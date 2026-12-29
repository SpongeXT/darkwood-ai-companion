using System.Collections.Generic;
using Pathfinding;
using UnityEngine;
using DarkwoodAICompanion.Brain;
using DarkwoodAICompanion.Perception;
namespace DarkwoodAICompanion.Companion {
    public enum CompanionMode {
        Follow, Stay, Guard, Attack,
        Retreat, SicEm, Scavenge, GoTo,
        Drag, Door
    }
    internal class CompanionManager {
        public static CompanionManager Instance;
        public Character Companion;
        public CompanionMode Mode = CompanionMode.Follow;
        public string State = "none";
        public Character CurrentEnemy;
        public Vector3 GuardPosition;
        public string LastEvent = "";
        public float LastEventTime;
        private float _nextScan;
        private float _nextRepath;
        private float _hitReactUntil;
        private Collider[] _myColliders;
        private Collider[] _playerColliders;
        private bool _collisionApplied;
        private bool _collisionIgnoreValue;
        private bool _combatInjected;
        private bool _following;
        private Character _blacklistedEnemy;
        private float _enemyBlacklistUntil;
        private float _enemyLostSince;
        private Character _stateEnemy;
        private string _attackState = "";
        private readonly List<Character> _hostiles = new List<Character>();
        private const int PathFailureLimit = 6;
        private const float PathFailureWindow = 12f;
        private const float SameDestinationEpsilon = 80f;
        private int _pathFailures;
        private float _lastPathFailureAt;
        private Vector3 _lastFailedTarget;
        private bool _hasLastFailedTarget;
        private float _deadSince;
        private Vector3 _stallPos;
        private float _stallSince;
        private bool _colliderSynced;
        private void SyncPlayerDamageRules(bool log) {
            if (Companion == null) return;
            Companion.doesNotTriggerTraps = false;
            Companion.doesNotTriggerMutatedTraps = false;
            Companion.diesOnBeartrap = false;
            var p = Player.Instance;
            if (p != null) {
                Companion.fireImmunity = p.fireImmunity;
                Companion.gasImmunity = p.gasImmunity;
                Companion.poisonImmunity = p.poisonImmunity;
                Companion.playerAcidImmunity = p.playerAcidImmunity;
                Companion.poisonResistance = p.poisonResistance;
                if (Companion.burnPrefab == null && p.burnPrefab != null) Companion.burnPrefab = p.burnPrefab;
            }
            if (log) { int pLayer = p != null ? p.gameObject.layer : -1; }
        }
        private void SyncPlayerColliderSize() {
            if (_colliderSynced || Companion == null || Player.Instance == null) return;
            try {
                var pCap = Player.Instance.GetComponent<CapsuleCollider>();
                var cCap = Companion.GetComponent<CapsuleCollider>();
                if (pCap != null && cCap != null && cCap.radius > pCap.radius) {
                    float oldR = cCap.radius;
                    cCap.radius = pCap.radius;
                    _colliderSynced = true;
                    return;
                }
                var pSph = Player.Instance.GetComponent<SphereCollider>();
                var cSph = Companion.GetComponent<SphereCollider>();
                if (pSph != null && cSph != null && cSph.radius > pSph.radius) {
                    float oldR = cSph.radius;
                    cSph.radius = pSph.radius;
                    _colliderSynced = true;
                    return;
                }
                _colliderSynced = true;
} catch { }
        }
        private bool _hadCompanion;
        private Vector3 _giveWayPos;
        private float _giveWaySince;
        private float _respawnAt;
        private bool _deathHandled;
        private int _lastDay = -1;
        private bool _sessionActive;
        private int _sessionProfileId = -1;
        private bool _pendingAutoSpawn;
        private CompanionMode _modeBeforeDeath = CompanionMode.Follow;
        private float _highlightUntil;
        private bool _highlightStuck;
        private float _stuckRetryAt;
        private float _stuckNotifyAt;
        private int _stuckCount;
        public float HighlightUntil => _highlightUntil;
        public bool HighlightIsStuck => _highlightStuck && Time.unscaledTime < _highlightUntil;
        public void HighlightCompanion(float seconds, bool stuck = false) {
            _highlightUntil = Mathf.Max(_highlightUntil, Time.unscaledTime + Mathf.Max(1f, seconds));
            _highlightStuck = stuck;
        }
        public bool HasCompanion => Companion != null && Companion.alive;
        public bool IsDowned { get; private set; }
        public bool IsReviving => _reviving;
        private bool _reviving;
        private float _reviveAnimUntil;
        public string DownedClip => _downedClip;
        private float _downedUntil;
        private float _downedMaxHealth;
        private string _downedClip = "";
        private CompanionMode _modeBeforeDowned = CompanionMode.Follow;
        private GameObject _downedInteract;
        private Character _sicEmTarget;
        private CompanionMode _sicEmReturnMode = CompanionMode.Follow;
        private float _sicEmUntil, _sicEmStillSince;
        private Vector3 _sicEmLastPos;
        private bool _sicEmPickArmed;
        private bool _gotoPickArmed;
        private Vector3 _gotoPos;
        private float _gotoUntil;
        private float _gotoHoldUntil;
        private float _gotoMarkerUntil;
        private int _gotoStuckCount;
        private const float GoToReach = 30f;
        private const float GoToTimeout = 60f;
        private const float GoToMarkerSeconds = 10f;
        private const float GoToMaxPlayerDistance = 2200f;
        private static readonly Collider[] SicEmPickBuffer = new Collider[32];
        private const int CharactersLayerMask = 2099200;
        private const float SicEmPickRadius = 120f, SicEmPickMaxPlayerDistance = 1800f;
        private const float SicEmTimeout = 45f, SicEmTargetLeash = 4000f, SicEmPlayerLeash = 2600f;
        private const float SicEmStallSeconds = 2.5f, SicEmStallMoveEpsilon = 15f;
        private Vector3 _lastPlayerPos;
        private bool _hasLastPlayerPos;
        private float _pendingFollowTeleportUntil;
        private const float FollowTeleportJump = 800f;
        private const float FollowTeleportMinDistance = 1500f;
        private Item _lootTarget;
        private float _lootScanAt;
        private float _lootCooldownUntil;
        private float _lootTargetSince;
        private Item _lootSkippedItem;
        private float _lootSkipUntil;
        private bool _lootFullNotified;
        private bool _bagWasOpen;
        private bool _suppressInventorySave;
        private static readonly Collider[] LootBuffer = new Collider[64];
        private const int LootLayerMask = 44165633;
        private const float LootPickupDistance = 30f;
        private const float LootTargetTimeout = 12f;
        private const float LootCandidateDelay = 0.8f;
        private const float LootSkipSeconds = 15f;
        private Item _scavengeTarget;
        private bool _scavengeTargetIsContainer;
        private Vector3 _scavengeTargetPos;
        private float _scavengeScanAt;
        private float _scavengeTargetSince;
        private float _scavengeStartedAt;
        private float _scavengeCooldownUntil;
        private Item _scavengeSkippedItem;
        private float _scavengeSkipUntil;
        private float _scavengeSearchSince;
        private float _scavengeArriveSince;
        private string _scavengePhase = "search";
        private bool _scavengeBagFullSaid;
        private bool _scavengeBagFull;
        private bool _scavengeUnreachable;
        private bool _scavengeUseAnchor;
        private Vector3 _scavengeAnchor;
        private bool _scavengeSummarySaid;
        private int _scavengeStuckCount;
        private readonly Dictionary<string, int> _scavengeFound = new Dictionary<string, int>();
        private static readonly Collider[] ScavengeBuffer = new Collider[1024];
        private const float ScavengeRadius = 420f;
        private const float ScavengeLeash = 1000f;
        private const float ScavengeMaxSeconds = 120f;
        private const float ScavengeTargetTimeout = 25f;
        private const float ScavengePickupDistance = 34f;
        private const float ScavengeSkipSeconds = 30f;
        private const float ScavengeSearchSeconds = 0.9f;
        private const float ScavengeReturnDistance = 14f;
        private const float ScavengeContainerReach = 24f;
        private const float ScavengeCorpseReach = 45f;
        public bool SicEmPickArmed => _sicEmPickArmed;
        public bool ArmSicEmPick() {
            if (!HasCompanion || IsDowned || Core.mainMenu || Core.loadingGame || Core.Paused) return false;
            _sicEmPickArmed = true;
            ChatWindow.ShowSubtitle("左键点怪，右键取消");
            return true;
        }
        public void CancelSicEm(string reason) {
            _sicEmPickArmed = false;
            if (Mode == CompanionMode.SicEm && HasCompanion && !IsDowned) EndSicEm(reason ?? "cancelled");
        }
        public bool GoToPickArmed => _gotoPickArmed;
        public Vector3 GoToTarget => _gotoPos;
        public bool ArmGoToPick() {
            if (!HasCompanion || IsDowned || Core.mainMenu || Core.loadingGame || Core.Paused) return false;
            _sicEmPickArmed = false;
            _gotoPickArmed = true;
            ChatWindow.ShowSubtitle("左键点地面：让它走过去（打怪 / 搜刮）；右键取消");
            return true;
        }
        public bool GoToCursor() {
            var p = Player.Instance;
            if (!HasCompanion || IsDowned || p == null || !p.alive || p.dying || Core.mainMenu || Core.loadingGame || Core.Paused || Time.timeScale <= 0f) return false;
            if ((Controller.Instance != null && Controller.Instance.playingCutscene) || p.inMenu() || (p.Inventory != null && p.Inventory.open) || ModMenu.MouseOver || ChatWindow.MouseOver) return false;
            Vector3 cursor;
            try { cursor = Core.mouseWorldPosition(true); } catch { return false; }
            Vector3 cpos = Companion.transform.position;
            if (Core.trueDistance(cursor, p.transform.position) > GoToMaxPlayerDistance) {
                ModMenu.Toast("太远了，指近一点");
                return false;
            }
            Character enemyAtCursor = PickSicEmTarget(cursor);
            if (enemyAtCursor != null && SicEm(enemyAtCursor)) {
                ModMenu.Toast("去打 " + enemyAtCursor.gameObject.name);
                return true;
            }
            bool emptyContainerHit;
            string emptyReason;
            Item containerAtCursor = PickContainerAtCursor(cursor, p.transform.position, out emptyContainerHit, out emptyReason);
            if (containerAtCursor != null) {
                ResetScavengeState();
                _scavengeTarget = containerAtCursor;
                _scavengeTargetIsContainer = true;
                _scavengeTargetPos = containerAtCursor.transform.position;
                _scavengeTargetSince = Time.time;
                _scavengeStartedAt = Time.time;
                _scavengeUseAnchor = true;
                _scavengeAnchor = containerAtCursor.transform.position;
                _scavengePhase = "search";
                SetMode(CompanionMode.Scavenge);
                ModMenu.Toast("去搜 " + containerAtCursor.gameObject.name);
                return true;
            }
            if (emptyContainerHit) {
                ModMenu.Toast("这个容器暂时不能搜");
                return false;
            }
            Vector3 snapped = SnapWalkable(cursor);
            bool ok = false;
            try { ok = Core.canWalkFromTo(cpos, snapped); } catch { }
            if (!ok) {
                for (int ring = 0; ring < 3 && !ok; ring++) {
                    float r = 40f + ring * 45f;
                    for (int i = 0; i < 8 && !ok; i++) {
                        float ang = i * 45f * Mathf.Deg2Rad;
                        Vector3 cand = SnapWalkable(cursor + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r));
                        try { ok = Core.canWalkFromTo(cpos, cand); } catch { }
                        if (ok) snapped = cand;
                    }
                }
            }
            if (!ok) {
                ModMenu.Toast("那里过不去");
                return false;
            }
            return GoTo(snapped);
        }
        private Item PickContainerAtCursor(Vector3 cursor, Vector3 playerPos, out bool emptyHit, out string emptyReason) {
            emptyHit = false;
            emptyReason = "";
            var p = Player.Instance;
            if (p != null && p.selectedObject != null) {
                Item selItem = p.selectedObject.GetComponent<Item>() ?? p.selectedObject.GetComponentInParent<Item>();
                if (selItem != null && !selItem.isDroppedItem && selItem.hasInventory) {
                    if (CompanionInventory.IsSearchableContainer(selItem, playerPos, 0f, true)) return selItem;
                    emptyHit = true;
                    emptyReason = selItem.gameObject.name + ":" + CompanionInventory.ExplainUnsearchableContainer(selItem, playerPos);
                }
            }
            const float pickRadius = 64f;
            int n = Physics.OverlapSphereNonAlloc(cursor, pickRadius, ScavengeBuffer, ~0, QueryTriggerInteraction.Collide);
            Item best = null;
            float bestDist = float.MaxValue;
            Item firstRejected = null;
            for (int i = 0; i < n; i++) {
                Collider col = ScavengeBuffer[i];
                ScavengeBuffer[i] = null;
                if (col == null) continue;
                Item item = col.GetComponent<Item>() ?? col.GetComponentInParent<Item>();
                if (item == null || item.isDroppedItem || !item.hasInventory) continue;
                if (!CompanionInventory.IsSearchableContainer(item, playerPos, 0f, true)) {
                    if (firstRejected == null) firstRejected = item;
                    continue;
                }
                float d = Core.trueDistance(cursor, item.transform.position);
                if (d < bestDist) {
                    bestDist = d;
                    best = item;
                }
            }
            if (best == null && firstRejected != null) {
                emptyHit = true;
                if (string.IsNullOrEmpty(emptyReason)) emptyReason = firstRejected.gameObject.name + ":" + CompanionInventory.ExplainUnsearchableContainer(firstRejected, playerPos);
            }
            return best;
        }
        public bool GoTo(Vector3 pos) {
            var c = Companion;
            if (c == null || !c.alive || IsDowned) return false;
            _sicEmPickArmed = false;
            _gotoPickArmed = false;
            if (Mode == CompanionMode.SicEm) CancelSicEm("goto");
            _gotoPos = pos;
            _gotoUntil = Time.time + GoToTimeout;
            _gotoMarkerUntil = Time.unscaledTime + GoToMarkerSeconds;
            _gotoStuckCount = 0;
            SetMode(CompanionMode.GoTo);
            State = "goto";
            return true;
        }
        private Item _dragItem;
        private Vector3 _dragDest;
        private float _dragUntil;
        private int _dragPhase;
        private HingeJoint _dragJoint;
        private float _dragOrigMass;
        private bool _dragMassChanged;
        private float _dragOrigWalk;
        private float _dragOrigChase;
        private float _dragOrigAiSpeed;
        private bool _dragSpeedChanged;
        private readonly CompanionRig _rig = new CompanionRig();
        private bool _dragSetBeingDragged;
        private float _dragStuckAt;
        private Vector3 _dragLastPos;
        private Vector3 _dragStartItemPos;
        private Item _lastDragItem;
        private Vector3 _lastDragStartPos;
        private bool _hasLastDragPos;
        private float _dragGrabReadyAt;
        private const float DragGrabPause = 0.35f;
        private const float DragReach = 42f;
        private const float DragGrabEdge = 30f;
        private const float DragDestReach = 50f;
        private const float DragApproachTimeout = 35f;
        private const float DragHaulTimeout = 40f;
        private const float DragMaxPlayerDistance = 900f;
        private const float DragHaulSpeed = 2.2f;
        private const float DragAnimSpeed = 0.45f;
        private const float DefaultWalkSpeed = 4.125f;
        private const float DefaultRunSpeed = 8.25f;
        public string LastDragFail = "";
        public bool IsDragging => _dragItem != null && _dragJoint != null;
        public bool IsHealing => _rig != null && _rig.IsHealing;
        public bool IsInBearTrap => Companion != null && (Companion.inBearTrap || Companion.startingInBearTrap || (_rig != null && _rig.IsInBearTrap));
        public float HealProgress => _rig != null ? _rig.HealProgress : 1f;
        private static int CountItemsInBag(Inventory inv, string type) {
            if (inv == null || inv.slots == null) return 0;
            int total = 0;
            for (int i = 0; i < inv.slots.Count; i++) {
                var sl = inv.slots[i];
                var it = sl != null ? sl.invItem : null;
                if (it != null && !InvItemClass.isNull(it) && it.type == type && it.amount > 0) total += it.amount;
            }
            return total;
        }
        public bool IsTorchLit => _torchOn;
        public bool IsHoldingAttackableLight => _torchOn && _torchItem != null && !InvItemClass.isNull(_torchItem) && _torchItem.baseClass != null && _torchItem.baseClass.isMelee;
        public bool IsHoldingNonAttackableLight => _torchOn && _torchItem != null && !InvItemClass.isNull(_torchItem) && _torchItem.baseClass != null && !_torchItem.baseClass.isMelee;
        private bool EnsureWeaponReadyForAttack() {
            if (IsHoldingNonAttackableLight) {
                string lt = _torchItem != null ? (_torchItem.type ?? "light") : "light";
                StopTorch(false);
                ApplyCompanionDamage();
            }
            return true;
        }
        public bool BeginPendingUse(InvItemClass item) {
            if (_rig == null || item == null || item.baseClass == null) return false;
            if (IsInBearTrap) { LastItemFail = "beartrap"; return false; }
            if (_pendingUseAt > 0f) { LastItemFail = "busy"; return false; }
            var bc = item.baseClass;
            float dur = EstimateUseDuration(bc);
            string startSnd = bc.attackSound ?? "";
            if (!string.IsNullOrEmpty(startSnd) && Companion != null) try { AudioController.Play(startSnd, Companion.transform, 0.85f, 0f, 0f); } catch { }
            _rig.TriggerHeal(dur, bc.aniLibrary ?? "", "");
            _pendingUseType = item.type ?? "";
            _pendingUseAt = Time.time + dur;
            _pendingUseIsBandage = _pendingUseType == "bandages" || _pendingUseType == "bandages_alcohol";
            return true;
        }
        private float EstimateUseDuration(InvItem bc) {
            float dur = 1.2f;
            try {
                string libName = bc != null ? (bc.aniLibrary ?? "") : "";
                tk2dSpriteAnimation lib = null;
                if (!string.IsNullOrEmpty(libName) && Player.Instance != null) lib = FindPlayerAnimLib(libName);
                if (lib == null && Player.Instance != null) lib = FindPlayerAnimLib("PlayerBandageAnims");
                if (lib != null) {
                    string[] cands = { "Bandage", "Bandaging", "Heal", "Use", "Eat", "Drink", "Fire1" };
                    for (int i = 0; i < cands.Length; i++) {
                        var cl = lib.GetClipByName(cands[i]);
                        if (cl != null && cl.frames != null && cl.frames.Length > 0 && cl.fps > 0.1f) { dur = Mathf.Clamp(cl.frames.Length / cl.fps, 0.6f, 2.5f); break; }
                    }
                }
} catch { }
            return dur;
        }
        private void SettlePendingUse() {
            string t = _pendingUseType ?? "";
            _pendingUseAt = 0f; _pendingUseType = ""; _pendingUseIsBandage = false;
            if (Companion == null || !Companion.alive || IsDowned) { try { _rig?.ClearDeferredHealSfx(); } catch { } return; }
            if (Companion.inBearTrap || Companion.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) { try { _rig?.ClearDeferredHealSfx(); } catch { } return; }
            try {
                bool applied = CompanionItemUse.ApplyConsumableNow(Companion, t);
                CompanionInventory.Save(Companion);
                if (_rig != null) { if (applied) _rig.ClearDeferredHealSfx(); else _rig.PlayDeferredHealSfx(); }
} catch { }
        }
        public bool UseBandage() {
            LastItemFail = "";
            var c = Companion;
            if (c == null || !c.alive || IsDowned) { LastItemFail = "downed"; return false; }
            if (IsInBearTrap) { LastItemFail = "beartrap"; return false; }
            if (c.maxHealth > 0f && c.health >= c.maxHealth - 1f) { LastItemFail = "full_hp"; return false; }
            var inv = c.inventory;
            if (inv == null || inv.slots == null) { LastItemFail = "no_bandage"; return false; }
            try {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var slot = inv.slots[i];
                    var it = slot != null ? slot.invItem : null;
                    if (it == null || InvItemClass.isNull(it) || it.amount <= 0) continue;
                    string t = it.type ?? "";
                    bool isAlc = t == "bandages_alcohol";
                    if (t != "bandages" && !isAlc) continue;
                    string aniLib = (it.baseClass != null && !string.IsNullOrEmpty(it.baseClass.aniLibrary)) ? it.baseClass.aniLibrary : "";
                    string snd = (it.baseClass != null && !string.IsNullOrEmpty(it.baseClass.getSound)) ? it.baseClass.getSound : "";
                    if (BeginPendingUse(it)) { return true; }
                    float oldHp = c.health;
                    if (Patches.CompanionNativeItemUse.Use(it, c)) {
                        try { CompanionInventory.Save(c); } catch { }
                        int leftCount = CountItemsInBag(inv, "bandages") + CountItemsInBag(inv, "bandages_alcohol");
                        return true;
                    }
                    Plugin.Log.LogWarning("[Heal] native use failed for " + t);
                    continue;
                }
} catch (System.Exception e) { Plugin.Log.LogWarning("[Heal] failed: " + e.Message); }
            LastItemFail = "no_bandage";
            return false;
        }
        public string EquippedWeaponHint() {
            string w = (_lastDamageWeapon ?? "").ToLowerInvariant();
            if (w.Contains("axe")) return "PlayerAxeAnims";
            if (w.Contains("shovel")) return "PlayerShovelAnims";
            if (w.Contains("board") || w.Contains("plank") || w.Contains("nail")) return "PlayerBoardAnims";
            if (w.Contains("pipe")) return "PlayerPipeAnims";
            if (w.Contains("pitchfork")) return "PlayerPitchforkAnims";
            return "";
        }
        public bool DragLastBack() {
            LastDragFail = "";
            if (IsInBearTrap) { LastDragFail = "beartrap"; return false; }
            if (_hasLastDragPos && _lastDragItem != null && IsDraggableItem(_lastDragItem, true)) {
                if (_lastDragItem.beingDragged && !IsDragging) { LastDragFail = "busy"; return false; }
                return StartDrag(_lastDragItem, _lastDragStartPos);
            }
            LastDragFail = "none";
            return false;
        }
        private Door FindNearestDoorForBarricade(Vector3 refPos) {
            Door[] doors = null;
            try { doors = UnityEngine.Object.FindObjectsOfType<Door>(); } catch { }
            if (doors == null) return null;
            Door best = null;
            float bestD = 650f;
            for (int i = 0; i < doors.Length; i++) {
                var d = doors[i];
                if (d == null || d.destroyed) continue;
                float dist = Core.trueDistance(DoorPos(d), refPos);
                if (dist < bestD) { bestD = dist; best = d; }
            }
            return best;
        }
        public bool DragNearest(Vector3 preferPoint, bool hasPreferPoint, string keyword = "", bool toDoor = false) {
            LastDragFail = "";
            var c = Companion;
            var p = Player.Instance;
            if (c == null || !c.alive || IsDowned || p == null) return false;
            if (IsInBearTrap) { LastDragFail = "beartrap"; return false; }
            Door door = null;
            if (toDoor) {
                Vector3 doorRef = hasPreferPoint && Core.trueDistance(preferPoint, p.transform.position) <= 500f
                    ? preferPoint
                    : p.transform.position;
                door = FindNearestDoorForBarricade(doorRef);
                if (door == null && doorRef != p.transform.position) door = FindNearestDoorForBarricade(p.transform.position);
                if (door == null) {
                    LastDragFail = "no_door";
                    ModMenu.Toast("附近没找到能抵的门");
                    return false;
                }
            }
            Item target = PickDragTarget(preferPoint, hasPreferPoint, keyword ?? "");
            if (target == null) {
                LastDragFail = "none";
                ModMenu.Toast("附近没找到能拖的东西");
                return false;
            }
            if (target.beingDragged) {
                LastDragFail = "busy";
                ModMenu.Toast("那个正被你拖着");
                return false;
            }
            if (target.GetComponent<HingeJoint>() != null) {
                LastDragFail = "busy";
                ModMenu.Toast("那个正被拖着呢");
                return false;
            }
            var rb = target.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) {
                LastDragFail = "heavy";
                ModMenu.Toast("那东西拖不动");
                return false;
            }
            Vector3 ipos = target.transform.position;
            Vector3 ppos = p.transform.position;
            Vector3 dest = ipos;
            bool destOk = false;
            if (door != null) {
                Vector3 dpos = DoorPos(door);
                Vector3 side = ppos - dpos;
                side.y = 0f;
                if (side.sqrMagnitude < 4f) { side = ipos - dpos; side.y = 0f; }
                if (side.sqrMagnitude < 4f) side = Vector3.forward;
                side.Normalize();
                Vector3 cand = dpos + side * 48f;
                Vector3 snapped;
                if (TrySnapWalkable(cand, out snapped)) { dest = snapped; destOk = true; }
                else { dest = SnapWalkable(cand); destOk = true; }
            }
            if (!destOk && hasPreferPoint && Core.trueDistance(preferPoint, ipos) >= 90f && Core.trueDistance(preferPoint, ppos) <= 700f) {
                Vector3 snapped;
                if (TrySnapWalkable(preferPoint, out snapped)) { dest = snapped; destOk = true; }
            }
            if (!destOk) {
                Vector3 dir = ipos - ppos;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) dir = c.transform.position - ipos;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
                dir.Normalize();
                float[] angles = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
                for (int i = 0; i < angles.Length; i++) {
                    Vector3 cand = ipos + Quaternion.Euler(0f, angles[i], 0f) * dir * 170f;
                    Vector3 snapped;
                    if (TrySnapWalkable(cand, out snapped)) { dest = snapped; destOk = true; break; }
                }
                if (!destOk) dest = SnapWalkable(ipos + dir * 170f);
            }
            return StartDrag(target, dest);
        }
        public bool StartDrag(Item item, Vector3 dest) {
            var c = Companion;
            if (c == null || !c.alive || IsDowned || item == null) return false;
            if (Mode == CompanionMode.SicEm) CancelSicEm("drag");
            StopDrag(true);
            _dragItem = item;
            _dragDest = dest;
            _dragPhase = 0;
            _dragUntil = Time.time + DragApproachTimeout;
            _dragStuckAt = 0f;
            _dragLastPos = c.transform.position;
            _dragStartItemPos = item.transform.position;
            _lastDragItem = item;
            _lastDragStartPos = item.transform.position;
            _hasLastDragPos = true;
            SetMode(CompanionMode.Drag);
            State = "drag-approach";
            return true;
        }
        public void StopDrag(bool release) {
            if (_dragJoint != null) {
                try { UnityEngine.Object.Destroy(_dragJoint); } catch { }
                _dragJoint = null;
            }
            if (_dragMassChanged && Companion != null) {
                try {
                    var rb = Companion.GetComponent<Rigidbody>();
                    if (rb != null) rb.mass = _dragOrigMass;
} catch { }
                _dragMassChanged = false;
            }
            if (_dragSpeedChanged && Companion != null) {
                try {
                    Companion.idleWalkSpeed = _dragOrigWalk;
                    Companion.chaseSpeed = _dragOrigChase;
                    if (Companion.AIpath != null) {
                        if (_dragOrigAiSpeed > 0f) Companion.AIpath.speed = _dragOrigAiSpeed;
                        Companion.AIpath.canMove = true;
                        Companion.AIpath.canSearch = true;
                    }
                    var rbC = Companion.GetComponent<Rigidbody>();
                    if (rbC != null) {
                        rbC.isKinematic = false;
                        rbC.velocity = Vector3.zero;
                        rbC.angularVelocity = Vector3.zero;
                    }
                    var anim = Companion.animator;
                    if (anim != null && anim.CurrentClip != null && anim.CurrentClip.fps > 0f) anim.ClipFps = anim.CurrentClip.fps;
} catch { }
                _dragSpeedChanged = false;
            }
            _dragGrabReadyAt = 0f;
            _nextRepath = 0f;
            _rig.TriggerDragStop(0.28f);
            if (_dragSetBeingDragged && _dragItem != null) {
                try { _dragItem.beingDragged = false; } catch { }
                _dragSetBeingDragged = false;
            }
            if (release && _dragItem != null) {
                try {
                    var rb = _dragItem.GetComponent<Rigidbody>();
                    if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
} catch { }
            }
            _dragItem = null;
            _dragPhase = 0;
        }
        private static bool IsDraggableItem(Item it, bool allowBeingDragged = false) {
            if (it == null || !it.draggable || it.isLight) return false;
            if (it.destroyed || it.disabled || !it.gameObject.activeInHierarchy) return false;
            if (!allowBeingDragged && it.beingDragged) return false;
            var rb = it.GetComponent<Rigidbody>();
            if (rb == null || rb.isKinematic) return false;
            return true;
        }
        private static bool DragNameMatches(Item it, string keyword) {
            if (string.IsNullOrEmpty(keyword)) return true;
            string real = "";
            try { real = it.getRealName() ?? ""; } catch { }
            string go = it.gameObject != null ? it.gameObject.name : "";
            if (real.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (go.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            switch (keyword) {
                case "衣柜":
                case "柜子":
                case "柜":
                case "橱柜":
                case "柜橱":
                case "木柜":
                case "药柜":
                case "wardrobe":
                case "cabinet":
                case "cupboard":
                case "dresser":
                case "locker":
                    return go.IndexOf("wardrobe", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("cabinet", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("cupboard", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("dresser", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("locker", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "箱子":
                case "木箱":
                case "板条箱":
                case "箱":
                case "crate":
                case "box":
                case "chest":
                    return go.IndexOf("crate", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("box", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("chest", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "家具":
                case "东西":
                case "它":
                case "他":
                case "她":
                case "摆设":
                case "障碍":
                case "furniture":
                case "stuff":
                case "it":
                    return true;
                case "桌子":
                case "木桌":
                case "桌":
                case "餐桌":
                case "书桌":
                case "茶几":
                case "table":
                case "desk":
                    return go.IndexOf("table", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("desk", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "椅子":
                case "椅":
                case "凳子":
                case "板凳":
                case "长凳":
                case "矮凳":
                case "凳":
                case "座":
                case "chair":
                case "stool":
                case "bench":
                    return go.IndexOf("chair", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("stool", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("bench", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("seat", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "架子":
                case "书架":
                case "货架":
                case "木架":
                case "shelf":
                case "rack":
                case "bookcase":
                    return go.IndexOf("shelf", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("rack", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("bookcase", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "沙发":
                case "sofa":
                case "couch":
                    return go.IndexOf("sofa", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("couch", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "床":
                case "木床":
                case "bed":
                    return go.IndexOf("bed", System.StringComparison.OrdinalIgnoreCase) >= 0;
                case "桶":
                case "木桶":
                case "barrel":
                case "keg":
                    return go.IndexOf("barrel", System.StringComparison.OrdinalIgnoreCase) >= 0 || go.IndexOf("keg", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || go.IndexOf("tub", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return false;
        }
        private Item PickDragTarget(Vector3 preferPoint, bool hasPreferPoint, string keyword) {
            var p = Player.Instance;
            if (p == null) return null;
            Vector3 ppos = p.transform.position;
            bool hasKw = !string.IsNullOrEmpty(keyword);
            try {
                if (p.selectedObject != null) {
                    var it = p.selectedObject.GetComponent<Item>();
                    if (IsDraggableItem(it, true) && DragNameMatches(it, keyword)) return it;
                }
} catch { }
            Item[] items = null;
            try { items = UnityEngine.Object.FindObjectsOfType<Item>(); } catch { }
            if (items == null) return null;
            Item best = null;
            if (hasKw) {
                float bestP = 900f;
                for (int i = 0; i < items.Length; i++) {
                    var it = items[i];
                    if (!IsDraggableItem(it, true) || !DragNameMatches(it, keyword)) continue;
                    float d = Core.trueDistance(it.transform.position, ppos);
                    if (d < bestP) { bestP = d; best = it; }
                }
                if (best == null && Companion != null) {
                    float bestC = 700f;
                    for (int i = 0; i < items.Length; i++) {
                        var it = items[i];
                        if (!IsDraggableItem(it, true) || !DragNameMatches(it, keyword)) continue;
                        float d = Core.trueDistance(it.transform.position, Companion.transform.position);
                        if (d < bestC) { bestC = d; best = it; }
                    }
                }
                return best;
            }
            if (hasPreferPoint) {
                float bestD = 110f;
                for (int i = 0; i < items.Length; i++) {
                    var it = items[i];
                    if (!IsDraggableItem(it)) continue;
                    float d = Core.trueDistance(it.transform.position, preferPoint);
                    if (d < bestD) { bestD = d; best = it; }
                }
                if (best != null) return best;
            }
            float bestP2 = 500f;
            for (int i = 0; i < items.Length; i++) {
                var it = items[i];
                if (!IsDraggableItem(it)) continue;
                float d = Core.trueDistance(it.transform.position, ppos);
                if (d < bestP2) { bestP2 = d; best = it; }
            }
            if (best != null) return best;
            if (Companion != null) {
                float bestC = 400f;
                for (int i = 0; i < items.Length; i++) {
                    var it = items[i];
                    if (!IsDraggableItem(it)) continue;
                    float d = Core.trueDistance(it.transform.position, Companion.transform.position);
                    if (d < bestC) { bestC = d; best = it; }
                }
            }
            return best;
        }
        private static bool InDragReach(Character c, Item item) {
            if (c == null || item == null) return false;
            Vector3 cpos = c.transform.position;
            if (Core.trueDistance(cpos, item.transform.position) <= DragReach) return true;
            try {
                Collider[] cols = item.GetComponentsInChildren<Collider>();
                for (int i = 0; i < cols.Length; i++) {
                    if (cols[i] == null || cols[i].isTrigger) continue;
                    Vector3 p = cols[i].ClosestPoint(cpos);
                    if (Vector3.Distance(p, cpos) <= DragGrabEdge) return true;
                }
} catch { }
            return false;
        }
        private bool AttachDragJoint(Item item) {
            var c = Companion;
            if (c == null || item == null) return false;
            var rb = c.GetComponent<Rigidbody>();
            if (rb == null) return false;
            try {
                if (item.GetComponent<HingeJoint>() != null) return false;
                Vector3 cpos = c.transform.position;
                Vector3 anchorWorld = item.transform.position;
                float bestD = float.MaxValue;
                Collider[] cols = item.GetComponentsInChildren<Collider>();
                for (int i = 0; i < cols.Length; i++) {
                    if (cols[i] == null || cols[i].isTrigger) continue;
                    Vector3 p = cols[i].ClosestPoint(cpos);
                    float d = Vector3.Distance(p, cpos);
                    if (d < bestD) { bestD = d; anchorWorld = p; }
                }
                var joint = item.gameObject.AddComponent<HingeJoint>();
                joint.autoConfigureConnectedAnchor = false;
                joint.connectedBody = rb;
                joint.axis = Vector3.forward;
                joint.anchor = item.transform.InverseTransformPoint(anchorWorld);
                joint.connectedAnchor = c.transform.InverseTransformPoint(anchorWorld);
                joint.useLimits = true;
                JointLimits limits = joint.limits;
                limits.max = 15f;
                joint.limits = limits;
                joint.enableCollision = true;
                joint.enablePreprocessing = false;
                _dragJoint = joint;
                _dragGrabReadyAt = Time.time + DragGrabPause;
                _dragOrigMass = rb.mass;
                if (rb.mass < 150f) { rb.mass = 150f; _dragMassChanged = true; }
                _dragOrigWalk = c.idleWalkSpeed;
                _dragOrigChase = c.chaseSpeed;
                _dragOrigAiSpeed = c.AIpath != null ? c.AIpath.speed : 0f;
                c.idleWalkSpeed = DragHaulSpeed;
                c.chaseSpeed = DragHaulSpeed;
                if (c.AIpath != null) c.AIpath.speed = DragHaulSpeed;
                _dragSpeedChanged = true;
                item.beingDragged = true;
                _dragSetBeingDragged = true;
                return true;
} catch (System.Exception e) {
                Plugin.Log.LogWarning("[Drag] attach failed: " + e.Message);
                return false;
            }
        }
        public bool SicEmNearest(string hint = "") {
            var p = Player.Instance;
            if (!HasCompanion || IsDowned || p == null || !p.alive || p.dying) return false;
            if (IsInBearTrap) { LastItemFail = "beartrap"; return false; }
            Vector3 ppos = p.transform.position;
            string h = (hint ?? "").ToLowerInvariant();
            string match = "";
            if (h.Contains("狗") || h.Contains("犬") || h.Contains("dog")) match = "dog";
            else if (h.Contains("狼") || h.Contains("wolf")) match = "wolf";
            else if (h.Contains("野人") || h.Contains("疯子") || h.Contains("暴徒") || h.Contains("人") || h.Contains("savage") || h.Contains("villager")) match = "savage";
            else if (h.Contains("鹿") || h.Contains("麋") || h.Contains("elk")) match = "elk";
            else if (h.Contains("女妖") || h.Contains("banshee")) match = "banshee";
            Character bestMatched = null;
            float bestMatchedDist = float.MaxValue;
            Character bestAny = null;
            float bestAnyDist = float.MaxValue;
            var all = GameStateReader.AllCharacters;
            for (int i = 0; i < all.Length; i++) {
                Character c = all[i];
                if (!IsSicEmCandidate(c, ppos)) continue;
                float d = Core.trueDistance(ppos, c.transform.position);
                if (d < bestAnyDist) { bestAnyDist = d; bestAny = c; }
                if (!string.IsNullOrEmpty(match)) {
                    string n = (c.gameObject.name ?? "").ToLowerInvariant();
                    bool hit = n.Contains(match) || (match == "savage" && (n.Contains("villager") || n.Contains("psycho") || n.Contains("bandit")));
                    if (hit && d < bestMatchedDist) { bestMatchedDist = d; bestMatched = c; }
                }
            }
            Character chosen = bestMatched != null ? bestMatched : bestAny;
            if (chosen == null) { return false; }
            bool ok = SicEm(chosen);
            return ok;
        }
        public bool SicEmAtCursor() {
            var p = Player.Instance;
            if (IsInBearTrap) { LastItemFail = "beartrap"; return false; }
            if (!HasCompanion || IsDowned || p == null || !p.alive || p.dying || Core.mainMenu || Core.loadingGame || Core.Paused || Time.timeScale <= 0f) { return false; }
            if ((Controller.Instance != null && Controller.Instance.playingCutscene) || p.inMenu() || (p.Inventory != null && p.Inventory.open) || ModMenu.MouseOver || ChatWindow.MouseOver) { return false; }
            Vector3 cursor;
            try { cursor = Core.mouseWorldPosition(true); } catch { return false; }
            Character target = PickSicEmTarget(cursor);
            if (target == null) {
                var direct = Core.GetCharacterAt(cursor);
                return false;
            }
            bool ok = SicEm(target);
            return ok;
        }
        private Character PickSicEmTarget(Vector3 cursor) {
            Vector3 ppos = Player.Instance.transform.position;
            Character direct = Core.GetCharacterAt(cursor) as Character;
            if (IsSicEmCandidate(direct, ppos)) return direct;
            Character best = null;
            float bestDist = float.MaxValue;
            var all = GameStateReader.AllCharacters;
            for (int i = 0; i < all.Length; i++) {
                Character c = all[i];
                if (c == null || c == best || !IsSicEmCandidate(c, ppos)) continue;
                float d = Core.trueDistance(c.transform.position, cursor);
                if (d <= SicEmPickRadius && d < bestDist) { bestDist = d; best = c; }
            }
            if (best != null) return best;
            int n = Physics.OverlapSphereNonAlloc(cursor, SicEmPickRadius, SicEmPickBuffer, CharactersLayerMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) {
                Collider col = SicEmPickBuffer[i];
                SicEmPickBuffer[i] = null;
                if (col == null) continue;
                Character c = col.GetComponentInParent<Character>();
                if (c == null && col.attachedRigidbody != null) c = col.attachedRigidbody.GetComponent<Character>();
                if (c == null || c == best || !IsSicEmCandidate(c, ppos)) continue;
                float d = Core.trueDistance(c.transform.position, cursor);
                if (d < bestDist) { bestDist = d; best = c; }
            }
            return best;
        }
        private bool IsSicEmCandidate(Character c, Vector3 playerPos) {
            return c != null && c != Companion && c.alive && !c.dying && c.gameObject.activeInHierarchy && GameStateReader.IsHostile(c, Companion)
                && Core.trueDistance(playerPos, c.transform.position) < SicEmPickMaxPlayerDistance;
        }
        public bool IsSicEmTarget(Character c) { return Mode == CompanionMode.SicEm && c != null && c == _sicEmTarget && c != Companion && c.alive && !c.dying && c.faction != Faction.player; }
        public bool SicEm(Character target) {
            if (target == null || Companion == null || !Companion.alive || IsDowned || target == Companion || !target.alive || target.dying || target.faction == Faction.player || !target.gameObject.activeInHierarchy) return false;
            if (Mode != CompanionMode.SicEm) _sicEmReturnMode = (Mode == CompanionMode.Stay || Mode == CompanionMode.Guard) ? Mode : CompanionMode.Follow;
            _sicEmTarget = target;
            Mode = CompanionMode.SicEm;
            CurrentEnemy = target;
            _sicEmUntil = Time.time + SicEmTimeout;
            _sicEmLastPos = Companion.transform.position;
            _sicEmStillSince = Time.time;
            _sicEmPickArmed = false;
            _enemyLostSince = 0f;
            _blacklistedEnemy = null;
            _enemyBlacklistUntil = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _committedTarget = null;
            _committedSince = 0f;
            _ownerHitAttacker = null;
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.SuppressAutoRetreat();
            FocusSicEmTarget();
            State = "sic-em:" + target.gameObject.name;
            NoteEvent("sic_em");
            return true;
        }
        private bool SicEmBusy(Character c) => c.attacking || c.dodging || c.gettingHit || c.recoveringFromHit || c.recoveringFromAttack || c.eating || c.playingCustomAni;
        public void NotifyCompanionHit(float duration = 0.6f) { _hitReactUntil = Mathf.Max(_hitReactUntil, Time.time + Mathf.Max(0.2f, duration)); }
        private void FocusSicEmTarget() {
            var c = Companion;
            var t = _sicEmTarget;
            if (c == null || t == null || c.inBearTrap || c.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) return;
            Transform tt = t.transform;
            c.lastKnownTargetPosition = tt.position;
            bool busy = SicEmBusy(c);
            if (c.target == tt && c.superTarget == tt && (busy || c.behaviour == Character.Behaviour.chasingTarget)) {
                if (!busy && c.AIpath != null) c.AIpath.setTarget(tt);
                return;
            }
            EnsureWeaponReadyForAttack();
            if (c.AIpath != null) { c.AIpath.canMove = true; c.AIpath.canSearch = true; }
            c.attackCharacter(tt);
        }
        private void UpdateSicEm(float now, Vector3 ppos) {
            var c = Companion;
            var t = _sicEmTarget;
            string reason = null;
            if (t == null) reason = "target gone";
            else if (!t.alive || t.dying) reason = "target dead";
            else if (!t.gameObject.activeInHierarchy) reason = "target left world";
            else if (t.invisible || t.ignoreMe) reason = "target hidden";
            else if (now >= _sicEmUntil) reason = "timeout";
            else if (Core.trueDistance(c.transform.position, t.transform.position) > SicEmTargetLeash) reason = "target out of reach";
            else if (Core.trueDistance(c.transform.position, ppos) > SicEmPlayerLeash) reason = "too far from player";
            if (reason != null) { EndSicEm(reason); return; }
            FocusSicEmTarget();
            TickSicEmStall(now, SicEmBusy(c));
            CurrentEnemy = t;
            State = "sic-em:" + t.gameObject.name;
        }
        private void TickSicEmStall(float now, bool busy) {
            var c = Companion;
            Vector3 pos = c.transform.position;
            if (busy || _sicEmStillSince <= 0f || Core.trueDistance(pos, _sicEmLastPos) > SicEmStallMoveEpsilon) { _sicEmLastPos = pos; _sicEmStillSince = now; return; }
            if (now - _sicEmStillSince < SicEmStallSeconds) return;
            _sicEmLastPos = pos;
            _sicEmStillSince = now;
            c.target = null;
            c.superTarget = null;
            c.currentAttack = null;
            c.specialAttacking = c.attacking = c.dodging = c.recoveringFromAttack = false;
            c.dontMoveTemporary = c.gettingHit = c.recoveringFromHit = false;
            if (c.AIpath != null) { c.AIpath.canMove = true; c.AIpath.canSearch = true; c.AIpath.setTarget(pos); }
            c.setBehaviour(Character.Behaviour.idle, true);
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _nextRepath = 0f;
            FocusSicEmTarget();
        }
        private void EndSicEm(string reason) {
            var c = Companion;
            var t = _sicEmTarget;
            _sicEmTarget = null;
            _sicEmPickArmed = false;
            if (c != null) {
                c.currentAttack = null;
                c.specialAttacking = c.attacking = c.dodging = c.recoveringFromAttack = false;
                Transform tt = t != null ? t.transform : null;
                if (tt != null && (c.target == tt || c.superTarget == tt)) c.stopAttacking(tt);
                c.target = null;
                c.superTarget = null;
                if (c.behaviour == Character.Behaviour.chasingTarget) c.setBehaviour(Character.Behaviour.idle, true);
                if (c.AIpath != null) c.AIpath.setTarget(c.transform.position);
            }
            CurrentEnemy = null;
            _stateEnemy = null;
            _attackState = "";
            _enemyLostSince = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _committedTarget = null;
            _committedSince = 0f;
            _ownerHitAttacker = null;
            CompanionMode back = _sicEmReturnMode;
            if (back != CompanionMode.Stay && back != CompanionMode.Guard) back = CompanionMode.Follow;
            Mode = back;
            if (c != null) { Configure(); Idle(); }
            State = "sic-em-end:" + reason;
            NoteEvent("sic_em_end");
        }
        public void SetDowned(Character c) {
            if (c == null || c != Companion || IsDowned || !c.alive || c.dying) return;
            IsDowned = true;
            _downedMaxHealth = c.maxHealth > 0f ? c.maxHealth : 120f;
            _modeBeforeDowned = Mode == CompanionMode.SicEm ? _sicEmReturnMode : Mode;
            if (Mode == CompanionMode.SicEm) Mode = _modeBeforeDowned;
            _sicEmTarget = null;
            _sicEmPickArmed = false;
            _lootTarget = null;
            ResetScavengeState();
            try { CompanionInventory.CloseIfOpen(c); } catch { }
            try { CompanionInventory.Save(c); } catch { }
            try { CompanionInteract.SetEnabled(c, false); } catch { }
            _downedUntil = ModConfig.DownedDuration.Value > 0f ? Time.time + ModConfig.DownedDuration.Value : 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            CurrentEnemy = null;
            _committedTarget = null;
            _committedSince = 0f;
            _ownerHitAttacker = null;
            c.health = 1f;
            c.alive = true;
            c.invulnerable = true;
            c.ignoreMe = true;
            c.dying = false;
            c.cuttingInHalf = false;
            c.cutInHalf = false;
            c.dontRotate = true;
            c.alignPosition = Vector3.zero;
            c.aggressiveness = Aggressiveness.neutral;
            c.target = null;
            c.superTarget = null;
            c.currentAttack = null;
            c.attacking = false;
            c.recoveringFromAttack = false;
            c.turningLeft = false;
            c.turningRight = false;
            c.PlayingAnim = false;
            MuteCompanionSounds(c);
            c.setBehaviour(Character.Behaviour.idle, true);
            try { c.removeFromPlayerAttackers(); } catch { }
            try {
                var cols = Core.getCharactersAround(c.transform.position, 400f);
                for (int i = 0; i < cols.Length; i++) {
                    var other = cols[i] != null ? cols[i].GetComponentInParent<Character>() : null;
                    if (other == null || other == c) continue;
                    if (other.target == c.transform || other.superTarget == c.transform) {
                        other.target = null;
                        other.superTarget = null;
                        if (other.AIpath != null) other.AIpath.setTarget(other.transform.position);
                    }
                }
} catch { }
            if (c.AIpath != null) {
                c.AIpath.canMove = false;
                c.AIpath.canSearch = false;
                c.AIpath.speed = 0f;
                c.AIpath.setTarget(c.transform.position);
            }
            _downedClip = PickDownedClip(c);
            c.clipToPlay = _downedClip;
            if (c.animator != null && !string.IsNullOrEmpty(_downedClip)) {
                try { c.animator.Play(_downedClip); } catch { }
            }
            EndVault();
            SetCompanionSolidColliders(false);
            CreateDownedInteract(c);
            State = "downed";
            NoteEvent("companion_downed");
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionDowned();
        }
        private void SetCompanionSolidColliders(bool enabled) {
            if (Companion == null) return;
            try {
                var cols = Companion.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) { if (cols[i] != null && !cols[i].isTrigger) cols[i].enabled = enabled; }
} catch { }
        }
        private string _savedIdle, _savedIdleLoop, _savedAggressive, _savedDefensive, _savedIdleLoopAggressive;
        private bool _soundsMuted;
        private void MuteCompanionSounds(Character c) {
            if (c == null || c.sounds == null || _soundsMuted) return;
            try {
                _savedIdle = c.sounds.idle;
                _savedIdleLoop = c.sounds.idleLoop;
                _savedAggressive = c.sounds.aggressive;
                _savedDefensive = c.sounds.defensive;
                _savedIdleLoopAggressive = c.sounds.idleLoopAggressive;
                c.sounds.idle = "";
                c.sounds.idleLoop = "";
                c.sounds.aggressive = "";
                c.sounds.defensive = "";
                c.sounds.idleLoopAggressive = "";
                if (c.sounds.idleAudioObject != null) { c.sounds.idleAudioObject.Stop(0.2f); c.sounds.idleAudioObject = null; }
                _soundsMuted = true;
} catch { }
        }
        private void RestoreCompanionSounds(Character c) {
            if (c == null || c.sounds == null || !_soundsMuted) return;
            try {
                c.sounds.idle = _savedIdle;
                c.sounds.idleLoop = _savedIdleLoop;
                c.sounds.aggressive = _savedAggressive;
                c.sounds.defensive = _savedDefensive;
                c.sounds.idleLoopAggressive = _savedIdleLoopAggressive;
} catch { }
            _soundsMuted = false;
        }
        public bool IsDownedInteract(Item item) { return item != null && _downedInteract != null && item.gameObject == _downedInteract; }
        private static string PickDownedClip(Character c) {
            try {
                var lib = c.animator != null ? c.animator.Library : null;
                if (lib != null && lib.clips != null) {
                    string[] names = { "Death1", "Death2", "Death3", "Idle" };
                    for (int i = 0; i < names.Length; i++) {
                        for (int j = 0; j < lib.clips.Length; j++) { if (lib.clips[j] != null && lib.clips[j].name == names[i]) return names[i]; }
                    }
                }
} catch { }
            return "";
        }
        private void CreateDownedInteract(Character c) {
            try {
                if (_downedInteract != null) Object.Destroy(_downedInteract);
                var go = new GameObject("CompanionDownedInteract");
                go.layer = 14;
                go.transform.SetParent(c.transform, false);
                go.transform.localPosition = Vector3.zero;
                var col = go.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(80f, 80f, 100f);
                var item = go.AddComponent<Item>();
                item.useDefaultName = true;
                item.name = "";
                item.isDroppedItem = false;
                item.doesNotNeedItemToDisarm = true;
                item.disarmTime = ModConfig.ReviveTime.Value;
                item.disarmChance = 2f;
                item.isSelectable = true;
                var sel = go.AddComponent<Selectable>();
                sel.overrideCanSeeAtCursor = true;
                sel.noCycle = false;
                var tr = go.AddComponent<Trigger>();
                tr.canDisarm = true;
                tr.triggered = false;
                tr.active = false;
                tr.affectsPlayer = false;
                tr.affectsCharacters = false;
                tr.multipleTrigger = false;
                tr.bendDownToDisarm = true;
                _downedInteract = go;
} catch (System.Exception e) { Plugin.Log.LogWarning("CreateDownedInteract failed: " + e.Message); }
        }
        public bool CanAffordReviveCost() { return true; }
        public bool TryPlayerProximityRevive(out string msg) {
            msg = "";
            if (!IsDowned || Companion == null) return false;
            var p = Player.Instance;
            if (p == null || !p.alive || p.dying) return false;
            Revive("hand");
            msg = "已救助 " + ModConfig.CompanionName.Value + "。";
            return true;
        }
        public bool TryConsumeReviveCost() { return true; }
        public void Revive(string reason) {
            if (!IsDowned) return;
            var c = Companion;
            IsDowned = false;
            if (_downedInteract != null) {
                try {
                    var p = Player.Instance;
                    if (p != null && p.disarmingTrap && p.selectedObject == _downedInteract.transform) {
                        p.interruptProgressBar();
                        p.stopAllPerformingActionAnims();
                    }
                    if (p != null && p.selectedObject == _downedInteract.transform) p.deselectObject(true);
} catch { }
                try { Object.Destroy(_downedInteract); } catch { }
                _downedInteract = null;
            }
            if (c == null) return;
            c.alive = true;
            c.invulnerable = false;
            c.ignoreMe = false;
            c.dying = false;
            c.cuttingInHalf = false;
            c.cutInHalf = false;
            c.gettingHit = false;
            c.recoveringFromHit = false;
            c.immobilised = false;
            c.spawning = false;
            c.jumping = false;
            c.dodging = false;
            c.dontRotate = false;
            c.dontRotateNoReset = false;
            c.dontMove = false;
            c.dontMoveTemporary = false;
            c.eating = false;
            c.inBearTrap = false;
            c.startingInBearTrap = false;
            c.endingInBearTrap = false;
            c.sleeping = false;
            c.wakingUp = false;
            c.playingCustomAni = false;
            c.customAni = "";
            c.startingCustomAni = false;
            c.endingCustomAni = false;
            c.wantToJumpThroughWindow = false;
            c.turningLeft = false;
            c.turningRight = false;
            c.startingLeftRotate = false;
            c.endingLeftRotate = false;
            c.startingRightRotate = false;
            c.endingRightRotate = false;
            c.scared = false;
            c.headingForLure = false;
            c.queuedAction = "";
            c.baseLocation = null;
            if (c.waypoints != null) c.waypoints.Clear();
            c.currentWaypoint = null;
            c.alignPosition = Vector3.zero;
            c.PlayingAnim = false;
            try { c.stopImmobilise(); } catch { }
            try {
                var rb = c.GetComponent<Rigidbody>();
                if (rb != null) { rb.constraints = c.normalConstraints; rb.isKinematic = false; }
} catch { }
            float maxHp = _downedMaxHealth > 0f ? _downedMaxHealth : (c.maxHealth > 0f ? c.maxHealth : 120f);
            c.health = Mathf.Max(20f, Mathf.Round(maxHp * 0.55f));
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _giveWaySince = 0f;
            _stallSince = 0f;
            _stuckRetryAt = 0f;
            _highlightUntil = 0f;
            float getUpDur = CompanionRig.GetUpFromGroundDuration();
            _reviving = true;
            _reviveAnimUntil = Time.time + getUpDur;
            if (c.AIpath != null) {
                c.AIpath.canMove = false;
                c.AIpath.canSearch = false;
                c.AIpath.speed = 0f;
                c.AIpath.setTarget(c.transform.position);
            }
            try {
                c.assignIdleClip("Idle");
                c.clipToPlay = "Idle";
                if (c.animator != null && c.animator.GetClipByName("Idle") != null) c.animator.Play("Idle");
} catch { }
            SetCompanionSolidColliders(true);
            RestoreCompanionSounds(c);
            try { CompanionInventory.Ensure(c); } catch { }
            try { CompanionInteract.Ensure(c); CompanionInteract.SetEnabled(c, true); } catch { }
            try { Configure(); } catch (System.Exception e) { Plugin.Log.LogWarning("Revive Configure failed: " + e.Message); }
            var m = _modeBeforeDowned;
            if (m == CompanionMode.Attack || m == CompanionMode.SicEm || m == CompanionMode.Scavenge) m = CompanionMode.Follow;
            SetMode(m);
            State = "reviving";
            NoteEvent("companion_revived");
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionRevived(reason);
        }
        private void UpdateDowned(bool dayChanged) {
            var c = Companion;
            if (c == null) { IsDowned = false; return; }
            if (_torchOn) StopTorch(true);
            State = "downed";
            if (c.health > 1f) c.health = 1f;
            if (c.target != null || c.superTarget != null) {
                c.target = null;
                c.superTarget = null;
            }
            if (c.aggressiveness != Aggressiveness.neutral) c.aggressiveness = Aggressiveness.neutral;
            if (c.AIpath != null) {
                c.AIpath.canMove = false;
                c.AIpath.canSearch = false;
                c.AIpath.speed = 0f;
            }
            bool timerDue = ModConfig.AutoReviveByTimer != null && ModConfig.AutoReviveByTimer.Value && _downedUntil > 0f && Time.time >= _downedUntil;
            bool dayDue = ModConfig.ReviveOnNextDay.Value && dayChanged;
            if (timerDue || dayDue) Revive(timerDue ? "timer" : "dawn");
        }
        public void Spawn(string prefab) {
            if (Player.Instance == null) {
                Plugin.Log.LogWarning("Spawn: player not in game yet");
                return;
            }
            Despawn();
            Vector3 ppos = Player.Instance.transform.position;
            Vector3 pos = FindSpawnSpot(ppos);
            GameObject prefabGo = Resources.Load<GameObject>("Prefabs/Characters/" + prefab);
            if (prefabGo == null) prefabGo = Resources.Load<GameObject>("Characters/" + prefab);
            if (prefabGo == null) {
                Plugin.Log.LogError("Spawn failed: prefab not found: " + prefab);
                return;
            }
            CompanionInteract.Spawning = true;
            try {
                GameObject go = Object.Instantiate(prefabGo, pos, Quaternion.Euler(90f, 0f, 0f));
                go.name = prefabGo.name;
                Companion = go.GetComponent<Character>();
                if (Companion == null) {
                    Plugin.Log.LogError("Spawn: no Character component on Characters/" + prefab);
                    Object.Destroy(go);
                    return;
                }
                _nextRepath = 0f;
                _myColliders = null;
                _playerColliders = null;
                _collisionApplied = false;
                _combatInjected = false;
                _following = false;
                _stateEnemy = null;
                _attackState = "";
                _deathHandled = false;
                _deadSince = 0f;
                _respawnAt = 0f;
                _pendingAutoSpawn = false;
                _lootTarget = null;
                _lootSkippedItem = null;
                _lootSkipUntil = 0f;
                _lootTargetSince = 0f;
                ResetScavengeState();
                _bagWasOpen = false;
                Mode = CompanionMode.Follow;
                try {
                    Companion.npc = null;
                    Core.removeFromSaveable(go.transform);
                    var so = go.GetComponent<SaveableObject>();
                    if (so != null) { so.dontSave = true; so.removeFromSavedObjects(); }
} catch { }
                Companion.spawnedManually = true;
                Companion.dummy = false;
                Companion.animationPreview = false;
                Companion.sleeping = false;
                Companion.temporarySpawned = false;
                Companion.spawnPoint = pos;
                Companion.lastKnownTargetPosition = pos;
                Companion.target = null;
                Companion.superTarget = null;
                Configure();
                try { CompanionInventory.Ensure(Companion); CompanionInventory.Load(Companion); } catch { }
                try { CompanionInteract.Ensure(Companion); } catch { }
                try { _rig.Attach(Companion); } catch { }
                try { Companion.enableComponents(true); } catch (System.Exception e) { Plugin.Log.LogWarning("enableComponents(true) failed: " + e.Message); }
                try { Singleton<Controller>.Instance.waitFramesAndRun(() => { try { if (Companion != null && !Companion.initialized) Companion.init(); } catch (System.Exception ex) { Plugin.Log.LogWarning("deferred init failed: " + ex.Message); } try { if (Companion != null) { Companion.enableComponents(true); Configure(); } try { Patches.CompanionNativePlayer2.ProbeShell(Companion.transform); } catch (System.Exception pex) { Plugin.Log.LogWarning("[NativeProbe] call threw: " + pex.Message); } } catch { } }, 1); } catch { }
                try { var rb2 = Companion.GetComponent<Rigidbody>(); if (rb2 != null) rb2.constraints = (rb2.constraints & ~RigidbodyConstraints.FreezePosition) & ~RigidbodyConstraints.FreezeRotation; } catch { }
                State = "spawned";
                CompanionPersistence.Save(this, CompanionBrain.Instance);
} finally { CompanionInteract.Spawning = false; }
        }
        public void Despawn() {
            if (Companion != null || _hadCompanion) _hadCompanion = false;
            try { StopDrag(true); } catch { }
            try { StopTorch(false); } catch { }
            try { _rig.Dispose(); } catch { }
            _autoThrowUntil = 0f;
            _autoTorchMutedUntil = 0f;
            _nextAutoFlareAt = 0f;
            _nextAutoMolotovAt = 0f;
            _throwCooldownUntil = 0f;
            LastItemFail = "";
            if (Companion != null) {
                if (!_suppressInventorySave) { try { CompanionInventory.Save(Companion); } catch { } }
                try { CompanionInventory.CloseIfOpen(Companion); } catch { }
                try { Object.Destroy(Companion.gameObject); } catch { }
            }
            Companion = null;
            try { CompanionHighlight.Destroy(); } catch { }
            _lootTarget = null;
            _lootScanAt = 0f;
            _lootCooldownUntil = 0f;
            _lootTargetSince = 0f;
            _lootSkippedItem = null;
            _lootSkipUntil = 0f;
            _lootFullNotified = false;
            ResetScavengeState();
            _bagWasOpen = false;
            _giveWaySince = 0f;
            _stuckRetryAt = 0f;
            _highlightUntil = 0f;
            CurrentEnemy = null;
            _myColliders = null;
            _playerColliders = null;
            _collisionApplied = false;
            _combatInjected = false;
            _stateEnemy = null;
            _attackState = "";
            _deathHandled = false;
            _deadSince = 0f;
            _respawnAt = 0f;
            _ownerHitAttacker = null;
            _ownerHitAt = -999f;
            _committedTarget = null;
            _lastKillRecorded = null;
            _committedSince = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _sicEmTarget = null;
            _sicEmPickArmed = false;
            IsDowned = false;
            _downedInteract = null;
            _downedClip = "";
            _downedUntil = 0f;
            _downedMaxHealth = 0f;
            _modeBeforeDowned = CompanionMode.Follow;
            _soundsMuted = false;
            _stallSince = 0f;
            State = "none";
        }
        public void ResetForScene() {
            Despawn();
            _hostiles.Clear();
            _nextScan = 0f;
            _nextRepath = 0f;
            _lastDay = -1;
            _pendingAutoSpawn = false;
            _stuckRetryAt = 0f;
            _highlightUntil = 0f;
            _hasLastPlayerPos = false;
            _pendingFollowTeleportUntil = 0f;
            LastEvent = "";
            LastEventTime = 0f;
        }
        public void OnPlayerActivated() {
            if (Player.Instance == null) return;
            bool loaded = Core.loadedGame;
            int pid = Core.currentProfile != null ? Core.currentProfile.id : 0;
            bool newSession = !_sessionActive || _sessionProfileId != pid;
            bool profileChanged = _sessionActive && _sessionProfileId != pid;
            _sessionActive = true;
            _sessionProfileId = pid;
            var brain = CompanionBrain.Instance;
            if (profileChanged) _suppressInventorySave = true;
            ResetForScene();
            _suppressInventorySave = false;
            if (loaded) {
                CompanionMode savedMode = CompanionMode.Follow;
                string savedPrefab = "";
                float savedTrust = -1f;
                bool hasSaved = ModConfig.PersistState.Value && CompanionPersistence.Load(out savedMode, out savedPrefab, out savedTrust);
                if (hasSaved) {
                    Mode = NormalizeMode(savedMode);
                    if (!string.IsNullOrEmpty(savedPrefab)) ModConfig.CompanionPrefab.Value = savedPrefab;
                    if (brain != null) brain.ResetForLoad(savedTrust);
} else if (newSession) {
                    Mode = CompanionMode.Follow;
                    if (brain != null) brain.ResetForLoad(-1f);
} else {
                    Mode = NormalizeMode(Mode);
                    if (brain != null) brain.ResetForScene(false);
                }
} else if (newSession) {
                Mode = CompanionMode.Follow;
                try { CompanionInventory.ClearSaved(); } catch { }
                if (brain != null) brain.ResetForNewGame();
} else {
                Mode = NormalizeMode(Mode);
                if (brain != null) brain.ResetForScene(false);
            }
            if (!ModConfig.AutoSpawn.Value) return;
            if (!CanAutoSpawn()) {
                _pendingAutoSpawn = true;
                return;
            }
            DoAutoSpawn();
        }
        private static CompanionMode NormalizeMode(CompanionMode mode) {
            if (mode == CompanionMode.Stay || mode == CompanionMode.Guard) return mode;
            return CompanionMode.Follow;
        }
        private bool CanAutoSpawn() {
            if (Core.mainMenu || Core.loadingGame) return false;
            if (Player.Instance == null || !Player.Instance.alive || Player.Instance.dying) return false;
            if (Dreams.Instance != null && Dreams.Instance.dreaming) return false;
            return true;
        }
        private void DoAutoSpawn() {
            CompanionMode desired = NormalizeMode(Mode);
            Spawn(ModConfig.CompanionPrefab.Value);
            if (Companion != null && desired != CompanionMode.Follow) SetMode(desired);
        }
        private int CurrentDay() {
            var ctrl = Controller.Instance;
            return ctrl != null ? ctrl.day : -1;
        }
        private void OnCompanionDied() {
            _deathHandled = true;
            _deadSince = Time.time;
            try { StopTorch(false); } catch { }
            float delay = ModConfig.RespawnDelay.Value;
            _respawnAt = delay > 0f ? Time.time + delay : 0f;
            _modeBeforeDeath = NormalizeMode(Mode);
            if (Mode == CompanionMode.SicEm) Mode = _modeBeforeDeath;
            _sicEmTarget = null;
            _sicEmPickArmed = false;
            _lootTarget = null;
            ResetScavengeState();
            State = "dead";
            NoteEvent("companion_died");
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionDied();
        }
        private void HandleRespawn(bool dayChanged) {
            if (!CanAutoSpawn()) return;
            if (!_deathHandled && _respawnAt <= 0f) return;
            bool timerDue = ModConfig.RespawnDelay.Value > 0f && _respawnAt > 0f && Time.time >= _respawnAt;
            bool dayDue = ModConfig.RespawnOnNextDay.Value && dayChanged;
            if (!timerDue && !dayDue) return;
            RespawnNow(dayDue && !timerDue ? "next day" : "timer");
        }
        public void RespawnNow(string reason) {
            CompanionMode desired = _modeBeforeDeath;
            _deathHandled = false;
            _deadSince = 0f;
            _respawnAt = 0f;
            Despawn();
            Spawn(ModConfig.CompanionPrefab.Value);
            if (Companion != null && desired != CompanionMode.Follow) SetMode(desired);
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionRespawned();
        }
        private bool _vaulting;
        private Quaternion _vaultStartRot;
        private Vector3 _vaultStart;
        private Vector3 _vaultEnd;
        private float _vaultStartTime;
        private float _vaultDuration = 0.55f;
        private float _vaultYaw;
        private float _vaultCooldownUntil;
        private Collider _vaultCollider;
        private readonly List<Collider> _vaultIgnoredCols = new List<Collider>();
        private static readonly Collider[] VaultScanBuffer = new Collider[24];
        private bool TryStartVault(float now, Vector3 destPos, bool allowFurniture = false) {
            if (_vaulting || now < _vaultCooldownUntil || Companion == null || !Companion.alive || IsDowned || Mode == CompanionMode.Drag) return false;
            Vector3 cpos = Companion.transform.position;
            Vector3 toDestXZ = new Vector3(destPos.x - cpos.x, 0f, destPos.z - cpos.z);
            if (toDestXZ.sqrMagnitude < 1600f) return false;
            toDestXZ.Normalize();
            int n = Physics.OverlapSphereNonAlloc(cpos, 58f, VaultScanBuffer, ~0, QueryTriggerInteraction.Ignore);
            Collider bestCol = null;
            Vector3 bestClosest = Vector3.zero;
            Vector3 bestDir = Vector3.zero;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++) {
                Collider col = VaultScanBuffer[i];
                VaultScanBuffer[i] = null;
                if (col == null || col.isTrigger) continue;
                var jumpable = col.GetComponent<Jumpable>() ?? col.GetComponentInParent<Jumpable>();
                if (jumpable == null) continue;
                var win = col.GetComponent<Window>() ?? col.GetComponentInParent<Window>();
                if (win != null && (win.barricaded || win.blocked)) continue;
                if (col.transform.IsChildOf(Companion.transform)) continue;
                Vector3 closest = col.ClosestPoint(cpos);
                Vector3 dir = new Vector3(closest.x - cpos.x, 0f, closest.z - cpos.z);
                if (dir.sqrMagnitude < 4f) dir = new Vector3(col.transform.position.x - cpos.x, 0f, col.transform.position.z - cpos.z);
                if (dir.sqrMagnitude < 1f) continue;
                float dist = dir.magnitude;
                dir /= dist;
                if (dist > 44f) continue;
                if (Vector3.Dot(dir, toDestXZ) < 0.40f) continue;
                if (dist < bestDist) {
                    bestDist = dist;
                    bestCol = col;
                    bestClosest = closest;
                    bestDir = dir;
                }
            }
            if (bestCol == null) return false;
            Vector3 across = new Vector3(bestClosest.x, cpos.y, bestClosest.z) + bestDir * 56f;
            for (int step = 0; step < 3 && bestCol.bounds.Contains(new Vector3(across.x, bestCol.bounds.center.y, across.z)); step++) across += bestDir * 24f;
            {
                Vector3 land;
                if (!TrySnapWalkableNear(across, 140f, out land)) return false;
                Vector3 toLand = new Vector3(land.x - cpos.x, 0f, land.z - cpos.z);
                if (toLand.sqrMagnitude < 100f || Vector3.Dot(toLand.normalized, bestDir) < 0.35f) return false;
                across = land;
            }
            _vaultStartRot = cpos == Companion.transform.position ? Companion.transform.rotation : Companion.transform.rotation;
            _vaulting = true;
            _vaultStart = cpos;
            _vaultEnd = across;
            _vaultStartTime = now;
            _vaultDuration = 0.52f;
            _vaultYaw = Mathf.Atan2(bestDir.x, bestDir.z) * Mathf.Rad2Deg;
            _vaultCollider = bestCol;
            _vaultIgnoredCols.Clear();
            try {
                var myCols = Companion.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < myCols.Length; i++) {
                    if (myCols[i] == null || myCols[i].isTrigger) continue;
                    Physics.IgnoreCollision(myCols[i], bestCol, true);
                    _vaultIgnoredCols.Add(myCols[i]);
                }
} catch { }
            try {
                if (Companion.AIpath != null) Companion.AIpath.canMove = false;
                var rb = Companion.GetComponent<Rigidbody>();
                if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
} catch { }
            _rig.TriggerVault(_vaultDuration);
            State = "vault";
            return true;
        }
        private void TickVault(float now) {
            if (!_vaulting || Companion == null) { EndVault(); return; }
            float t = Mathf.Clamp01((now - _vaultStartTime) / Mathf.Max(0.05f, _vaultDuration));
            float s = Mathf.SmoothStep(0f, 1f, t);
            Vector3 pos = Vector3.Lerp(_vaultStart, _vaultEnd, s);
            pos.y = _vaultStart.y;
            Companion.transform.position = pos;
            Companion.transform.rotation = Quaternion.Euler(90f, _vaultYaw, 0f);
            try {
                var rb = Companion.GetComponent<Rigidbody>();
                if (rb != null) { rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
} catch { }
            if (t >= 1f) {
                string objName = _vaultCollider != null ? _vaultCollider.gameObject.name : "?";
                EndVault();
                _vaultCooldownUntil = now + 0.65f;
            }
        }
        private float _nextGroundCheckAt;
        private float _nextSpeedSyncAt;
        private float SnapYToGround(Vector3 pos) {
            try {
                RaycastHit hit;
                if (Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out hit, 200f, ~0, QueryTriggerInteraction.Ignore)) return hit.point.y;
} catch { }
            return pos.y;
        }
        private void EndVault() {
            if (_vaultCollider != null) {
                for (int i = 0; i < _vaultIgnoredCols.Count; i++) {
                    var mc = _vaultIgnoredCols[i];
                    if (mc == null) continue;
                    try { Physics.IgnoreCollision(mc, _vaultCollider, false); } catch { }
                }
            }
            _vaultIgnoredCols.Clear();
            _vaultCollider = null;
            _vaulting = false;
            try {
                if (Companion != null) {
                    Vector3 e = Companion.transform.eulerAngles;
                    float yaw = _vaultStartRot.eulerAngles.y;
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, 0f)) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(_vaultYaw, 0f)) > 0.01f) yaw = _vaultYaw;
                    Companion.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                    Vector3 ep = Companion.transform.position;
                    float groundY = SnapYToGround(ep);
                    Companion.transform.position = new Vector3(ep.x, groundY, ep.z);
                    var rb2 = Companion.GetComponent<Rigidbody>();
                    if (rb2 != null && !rb2.isKinematic) { rb2.velocity = Vector3.zero; rb2.angularVelocity = Vector3.zero; }
                }
} catch { }
            if (Companion != null && Companion.AIpath != null && !IsDowned && Mode != CompanionMode.Drag) {
                Companion.AIpath.canMove = true;
                Companion.AIpath.canSearch = true;
            }
            _nextRepath = 0f;
        }
        private void SyncMatchedSpeeds() {
            if (Companion == null || Mode == CompanionMode.Drag) return;
            float cfgWalk = ModConfig.FollowWalkSpeed.Value;
            float cfgRun = ModConfig.FollowRunSpeed.Value;
            bool manualWalk = Mathf.Abs(cfgWalk - DefaultWalkSpeed) > 0.01f;
            bool manualRun = Mathf.Abs(cfgRun - DefaultRunSpeed) > 0.01f;
            float walkSpeed = Mathf.Clamp(cfgWalk, 0f, 16f);
            float runSpeed = Mathf.Clamp(cfgRun, 0f, 30f);
            float pWalk = 0f, pRun = 0f, pMass = 0f, pDrag = 0f;
            try {
                var p = Player.Instance;
                if (p != null) {
                    var prb = p.Rigidbody;
                    if (prb != null && prb.mass > 0.01f && prb.mass < 100f && prb.drag > 0.01f) {
                        pMass = prb.mass;
                        pDrag = prb.drag;
} else {
                        pMass = 2f;
                        pDrag = prb != null && prb.drag > 0.01f ? prb.drag : 10f;
                    }
                    float factor = 9.9f / (pMass * pDrag);
                    pWalk = p.walkSpeed > 0f ? p.walkSpeed : 0f;
                    pRun = p.runSpeed > 0f ? p.runSpeed * Mathf.Max(0.1f, p.runSpeedModifier) : 0f;
                    if (pWalk > 0f && !manualWalk) { walkSpeed = Mathf.Clamp(pWalk * factor, 1.0f, 12.0f); }
                    if (pRun > 0f && !manualRun) runSpeed = Mathf.Clamp(pRun * factor, 1.0f, 18.0f);
                }
} catch { }
            Companion.idleWalkSpeed = walkSpeed;
            Companion.chaseSpeed = runSpeed;
        }
        public void Configure() {
            if (Companion == null) return;
            if (IsDowned) return;
            Companion.faction = Faction.player;
            Companion.onlyAttackPlayer = false;
            Companion.aggressive = false;
            Companion.aggressiveness = Aggressiveness.neutral;
            Companion.cowardiness = Cowardiness.never;
            SyncMatchedSpeeds();
            if (Companion.maxHealth > 0f && Companion.maxHealth < 100f) {
                Companion.maxHealth = 120f;
                Companion.health = 120f;
            }
            if (Companion.maxStamina > 0f && Companion.maxStamina < 100f) {
                Companion.maxStamina = 100f;
                Companion.stamina = 100f;
            }
            Companion.nocturnal = false;
            Companion.temporarySpawned = false;
            Companion.canOpenDoor = true;
            Companion.canAttackDoor = false;
            Companion.aroundMeDamage = 0;
            Companion.canJump = true;
            Companion.walksThroughJumpable = false;
            SyncPlayerDamageRules(true);
            Companion.ignoreMe = false;
            Companion.blind = false;
            Companion.deaf = false;
            Companion.relentlessPursuit = true;
            try {
                if (Companion.seekerType != Character.SeekerType.noBarricades) {
                    Companion.seekerType = Character.SeekerType.noBarricades;
                    Companion.initSeekerType();
                }
} catch { }
            Companion.modifyAttackFaction("mutant", true);
            Companion.modifyAttackFaction("animalAggressive", true);
            Companion.modifyAttackFaction("villagerPsycho", true);
            Companion.modifyAttackFaction("army", true);
            Companion.modifyAttackFaction("player", false);
            Companion.modifyAttackFaction("animalPassive", false);
            Companion.modifyAttackFaction("villagerNeutral", false);
            if (Companion.enemyTypes != null) {
                for (int i = 0; i < Companion.enemyTypes.Count; i++) {
                    var et = Companion.enemyTypes[i];
                    bool hostile = GameStateReader.IsHostileFaction(et.faction);
                    et.attacks = hostile;
                    et.runsAwayFrom = false;
                }
            }
            if (Companion.activities != null && Companion.activities.Count > 0) {
                try { if (Companion.currentActivity != null) Companion.currentActivity.interrupt(); } catch { }
                Companion.activities.Clear();
            }
            if (Companion.currentActivity == null) {
                try { Companion.currentActivity = new Character.Activity(); } catch { }
            }
            if (Player.Instance != null && Companion.target == Player.Instance.transform && Mode != CompanionMode.Attack) {
                Companion.target = null;
                Companion.superTarget = null;
            }
            IgnorePlayerCollision();
            SyncPlayerColliderSize();
            EnsureCombat();
        }
        private void EnsureCombat() {
            if (Companion == null || _combatInjected) return;
            if (Companion.attacks != null && Companion.attacks.Count > 0) {
                ApplyCompanionDamage();
                _combatInjected = true;
                return;
            }
            try {
                GameObject donorGo = Resources.Load<GameObject>("Prefabs/Characters/Redneck");
                if (donorGo == null) donorGo = Resources.Load<GameObject>("Characters/Redneck");
                if (donorGo == null) donorGo = Resources.Load<GameObject>("Prefabs/Characters/NPC/Redneck");
                var donor = donorGo != null ? donorGo.GetComponent<Character>() : null;
                if (donor == null || donor.attacks == null || donor.attacks.Count == 0) {
                    Plugin.Log.LogWarning("EnsureCombat: donor prefab/attacks not found");
                    return;
                }
                var anim = Companion.animator;
                var src = anim != null ? anim.Library : null;
                if (src == null || src.clips == null || src.clips.Length == 0) {
                    Plugin.Log.LogWarning("EnsureCombat: no animation library; skip attack injection");
                    return;
                }
                string[] bases = { "PushingStart", "Get", "BeartrapStart" };
                var newClips = new List<tk2dSpriteAnimationClip>();
                var newAttacks = new List<Character.Attack>();
                for (int i = 0; i < donor.attacks.Count; i++) {
                    var a = donor.attacks[i];
                    if (a == null) continue;
                    var baseClip = src.GetClipByName(bases[i % bases.Length]);
                    if (baseClip == null || baseClip.frames == null || baseClip.frames.Length == 0) continue;
                    var clip = new tk2dSpriteAnimationClip(baseClip);
                    clip.name = "Attack" + (i + 1);
                    clip.wrapMode = tk2dSpriteAnimationClip.WrapMode.Once;
                    clip.fps = 12f;
                    for (int f = 0; f < clip.frames.Length; f++) {
                        var fr = clip.frames[f];
                        if (fr == null) continue;
                        fr.triggerEvent = false;
                        fr.eventInfo = "";
                        fr.eventInt = 0;
                        fr.eventFloat = 0f;
                        if (fr.triggers != null) fr.triggers.Clear();
                    }
                    int hit = Mathf.Min(3, clip.frames.Length - 1);
                    clip.frames[hit].triggerEvent = true;
                    clip.frames[hit].eventInfo = a.name;
                    clip.frames[hit].eventInt = 997;
                    newClips.Add(clip);
                    var na = new Character.Attack(a);
                    na.intervalType = na.name;
                    na.attackInterval = Mathf.Min(na.attackInterval, 1.5f);
                    na.recoverTime = Mathf.Clamp(na.recoverTime, 0.4f, 1.5f);
                    newAttacks.Add(na);
                }
                if (newAttacks.Count == 0 || newClips.Count != newAttacks.Count) {
                    Plugin.Log.LogWarning("EnsureCombat: no usable base clips; skip attack injection");
                    return;
                }
                int maxRange = 0;
                for (int i = 0; i < newAttacks.Count; i++) maxRange = Mathf.Max(maxRange, newAttacks[i].maxAttackDistance);
                Companion.attacks = newAttacks;
                Companion.sensorTypes = new List<Character.SensorType>();
                foreach (var st in donor.sensorTypes) if (st != null) Companion.sensorTypes.Add(new Character.SensorType(st));
                Companion.hasMeleeAttack = true;
                Companion.hasRangedAttack = false;
                Companion.attackType = AttackType.normal;
                Companion.wantToAttackDistance = maxRange;
                Companion.initChar();
                var clips = new List<tk2dSpriteAnimationClip>(src.clips);
                clips.AddRange(newClips);
                var lib = new GameObject("CompanionAnimLib").AddComponent<tk2dSpriteAnimation>();
                lib.transform.SetParent(Companion.transform, false);
                lib.clips = clips.ToArray();
                anim.Library = lib;
                ApplyCompanionDamage();
                _combatInjected = true;
} catch (System.Exception e) { Plugin.Log.LogWarning("EnsureCombat failed: " + e.Message); }
        }
        public void RefreshDamage() { ApplyCompanionDamage(); }
        private string _lastDamageWeapon = "";
        private string _lastDamageWeaponLib = "";
        private string _lastDamageWeaponAttackSound = "";
        private string _lastDamageWeaponAttack2Sound = "";
        private string _lastDamageWeaponAimReturnSound = "";
        private string _lastDamageWeaponGetSound = "";
        private string _lastDamageWeaponHideSound = "";
        private bool _activeWeaponIsFirearm;
        private float _activeWeaponAimDur;
        private InvItem _activeWeaponBaseClass;
        private InvItemClass _activeWeaponItem;
        private bool _activeWeaponCanCutInHalf;
        private bool _activeWeaponAttackDoesNotInterrupt;
        private int _activeWeaponDamage;
        private int _activeWeaponBarricadeDamage;
        private int _activeWeaponDurabilityDrain;
        private int _activeWeaponBarricadeDurabilityDrain;
        private int _activeWeaponSpecialDamage;
        private int _activeWeaponSpecialBarricadeDamage;
        private int _activeWeaponSpecialDurabilityDrain;
        private bool _activeWeaponHasSpecial;
        private float _activeWeaponReach;
        private float _activeWeaponStaminaDrain;
        private int _meleeHitLogCount;
        private float _pendingShotAt;
        private string _pendingShotQuery = "";
        private bool _aimingActive;
        private float _aimStartAt;
        private GameObject _nativeFireProxy;
        private Transform GetNativeFireProxy(Vector3 pos, float yaw) {
            if ((object)_nativeFireProxy == null) {
                _nativeFireProxy = new GameObject("DWAI_NativeFireProxy");
                _nativeFireProxy.hideFlags = HideFlags.HideAndDontSave;
                _nativeFireProxy.SetActive(false);
            }
            _nativeFireProxy.transform.position = pos;
            _nativeFireProxy.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            return _nativeFireProxy.transform;
        }
        private Character _nativeTarget;
        private float _nextNativeBurstStepAt;
        private float _nativeShotFrameDur = 0.04f;
        private int _nativeBurstLeft;
        private InvItemClass _nativeBurstGun;
        private string _pendingUseType = "";
        private float _pendingUseAt;
        private bool _pendingUseIsBandage;
        private string _activeWeaponAimSound = "";
        private string _equippedWeaponType = "";
        private float _reloadUntil;
        private string _reloadGunType = "";
        private InvItemClass _reloadGunItem;
        private float _nextInvSaveAt;
        private float _nextAutoReloadCheckAt;
        private string _lastEquippedArmor = "";
        private float _lastArmorValue = -1f;
        public bool IsReloading => Time.time < _reloadUntil;
        private struct PendingMeleeHit {
            public Character target;
            public float damage;
            public Transform attacker;
            public bool canCutInHalf;
            public bool byPlayer;
            public bool canInterrupt;
            public bool normalHit;
            public bool showRedScreen;
            public bool force;
            public bool dontShowHealthBar;
            public float expiresAt;
        }
        private readonly List<PendingMeleeHit> _pendingMeleeHits = new List<PendingMeleeHit>(4);
        public bool IsFlushingMeleeHit { get; private set; }
        public bool ShouldQueueMeleeHit() {
            if (_rig == null || Companion == null || !Companion.alive || IsDowned) return false;
            return _rig.IsMeleeImpactPending;
        }
        public void QueueMeleeHit(Character target, float damage, Transform attacker, bool canCutInHalf, bool byPlayer, bool canInterrupt, bool normalHit, bool showRedScreen, bool force, bool dontShowHealthBar) {
            if (target == null) return;
            _pendingMeleeHits.Add(new PendingMeleeHit {
                target = target, damage = damage, attacker = attacker, canCutInHalf = canCutInHalf,
                byPlayer = byPlayer, canInterrupt = canInterrupt, normalHit = normalHit, showRedScreen = showRedScreen,
                force = force, dontShowHealthBar = dontShowHealthBar, expiresAt = Time.time + 2.8f,
            });
        }
        public void ClearPendingMeleeHit() { _pendingMeleeHits.Clear(); }
        public void FlushPendingMeleeHit() {
            if (_pendingMeleeHits.Count == 0) return;
            IsFlushingMeleeHit = true;
            try {
                float now = Time.time;
                for (int i = 0; i < _pendingMeleeHits.Count; i++) {
                    var h = _pendingMeleeHits[i];
                    if (h.target == null || !h.target.alive || h.target.dying) continue;
                    if (now > h.expiresAt) continue;
                    try { h.target.getHit(h.damage, h.attacker, h.canCutInHalf, h.byPlayer, h.canInterrupt, h.normalHit, h.showRedScreen, h.force, h.dontShowHealthBar); }
                    catch { }
                }
} finally {
                _pendingMeleeHits.Clear();
                IsFlushingMeleeHit = false;
            }
        }
        private static float ClipDur(tk2dSpriteAnimationClip cl, float min, float max) {
            if (cl == null || cl.frames == null || cl.frames.Length == 0 || cl.fps <= 0.1f) return min;
            return Mathf.Clamp(cl.frames.Length / cl.fps, min, max);
        }
        internal static float AttackClipDuration(Character c) {
            float best = 0f;
            try {
                var anim = c != null ? c.animator : null;
                var lib = anim != null ? anim.Library : null;
                if (lib != null) {
                    for (int i = 1; i <= 4; i++) {
                        var cl = lib.GetClipByName("Attack" + i);
                        if (cl == null || cl.frames == null || cl.frames.Length == 0 || cl.fps <= 0.1f) continue;
                        float d = cl.frames.Length / cl.fps;
                        if (d > best) best = d;
                    }
                }
} catch { }
            return best > 0.05f ? best : 0.55f;
        }
        private static int CountItemAmount(Inventory inv, string type) {
            if (inv == null || inv.slots == null || string.IsNullOrEmpty(type)) return 0;
            int total = 0;
            for (int i = 0; i < inv.slots.Count; i++) {
                var it = inv.slots[i] != null ? inv.slots[i].invItem : null;
                if (it == null || InvItemClass.isNull(it) || it.baseClass == null) continue;
                if (it.type != type) continue;
                total += Mathf.Max(1, it.amount);
            }
            return total;
        }
        private bool StartReloadGun(InvItemClass gun) {
            if (gun == null || gun.baseClass == null || !gun.baseClass.isFirearm) return false;
            var c = Companion;
            if (c == null || c.inventory == null || !c.alive || IsDowned || IsReloading) return false;
            var bc = gun.baseClass;
            if (!bc.hasAmmo || string.IsNullOrEmpty(bc.ammoType)) return false;
            int cap = bc.clipSize > 0 ? bc.clipSize : 2;
            if (gun.ammo >= cap) return false;
            if (!CompanionItemUse.HasItem(c.inventory, bc.ammoType)) return false;
            int need = Mathf.Max(0, cap - gun.ammo);
            int reserve = CountItemAmount(c.inventory, bc.ammoType);
            bool single = bc.ammoReloadType == InvItem.AmmoReloadType.single;
            int rounds = single ? Mathf.Min(need, Mathf.Max(1, reserve)) : 1;
            float rDur = 1.2f, startDur = 0f, loopDur = 0f, endDur = 0f;
            bool useSeq = false;
            try {
                var libObj = Player.Instance != null && !string.IsNullOrEmpty(bc.aniLibrary) ? FindPlayerAnimLib(bc.aniLibrary) : null;
                if (libObj != null) {
                    var rcl = libObj.GetClipByName("Reload");
                    var rs = libObj.GetClipByName("ReloadStart");
                    var rl = libObj.GetClipByName("ReloadLoop");
                    var re = libObj.GetClipByName("ReloadEnd");
                    if (single && rs != null && rl != null && re != null) {
                        useSeq = true;
                        startDur = ClipDur(rs, 0.15f, 1.5f);
                        loopDur = ClipDur(rl, 0.15f, 1.5f);
                        endDur = ClipDur(re, 0.15f, 1.5f);
                        rDur = startDur + loopDur * Mathf.Max(1, rounds) + endDur;
} else if (rcl != null) {
                        rDur = ClipDur(rcl, 0.4f, 3.0f);
} else if (rl != null) { rDur = ClipDur(rl, 0.4f, 3.0f); }
                }
} catch { }
            _reloadGunType = gun.type ?? "";
            _reloadGunItem = gun;
            _reloadUntil = Time.time + rDur;
            if (!string.IsNullOrEmpty(bc.reloadSound)) try { AudioController.Play(bc.reloadSound, c.transform, 0.85f, 0f, 0f); } catch { }
            if (_rig != null) {
                if (useSeq) _rig.TriggerReloadSequence(startDur, loopDur, rounds, endDur);
                else _rig.TriggerReload(rDur);
            }
            return true;
        }
        private void TryStartAutoReload(float now) {
            if (now < _nextAutoReloadCheckAt) return;
            _nextAutoReloadCheckAt = now + 0.45f;
            var c = Companion;
            if (c == null || c.inventory == null || c.inventory.slots == null || !c.alive || IsDowned || IsReloading || IsDragging) return;
            if (c.inBearTrap || c.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) return;
            var inv = c.inventory;
            if (NearestHostile(c.transform.position, 900f) != null) {
                for (int i = 0; i < inv.slots.Count; i++) {
                    var sl0 = inv.slots[i];
                    var it0 = sl0 != null ? sl0.invItem : null;
                    if (it0 == null || InvItemClass.isNull(it0) || it0.baseClass == null || !it0.baseClass.isFirearm) continue;
                    if (!it0.baseClass.hasAmmo || it0.ammo > 0) return;
                }
            }
            if (!string.IsNullOrEmpty(_equippedWeaponType)) {
                var eq = CompanionItemUse.FindItem(inv, _equippedWeaponType);
                if (eq != null && eq.baseClass != null && eq.baseClass.isFirearm && eq.ammo <= 0) {
                    if (StartReloadGun(eq)) return;
                }
            }
            for (int i = 0; i < inv.slots.Count; i++) {
                var sl = inv.slots[i];
                var it = sl != null ? sl.invItem : null;
                if (it == null || InvItemClass.isNull(it) || it.baseClass == null || !it.baseClass.isFirearm) continue;
                if (it.baseClass.hasAmmo && it.ammo <= 0) {
                    if (StartReloadGun(it)) return;
                }
            }
        }
        private static bool GunHasAnyAmmo(Inventory inv, InvItemClass gun) {
            if (gun == null || gun.baseClass == null) return false;
            var bc = gun.baseClass;
            if (!bc.hasAmmo) return true;
            if (gun.ammo > 0) return true;
            if (!string.IsNullOrEmpty(bc.ammoType) && CompanionItemUse.HasItem(inv, bc.ammoType)) return true;
            return false;
        }
        private static bool GunTypeHasAnyAmmo(Inventory inv, string type) {
            if (inv == null || inv.slots == null || string.IsNullOrEmpty(type)) return false;
            for (int i = 0; i < inv.slots.Count; i++) {
                var it = inv.slots[i] != null ? inv.slots[i].invItem : null;
                if (it == null || InvItemClass.isNull(it) || it.baseClass == null || !it.baseClass.isFirearm) continue;
                if (it.type != type) continue;
                if (GunHasAnyAmmo(inv, it)) return true;
            }
            return false;
        }
        private float _nextDamageRefresh;
        public string ActiveWeaponType => _lastDamageWeapon ?? "";
        public string ActiveWeaponAniLib => _lastDamageWeaponLib ?? "";
        public string ActiveWeaponAttackSound => _lastDamageWeaponAttackSound ?? "";
        public bool ActiveWeaponIsFirearm => _activeWeaponIsFirearm;
        public float ActiveWeaponAimDur => _activeWeaponAimDur;
        public string ActiveWeaponAimSound => _activeWeaponAimSound ?? "";
        public string ActiveWeaponAttack2Sound => _lastDamageWeaponAttack2Sound ?? "";
        public string ActiveWeaponAimReturnSound => _lastDamageWeaponAimReturnSound ?? "";
        public string ActiveWeaponGetSound => _lastDamageWeaponGetSound ?? "";
        public string ActiveWeaponHideSound => _lastDamageWeaponHideSound ?? "";
        public bool ActiveWeaponCanCutInHalf => _activeWeaponCanCutInHalf;
        public bool ActiveWeaponAttackDoesNotInterrupt => _activeWeaponAttackDoesNotInterrupt;
        public int ActiveWeaponDamage => _activeWeaponDamage;
        public int ActiveWeaponBarricadeDamage => _activeWeaponBarricadeDamage;
        public int ActiveWeaponDurabilityDrain => _activeWeaponDurabilityDrain;
        public int ActiveWeaponBarricadeDurabilityDrain => _activeWeaponBarricadeDurabilityDrain;
        public int ActiveWeaponSpecialDamage => _activeWeaponSpecialDamage;
        public int ActiveWeaponSpecialBarricadeDamage => _activeWeaponSpecialBarricadeDamage;
        public int ActiveWeaponSpecialDurabilityDrain => _activeWeaponSpecialDurabilityDrain;
        public bool ActiveWeaponHasSpecial => _activeWeaponHasSpecial;
        public InvItem ActiveWeaponBaseClass => _activeWeaponBaseClass;
        public float ActiveWeaponReach => _activeWeaponReach;
        public float ActiveWeaponStaminaDrain => _activeWeaponStaminaDrain;
        public bool IsMeleeWeaponActive => _activeWeaponBaseClass != null && _activeWeaponBaseClass.isMelee && !_activeWeaponIsFirearm;
        public string ActiveArmorType => _lastEquippedArmor ?? "";
        public float ActiveArmorValue => _lastArmorValue > 0f ? _lastArmorValue : 0f;
        public bool EquipWeapon(string query, out string equippedType) {
            equippedType = "";
            LastItemFail = "";
            var c = Companion;
            if (c == null || c.inventory == null) { LastItemFail = "no_item"; return false; }
            InvItemClass item = null;
            string ql = (query ?? "").Trim().ToLowerInvariant();
            if (ql == "melee" || ql == "近战" || ql == "冷兵器" || ql == "近战武器") {
                int bestDmg = -1;
                if (c.inventory.slots != null) {
                    for (int i = 0; i < c.inventory.slots.Count; i++) {
                        var sl = c.inventory.slots[i];
                        var it = sl != null ? sl.invItem : null;
                        if (it == null || InvItemClass.isNull(it) || it.baseClass == null || !it.baseClass.isMelee) continue;
                        if (it.baseClass.hasDurability && it.durability <= 0f) continue;
                        int dmg = it.baseClass.damage;
                        try { dmg = it.getModdedDamage(dmg); } catch { }
                        if (dmg > bestDmg) { bestDmg = dmg; item = it; }
                    }
                }
} else if (ql == "gun" || ql == "ranged" || ql == "firearm" || ql == "远程" || ql == "枪" || ql == "热武器" || ql == "枪械") {
                InvItemClass fallbackGun = null;
                if (c.inventory.slots != null) {
                    for (int i = 0; i < c.inventory.slots.Count; i++) {
                        var sl = c.inventory.slots[i];
                        var it = sl != null ? sl.invItem : null;
                        if (it == null || InvItemClass.isNull(it) || it.baseClass == null || !it.baseClass.isFirearm) continue;
                        if (fallbackGun == null) fallbackGun = it;
                        bool hasAmmo = !it.baseClass.hasAmmo || it.ammo > 0 || (!string.IsNullOrEmpty(it.baseClass.ammoType) && CompanionItemUse.HasItem(c.inventory, it.baseClass.ammoType));
                        if (hasAmmo) { item = it; break; }
                    }
                }
                if (item == null) item = fallbackGun;
} else { item = CompanionItemUse.FindMatchingItem(c.inventory, query); }
            if (item == null || item.baseClass == null) { LastItemFail = "no_item"; return false; }
            var bc = item.baseClass;
            if (!bc.isMelee && !bc.isFirearm) { LastItemFail = "not_weapon"; return false; }
            equippedType = item.type ?? "";
            _equippedWeaponType = equippedType;
            if (_torchOn && _torchItem != null && _torchItem.type != equippedType) PutAwayTorch(false);
            ApplyCompanionDamage();
            return true;
        }
        public string ActiveTorchAniLib => (_torchItem != null && _torchItem.baseClass != null && !string.IsNullOrEmpty(_torchItem.baseClass.aniLibrary)) ? _torchItem.baseClass.aniLibrary : "PlayerTorchAnims";
        private bool _torchOn;
        private InvItemClass _torchItem;
        private string _lastLightType = "";
        public string ActiveLightType => (_torchOn && _torchItem != null && !InvItemClass.isNull(_torchItem)) ? (_torchItem.type ?? "") : "";
        public string LastLightType => _lastLightType ?? "";
        private GameObject _torchLightGo;
        private GameObject _torchFlameGo;
        private float _torchRefreshAt;
        private float _nextTorchAuto;
        private bool _torchAutoOn;
        private float _throwCooldownUntil;
        private float _nextAutoFlareAt;
        private float _nextAutoMolotovAt;
        private float _autoThrowUntil;
        private float _autoTorchMutedUntil;
        private Vector3 _lastCursorWorld;
        private bool _hasLastCursorWorld;
        private bool _wasTrappedMgr;
        public bool TorchOn => _torchOn;
        public void MuteAutoThrow(float seconds) { _autoThrowUntil = Time.time + Mathf.Max(1f, seconds); }
        public void UnmuteAutoThrow() { _autoThrowUntil = 0f; }
        public string LastItemFail = "";
        public void SyncArmorNow() {
            if (Companion == null) return;
            try {
                float bestArmor = 0f;
                string bestArmorType = "";
                var ainv = Companion.inventory;
                if (ainv != null && ainv.slots != null) {
                    for (int i = 0; i < ainv.slots.Count; i++) {
                        var sl = ainv.slots[i];
                        var it = sl != null ? sl.invItem : null;
                        if (it == null || InvItemClass.isNull(it) || it.baseClass == null) continue;
                        if (!it.baseClass.isArmor) continue;
                        if (it.baseClass.hasDurability && it.durability <= 0f) continue;
                        if (it.baseClass.armorValue > bestArmor) {
                            bestArmor = it.baseClass.armorValue;
                            bestArmorType = it.baseClass.type ?? "";
                        }
                    }
                }
                if (bestArmorType != _lastEquippedArmor || Mathf.Abs(bestArmor - _lastArmorValue) > 0.001f) {
                    _lastEquippedArmor = bestArmorType;
                    _lastArmorValue = bestArmor;
                }
} catch { }
        }
        private void ApplyCompanionDamage() {
            if (Companion == null) return;
            try {
                int fistsDmg = 0;
                try {
                    var p = Player.Instance;
                    if (p != null && p.fists != null && p.fists.baseClass != null) fistsDmg = p.fists.baseClass.damage;
} catch { }
                if (fistsDmg <= 0) fistsDmg = 5;
                int weaponDmg = 0;
                string weaponName = "";
                string weaponLib = "";
                string weaponAtkSnd = "";
                InvItem weaponBc = null;
                InvItemClass weaponItem = null;
                try {
                    if (IsHoldingAttackableLight && _torchItem.baseClass.damage > 0) {
                        int ldmg = _torchItem.baseClass.damage;
                        try { ldmg = _torchItem.getModdedDamage(ldmg); } catch { }
                        weaponDmg = ldmg;
                        weaponName = _torchItem.baseClass.type ?? "";
                        weaponLib = _torchItem.baseClass.aniLibrary ?? "";
                        weaponAtkSnd = !string.IsNullOrEmpty(_torchItem.baseClass.attackSound) ? _torchItem.baseClass.attackSound : (_torchItem.baseClass.attack2Sound ?? "");
                        weaponBc = _torchItem.baseClass;
                        weaponItem = _torchItem;
} else {
                        var inv = Companion.inventory;
                        if (inv != null && inv.slots != null) {
                            InvItemClass explicitIt = null;
                            if (!string.IsNullOrEmpty(_equippedWeaponType)) {
                                var found = CompanionItemUse.FindItem(inv, _equippedWeaponType);
                                if (found != null && found.baseClass != null && (found.baseClass.isMelee || found.baseClass.isFirearm)
                                    && !(found.baseClass.hasDurability && found.durability <= 0f)) explicitIt = found;
                                else _equippedWeaponType = "";
                            }
                            if (explicitIt != null && (!explicitIt.baseClass.isFirearm || GunTypeHasAnyAmmo(inv, explicitIt.type) || IsReloading)) {
                                var ebc = explicitIt.baseClass;
                                weaponDmg = ebc.isMelee ? ebc.damage : 0;
                                try { if (ebc.isMelee) weaponDmg = explicitIt.getModdedDamage(weaponDmg); } catch { }
                                weaponName = ebc.type ?? "";
                                weaponLib = ebc.aniLibrary ?? "";
                                weaponAtkSnd = !string.IsNullOrEmpty(ebc.attackSound) ? ebc.attackSound : (ebc.attack2Sound ?? "");
                                weaponBc = ebc;
                                weaponItem = explicitIt;
} else {
                                InvItemClass fallbackGun = null;
                                for (int i = 0; i < inv.slots.Count; i++) {
                                    var slot = inv.slots[i];
                                    var it = slot != null ? slot.invItem : null;
                                    if (it == null || InvItemClass.isNull(it) || it.baseClass == null) continue;
                                    if (it.baseClass.isMelee && it.baseClass.damage > 0) {
                                        if (it.baseClass.hasDurability && it.durability <= 0f) continue;
                                        int dmg = it.baseClass.damage;
                                        try { dmg = it.getModdedDamage(dmg); } catch { }
                                        if (dmg > weaponDmg) {
                                            weaponDmg = dmg;
                                            weaponName = it.baseClass.type ?? "";
                                            weaponLib = it.baseClass.aniLibrary ?? "";
                                            weaponAtkSnd = !string.IsNullOrEmpty(it.baseClass.attackSound) ? it.baseClass.attackSound : (it.baseClass.attack2Sound ?? "");
                                            weaponBc = it.baseClass;
                                            weaponItem = it;
                                        }
} else if (it.baseClass.isFirearm && fallbackGun == null && GunHasAnyAmmo(inv, it)) { fallbackGun = it; }
                                }
                                if (weaponBc == null && fallbackGun != null && fallbackGun.baseClass != null) {
                                    var gbc = fallbackGun.baseClass;
                                    weaponName = gbc.type ?? "";
                                    weaponLib = gbc.aniLibrary ?? "";
                                    weaponAtkSnd = !string.IsNullOrEmpty(gbc.attackSound) ? gbc.attackSound : (gbc.attack2Sound ?? "");
                                    weaponBc = gbc;
                                    weaponItem = fallbackGun;
                                }
                            }
                        }
                    }
} catch { }
                SyncArmorNow();
                bool isGun = weaponBc != null && weaponBc.isFirearm;
                _activeWeaponIsFirearm = isGun;
                float aimDur = 0f;
                float swingDur = 0f;
                float fireRate = weaponBc != null ? weaponBc.fireRate : 0f;
                _activeWeaponAimSound = weaponBc != null ? (weaponBc.aimSound ?? "") : "";
                try {
                    if (weaponBc != null && !isGun) {
                        if (weaponBc.minAim > 0.05f) aimDur = Mathf.Clamp(weaponBc.minAim, 0.1f, 2.0f);
                        if (!string.IsNullOrEmpty(weaponLib)) {
                            var libObj = Player.Instance != null ? FindPlayerAnimLib(weaponLib) : null;
                            if (libObj != null) {
                                var aimCl = libObj.GetClipByName("Aim") ?? libObj.GetClipByName("Prepare")
                                    ?? libObj.GetClipByName("Charge") ?? libObj.GetClipByName("Windup")
                                    ?? libObj.GetClipByName("AimLoop");
                                if (aimCl != null && aimCl.frames != null && aimCl.frames.Length > 0 && aimCl.fps > 0.1f) {
                                    float ad = aimCl.frames.Length / aimCl.fps;
                                    if (aimCl.wrapMode == tk2dSpriteAnimationClip.WrapMode.Loop) aimDur = Mathf.Max(aimDur, Mathf.Clamp(ad, 0.25f, 1.0f));
                                    else aimDur = Mathf.Clamp(ad, 0.15f, 2.0f);
                                }
                                var cl = libObj.GetClipByName("Fire1") ?? libObj.GetClipByName("Fire2") ?? libObj.GetClipByName("Fire");
                                if (cl != null && cl.frames != null && cl.frames.Length > 0 && cl.fps > 0.1f) swingDur = Mathf.Clamp(cl.frames.Length / cl.fps, 0.25f, 2.0f);
                            }
                        }
} else if (weaponBc != null && isGun && !string.IsNullOrEmpty(weaponLib)) {
                        var libObj = Player.Instance != null ? FindPlayerAnimLib(weaponLib) : null;
                        if (libObj != null) {
                            var aimCl = libObj.GetClipByName("Aim");
                            if (aimCl != null && aimCl.frames != null && aimCl.frames.Length > 0 && aimCl.fps > 0.1f) aimDur = Mathf.Clamp(aimCl.frames.Length / aimCl.fps, 0.15f, 1.2f);
                            var cl = libObj.GetClipByName("Fire1") ?? libObj.GetClipByName("Fire");
                            if (cl != null && cl.frames != null && cl.frames.Length > 0 && cl.fps > 0.1f) swingDur = Mathf.Clamp(cl.frames.Length / cl.fps, 0.15f, 2.0f);
                        }
                    }
} catch { }
                _activeWeaponAimDur = aimDur > 0.05f ? aimDur : (isGun ? 0.35f : 0f);
                bool meleeW = weaponBc != null && weaponBc.isMelee && !isGun;
                float meleeReach = 0f;
                if (meleeW) {
                    try {
                        var sgo = weaponBc.meleeSensor as GameObject;
                        if (sgo != null) {
                            var box = sgo.GetComponent<BoxCollider>();
                            if (box != null) meleeReach = box.center.y + box.size.y * 0.5f;
                        }
} catch { }
                    if (meleeReach < 30f) meleeReach = 60f;
} else if (!isGun) { meleeReach = 45f; }
                if (Companion.attacks != null && Companion.attacks.Count > 0) {
                    float wantRecover = 0.55f;
                    float wantInterval = 1.0f;
                    float atkClipDur = 0.55f;
                    if (!isGun) {
                        atkClipDur = AttackClipDuration(Companion);
                        float cycle = aimDur + (swingDur > 0f ? swingDur : 0.45f);
                        wantRecover = Mathf.Clamp(cycle - atkClipDur, 0.35f, 2.6f);
                        wantInterval = Mathf.Clamp(cycle, 0.50f, 3.6f);
                    }
                    bool timingLocked = _rig != null && _rig.TimingOverrideActive;
                    for (int i = 0; i < Companion.attacks.Count; i++) {
                        var a = Companion.attacks[i];
                        if (a == null) continue;
                        a.disabled = isGun;
                        if (!isGun) {
                            if (!timingLocked) {
                                a.attackInterval = wantInterval;
                                a.recoverTime = wantRecover;
                            }
                            if (meleeReach > 0f) {
                                a.minAttackDistance = 0;
                                a.maxAttackDistance = Mathf.RoundToInt(meleeReach);
                            }
                        }
                    }
                    if (meleeReach > 0f) Companion.wantToAttackDistance = Mathf.RoundToInt(meleeReach);
                }
                float scale = 1f;
                try { if (ModConfig.DamageScale != null) scale = Mathf.Clamp(ModConfig.DamageScale.Value, 0.25f, 3f); } catch { }
                int target = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(fistsDmg, weaponDmg) * scale));
                _activeWeaponBaseClass = weaponBc;
                _activeWeaponItem = weaponItem;
                _activeWeaponDamage = target;
                _activeWeaponCanCutInHalf = meleeW && weaponBc.canCutInHalf;
                _activeWeaponAttackDoesNotInterrupt = meleeW && weaponBc.attackDoesNotInterrupt;
                _lastDamageWeaponAttack2Sound = weaponBc != null ? (weaponBc.attack2Sound ?? "") : "";
                _lastDamageWeaponAimReturnSound = weaponBc != null ? (weaponBc.aimReturnSound ?? "") : "";
                _lastDamageWeaponGetSound = weaponBc != null ? (weaponBc.getSound ?? "") : "";
                _lastDamageWeaponHideSound = weaponBc != null ? (weaponBc.hideSound ?? "") : "";
                _activeWeaponBarricadeDamage = 0;
                _activeWeaponDurabilityDrain = 0;
                _activeWeaponBarricadeDurabilityDrain = 0;
                _activeWeaponSpecialDamage = 0;
                _activeWeaponSpecialBarricadeDamage = 0;
                _activeWeaponSpecialDurabilityDrain = 0;
                _activeWeaponHasSpecial = false;
                _activeWeaponStaminaDrain = 0f;
                _activeWeaponReach = meleeReach;
                if (meleeW) {
                    _activeWeaponStaminaDrain = weaponBc.staminaAttackDrain;
                    _activeWeaponBarricadeDamage = weaponBc.barricadeDamage > 0 ? Mathf.Max(1, Mathf.RoundToInt(weaponBc.barricadeDamage * scale)) : 0;
                    try { _activeWeaponDurabilityDrain = weaponItem != null ? weaponItem.getModdedDurabilityDrain(weaponBc.damageDurabilityDrain) : weaponBc.damageDurabilityDrain; } catch { _activeWeaponDurabilityDrain = weaponBc.damageDurabilityDrain; }
                    try { _activeWeaponBarricadeDurabilityDrain = weaponItem != null ? weaponItem.getModdedDurabilityDrain(weaponBc.barricadeDamageDurabilityDrain) : weaponBc.barricadeDamageDurabilityDrain; } catch { _activeWeaponBarricadeDurabilityDrain = weaponBc.barricadeDamageDurabilityDrain; }
                    int spDmg = weaponBc.specialDamage;
                    try { if (weaponItem != null) spDmg = weaponItem.getModdedDamage(spDmg); } catch { }
                    _activeWeaponSpecialDamage = spDmg > 0 ? Mathf.Max(1, Mathf.RoundToInt(spDmg * scale)) : 0;
                    int spBarr = weaponBc.specialBarricadeDamage;
                    try { if (weaponItem != null) spBarr = weaponItem.getModdedDamage(spBarr); } catch { }
                    _activeWeaponSpecialBarricadeDamage = spBarr > 0 ? Mathf.Max(1, Mathf.RoundToInt(spBarr * scale)) : 0;
                    try { _activeWeaponSpecialDurabilityDrain = weaponItem != null ? weaponItem.getModdedDurabilityDrain(weaponBc.specialDamageDurabilityDrain) : weaponBc.specialDamageDurabilityDrain; } catch { _activeWeaponSpecialDurabilityDrain = weaponBc.specialDamageDurabilityDrain; }
                    _activeWeaponHasSpecial = _activeWeaponSpecialDamage > 0 && weaponBc.meleeSensorSpecial != null;
                }
                try { if (Companion.canCutInHalf != _activeWeaponCanCutInHalf) Companion.canCutInHalf = _activeWeaponCanCutInHalf; } catch { }
                if (Companion.sensorTypes != null) {
                    for (int i = 0; i < Companion.sensorTypes.Count; i++) {
                        var st = Companion.sensorTypes[i];
                        if (st == null) continue;
                        if (st.isRanged) continue;
                        float ratio = st.damage > 0 ? (float)target / st.damage : 1f;
                        st.damage = target;
                        if (st.barricadeDamage > 0) st.barricadeDamage = Mathf.Max(1, Mathf.RoundToInt(st.barricadeDamage * ratio));
                    }
                }
                _lastDamageWeapon = weaponName;
                _lastDamageWeaponLib = weaponLib;
                _lastDamageWeaponAttackSound = weaponAtkSnd;
} catch (System.Exception e) { Plugin.Log.LogWarning("ApplyCompanionDamage failed: " + e.Message); }
        }
        private Player _cachedPlayer;
        private Character _cachedCompanion;
        private void IgnorePlayerCollision() {
            if (Companion == null || Player.Instance == null) return;
            bool ignore = !ModConfig.CollideWithPlayer.Value;
            if (_cachedPlayer != Player.Instance || _cachedCompanion != Companion) {
                _cachedPlayer = Player.Instance;
                _cachedCompanion = Companion;
                _myColliders = null;
                _playerColliders = null;
                _collisionApplied = false;
            }
            if (_collisionApplied && _collisionIgnoreValue == ignore) return;
            if (_myColliders == null || _myColliders.Length == 0) _myColliders = Companion.GetComponentsInChildren<Collider>(true);
            if (_playerColliders == null || _playerColliders.Length == 0) _playerColliders = Player.Instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < _myColliders.Length; i++) {
                if (_myColliders[i] == null) continue;
                for (int j = 0; j < _playerColliders.Length; j++) {
                    if (_playerColliders[j] == null || _myColliders[i] == _playerColliders[j]) continue;
                    try { Physics.IgnoreCollision(_myColliders[i], _playerColliders[j], ignore); } catch { }
                }
            }
            _collisionApplied = true;
            _collisionIgnoreValue = ignore;
        }
        private static float StopDistance => Mathf.Max(16f, ModConfig.FollowOffset.Value);
        private static Vector3 RadialDir(Vector3 from, Vector3 to) {
            Vector3 d = to - from;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) {
                if (Player.Instance != null) {
                    d = Player.Instance.transform.right;
                    d.y = 0f;
                }
                if (d.sqrMagnitude < 0.01f) d = Vector3.right;
            }
            return d.normalized;
        }
        private static bool TrySnapWalkable(Vector3 pos, out Vector3 result) {
            result = pos;
            try {
                if (AstarPath.active != null) {
                    NNInfo nn = AstarPath.active.GetNearest(pos, NNConstraint.Default);
                    if (nn.node != null) {
                        result = nn.clampedPosition;
                        return (result - pos).sqrMagnitude < 400f;
                    }
                }
} catch { }
            return false;
        }
        private static Vector3 SnapWalkable(Vector3 pos) {
            Vector3 snapped;
            return TrySnapWalkable(pos, out snapped) ? snapped : pos;
        }
        private Vector3 FollowPoint(Vector3 ppos, float radius) {
            Vector3 dir = RadialDir(ppos, Companion.transform.position);
            return SnapWalkable(ppos + dir * radius);
        }
        private static Vector3[] RingDirs() {
            Vector3 right = Player.Instance != null ? Player.Instance.transform.right : Vector3.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();
            var dirs = new Vector3[8];
            for (int i = 0; i < 8; i++) dirs[i] = Quaternion.Euler(0f, i * 45f, 0f) * right;
            return dirs;
        }
        private void PlaceCompanionAt(Character c, Vector3 dest) {
            c.spawnPoint = dest;
            c.lastKnownTargetPosition = dest;
            if (c.AIpath != null) {
                c.AIpath.canMove = true;
                c.AIpath.canSearch = true;
                c.AIpath.setTarget(dest);
            }
            c.setBehaviour(Character.Behaviour.idle, true);
            _nextRepath = 0f;
            _nextScan = 0f;
        }
        private Vector3 FindSpawnSpot(Vector3 ppos) {
            float radius = Mathf.Min(StopDistance, 60f);
            try { if (Player.Instance != null && Player.Instance.isInside) radius = 10f; } catch { }
            var dirs = RingDirs();
            for (int i = 0; i < dirs.Length; i++) {
                Vector3 snapped;
                if (TrySnapWalkable(ppos + dirs[i] * radius, out snapped)) return snapped;
            }
            return ppos + dirs[0] * radius;
        }
        public void SetMode(CompanionMode mode) {
            if (mode != CompanionMode.SicEm) { _sicEmTarget = null; _sicEmPickArmed = false; }
            if (mode != CompanionMode.GoTo) _gotoPickArmed = false;
            if (mode != CompanionMode.Drag) StopDrag(true);
            if (mode != CompanionMode.Door) _doorTarget = null;
            if (mode != CompanionMode.Follow && mode != CompanionMode.Stay && mode != CompanionMode.Guard) _lootTarget = null;
            if (mode != CompanionMode.Scavenge) ResetScavengeState();
            if (IsDowned) {
                Mode = mode;
                _modeBeforeDowned = mode;
                return;
            }
            Mode = mode;
            _stuckRetryAt = 0f;
            _stuckCount = 0;
            if (mode == CompanionMode.Scavenge) {
                _scavengeStartedAt = Time.time;
                _scavengeScanAt = 0f;
                _scavengeCooldownUntil = 0f;
                ResetScavengeFields();
            }
            _giveWaySince = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _stallSince = 0f;
            _following = false;
            if (Companion != null && (mode == CompanionMode.Guard || mode == CompanionMode.Stay)) GuardPosition = SnapWalkable(Companion.transform.position);
            if (Companion != null && mode != CompanionMode.Attack && mode != CompanionMode.SicEm) {
                CurrentEnemy = null;
                Companion.target = null;
                Companion.superTarget = null;
                if (Companion.AIpath != null) {
                    Companion.AIpath.canMove = false;
                    Companion.AIpath.setTarget(Companion.transform.position);
                }
                if (Companion.behaviour != Character.Behaviour.idle) Companion.setBehaviour(Character.Behaviour.idle, false);
            }
            if (mode != CompanionMode.Retreat && CompanionBrain.Instance != null) CompanionBrain.Instance.SuppressAutoRetreat();
            if (Companion != null) Configure();
            if (mode == CompanionMode.Follow || mode == CompanionMode.Stay || mode == CompanionMode.Guard) CompanionPersistence.Save(this, CompanionBrain.Instance);
        }
        private void ResetScavengeFields() {
            _scavengeTarget = null;
            _scavengeSkippedItem = null;
            _scavengeSkipUntil = 0f;
            _scavengeSearchSince = 0f;
            _scavengeArriveSince = 0f;
            _scavengePhase = "search";
            _scavengeBagFullSaid = false;
            _scavengeBagFull = false;
            _scavengeUnreachable = false;
            _scavengeUseAnchor = false;
            _scavengeSummarySaid = false;
            _scavengeStuckCount = 0;
            _scavengeFound.Clear();
        }
        private void ResetScavengeState() {
            _scavengeTargetIsContainer = false;
            _scavengeTargetPos = Vector3.zero;
            _scavengeScanAt = 0f;
            _scavengeTargetSince = 0f;
            _scavengeStartedAt = 0f;
            _scavengeCooldownUntil = 0f;
            ResetScavengeFields();
        }
        public void Update() {
            try { CompanionHighlight.Update(Companion, _highlightUntil); } catch { }
            if (Core.mainMenu) {
                if (_sessionActive && !Core.coreStarted) {
                    _sessionActive = false;
                    ResetForScene();
                    if (CompanionBrain.Instance != null) CompanionBrain.Instance.ResetForScene(false);
                }
                return;
            }
            int day = CurrentDay();
            bool dayChanged = false;
            if (day >= 0) {
                if (_lastDay >= 0 && day != _lastDay) dayChanged = true;
                _lastDay = day;
            }
            if (_pendingAutoSpawn && CanAutoSpawn()) {
                _pendingAutoSpawn = false;
                DoAutoSpawn();
                return;
            }
            if (Companion != null && Companion.alive && !IsDowned && !_vaulting && Mode != CompanionMode.Drag && Time.time >= _nextGroundCheckAt) {
                _nextGroundCheckAt = Time.time + 0.25f;
                try {
                    Vector3 cp = Companion.transform.position;
                    float gy = SnapYToGround(cp);
                    if (cp.y - gy > 6f) { Companion.transform.position = new Vector3(cp.x, gy, cp.z); }
} catch { }
            }
            if (Player.Instance == null || Core.loadingGame) {
                if (Companion != null) Idle();
                return;
            }
            if (Companion == null) {
                if (_hadCompanion) {
                    _hadCompanion = false;
                    try { StopTorch(false); } catch { }
                    Plugin.Log.LogWarning("Companion object lost (destroyed externally)");
                    if (ModConfig.AutoSpawn.Value && CanAutoSpawn()) _pendingAutoSpawn = true;
                }
                HandleRespawn(dayChanged);
                return;
            }
            _hadCompanion = true;
            if (!Companion.alive) {
                if (!_deathHandled) OnCompanionDied();
                State = "dead";
                try { _rig.Update(Companion, this); } catch { }
                HandleRespawn(dayChanged);
                return;
            }
            UpdatePlayerTeleportFollow();
            try { CompanionEffectMirror.Tick(Companion); } catch { }
            try { SyncArmorNow(); } catch { }
            if (IsDowned) {
                UpdateDowned(dayChanged);
                try { _rig.Update(Companion, this); } catch { }
                return;
            }
            if (_reviving) {
                if (Time.time < _reviveAnimUntil) {
                    if (Companion.attacking) Companion.attacking = false;
                    if (Companion.AIpath != null) { Companion.AIpath.canMove = false; Companion.AIpath.canSearch = false; Companion.AIpath.speed = 0f; }
                    State = "reviving";
                    try { _rig.Update(Companion, this); } catch { }
                    return;
                }
                _reviving = false;
                if (Companion.AIpath != null) {
                    Companion.AIpath.canMove = true;
                    Companion.AIpath.canSearch = true;
                    Companion.AIpath.speed = Companion.idleWalkSpeed;
                    Companion.AIpath.setTarget(Companion.transform.position);
                }
                _nextRepath = 0f;
                State = "follow";
            }
            bool bagOpen = CompanionInventory.IsOpen(Companion);
            if (_bagWasOpen && !bagOpen) CompanionInventory.Save(Companion);
            _bagWasOpen = bagOpen;
            if (_sicEmPickArmed) {
                var pp = Player.Instance;
                bool uiBlocked = Core.Paused || Core.forbidInputs || (pp != null && (pp.inMenu() || (pp.Inventory != null && pp.Inventory.open))) || ModMenu.MouseOver || ChatWindow.MouseOver;
                if (!uiBlocked) {
                    if (Input.GetMouseButtonDown(1)) {
                        _sicEmPickArmed = false;
                        try { if (Controller.Instance != null) Controller.Instance.forbidInputs(0.1f); } catch { }
} else if (Input.GetMouseButtonDown(0)) {
                        _sicEmPickArmed = false;
                        try { if (Controller.Instance != null) Controller.Instance.forbidInputs(0.1f); } catch { }
                    }
                }
            }
            if (_gotoPickArmed) {
                var pp = Player.Instance;
                bool uiBlocked = Core.Paused || Core.forbidInputs || (pp != null && (pp.inMenu() || (pp.Inventory != null && pp.Inventory.open))) || ModMenu.MouseOver || ChatWindow.MouseOver;
                if (!uiBlocked) {
                    if (Input.GetMouseButtonDown(1)) {
                        _gotoPickArmed = false;
                        try { if (Controller.Instance != null) Controller.Instance.forbidInputs(0.1f); } catch { }
} else if (Input.GetMouseButtonDown(0)) {
                        _gotoPickArmed = false;
                        try { if (Controller.Instance != null) Controller.Instance.forbidInputs(0.1f); } catch { }
                    }
                }
            }
            float now = Time.time;
            try {
                if (!ModMenu.MouseOver && !ChatWindow.MouseOver) {
                    _lastCursorWorld = Core.mouseWorldPosition(true);
                    _hasLastCursorWorld = true;
                }
} catch { }
            if (Companion.maxStamina > 0f && Companion.stamina < Companion.maxStamina * 0.6f) {
                try { Companion.stamina = Companion.maxStamina; } catch { }
            }
            if (now >= _nextDamageRefresh) {
                _nextDamageRefresh = now + 0.5f;
                ApplyCompanionDamage();
            }
            if (now >= _nextScan) {
                _nextScan = now + 0.25f;
                ScanHostiles();
            }
            UpdateTorch(now);
            UpdateTorchAuto(now);
            UpdateAutoThrow(now);
            if (_reloadUntil > 0f && now >= _reloadUntil) {
                _reloadUntil = 0f;
                string rg = _reloadGunType;
                _reloadGunType = "";
                var reloadGun = _reloadGunItem;
                _reloadGunItem = null;
                try {
                    if (!string.IsNullOrEmpty(rg) && Companion.inventory != null) {
                        var gunIt = reloadGun;
                        if (gunIt == null || InvItemClass.isNull(gunIt) || gunIt.baseClass == null || !gunIt.baseClass.isFirearm) gunIt = CompanionItemUse.FindItem(Companion.inventory, rg);
                        if (gunIt != null && gunIt.baseClass != null && gunIt.baseClass.isFirearm) {
                            var gbc = gunIt.baseClass;
                            int cap = gbc.clipSize > 0 ? gbc.clipSize : 2;
                            int need = Mathf.Max(0, cap - gunIt.ammo);
                            int loaded = 0;
                            if (need > 0 && !string.IsNullOrEmpty(gbc.ammoType) && CompanionItemUse.HasItem(Companion.inventory, gbc.ammoType)) {
                                if (gbc.ammoReloadType == InvItem.AmmoReloadType.magazine) {
                                    int rem = Companion.inventory.removeItemAmount(gbc.ammoType, 1);
                                    if (rem == 0) {
                                        loaded = need;
                                        gunIt.ammo = cap;
                                    }
} else {
                                    while (loaded < need && CompanionItemUse.HasItem(Companion.inventory, gbc.ammoType)) {
                                        int rem = Companion.inventory.removeItemAmount(gbc.ammoType, 1);
                                        if (rem != 0) break;
                                        gunIt.ammo++;
                                        loaded++;
                                    }
                                }
                            }
                            if (loaded > 0) {
                                try { CompanionInventory.Save(Companion); } catch { }
                            }
                        }
                    }
} catch { }
            }
            if (_pendingMeleeHits.Count > 0 && (_rig == null || !_rig.IsMeleeImpactPending)) FlushPendingMeleeHit();
            if (Companion != null && _hitReactUntil > 0f && now >= _hitReactUntil && (Companion.gettingHit || Companion.recoveringFromHit)) {
                Companion.gettingHit = false;
                Companion.recoveringFromHit = false;
                _hitReactUntil = 0f;
            }
            TryStartAutoReload(now);
            if (_pendingUseAt > 0f && now >= _pendingUseAt) SettlePendingUse();
            bool meleeAimTurn = _rig != null && _rig.IsMeleeAiming && !_activeWeaponIsFirearm;
            if ((_aimingActive || meleeAimTurn) && _hostiles.Count > 0 && Companion != null && Companion.alive) {
                try {
                    var ht = NearestVisibleHostile(Companion.transform.position, 900f) ?? NearestHostile(Companion.transform.position, 900f);
                    if (ht != null) {
                        Vector3 d = ht.transform.position - Companion.transform.position; d.y = 0f;
                        if (d.sqrMagnitude > 0.01f) {
                            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                            float cur = Companion.transform.eulerAngles.y;
                            float delta = Mathf.DeltaAngle(cur, want);
                            float maxStep = 720f * Time.deltaTime;
                            float step = Mathf.Clamp(delta * Mathf.Min(1f, Time.deltaTime * 12f), -maxStep, maxStep);
                            Companion.transform.rotation = Quaternion.Euler(90f, cur + step, 0f);
                        }
                    }
} catch { }
            }
            if (_nativeBurstLeft > 0 && now >= _nextNativeBurstStepAt) {
                _nativeBurstLeft--;
                _nextNativeBurstStepAt = now + Mathf.Max(_nativeShotFrameDur, _nativeBurstGun != null && _nativeBurstGun.baseClass != null ? _nativeBurstGun.baseClass.fireRate : 0.1f);
                try {
                    if (_nativeBurstGun != null && _nativeTarget != null && Companion != null && Companion.alive && !IsDowned && HasDirectLOS(_nativeTarget) && _nativeBurstGun.ammo > 0) {
                        NativeFireOnce(_nativeBurstGun, _nativeTarget);
                        if (_rig != null) _rig.TriggerShotStep();
                        if (_nativeBurstLeft == 0 && _activeWeaponIsFirearm && _hostiles.Count > 0 && !IsDowned && !IsReloading) {
                            _pendingShotQuery = _lastDamageWeapon ?? "";
                            _pendingShotAt = Mathf.Max(_nextFirearmAt, Time.time + 0.05f);
                        }
} else { _nativeBurstLeft = 0; _aimingActive = false; _pendingShotAt = 0f; }
} catch { _nativeBurstLeft = 0; }
            }
            if (_pendingShotAt > 0f && now >= _pendingShotAt) {
                _pendingShotAt = 0f;
                _aimingActive = false;
                string pendQuery = _pendingShotQuery ?? "";
                string pendShot;
                if (!ShootFirearmAt(pendQuery, out pendShot, true)) {
                    if (LastItemFail == "no_ammo") { _nextFirearmAt = now + 0.5f; try { ApplyCompanionDamage(); } catch { } }
                    else if (LastItemFail == "no_target" || LastItemFail == "no_los") _nextFirearmAt = now + 0.35f;
                    else if (LastItemFail == "busy") { _pendingShotAt = Mathf.Max(now + 0.02f, _nextFirearmAt + 0.01f); _aimingActive = true; }
                    else if (LastItemFail == "turning") { _pendingShotAt = now + 0.03f; _aimingActive = true; }
                }
            }
            if (_aimingActive && _pendingShotAt <= 0f && _nativeBurstLeft <= 0 && (_rig == null || !_rig.IsAiming) && now >= _nextFirearmAt) { _aimingActive = false; }
            if (_activeWeaponIsFirearm && !IsReloading && _hostiles.Count > 0 && !IsDowned && !Companion.inBearTrap && !Companion.startingInBearTrap && (_rig == null || !_rig.IsInBearTrap) && !IsDragging && now >= _nextFirearmAt && _pendingShotAt <= 0f && !_aimingActive) {
                string autoShot;
                if (!BeginAimThenShoot(_lastDamageWeapon) && !ShootFirearmAt(_lastDamageWeapon, out autoShot)) {
                    if (LastItemFail == "no_ammo") _nextFirearmAt = now + 2.5f;
                    else if (LastItemFail == "no_target" || LastItemFail == "no_los") _nextFirearmAt = now + 0.35f;
                }
            }
            try { _rig.Update(Companion, this); } catch { }
            SyncTorchFlamePosition();
            bool trappedNow = Companion.inBearTrap || Companion.startingInBearTrap || (_rig != null && _rig.IsInBearTrap);
            if (trappedNow) {
                if (Companion.attacking) Companion.attacking = false;
                _pendingShotAt = 0f;
                _aimingActive = false;
                _nativeBurstLeft = 0;
                if (Companion.AIpath != null) { Companion.AIpath.canMove = false; Companion.AIpath.canSearch = false; }
                State = "beartrap";
                _wasTrappedMgr = true;
                return;
            }
            if (_wasTrappedMgr) {
                _wasTrappedMgr = false;
                Companion.immobilised = false;
                if (Companion.AIpath != null) {
                    Companion.AIpath.canMove = true;
                    Companion.AIpath.canSearch = true;
                }
                _nextRepath = 0f;
                _stuckCount = 0;
                if (State == "beartrap") State = "follow";
            }
            if (_pathFailures >= PathFailureLimit) {
                if (Mode == CompanionMode.SicEm) { EndSicEm("unreachable"); return; }
                HandleUnreachable();
                return;
            }
            _stallSince = 0f; _stallPos = Companion.transform.position;
            if (_vaulting) TickVault(Time.time);
            Character enemy = Mode == CompanionMode.SicEm ? _sicEmTarget : PickEnemy();
            if (CurrentEnemy != null && (!CurrentEnemy.alive || CurrentEnemy.dying) && CurrentEnemy != _lastKillRecorded) {
                _lastKillRecorded = CurrentEnemy;
                if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnEnemyKilled(CurrentEnemy.gameObject.name);
            }
            CurrentEnemy = enemy;
            Vector3 ppos = Player.Instance != null ? Player.Instance.transform.position : Companion.transform.position;
            float distToPlayer = Vector3.Distance(Companion.transform.position, ppos);
            try {
                if (Mode == CompanionMode.Drag && _dragPhase == 1) {
                    if (Companion.chaseSpeed > DragHaulSpeed) Companion.chaseSpeed = DragHaulSpeed;
} else if (Mode != CompanionMode.Drag) {
                    if (now >= _nextSpeedSyncAt) { _nextSpeedSyncAt = now + 0.5f; SyncMatchedSpeeds(); }
                }
} catch { }
            if (Mode == CompanionMode.Retreat) {
                float stop = StopDistance;
                bool defend = enemy != null && Vector3.Distance(enemy.transform.position, Companion.transform.position) < 90f;
                if (distToPlayer > stop + 4f && !defend) {
                    bool playerRunning = false;
                    try { playerRunning = Player.Instance != null && Player.Instance.running; } catch { }
                    bool farBehind = distToPlayer > stop + 300f;
                    Character.Behaviour beh = (playerRunning && distToPlayer > stop + 100f) || farBehind
                        ? Character.Behaviour.running
                        : Character.Behaviour.walking;
                    if (now >= _nextRepath) MoveTo(FollowPoint(ppos, stop), beh);
                    State = "retreat";
                    return;
                }
                if (!defend) {
                    Idle();
                    State = "retreat-idle";
                    return;
                }
            }
            if (Mode == CompanionMode.SicEm) {
                UpdateSicEm(now, ppos);
                return;
            }
            if (_blacklistedEnemy != null && now >= _enemyBlacklistUntil) {
                _blacklistedEnemy = null;
                _enemyBlacklistUntil = 0f;
            }
            if (enemy != null && now >= _enemyBlacklistUntil && enemy != _blacklistedEnemy) {
                float d = Vector3.Distance(enemy.transform.position, Companion.transform.position);
                float dPlayer = Vector3.Distance(enemy.transform.position, ppos);
                float engageRange = ModConfig.EngageRange.Value;
                bool engage = false;
                if (Mode == CompanionMode.Attack) engage = dPlayer < 1200f;
                else if (Mode == CompanionMode.Follow) engage = (d < engageRange || dPlayer < engageRange) && distToPlayer < engageRange + 160f;
                else if (Mode == CompanionMode.Guard)
                    engage = d < 180f && Core.trueDistance(enemy.transform.position, GuardPosition) < 220f && Core.trueDistance(Companion.transform.position, GuardPosition) < 140f;
                else if (Mode == CompanionMode.Stay)
                    engage = d < 60f && Core.trueDistance(enemy.transform.position, GuardPosition) < 80f && Core.trueDistance(Companion.transform.position, GuardPosition) < 60f;
                else if (Mode == CompanionMode.Retreat) engage = d < 90f;
                else if (Mode == CompanionMode.Scavenge) engage = d < engageRange || (dPlayer < engageRange && distToPlayer < 700f);
                else if (Mode == CompanionMode.GoTo) engage = d < engageRange || (Core.trueDistance(enemy.transform.position, _gotoPos) < 260f && d < 600f);
                if (engage) {
                    if (Companion.target == null && Companion.behaviour == Character.Behaviour.chasingTarget) {
                        if (_enemyLostSince <= 0f) _enemyLostSince = now;
                        else if (now - _enemyLostSince > 3f) {
                            _blacklistedEnemy = enemy;
                            _enemyBlacklistUntil = now + 8f;
                            _enemyLostSince = 0f;
                            engage = false;
                        }
} else { _enemyLostSince = 0f; }
                }
                if (engage) {
                    if (Companion.AIpath != null) Companion.AIpath.canMove = true;
                    if (_activeWeaponIsFirearm) {
                        try { Companion.AIpath.canMove = false; } catch { }
                        if (_stateEnemy != enemy) { _stateEnemy = enemy; _attackState = "native-fire-hold:" + enemy.gameObject.name; }
                        State = _attackState;
                        return;
                    }
                    if (Companion.target != enemy.transform || Companion.behaviour != Character.Behaviour.chasingTarget) {
                        EnsureWeaponReadyForAttack();
                        Companion.attackCharacter(enemy.transform);
                    }
                    if (_stateEnemy != enemy) { _stateEnemy = enemy; _attackState = "attack:" + enemy.gameObject.name; }
                    State = _attackState;
                    return;
                }
            }
            if (_stuckRetryAt > 0f && Player.Instance != null && _stallSince > 0f) {
                try {
                    if (Vector3.Distance(Player.Instance.transform.position, _stallPos) > 120f) {
                        _stuckRetryAt = 0f;
                        _stuckCount = 0;
                        _pathFailures = 1;
                    }
} catch { }
            }
            if (now < _stuckRetryAt && Mode != CompanionMode.Attack && Mode != CompanionMode.Retreat && Mode != CompanionMode.SicEm) {
                Idle();
                State = "stuck";
                return;
            }
            if (Mode == CompanionMode.Scavenge) {
                TryUpdateScavenge(now, ppos, distToPlayer);
                return;
            }
            if (TryUpdateLoot(now, ppos, distToPlayer, enemy)) return;
            switch (Mode) {
                case CompanionMode.Follow: {
                    float stop = StopDistance;
                    float start = Mathf.Max(ModConfig.FollowDistance.Value, stop + 10f);
                    if (distToPlayer <= stop + 10f) { _stuckCount = 0; }
                    if (distToPlayer > start) _following = true;
                    else if (distToPlayer <= stop) _following = false;
                    if (_following) {
                        _giveWaySince = 0f;
                        bool playerRunning = false;
                        try { playerRunning = Player.Instance != null && Player.Instance.running; } catch { }
                        bool farBehind = distToPlayer > stop + 300f;
                        Character.Behaviour beh = (playerRunning && distToPlayer > stop + 100f) || farBehind
                            ? Character.Behaviour.running
                            : Character.Behaviour.walking;
                        if (now >= _nextRepath) MoveTo(ppos, beh);
                        State = "follow";
} else if (distToPlayer < stop - 12f) {
                        Vector3 cposNow = Companion.transform.position;
                        if (_giveWaySince <= 0f || Core.trueDistance(cposNow, _giveWayPos) > 4f) {
                            _giveWaySince = now;
                            _giveWayPos = cposNow;
                        }
                        if (now - _giveWaySince > 1.5f) {
                            Idle();
                            State = "give-way-idle";
} else {
                            Vector3 dir = RadialDir(ppos, cposNow);
                            Vector3 back = SnapWalkable(cposNow + dir * 14f);
                            if (now >= _nextRepath) MoveTo(back, Character.Behaviour.walking);
                            State = "give-way";
                        }
} else {
                        _giveWaySince = 0f;
                        Idle();
                        State = "idle";
                    }
                    break;
                }
                case CompanionMode.Stay:
                case CompanionMode.Guard:
                    if (Core.trueDistance(Companion.transform.position, GuardPosition) > 1.5f) {
                        MoveTo(GuardPosition, Character.Behaviour.walking);
                        State = "guard";
} else {
                        _stuckCount = 0;
                        Idle();
                        State = "guard-idle";
                    }
                    break;
                case CompanionMode.Attack:
                    if (enemy != null && enemy != _blacklistedEnemy && Vector3.Distance(enemy.transform.position, ppos) < 500f) {
                        if (now >= _nextRepath) MoveTo(enemy.transform.position, Character.Behaviour.running);
                        State = "attack-chase";
} else {
                        SetMode(CompanionMode.Follow);
                        State = "follow";
                    }
                    break;
                case CompanionMode.GoTo: {
                    float dGoal = Core.trueDistance(Companion.transform.position, _gotoPos);
                    if (now >= _gotoUntil) {
                        SetMode(CompanionMode.Follow);
                        State = "goto-timeout";
                        break;
                    }
                    if (dGoal <= GoToReach) {
                        if (_gotoHoldUntil <= 0f) { _gotoHoldUntil = now + 6f; }
                        if (now < _gotoHoldUntil) {
                            Idle();
                            State = "goto-hold";
                            break;
                        }
                        _gotoHoldUntil = 0f;
                        SetMode(CompanionMode.Follow);
                        State = "goto-done";
                        break;
                    }
                    _gotoHoldUntil = 0f;
                    MoveTo(_gotoPos, dGoal > 300f ? Character.Behaviour.running : Character.Behaviour.walking);
                    State = "goto";
                    break;
                }
                case CompanionMode.Door: {
                    var door = _doorTarget;
                    if (door == null || door.destroyed || (door.opened != _doorClose)) {
                        bool ok = door != null && !door.destroyed;
                        StopDoor();
                        SetMode(CompanionMode.Follow);
                        State = "door-done";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDoorDone(ok, _doorClose);
                        break;
                    }
                    if (now >= _doorUntil) {
                        StopDoor();
                        SetMode(CompanionMode.Follow);
                        State = "door-timeout";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDoorDone(false, _doorClose);
                        break;
                    }
                    Vector3 dpos = DoorPos(door);
                    float dDoor = Core.trueDistance(Companion.transform.position, dpos);
                    if (dDoor <= DoorReach) {
                        try {
                            if (!_doorClose && (door.blocked || door.barricaded || DoorLocked(door))) {
                                AudioController.Play("door_locked", door.transform, 0.7f, 0f, 0f);
} else if (_doorClose) door.close(Companion.transform);
                            else door.open(Vector3.zero, Companion.transform);
} catch (System.Exception e) { Plugin.Log.LogWarning("[Door] " + e.Message); }
                        StopDoor();
                        SetMode(CompanionMode.Follow);
                        State = "door-done";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDoorDone(true, _doorClose);
                        break;
                    }
                    if (now >= _nextRepath) MoveTo(dpos, dDoor > 260f ? Character.Behaviour.running : Character.Behaviour.walking);
                    State = "door-approach";
                    break;
                }
                case CompanionMode.Drag: {
                    var item = _dragItem;
                    if (item == null || !item.gameObject.activeInHierarchy) {
                        StopDrag(false);
                        SetMode(CompanionMode.Follow);
                        State = "drag-gone";
                        break;
                    }
                    if (now >= _dragUntil || distToPlayer > DragMaxPlayerDistance) {
                        bool wasHaul = _dragPhase == 1;
                        StopDrag(true);
                        SetMode(CompanionMode.Follow);
                        State = wasHaul ? "drag-done" : "drag-fail";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDragDone(wasHaul);
                        break;
                    }
                    if (_dragPhase == 0) {
                        float dItem = Core.trueDistance(Companion.transform.position, item.transform.position);
                        if (InDragReach(Companion, item)) {
                            if (AttachDragJoint(item)) {
                                _dragPhase = 1;
                                _dragUntil = now + DragHaulTimeout;
                                _dragStuckAt = now;
                                _dragLastPos = Companion.transform.position;
                                State = "drag-haul";
} else {
                                StopDrag(false);
                                SetMode(CompanionMode.Follow);
                                State = "drag-fail";
                                if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDragDone(false);
                            }
                            break;
                        }
                        if (now >= _nextRepath) MoveTo(item.transform.position, dItem > 260f ? Character.Behaviour.running : Character.Behaviour.walking);
                        State = "drag-approach";
                        break;
                    }
                    if (_dragJoint == null) {
                        float itemMovedExt = Core.trueDistance(item.transform.position, _dragStartItemPos);
                        StopDrag(true);
                        SetMode(CompanionMode.Follow);
                        State = "drag-stopped";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDragDone(itemMovedExt > 15f);
                        break;
                    }
                    try {
                        var anim = Companion.animator;
                        if (anim != null && anim.CurrentClip != null && anim.CurrentClip.fps > 0f) anim.ClipFps = anim.CurrentClip.fps * DragAnimSpeed;
} catch { }
                    float dDest = Core.trueDistance(Companion.transform.position, _dragDest);
                    if (dDest <= DragDestReach) {
                        StopDrag(true);
                        SetMode(CompanionMode.Follow);
                        State = "drag-done";
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDragDone(true);
                        break;
                    }
                    if (now - _dragStuckAt >= 4f) {
                        float moved = Core.trueDistance(Companion.transform.position, _dragLastPos);
                        _dragLastPos = Companion.transform.position;
                        _dragStuckAt = now;
                        if (moved < 10f) {
                            float itemMoved = Core.trueDistance(item.transform.position, _dragStartItemPos);
                            StopDrag(true);
                            SetMode(CompanionMode.Follow);
                            State = itemMoved > 15f ? "drag-done" : "drag-stuck";
                            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnDragDone(itemMoved > 15f);
                            break;
                        }
                    }
                    if (Companion.AIpath != null) Companion.AIpath.speed = DragHaulSpeed;
                    if (now < _dragGrabReadyAt) {
                        if (Companion.AIpath != null) Companion.AIpath.canMove = false;
                        State = "drag-grab";
                        break;
                    }
                    if (now >= _nextRepath) MoveTo(_dragDest, Character.Behaviour.walking);
                    State = "drag-haul";
                    break;
                }
            }
        }
        private const float OwnerHitMemory = 6f;
        private const float OwnerThreatRange = 1500f;
        private const float MinCommitSeconds = 3f;
        private const float CommittedSwitchRatio = 0.4f;
        private const float SwitchRatio = 0.7f;
        private const float WoundedFactor = 0.55f;
        private const float ThreatFactor = 0.75f;
        private Character _ownerHitAttacker;
        private float _ownerHitAt = -999f;
        private Character _committedTarget;
        private Character _lastKillRecorded;
        private float _committedSince;
        public void NoteOwnerHit(Transform attacker) {
            if (attacker == null) return;
            Character c = attacker.GetComponent<Character>();
            if (c == null) c = attacker.GetComponentInParent<Character>();
            if (c == null || c == Companion || !c.alive || c.dying) return;
            if (c.faction == Faction.player) return;
            if (!GameStateReader.IsHostile(c, Companion)) return;
            _ownerHitAttacker = c;
            _ownerHitAt = Time.time;
        }
        private Character PickEnemy() {
            var player = Player.Instance;
            Transform owner = player != null ? player.transform : null;
            Vector3 ppos = owner != null ? owner.position : Companion.transform.position;
            float distToPlayer = Vector3.Distance(Companion.transform.position, ppos);
            Character lastHitter = null;
            if (_ownerHitAttacker != null) {
                if (_ownerHitAttacker.alive && Time.time - _ownerHitAt <= OwnerHitMemory) lastHitter = _ownerHitAttacker;
                else { _ownerHitAttacker = null; _ownerHitAt = -999f; }
            }
            Character held = CurrentEnemy;
            Character best = null;
            float bestScore = float.MaxValue;
            bool bestThreat = false;
            bool heldInCandidates = false;
            float heldScore = float.MaxValue;
            bool heldThreat = false;
            if (held != null && held.alive && !held.dying && !IsBlacklisted(held) && CanEngage(held, ppos, distToPlayer) && GameStateReader.IsHostile(held, Companion)) {
                heldInCandidates = true;
                heldScore = ScoreFor(held, owner, lastHitter, out heldThreat);
                best = held;
                bestScore = heldScore;
                bestThreat = heldThreat;
            }
            for (int i = 0; i < _hostiles.Count; i++) {
                var h = _hostiles[i];
                if (h == null || h == held || !h.alive || h.dying) continue;
                if (IsBlacklisted(h) || !CanEngage(h, ppos, distToPlayer)) continue;
                bool threat;
                float score = ScoreFor(h, owner, lastHitter, out threat);
                if (Better(threat, score, bestThreat, bestScore)) {
                    best = h;
                    bestScore = score;
                    bestThreat = threat;
                }
            }
            if (best == null) return null;
            if (heldInCandidates && best != held) {
                bool newThreatOverNonThreat = bestThreat && !heldThreat;
                if (Companion.attacking) best = held;
                else if (!newThreatOverNonThreat) {
                    float ratio = HeldFor(held) < MinCommitSeconds ? CommittedSwitchRatio : SwitchRatio;
                    if (bestThreat == heldThreat && bestScore >= heldScore * ratio) best = held;
                }
            }
            Remember(best);
            return best;
        }
        private bool IsBlacklisted(Character c) { return c == _blacklistedEnemy && Time.time < _enemyBlacklistUntil; }
        private bool CanEngage(Character h, Vector3 ppos, float distToPlayer) {
            float d = Vector3.Distance(h.transform.position, Companion.transform.position);
            float dPlayer = Vector3.Distance(h.transform.position, ppos);
            float range = ModConfig.EngageRange.Value;
            if (Mode == CompanionMode.Attack) return dPlayer < 500f;
            if (Mode == CompanionMode.Follow) return d < range && dPlayer < range && distToPlayer < range + 40f;
            if (Mode == CompanionMode.Guard) return d < 180f && Core.trueDistance(h.transform.position, GuardPosition) < 220f && Core.trueDistance(Companion.transform.position, GuardPosition) < 140f;
            if (Mode == CompanionMode.Stay) return d < 60f && Core.trueDistance(h.transform.position, GuardPosition) < 80f && Core.trueDistance(Companion.transform.position, GuardPosition) < 60f;
            if (Mode == CompanionMode.Retreat) return d < 90f;
            return false;
        }
        private float ScoreFor(Character e, Transform owner, Character lastHitter, out bool threat) {
            float ownerDist = owner != null ? Core.trueDistance(e.transform.position, owner.position) : float.MaxValue;
            threat = false;
            if (e == lastHitter) {
                threat = true;
                return ownerDist * 0.5f;
            }
            if (owner != null && Targets(e, owner) && ownerDist <= OwnerThreatRange) {
                threat = true;
                return ownerDist;
            }
            float hpFrac = e.maxHealth > 0f ? Mathf.Clamp01(e.health / e.maxHealth) : 1f;
            float factor = Mathf.Lerp(WoundedFactor, 1f, hpFrac);
            if (Targets(e, owner) || (Companion != null && Targets(e, Companion.transform))) factor *= ThreatFactor;
            return Core.trueDistance(Companion.transform.position, e.transform.position) * factor;
        }
        private static bool Targets(Character e, Transform t) { return t != null && (e.target == t || e.superTarget == t); }
        private static bool Better(bool threat, float score, bool bestThreat, float bestScore) {
            if (threat != bestThreat) return threat;
            return score < bestScore;
        }
        private void Remember(Character target) {
            if (_committedTarget != target) {
                _committedTarget = target;
                _committedSince = Time.time;
            }
        }
        private float HeldFor(Character target) { return _committedTarget == target ? Time.time - _committedSince : 0f; }
        private void MoveTo(Vector3 pos, Character.Behaviour behaviour) {
            var c = Companion;
            if (c == null || !c.alive) return;
            c.target = null;
            c.superTarget = null;
            c.dontMoveTemporary = false;
            if (Time.time >= _hitReactUntil) {
                c.gettingHit = false;
                c.recoveringFromHit = false;
            }
            c.playingCustomAni = false;
            c.dodging = false;
            c.recoveringFromAttack = false;
            if (c.AIpath != null) {
                c.AIpath.canMove = true;
                c.AIpath.canSearch = true;
                if (Mode != CompanionMode.Drag) {
                    c.AIpath.speed = (behaviour == Character.Behaviour.running || behaviour == Character.Behaviour.chasingTarget || behaviour == Character.Behaviour.escaping)
                        ? c.chaseSpeed
                        : c.idleWalkSpeed;
                }
            }
            if (!_vaulting) TryStartVault(Time.time, pos);
            c.goToPos(pos, behaviour);
        }
        private void Idle() {
            if (Companion.target != null || Companion.superTarget != null) {
                Companion.target = null;
                Companion.superTarget = null;
            }
            if (Companion.behaviour != Character.Behaviour.idle) {
                if (Companion.AIpath != null) {
                    Companion.AIpath.canMove = false;
                    Companion.AIpath.setTarget(Companion.transform.position);
                }
                Companion.setBehaviour(Character.Behaviour.idle, false);
} else if (Companion.AIpath != null && Companion.AIpath.canMove) {
                Companion.AIpath.canMove = false;
                Companion.AIpath.setTarget(Companion.transform.position);
            }
        }
        private void ScanHostiles() {
            _hostiles.Clear();
            var all = GameStateReader.AllCharacters;
            for (int i = 0; i < all.Length; i++) {
                var c = all[i];
                if (c == null || c == Companion || !c.alive) continue;
                if (GameStateReader.IsHostile(c, Companion)) _hostiles.Add(c);
            }
            try {
                var cols = Core.getCharactersAround(Companion.transform.position, 250f);
                for (int i = 0; i < cols.Length; i++) {
                    var c = cols[i] != null ? cols[i].GetComponentInParent<Character>() : null;
                    if (c == null || c == Companion || !c.alive || _hostiles.Contains(c)) continue;
                    if (GameStateReader.IsHostile(c, Companion)) _hostiles.Add(c);
                }
} catch { }
        }
        public void NotePathFailure(Character c) {
            if (c == null || c != Companion) return;
            float now = Time.time;
            if (_lootTarget != null) {
                SkipLootTarget(_lootTarget, now);
                _lootTarget = null;
                _lootCooldownUntil = now + 1f;
            }
            if (_scavengeTarget != null) {
                _scavengeSkippedItem = _scavengeTarget;
                _scavengeSkipUntil = now + ScavengeSkipSeconds;
                _scavengeTarget = null;
                _scavengeSearchSince = 0f;
                _scavengeArriveSince = 0f;
                _scavengeCooldownUntil = now + 1f;
            }
            if (now - _lastPathFailureAt > PathFailureWindow) {
                _pathFailures = 0;
                _hasLastFailedTarget = false;
            }
            _lastPathFailureAt = now;
            Vector3 dest = c.AIpath != null ? c.AIpath.targetPos : c.lastKnownTargetPosition;
            if (!_hasLastFailedTarget || Vector3.Distance(dest, _lastFailedTarget) > SameDestinationEpsilon) {
                _pathFailures = 1;
                _lastFailedTarget = dest;
                _hasLastFailedTarget = true;
} else { _pathFailures++; }
        }
        private static void ResetCharacterState(Character c) {
            c.target = null;
            c.superTarget = null;
            c.currentAttack = null;
            c.attacking = false;
            c.recoveringFromAttack = false;
            c.dontMoveTemporary = false;
            c.gettingHit = false;
            c.recoveringFromHit = false;
            c.inBearTrap = false;
            c.eating = false;
            c.baseLocation = null;
            if (c.waypoints != null) c.waypoints.Clear();
        }
        private void HandleUnreachable() {
            Character c = Companion;
            if (c == null) return;
            float now = Time.time;
            ResetCharacterState(c);
            if (c.AIpath != null) {
                c.AIpath.canMove = false;
                c.AIpath.canSearch = true;
                c.AIpath.setTarget(c.transform.position);
            }
            try { c.setBehaviour(Character.Behaviour.idle, true); } catch { }
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _giveWaySince = 0f;
            _nextRepath = 0f;
            _lootTarget = null;
            _lootCooldownUntil = now + 1f;
            bool scavenging = Mode == CompanionMode.Scavenge;
            bool goingTo = Mode == CompanionMode.GoTo;
            if (scavenging) {
                if (_scavengeTarget != null) SkipScavengeTarget(_scavengeTarget, now);
                _scavengeTarget = null;
                _scavengeSearchSince = 0f;
                _scavengeArriveSince = 0f;
                _scavengeCooldownUntil = now + 1.5f;
                _scavengeStuckCount++;
                _scavengeUnreachable = true;
} else {
                ResetScavengeState();
                if (goingTo) {
                    _gotoStuckCount++;
                    if (_gotoStuckCount >= 2) SetMode(CompanionMode.Follow);
                }
            }
            if (Mode == CompanionMode.Stay || Mode == CompanionMode.Guard) { GuardPosition = SnapWalkable(c.transform.position); }
            _stuckCount = Mathf.Min(_stuckCount + 1, 3);
            _stuckRetryAt = now + Mathf.Min(6f, 3f * Mathf.Pow(2f, Mathf.Max(0, _stuckCount - 1)));
            HighlightCompanion(15f, true);
            if (scavenging && _scavengeStuckCount >= 3) {
                SayScavengeSummary();
                SetMode(CompanionMode.Follow);
            }
            bool notify = now >= _stuckNotifyAt;
            if (notify) {
                _stuckNotifyAt = now + 30f;
                if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionStuck();
                ModMenu.Toast("同伴卡住了，已高亮位置（不会传送）");
            }
            Plugin.Log.LogWarning("[Stuck] companion unreachable at " + c.transform.position + " mode=" + Mode + " scavStuck=" + _scavengeStuckCount + " distToPlayer=" + (Player.Instance != null ? Vector3.Distance(c.transform.position, Player.Instance.transform.position).ToString("0") : "?") + " notify=" + notify + " retryIn=" + (_stuckRetryAt - now).ToString("0") + "s; highlighted, no teleport");
        }
        private void UpdatePlayerTeleportFollow() {
            var p = Player.Instance;
            if (p == null) return;
            Vector3 ppos = p.transform.position;
            if (_hasLastPlayerPos) {
                float jump = Vector3.Distance(ppos, _lastPlayerPos);
                if (jump > FollowTeleportJump) { OnPlayerTeleported(ppos, jump); }
            }
            _lastPlayerPos = ppos;
            _hasLastPlayerPos = true;
            if (_pendingFollowTeleportUntil > 0f) {
                if (Time.time >= _pendingFollowTeleportUntil) {
                    _pendingFollowTeleportUntil = 0f;
} else {
                    Vector3 dest;
                    if (TryFindFollowSpot(ppos, out dest)) {
                        _pendingFollowTeleportUntil = 0f;
                        DoFollowTeleport(dest, "location");
                    }
                }
            }
        }
        private void OnPlayerTeleported(Vector3 ppos, float jump) {
            var c = Companion;
            if (c == null || !c.alive) return;
            if (Core.mainMenu || Core.loadingGame || Core.Paused) return;
            try {
                var dreams = Dreams.Instance;
                if (dreams != null && (dreams.dreaming || dreams.dreamPrepared || dreams.wantToDream)) return;
} catch { }
            if (Mode == CompanionMode.Stay || Mode == CompanionMode.Guard) return;
            float d = Vector3.Distance(c.transform.position, ppos);
            if (d < FollowTeleportMinDistance) return;
            Vector3 dest;
            if (TryFindFollowSpot(ppos, out dest)) {
                DoFollowTeleport(dest, "location");
} else { _pendingFollowTeleportUntil = Time.time + 3f; }
        }
        private bool TryFindFollowSpot(Vector3 ppos, out Vector3 dest) {
            dest = ppos;
            float radius = Mathf.Min(StopDistance, 60f);
            try { if (Player.Instance != null && Player.Instance.isInside) radius = 24f; } catch { }
            var dirs = RingDirs();
            for (int i = 0; i < dirs.Length; i++) {
                Vector3 snapped;
                if (TrySnapWalkableNear(ppos + dirs[i] * radius, 120f, out snapped)) { dest = snapped; return true; }
            }
            return TrySnapWalkableNear(ppos, 250f, out dest);
        }
        private void DoFollowTeleport(Vector3 dest, string reason) {
            var c = Companion;
            if (c == null || !c.alive) return;
            if (Mode == CompanionMode.SicEm) EndSicEm("follow_teleport");
            StopDrag(true);
            CurrentEnemy = null;
            _committedTarget = null;
            _blacklistedEnemy = null;
            _enemyLostSince = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            _stallSince = 0f;
            _giveWaySince = 0f;
            _stuckRetryAt = 0f;
            _stuckCount = 0;
            _highlightUntil = 0f;
            _lootTarget = null;
            ResetCharacterState(c);
            c.teleport(dest);
            c.spawnPoint = dest;
            c.lastKnownTargetPosition = dest;
            if (IsDowned) { return; }
            PlaceCompanionAt(c, dest);
            if (Mode == CompanionMode.Attack || Mode == CompanionMode.Retreat || Mode == CompanionMode.Scavenge || Mode == CompanionMode.GoTo || Mode == CompanionMode.Drag) {
                Mode = CompanionMode.Follow;
                ResetScavengeState();
} else if (Mode == CompanionMode.Stay || Mode == CompanionMode.Guard) { GuardPosition = dest; }
            State = "follow";
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnFollowedThroughTransition();
        }
        private Door _doorTarget;
        private float _doorUntil;
        private bool _doorClose;
        private const float DoorReach = 70f;
        private const float DoorTimeout = 25f;
        public string LastDoorFail = "";
        private static Vector3 DoorPos(Door d) {
            if (d == null) return Vector3.zero;
            try { if (d.body != null) return d.body.position; } catch { }
            return d.transform.position;
        }
        private static bool DoorLocked(Door d) {
            if (d == null) return true;
            try { var pad = d.GetComponent<Padlock>(); if (pad != null && pad.locked) return true; } catch { }
            try { var lk = d.GetComponent<Locked>(); if (lk != null && lk.locked) return true; } catch { }
            return false;
        }
        private Door PickDoor(bool close) {
            var p = Player.Instance;
            if (p == null) return null;
            Vector3 ppos = p.transform.position;
            string selName = "null";
            try {
                if (p.selectedObject != null) {
                    selName = p.selectedObject.name;
                    var d = Door.getDoorScript(p.selectedObject);
                    if (d == null) d = p.selectedObject.GetComponentInParent<Door>();
                    if (d != null && !d.destroyed) {
                        bool canPick = d.opened == close;
                        if (!canPick) {
                            string act = "";
                            try { var cur = p.cursor; if (cur != null && cur.actionText != null && cur.actionText.gameObject.activeInHierarchy) act = cur.actionText.text ?? ""; } catch { }
                            if (close && (act.Contains("关") || act.ToLowerInvariant().Contains("close"))) canPick = true;
                            else if (!close && (act.Contains("开") || act.ToLowerInvariant().Contains("open"))) canPick = true;
                        }
                        if (canPick && (close || (!d.barricaded && !d.blocked && !DoorLocked(d)))) return d;
                    }
                }
} catch { }
            Door[] doors = null;
            try { doors = UnityEngine.Object.FindObjectsOfType<Door>(); } catch { }
            if (doors == null) return null;
            Door best = null;
            float bestD = 750f;
            Door nearestAny = null;
            float nearestAnyD = float.MaxValue;
            for (int i = 0; i < doors.Length; i++) {
                var d = doors[i];
                if (d == null || d.destroyed) continue;
                float dist = Core.trueDistance(DoorPos(d), ppos);
                if (dist < nearestAnyD) { nearestAnyD = dist; nearestAny = d; }
                if (d.opened != close) continue;
                if (!close && (d.barricaded || d.blocked || DoorLocked(d))) continue;
                if (dist < bestD) { bestD = dist; best = d; }
            }
            if (best == null && Companion != null) {
                float bestC = 550f;
                for (int i = 0; i < doors.Length; i++) {
                    var d = doors[i];
                    if (d == null || d.destroyed) continue;
                    if (d.opened != close) continue;
                    if (!close && (d.barricaded || d.blocked || DoorLocked(d))) continue;
                    float dist = Core.trueDistance(DoorPos(d), Companion.transform.position);
                    if (dist < bestC) { bestC = dist; best = d; }
                }
            }
            if (best == null) {
            }
            return best;
        }
        public bool TakeOutTorch(bool auto = false) => TakeOutLight("", auto);
        public bool TakeOutLight(string preferredType = "", bool auto = false) {
            LastItemFail = "";
            var c = Companion;
            if (c == null || !c.alive || IsDowned) { LastItemFail = "none"; return false; }
            if (auto && string.IsNullOrEmpty(preferredType) && !string.IsNullOrEmpty(_lastLightType)) preferredType = _lastLightType;
            var torch = CompanionItemUse.FindLightItem(c.inventory, preferredType);
            if (torch == null) { LastItemFail = preferredType == "flashlight" ? "no_flashlight" : (preferredType == "lantern" ? "no_lantern" : "no_torch"); return false; }
            if (_torchOn && _torchItem != null && !InvItemClass.isNull(_torchItem) && _torchItem.durability > 0f && _torchItem.type == torch.type) { LastItemFail = "already"; return false; }
            if (_torchOn) StopTorch(false);
            _torchLightGo = CompanionItemUse.AttachLight(c, torch, out _torchFlameGo);
            if (_torchLightGo == null && _torchFlameGo == null) { LastItemFail = "no_light"; return false; }
            _torchItem = torch;
            _lastLightType = torch.type == "flashlight_02" ? "flashlight" : (torch.type ?? "");
            _torchOn = true;
            _torchAutoOn = auto;
            if (!auto) _autoTorchMutedUntil = 0f;
            _torchRefreshAt = Time.time + 1f;
            return true;
        }
        public bool PutAwayTorch(bool manual = true) {
            LastItemFail = "";
            if (!_torchOn) { LastItemFail = "not_on"; return false; }
            if (manual) _autoTorchMutedUntil = Time.time + 180f;
            StopTorch(true);
            return true;
        }
        private void StopTorch(bool log) {
            CompanionItemUse.DestroyLight(_torchLightGo, _torchFlameGo);
            _torchLightGo = null;
            _torchFlameGo = null;
            _torchItem = null;
            _torchOn = false;
            _torchAutoOn = false;
        }
        private void BurnOutTorch(InvItemClass it) {
            var c = Companion;
            StopTorch(false);
            try { if (it != null && it.slot != null) it.slot.removeItem(); } catch { }
            try { if (c != null && c.inventory != null) c.inventory.refresh(); } catch { }
            try { if (c != null) CompanionInventory.Save(c); } catch { }
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnTorchBurnedOut();
        }
        private void SyncTorchFlamePosition() {
            if (!_torchOn || _torchFlameGo == null || _torchItem == null || _torchItem.baseClass == null) return;
            try {
                var ep = _torchItem.baseClass.emitterPositions;
                if (ep == null || ep.typesDict == null) return;
                string clip = _rig.CurrentTorsoClip;
                if (string.IsNullOrEmpty(clip) || !ep.typesDict.ContainsKey(clip)) return;
                var entry = ep.typesDict[clip];
                if (entry == null || entry.positions == null || entry.positions.Count == 0) return;
                int fi = Mathf.Clamp(_rig.CurrentTorsoFrame, 0, entry.positions.Count - 1);
                Vector2 p2 = entry.positions[fi];
                _torchFlameGo.transform.localPosition = new Vector3(p2.x, p2.y, _torchFlameGo.transform.localPosition.z);
} catch { }
        }
        private void UpdateTorch(float now) {
            if (!_torchOn) return;
            var c = Companion;
            var it = _torchItem;
            if (c == null || it == null || InvItemClass.isNull(it) || it.slot == null || it.durability <= 0f) {
                bool burned = it != null && !InvItemClass.isNull(it) && it.durability <= 0f;
                if (burned) BurnOutTorch(it);
                else StopTorch(false);
                return;
            }
            float drain = it.baseClass != null ? it.baseClass.durabilityDrain : 0f;
            if (drain > 0f) {
                it.durability -= drain * 3f * Time.deltaTime;
                if (it.durability <= 0f) {
                    it.durability = 0f;
                    BurnOutTorch(it);
                    return;
                }
                if (now >= _torchRefreshAt) {
                    _torchRefreshAt = now + 1f;
                    try { it.refresh(); } catch { }
                }
            }
        }
        private bool IsDarkNow() {
            try {
                var p = Player.Instance;
                if (p != null && p.whereAmI != null && p.whereAmI.inUndergroundLocation) return true;
                var ctrl = Controller.Instance;
                if (ctrl != null && ctrl.nightTime > 0f) {
                    int tm = ctrl.CurrentTime;
                    if (tm >= ctrl.nightTime || tm < ctrl.dayTime) return true;
                }
} catch { }
            return false;
        }
        private bool PlayerHoldsTorch() {
            try {
                var p = Player.Instance;
                if (p == null) return false;
                var it = p.currentItem;
                if (InvItemClass.isNull(it) || it.baseClass == null) return false;
                return it.type == CompanionItemUse.TorchType || (it.baseClass.lightEmitter != null && it.activated);
} catch { }
            return false;
        }
        private void UpdateTorchAuto(float now) {
            if (now < _nextTorchAuto) return;
            _nextTorchAuto = now + 1f;
            var c = Companion;
            if (c == null || !c.alive || IsDowned) return;
            bool dark = IsDarkNow();
            bool playerTorch = PlayerHoldsTorch();
            if (_torchOn) {
                if (!dark && !playerTorch && _torchAutoOn) {
                    PutAwayTorch(false);
                    if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnAutoTorch(false, false);
                }
                return;
            }
            if (now < _autoTorchMutedUntil) return;
            if (!dark && !playerTorch) return;
            if (ModConfig.AutoTorch != null && !ModConfig.AutoTorch.Value) return;
            if (CompanionItemUse.FindItem(c.inventory, CompanionItemUse.TorchType) == null) return;
            if (TakeOutTorch(true)) { if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnAutoTorch(true, dark); }
        }
        public bool HasItem(string type) { return CompanionItemUse.HasItem(Companion != null ? Companion.inventory : null, type); }
        private float _nextFirearmAt;
        private static readonly System.Collections.Generic.Dictionary<string, tk2dSpriteAnimation> _animLibCache =
            new System.Collections.Generic.Dictionary<string, tk2dSpriteAnimation>();
        private static tk2dSpriteAnimation FindPlayerAnimLib(string name) {
            if (string.IsNullOrEmpty(name)) return null;
            tk2dSpriteAnimation hit;
            if (_animLibCache.TryGetValue(name, out hit)) return hit;
            try {
                var all = Resources.FindObjectsOfTypeAll<tk2dSpriteAnimation>();
                for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].name == name) { _animLibCache[name] = all[i]; return all[i]; }
} catch { }
            return null;
        }
        private bool BeginAimThenShoot(string query) {
            if (_rig == null || Companion == null) return false;
            try { if (NearestVisibleHostile(Companion.transform.position, 900f) == null) return false; } catch { }
            if (_pendingShotAt > 0f) return true;
            if (_rig.IsAiming) {
                _aimingActive = true;
                _aimStartAt = Time.time;
                _pendingShotQuery = query ?? "";
                _pendingShotAt = Time.time + 0.02f;
                return true;
            }
            float aimDur = _activeWeaponAimDur > 0.05f ? Mathf.Clamp(_activeWeaponAimDur, 0.15f, 1.2f) : 0.35f;
            if (!_rig.BeginAim(aimDur)) return false;
            _aimingActive = true;
            _aimStartAt = Time.time;
            _pendingShotQuery = query ?? "";
            _pendingShotAt = Time.time + aimDur;
            return true;
        }
        public void OnNativeShotAnimFinished() {
            try {
                var c = Companion;
                if (c == null || !c.alive || IsDowned) return;
                if (_nativeBurstLeft > 0) { _nextNativeBurstStepAt = Time.time; }
} catch { }
        }
        private bool NativeFireOnce(InvItemClass gun, Character target) {
            var c = Companion;
            if (c == null || gun == null || target == null) return false;
            var bc = gun.baseClass;
            if (bc == null) return false;
            float aimVal = bc.maxAim > bc.minAim ? (bc.minAim + bc.maxAim) * 0.5f : 0.5f;
            bool ok = false;
            try {
                Vector3 d = target.transform.position - c.transform.position; d.y = 0f;
                Transform fireTf = c.transform;
                if (d.sqrMagnitude > 0.01f) {
                    float ang = Quaternion.LookRotation(d.normalized).eulerAngles.y;
                    float cur = c.transform.eulerAngles.y;
                    if (Mathf.Abs(Mathf.DeltaAngle(cur, ang)) < 18f) c.transform.rotation = Quaternion.Euler(90f, ang, 0f);
                    fireTf = GetNativeFireProxy(c.transform.position, ang);
                }
                ok = Patches.CompanionNativePlayer2.NativeFire(gun, fireTf, aimVal);
                if (ok) {
                    try { if (_rig != null) _rig.StashShotSound(bc.attackSound ?? ""); } catch { }
                    try {
                        var libObj = Player.Instance != null && !string.IsNullOrEmpty(bc.aniLibrary) ? FindPlayerAnimLib(bc.aniLibrary) : null;
                        var fcl = libObj != null ? libObj.GetClipByName("Fire1") : null;
                        if (fcl != null && fcl.fps > 0.1f) _nativeShotFrameDur = 1f / fcl.fps;
} catch { }
                }
} catch { ok = false; }
            return ok;
        }
        public bool ShootFirearmAt(string query, out string usedType, bool aimReady = false) {
            usedType = "";
            LastItemFail = "";
            var c = Companion;
            if (c == null || !c.alive || IsDowned) { LastItemFail = "downed"; return false; }
            if (c.inBearTrap || c.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) { LastItemFail = "beartrap"; return false; }
            if (Time.time < _nextFirearmAt) { LastItemFail = "busy"; return false; }
            if (!aimReady && _activeWeaponIsFirearm && _pendingShotAt <= 0f && !_aimingActive) {
                if (BeginAimThenShoot(query)) { LastItemFail = "aiming"; return false; }
            }
            var inv = c.inventory;
            if (inv == null || inv.slots == null) { LastItemFail = "no_gun"; return false; }
            InvItemClass gun = null;
            InvItemClass reloadableGun = null;
            InvItemClass firstMatch = null;
            string q = !string.IsNullOrEmpty(query) ? CompanionInventory.ResolveQuery(query).ToLowerInvariant() : "";
            for (int i = 0; i < inv.slots.Count; i++) {
                var sl = inv.slots[i];
                var it = sl != null ? sl.invItem : null;
                if (it == null || InvItemClass.isNull(it) || it.baseClass == null || !it.baseClass.isFirearm) continue;
                if (!string.IsNullOrEmpty(q)) {
                    string t = (it.type ?? "").ToLowerInvariant();
                    string dn = CompanionInventory.DisplayName(it.type ?? "").ToLowerInvariant();
                    if (!t.Contains(q) && !dn.Contains(q)) continue;
                }
                if (firstMatch == null) firstMatch = it;
                var ibc = it.baseClass;
                if (!ibc.hasAmmo || it.ammo > 0) { gun = it; break; }
                if (reloadableGun == null && !string.IsNullOrEmpty(ibc.ammoType) && CompanionItemUse.HasItem(inv, ibc.ammoType)) reloadableGun = it;
            }
            if (gun == null) gun = reloadableGun ?? firstMatch;
            if (gun == null) { LastItemFail = "no_gun"; return false; }
            var bc = gun.baseClass;
            usedType = gun.type ?? "";
            if (IsReloading) { LastItemFail = "reloading"; return false; }
            bool usedLoaded = false;
            if (bc.hasAmmo) {
                if (gun.ammo > 0) { gun.ammo--; usedLoaded = true; }
                else if (!string.IsNullOrEmpty(bc.ammoType) && CompanionItemUse.HasItem(inv, bc.ammoType)) {
                    if (StartReloadGun(gun)) { LastItemFail = "reloading"; return false; }
                    LastItemFail = "no_ammo";
                    return false;
} else {
                    if (!string.IsNullOrEmpty(bc.emptyClipSound)) try { AudioController.Play(bc.emptyClipSound, c.transform, 0.85f, 0f, 0f); } catch { }
                    LastItemFail = "no_ammo";
                    return false;
                }
            }
            Character target = NearestVisibleHostile(c.transform.position, 900f);
            if (target == null) {
                if (usedLoaded) gun.ammo++;
                _aimingActive = false;
                var blocked = NearestHostile(c.transform.position, 900f);
                if (blocked != null) {
                    LastItemFail = "no_los";
} else LastItemFail = "no_target";
                return false;
            }
            try {
                Vector3 dir = target.transform.position - c.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.01f) {
                    float ang = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    float cur = c.transform.eulerAngles.y;
                    float off = Mathf.Abs(Mathf.DeltaAngle(cur, ang));
                    if (off > 12f) {
                        if (usedLoaded) gun.ammo++;
                        _aimingActive = true;
                        LastItemFail = "turning";
                        return false;
                    }
                    c.transform.rotation = Quaternion.Euler(90f, ang, 0f);
                }
                float fire1Dur = 0.35f;
                float aimTail = 0.12f;
                try {
                    var libObj = Player.Instance != null && !string.IsNullOrEmpty(bc.aniLibrary) ? FindPlayerAnimLib(bc.aniLibrary) : null;
                    if (libObj != null) {
                        var fcl = libObj.GetClipByName("Fire1") ?? libObj.GetClipByName("Fire");
                        if (fcl != null && fcl.frames != null && fcl.frames.Length > 0 && fcl.fps > 0.1f) fire1Dur = Mathf.Clamp(fcl.frames.Length / fcl.fps, 0.15f, 2.0f);
                        var aimCl = libObj.GetClipByName("Aim");
                        if (aimCl != null && aimCl.frames != null && aimCl.frames.Length > 0 && aimCl.fps > 0.1f) {
                            int fin = Mathf.Clamp(bc.aimFinishedFrame, 0, aimCl.frames.Length);
                            aimTail = Mathf.Clamp((aimCl.frames.Length - fin) / aimCl.fps, 0.0f, 0.6f);
                        }
                    }
} catch { }
                float rate = Mathf.Max(0f, bc.fireRate);
                float shotCd;
                if (bc.fireMode == InvItem.FireMode.fullAuto) {
                    shotCd = Mathf.Clamp(Mathf.Max(0.02f, rate), 0.02f, 3.0f);
} else if (bc.fireMode == InvItem.FireMode.burst) {
                    int burstN = Mathf.Max(1, bc.burstAmount);
                    shotCd = Mathf.Clamp(fire1Dur + Mathf.Max(0, burstN - 1) * Mathf.Max(0.02f, rate) + 0.12f, 0.15f, 3.0f);
} else { shotCd = Mathf.Clamp(Mathf.Max(fire1Dur, rate) + aimTail + 0.08f, 0.15f, 3.0f); }
                bool keepAiming = _activeWeaponIsFirearm && _hostiles.Count > 0 && !IsDowned && !IsReloading;
                _aimingActive = keepAiming;
                if (usedLoaded) gun.ammo++;
                int ammoBefore = gun.ammo;
                bool fired = false;
                try { fired = NativeFireOnce(gun, target); } catch (System.Exception ne) { Plugin.Log.LogWarning("[NativeFire2] exception: " + ne.Message); }
                if (_rig != null) _rig.TriggerShot(fire1Dur);
                _nextFirearmAt = Time.time + shotCd;
                if (!fired) {
                    LastItemFail = "native_fire_failed";
                    Plugin.Log.LogWarning("[NativeFire2] fire failed, restoring ammo gun=" + usedType);
                    gun.ammo = ammoBefore;
                    return false;
                }
                if (bc.fireMode == InvItem.FireMode.burst) {
                    _nativeBurstLeft = Mathf.Max(0, bc.burstAmount - 1);
                    _nativeTarget = target;
                    _nativeBurstGun = gun;
                    _nextNativeBurstStepAt = Time.time + Mathf.Max(0.02f, rate);
                }
                if (keepAiming) {
                    _pendingShotQuery = query ?? "";
                    _pendingShotAt = Time.time + shotCd;
                }
                if (Time.time >= _nextInvSaveAt) { _nextInvSaveAt = Time.time + 0.5f; try { CompanionInventory.Save(c); } catch { } }
                return true;
} catch (System.Exception e) {
                LastItemFail = "error";
                Plugin.Log.LogWarning("[Firearm] shot failed (" + usedType + "): " + e.Message);
                return false;
            }
        }
        public bool UseAnyItem(string query, out string usedType) {
            usedType = "";
            LastItemFail = "";
            var c = Companion;
            if (c == null || !c.alive || IsDowned) { LastItemFail = "downed"; return false; }
            if (c.inBearTrap || c.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) { LastItemFail = "beartrap"; return false; }
            string fail;
            bool ok = CompanionItemUse.UseItem(c, query, out fail, out usedType);
            if (!ok && fail == "using") return true;
            if (!ok) { LastItemFail = fail; return false; }
            try {
                var db = Singleton<ItemsDatabase>.Instance;
                var bc = db != null ? db.getItem(usedType, false) : null;
                bool isNonConsumable = bc != null && (bc.isThrowable || bc.isFirearm || bc.isMelee || bc.isFlashlight || bc.lightEmitter != null || bc.lightRadius > 0f);
                if (_rig != null && !isNonConsumable) { _rig.TriggerHeal(1.2f, bc != null ? (bc.aniLibrary ?? "") : "", ""); }
} catch { }
            try { CompanionInventory.Save(c); } catch { }
            return true;
        }
        public int CountHostilesNear(Vector3 pos, float range) {
            int n = 0;
            for (int i = 0; i < _hostiles.Count; i++) {
                var h = _hostiles[i];
                if (h == null || !h.alive || h.dying) continue;
                try { if (Core.trueDistance(h.transform.position, pos) <= range) n++; } catch { }
            }
            return n;
        }
        public void OnCompanionMeleeHitLanded(Character target, float damage) {
            var item = _activeWeaponItem;
            var bc = _activeWeaponBaseClass;
            if (item == null || bc == null || !bc.isMelee) return;
            if (InvItemClass.isNull(item)) return;
            if (!bc.hasDurability) return;
            int drain = _activeWeaponDurabilityDrain;
            if (drain <= 0) return;
            float str = 1f;
            try { if (Companion != null) str = Mathf.Max(0.1f, Companion.strengthModifier); } catch { }
            float before = item.durability;
            try { item.drainDurability(drain * str); } catch { }
            float after = before;
            bool broken = false;
            try { after = item.durability; broken = after <= 0f; } catch { broken = true; }
            _meleeHitLogCount++;
            if (_meleeHitLogCount <= 12 || broken || _meleeHitLogCount % 10 == 0) if (broken) {
                string ds = bc.destroySound ?? "";
                if (!string.IsNullOrEmpty(ds) && Companion != null) CompanionRig.PlaySfx(ds, Companion.transform, 0.9f);
                if (!string.IsNullOrEmpty(_equippedWeaponType) && _equippedWeaponType == (bc.type ?? "")) _equippedWeaponType = "";
                try { ApplyCompanionDamage(); } catch { }
            }
        }
        private Character NearestHostile(Vector3 from, float maxDist, bool nearPoint = false, Vector3 point = default(Vector3), float pointRadius = 0f) {
            Character best = null;
            float bestD = 99999f;
            for (int i = 0; i < _hostiles.Count; i++) {
                var h = _hostiles[i];
                if (h == null || !h.alive || h.dying) continue;
                float d = nearPoint ? Core.trueDistance(h.transform.position, point) : Core.trueDistance(h.transform.position, from);
                if (nearPoint && d > pointRadius) continue;
                if (!nearPoint && d > maxDist) continue;
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }
        public Vector3 ResolveThrowTarget(bool preferEnemy, string arg, out bool atEnemy) {
            atEnemy = false;
            var c = Companion;
            if (c == null) return Vector3.zero;
            Vector3 cpos = c.transform.position;
            bool hasCursor = _hasLastCursorWorld;
            Vector3 cursor = _lastCursorWorld;
            bool wantEnemy = preferEnemy || arg == "enemy";
            if (wantEnemy) {
                Character best = hasCursor ? NearestHostile(cpos, 0f, true, cursor, 320f) : null;
                if (best == null) best = NearestHostile(cpos, 650f);
                if (best != null) {
                    atEnemy = true;
                    return best.transform.position;
                }
            }
            if (arg == "cursor" && hasCursor) return cursor;
            if (hasCursor && Core.trueDistance(cursor, cpos) >= 20f) return cursor;
            Character near = NearestHostile(cpos, 650f);
            if (near != null) { atEnemy = true; return near.transform.position; }
            return cpos + c.transform.forward * 150f;
        }
        public bool ThrowItemAt(string type, bool preferEnemy, out bool atEnemy, string arg = "", bool hasPoint = false, Vector3 point = default(Vector3)) {
            atEnemy = false;
            LastItemFail = "";
            var c = Companion;
            if (c == null || !c.alive || IsDowned) { LastItemFail = "none"; return false; }
            if (c.inBearTrap || c.startingInBearTrap || (_rig != null && _rig.IsInBearTrap)) { LastItemFail = "beartrap"; return false; }
            float now = Time.time;
            if (now < _throwCooldownUntil) { LastItemFail = "busy"; return false; }
            var item = CompanionItemUse.FindMatchingItem(c.inventory, type);
            if (item == null) { LastItemFail = "none"; return false; }
            if (!hasPoint && arg == "enemy") {
                Character targetEnemy = _hasLastCursorWorld ? NearestHostile(c.transform.position, 0f, true, _lastCursorWorld, 260f) : null;
                if (targetEnemy == null) targetEnemy = NearestHostile(c.transform.position, 450f);
                if (targetEnemy == null) { LastItemFail = "no_target"; return false; }
            }
            Vector3 target = hasPoint ? point : ResolveThrowTarget(preferEnemy, arg, out atEnemy);
            float dist = Core.trueDistance(target, c.transform.position);
            if (dist > 380f) {
                if (atEnemy && dist <= 650f) {
                    Vector3 dirTo = target - c.transform.position;
                    dirTo.y = 0f;
                    if (dirTo.sqrMagnitude > 0.01f) target = c.transform.position + dirTo.normalized * 360f;
                    dist = 360f;
} else {
                    LastItemFail = "too_far";
                    return false;
                }
            }
            if (type == CompanionItemUse.MolotovType) {
                var p = Player.Instance;
                if (p != null && Core.trueDistance(target, p.transform.position) < 130f) { LastItemFail = "too_close"; return false; }
                if (dist < 120f) { LastItemFail = "too_close"; return false; }
            }
            if (Mode == CompanionMode.Drag) { StopDrag(true); SetMode(CompanionMode.Follow); }
            string fail;
            if (!CompanionItemUse.Throw(c, item, target, out fail)) {
                LastItemFail = fail;
                return false;
            }
            string throwSnd = "";
            try {
                if (item.baseClass != null) {
                    throwSnd = !string.IsNullOrEmpty(item.baseClass.attackSound)
                        ? item.baseClass.attackSound
                        : (item.baseClass.activateSound ?? "");
                }
} catch { }
            _rig.TriggerThrow(0.45f, throwSnd);
            _throwCooldownUntil = now + 0.9f;
            try { CompanionInventory.Save(c); } catch { }
            return true;
        }
        private void UpdateAutoThrow(float now) {
            var c = Companion;
            var p = Player.Instance;
            if (c == null || p == null || !c.alive || IsDowned) return;
            if (now < _autoThrowUntil) return;
            if (c.attacking || c.recoveringFromAttack) return;
            bool dark = IsDarkNow();
            bool playerTorch = PlayerHoldsTorch();
            Vector3 cpos = c.transform.position;
            Vector3 ppos = p.transform.position;
            if (dark && !_torchOn && !playerTorch && now >= _nextAutoFlareAt && (ModConfig.AutoFlare == null || ModConfig.AutoFlare.Value)
                && CompanionItemUse.FindItem(c.inventory, CompanionItemUse.FlareType) != null) {
                float dp = Core.trueDistance(cpos, ppos);
                if (dp <= 520f) {
                    bool atEnemy;
                    Vector3 target = ppos + new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
                    if (ThrowItemAt(CompanionItemUse.FlareType, false, out atEnemy, "", true, target)) {
                        _nextAutoFlareAt = now + 75f;
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnAutoFlare();
} else _nextAutoFlareAt = now + 5f;
                }
            }
            if (now >= _nextAutoMolotovAt && (ModConfig.AutoMolotov == null || ModConfig.AutoMolotov.Value) && Mode != CompanionMode.Retreat && c.maxHealth > 0f && c.health / c.maxHealth > 0.3f
                && CompanionItemUse.FindItem(c.inventory, CompanionItemUse.MolotovType) != null) {
                Character best = null;
                float bestD = 99999f;
                for (int i = 0; i < _hostiles.Count; i++) {
                    var h = _hostiles[i];
                    if (h == null || !h.alive || h.dying) continue;
                    float dc = Core.trueDistance(h.transform.position, cpos);
                    float dp = Core.trueDistance(h.transform.position, ppos);
                    if (dc < 140f || dc > 340f || dp < 170f) continue;
                    bool tough = h.health >= 60f;
                    bool cluster = false;
                    if (!tough) {
                        for (int j = 0; j < _hostiles.Count; j++) {
                            var o = _hostiles[j];
                            if (o == null || o == h || !o.alive || o.dying) continue;
                            if (Core.trueDistance(o.transform.position, h.transform.position) <= 220f) { cluster = true; break; }
                        }
                    }
                    if (!tough && !cluster) continue;
                    if (dc < bestD) { bestD = dc; best = h; }
                }
                if (best != null) {
                    bool atEnemy;
                    if (ThrowItemAt(CompanionItemUse.MolotovType, true, out atEnemy)) {
                        _nextAutoMolotovAt = now + 50f;
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnAutoMolotov();
} else _nextAutoMolotovAt = now + 5f;
                }
            }
        }
        public bool GoOpenDoor(bool close) {
            LastDoorFail = "";
            var c = Companion;
            var p = Player.Instance;
            if (c == null || !c.alive || IsDowned || p == null) return false;
            if (IsInBearTrap) { LastDoorFail = "beartrap"; return false; }
            Door door = PickDoor(close);
            if (door == null) {
                LastDoorFail = "none";
                return false;
            }
            if (!close) {
                if (door.destroyed) { LastDoorFail = "broken"; return false; }
                if (door.opened) { LastDoorFail = "already"; return false; }
                if (door.barricaded || door.blocked) { LastDoorFail = "blocked"; return false; }
                if (DoorLocked(door)) { LastDoorFail = "locked"; return false; }
} else if (!door.opened) {
                LastDoorFail = "already";
                return false;
            }
            if (Mode == CompanionMode.SicEm) CancelSicEm("door");
            StopDrag(true);
            _doorTarget = door;
            _doorClose = close;
            _doorUntil = Time.time + DoorTimeout;
            SetMode(CompanionMode.Door);
            State = "door";
            return true;
        }
        private void StopDoor() { _doorTarget = null; }
        public bool CallCompanion() {
            var c = Companion;
            var p = Player.Instance;
            if (c == null || !c.alive || IsDowned || p == null) return false;
            CurrentEnemy = null;
            _committedTarget = null;
            _blacklistedEnemy = null;
            _enemyLostSince = 0f;
            _pathFailures = 0;
            _hasLastFailedTarget = false;
            ResetCharacterState(c);
            Vector2 dir = Random.insideUnitCircle;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            dir.Normalize();
            Vector3 dest = SnapWalkable(p.transform.position + new Vector3(dir.x, 0f, dir.y) * 60f);
            c.teleport(dest);
            PlaceCompanionAt(c, dest);
            _lootTarget = null;
            if (Mode == CompanionMode.SicEm) { EndSicEm("called"); }
            if (Mode == CompanionMode.Attack || Mode == CompanionMode.Retreat || Mode == CompanionMode.Scavenge) { Mode = CompanionMode.Follow; ResetScavengeState(); }
            else if (Mode == CompanionMode.Stay || Mode == CompanionMode.Guard) GuardPosition = dest;
            _giveWaySince = 0f;
            _stuckRetryAt = 0f;
            _stuckCount = 0;
            _highlightUntil = 0f;
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.SuppressAutoRetreat();
            State = "called";
            NoteEvent("companion_called");
            return true;
        }
        public Inventory CompanionBag => Companion != null ? Companion.inventory : null;
        public bool OpenCompanionInventory() {
            if (Companion == null || !Companion.alive || IsDowned) return false;
            return CompanionInventory.Open(Companion);
        }
        public void GiveAllToPlayer(out int moved, out int left) {
            CompanionInventory.GiveAllToPlayer(Companion, out moved, out left);
            if (moved > 0) CompanionInventory.Save(Companion);
        }
        public bool GiveSlotToPlayer(int index) {
            bool ok = CompanionInventory.GiveSlotToPlayer(Companion, index);
            if (ok) CompanionInventory.Save(Companion);
            return ok;
        }
        public int GiveTypeToPlayer(string query, out int moved) {
            int n = CompanionInventory.GiveTypeToPlayer(Companion, query, out moved);
            if (moved > 0) CompanionInventory.Save(Companion);
            return n;
        }
        public void CancelLoot() {
            _lootTarget = null;
            _lootCooldownUntil = Time.time + 0.5f;
        }
        private void ScavengeLootDone(Character c, float now) {
            _scavengeTarget = null;
            _scavengeStuckCount = 0;
            _scavengeCooldownUntil = now + 0.2f;
            CompanionInventory.Save(c);
            State = "scavenge-loot";
        }
        private void SkipScavengeTarget(Item item, float now) {
            if (item == null) return;
            _scavengeSkippedItem = item;
            _scavengeSkipUntil = now + ScavengeSkipSeconds;
        }
        private void BeginScavengeReturn(float now) {
            _scavengePhase = "return";
            _scavengeTarget = null;
            _scavengeSearchSince = 0f;
            _scavengeArriveSince = 0f;
            _scavengeCooldownUntil = now + 0.3f;
            State = "scavenge-return";
        }
        private void SayScavengeSummary() {
            if (_scavengeSummarySaid) return;
            _scavengeSummarySaid = true;
            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnScavengeDone(_scavengeFound, _scavengeBagFull, _scavengeUnreachable);
        }
        private void TryUpdateScavenge(float now, Vector3 ppos, float distToPlayer) {
            var c = Companion;
            if (c == null || c.inventory == null) { SetMode(CompanionMode.Follow); return; }
            if (c.attacking || c.gettingHit || c.recoveringFromHit || c.eating || c.playingCustomAni || c.dodging || c.recoveringFromAttack) return;
            if (_scavengePhase == "return") {
                float stop = StopDistance + 6f;
                if (distToPlayer <= stop + ScavengeReturnDistance || distToPlayer <= ModConfig.FollowDistance.Value) {
                    SayScavengeSummary();
                    SetMode(CompanionMode.Follow);
                    return;
                }
                if (now >= _nextRepath) MoveTo(FollowPoint(ppos, stop), distToPlayer > stop + 60f ? Character.Behaviour.running : Character.Behaviour.walking);
                State = "scavenge-return";
                return;
            }
            float leashDist = _scavengeUseAnchor ? Core.trueDistance(c.transform.position, _scavengeAnchor) : distToPlayer;
            float leashLimit = _scavengeUseAnchor ? 700f : ScavengeLeash;
            if (now - _scavengeStartedAt > ScavengeMaxSeconds || leashDist > leashLimit) {
                BeginScavengeReturn(now);
                return;
            }
            if (now < _scavengeCooldownUntil) return;
            if (_scavengeTarget != null) {
                var t = _scavengeTarget;
                bool isContainer = _scavengeTargetIsContainer;
                bool valid = t != null && t.gameObject != null && t.gameObject.activeInHierarchy && !(t == _scavengeSkippedItem && now < _scavengeSkipUntil)
                    && (isContainer ? CompanionInventory.IsSearchableContainer(t, ppos, 0f, true) : CompanionInventory.IsLootable(t, ppos, 0f, true));
                if (valid) {
                    var src = t.GetComponent<Inventory>();
                    if (src == null || src.slots == null || src.slots.Count == 0) valid = false;
                    else {
                        bool anyLootable = false;
                        bool any = false;
                        for (int i = 0; i < src.slots.Count; i++) {
                            var s = src.slots[i];
                            if (s != null && CompanionInventory.IsLootableInvItem(s.invItem)) {
                                anyLootable = true;
                                if (CompanionInventory.CanAccept(c.inventory, s.invItem)) { any = true; break; }
                            }
                        }
                        if (!any) {
                            if (anyLootable) {
                                _scavengeBagFull = true;
                                if (!_scavengeBagFullSaid) {
                                    _scavengeBagFullSaid = true;
                                    if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnBagFull();
                                }
                            }
                            valid = false;
                        }
                    }
                }
                if (valid && now - _scavengeTargetSince > ScavengeTargetTimeout) {
                    SkipScavengeTarget(t, now);
                    _scavengeUnreachable = true;
                    valid = false;
                }
                if (!valid) { _scavengeTarget = null; _scavengeSearchSince = 0f; _scavengeArriveSince = 0f; }
            }
            if (_scavengeTarget == null) {
                if (_scavengeUseAnchor) {
                    BeginScavengeReturn(now);
                    return;
                }
                if (now < _scavengeScanAt) return;
                _scavengeScanAt = now + 0.5f;
                bool sawLootable;
                bool sawAcceptable;
                bool isContainer;
                Vector3 movePos;
                Item found = FindScavengeTarget(ppos, now, out sawLootable, out sawAcceptable, out isContainer, out movePos);
                if (found == null) {
                    if (sawLootable && !sawAcceptable) {
                        _scavengeBagFull = true;
                        if (!_scavengeBagFullSaid) {
                            _scavengeBagFullSaid = true;
                            if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnBagFull();
                        }
                    }
                    BeginScavengeReturn(now);
                    return;
                }
                _scavengeTarget = found;
                _scavengeTargetIsContainer = isContainer;
                _scavengeTargetPos = movePos;
                _scavengeTargetSince = now;
                _scavengeSearchSince = 0f;
                _scavengeArriveSince = 0f;
                State = "scavenge-move";
                return;
            }
            Vector3 ipos = _scavengeTarget.transform.position;
            float d = Core.trueDistance(c.transform.position, ipos);
            float dSnap = Core.trueDistance(c.transform.position, _scavengeTargetPos);
            float reach = ScavengeContainerReach;
            if (_scavengeTargetIsContainer) {
                try {
                    var tcol = _scavengeTarget.GetComponent<Collider>();
                    if (tcol != null) {
                        Vector3 ext = tcol.bounds.extents;
                        reach = Mathf.Max(reach, Mathf.Max(ext.x, ext.z) + 18f);
                    }
} catch { }
                if (_scavengeTarget.GetComponent<Character>() != null) reach = Mathf.Max(reach, ScavengeCorpseReach);
            }
            bool arrived = _scavengeTargetIsContainer
                ? (dSnap <= ScavengeContainerReach || (d <= reach && HasClearPath(c.transform.position, ipos, c, _scavengeTarget)))
                : d <= ScavengePickupDistance;
            if (arrived) {
                _scavengeArriveSince = 0f;
                if (_scavengeTargetIsContainer) {
                    if (_scavengeSearchSince <= 0f) {
                        _scavengeSearchSince = now;
                        Idle();
                        State = "scavenge-search";
                        return;
                    }
                    if (now - _scavengeSearchSince < ScavengeSearchSeconds) {
                        Idle();
                        State = "scavenge-search";
                        return;
                    }
                    var t = _scavengeTarget;
                    bool ok = CompanionInventory.TrySearchContainer(t, c, _scavengeFound);
                    _scavengeSearchSince = 0f;
                    if (ok) {
                        ScavengeLootDone(c, now);
                        return;
                    }
                    SkipScavengeTarget(t, now);
                    _scavengeTarget = null;
                    _scavengeCooldownUntil = now + 0.5f;
                    return;
                }
                string type;
                int amount;
                if (CompanionInventory.TryPickup(_scavengeTarget, c, out type, out amount)) {
                    int cur;
                    _scavengeFound.TryGetValue(type, out cur);
                    _scavengeFound[type] = cur + amount;
                    ScavengeLootDone(c, now);
                    return;
                }
                SkipScavengeTarget(_scavengeTarget, now);
                _scavengeTarget = null;
                _scavengeCooldownUntil = now + 0.5f;
                return;
            }
            if (dSnap <= 14f) {
                if (_scavengeArriveSince <= 0f) _scavengeArriveSince = now;
                else if (now - _scavengeArriveSince > 1.5f) {
                    SkipScavengeTarget(_scavengeTarget, now);
                    _scavengeUnreachable = true;
                    _scavengeTarget = null;
                    _scavengeArriveSince = 0f;
                    _scavengeCooldownUntil = now + 0.5f;
                    return;
                }
} else if (_scavengeArriveSince > 0f) { _scavengeArriveSince = 0f; }
            if (now >= _nextRepath) MoveTo(_scavengeTargetPos, d > 140f ? Character.Behaviour.running : Character.Behaviour.walking);
            State = "scavenge-move";
        }
        private static bool TrySnapWalkableNear(Vector3 pos, float maxDist, out Vector3 result) {
            result = pos;
            try {
                if (AstarPath.active != null) {
                    NNInfo nn = AstarPath.active.GetNearest(pos, NNConstraint.Default);
                    if (nn.node != null) {
                        result = nn.clampedPosition;
                        return (result - pos).sqrMagnitude < maxDist * maxDist;
                    }
                }
} catch { }
            return false;
        }
        private bool HasDirectLOS(Character target) {
            try {
                var c = Companion;
                if (c == null || target == null) return false;
                Vector3 a = c.transform.position + Vector3.up * 8f;
                Vector3 b = target.transform.position + Vector3.up * 8f;
                Vector3 dir = b - a;
                float dist = dir.magnitude;
                if (dist < 0.01f) return true;
                RaycastHit[] hits = Physics.RaycastAll(a, dir / dist, dist, 18909185, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++) {
                    var col = hits[i].collider;
                    if (col == null) continue;
                    if (col.gameObject == c.gameObject || col.transform.IsChildOf(c.transform)) continue;
                    if (col.gameObject == target.gameObject || col.transform.IsChildOf(target.transform)) continue;
                    float hd = hits[i].distance;
                    if (hd < 12f || hd > dist - 12f) continue;
                    return false;
                }
                return true;
} catch { return true; }
        }
        private Character NearestVisibleHostile(Vector3 from, float maxDist) {
            Character best = null;
            float bestD = 99999f;
            for (int i = 0; i < _hostiles.Count; i++) {
                var h = _hostiles[i];
                if (h == null || !h.alive || h.dying) continue;
                float d = Core.trueDistance(h.transform.position, from);
                if (d > maxDist || d >= bestD) continue;
                if (!HasDirectLOS(h)) continue;
                bestD = d;
                best = h;
            }
            return best;
        }
        private static bool HasClearPath(Vector3 from, Vector3 to, Character self, Item target) {
            try {
                Vector3 a = from + Vector3.up * 8f;
                Vector3 b = to + Vector3.up * 8f;
                Vector3 dir = b - a;
                float dist = dir.magnitude;
                if (dist < 0.01f) return true;
                RaycastHit[] hits = Physics.RaycastAll(a, dir / dist, dist, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits.Length; i++) {
                    var col = hits[i].collider;
                    if (col == null) continue;
                    if (self != null && (col.gameObject == self.gameObject || col.transform.IsChildOf(self.transform))) continue;
                    if (target != null && (col.gameObject == target.gameObject || col.transform.IsChildOf(target.transform))) continue;
                    return false;
                }
                return true;
} catch { return true; }
        }
        private static bool FindReachablePoint(Vector3 itemPos, Vector3 fromPos, out Vector3 result) {
            result = itemPos;
            Vector3 snapped;
            bool haveSnap = TrySnapWalkableNear(itemPos, 120f, out snapped);
            if (haveSnap) {
                bool ok = true;
                try { ok = Core.canWalkFromTo(fromPos, snapped); } catch { }
                if (ok) { result = snapped; return true; }
            }
            for (int ring = 0; ring < 3; ring++) {
                float r = 30f + ring * 35f;
                for (int i = 0; i < 8; i++) {
                    float ang = i * 45f * Mathf.Deg2Rad;
                    Vector3 cand = itemPos + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    Vector3 cs;
                    if (!TrySnapWalkableNear(cand, 60f, out cs)) continue;
                    bool ok = true;
                    try { ok = Core.canWalkFromTo(fromPos, cs); } catch { }
                    if (ok) { result = cs; return true; }
                }
            }
            if (haveSnap) { result = snapped; return true; }
            return false;
        }
        private Item FindScavengeTarget(Vector3 ppos, float now, out bool sawLootable, out bool sawAcceptable, out bool isContainer, out Vector3 movePos) {
            sawLootable = false;
            sawAcceptable = false;
            isContainer = false;
            movePos = Vector3.zero;
            var c = Companion;
            if (c == null) return null;
            var inv = c.inventory;
            if (inv == null) return null;
            Vector3 cpos = c.transform.position;
            int n;
            try { n = Physics.OverlapSphereNonAlloc(cpos, ScavengeRadius, ScavengeBuffer, LootLayerMask, QueryTriggerInteraction.Collide); }
            catch { return null; }
            Item best = null;
            bool bestIsContainer = false;
            Vector3 bestPos = Vector3.zero;
            float bestDist = float.MaxValue;
            string diag = "";
            int diagCount = 0;
            for (int i = 0; i < n; i++) {
                var col = ScavengeBuffer[i];
                if (col == null) continue;
                var item = col.GetComponent<Item>();
                if (item == null) item = col.GetComponentInParent<Item>();
                if (item == null) continue;
                if (item.gameObject == c.gameObject || item.transform.IsChildOf(c.transform)) continue;
                var p = Player.Instance;
                if (p != null && (item.gameObject == p.gameObject || item.transform.IsChildOf(p.transform))) continue;
                if (item == _scavengeSkippedItem && now < _scavengeSkipUntil) continue;
                bool container = !item.isDroppedItem;
                if (container) {
                    if (!CompanionInventory.IsSearchableContainer(item, ppos, 0f, true)) continue;
} else { if (!CompanionInventory.IsLootable(item, ppos, 0f, true)) continue; }
                Vector3 ipos = item.transform.position;
                if (_scavengeUseAnchor) {
                    if (Core.trueDistance(ipos, _scavengeAnchor) > 800f) continue;
} else if (Core.trueDistance(ipos, ppos) > ScavengeLeash) continue;
                var src = item.GetComponent<Inventory>();
                if (src == null || src.slots == null || src.slots.Count == 0) continue;
                bool anyAccept = false;
                bool anyLootable = false;
                for (int s = 0; s < src.slots.Count; s++) {
                    var slot = src.slots[s];
                    if (slot == null || !CompanionInventory.IsLootableInvItem(slot.invItem)) continue;
                    anyLootable = true;
                    if (CompanionInventory.CanAccept(inv, slot.invItem)) { anyAccept = true; break; }
                }
                if (!anyLootable) continue;
                sawLootable = true;
                if (!anyAccept) { if (diagCount++ < 6) diag += " [" + item.gameObject.name + " full]"; continue; }
                sawAcceptable = true;
                Vector3 snapped;
                bool snappedOk = FindReachablePoint(ipos, cpos, out snapped);
                if (!snappedOk) { if (diagCount++ < 6) diag += " [" + item.gameObject.name + " nosnap]"; continue; }
                float dist = Core.trueDistance(cpos, ipos);
                if (dist > ScavengeRadius) continue;
                if (diagCount++ < 6) diag += " [" + item.gameObject.name + " ok d=" + dist.ToString("0") + "]";
                if (dist < bestDist) {
                    bestDist = dist;
                    best = item;
                    bestIsContainer = container;
                    bestPos = snapped;
                }
            }
            if (best != null) {
                isContainer = bestIsContainer;
                movePos = bestPos;
            }
            return best;
        }
        private bool TryUpdateLoot(float now, Vector3 ppos, float distToPlayer, Character enemy) {
            if (ModConfig.AutoLoot == null || !ModConfig.AutoLoot.Value) { _lootTarget = null; return false; }
            if (Companion == null || Companion.inventory == null) { _lootTarget = null; return false; }
            if (Mode != CompanionMode.Follow && Mode != CompanionMode.Stay && Mode != CompanionMode.Guard) { _lootTarget = null; return false; }
            if (enemy != null || CurrentEnemy != null || _hostiles.Count > 0) { _lootTarget = null; return false; }
            if (Companion.attacking || Companion.gettingHit || Companion.recoveringFromHit || Companion.eating || Companion.playingCustomAni || Companion.dodging || Companion.recoveringFromAttack) return false;
            if (distToPlayer > 260f) { _lootTarget = null; return false; }
            if (now < _lootCooldownUntil) return false;
            if (_lootTarget != null) {
                var t = _lootTarget;
                bool valid = t != null && t.gameObject != null && t.gameObject.activeInHierarchy && !(t == _lootSkippedItem && now < _lootSkipUntil)
                    && CompanionInventory.IsLootable(t, ppos, ModConfig.LootMinPlayerDistance.Value);
                if (valid) {
                    var src = t.GetComponent<Inventory>();
                    if (src == null || src.slots == null || src.slots.Count == 0 || InvItemClass.isNull(src.slots[0].invItem)
                        || !CompanionInventory.CanAccept(Companion.inventory, src.slots[0].invItem)) valid = false;
                }
                if (valid && now - _lootTargetSince > LootTargetTimeout) {
                    SkipLootTarget(t, now);
                    valid = false;
                }
                if (!valid) _lootTarget = null;
            }
            if (_lootTarget == null) {
                if (now < _lootScanAt) return false;
                _lootScanAt = now + 0.4f;
                bool sawLootable;
                _lootTarget = FindLootTarget(ppos, now, out sawLootable);
                if (_lootTarget == null) {
                    if (sawLootable && !_lootFullNotified) {
                        _lootFullNotified = true;
                        if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnBagFull();
                    }
                    return false;
                }
                _lootTargetSince = now;
                _lootFullNotified = false;
                return false;
            }
            if (now - _lootTargetSince < LootCandidateDelay) return false;
            Vector3 ipos = _lootTarget.transform.position;
            float d = Core.trueDistance(Companion.transform.position, ipos);
            if (d <= LootPickupDistance) {
                string type;
                int amount;
                if (CompanionInventory.TryPickup(_lootTarget, Companion, out type, out amount)) {
                    _lootTarget = null;
                    _lootCooldownUntil = now + 0.25f;
                    _lootFullNotified = false;
                    CompanionInventory.Save(Companion);
                    if (CompanionBrain.Instance != null) CompanionBrain.Instance.OnCompanionLooted(type, amount);
                    State = "loot";
                    return true;
                }
                SkipLootTarget(_lootTarget, now);
                _lootTarget = null;
                _lootCooldownUntil = now + 1f;
                return false;
            }
            if (now >= _nextRepath) MoveTo(ipos, d > 90f ? Character.Behaviour.running : Character.Behaviour.walking);
            State = "loot";
            return true;
        }
        private void SkipLootTarget(Item item, float now) {
            if (item == null) return;
            _lootSkippedItem = item;
            _lootSkipUntil = now + LootSkipSeconds;
        }
        private Item FindLootTarget(Vector3 ppos, float now, out bool sawLootable) {
            sawLootable = false;
            var c = Companion;
            if (c == null) return null;
            var inv = c.inventory;
            if (inv == null) return null;
            float radius = ModConfig.LootRadius.Value;
            if (radius <= 0f) return null;
            Vector3 cpos = c.transform.position;
            int n;
            try { n = Physics.OverlapSphereNonAlloc(cpos, radius, LootBuffer, LootLayerMask, QueryTriggerInteraction.Collide); }
            catch { return null; }
            Item best = null;
            float bestD = float.MaxValue;
            float minPlayerDist = ModConfig.LootMinPlayerDistance.Value;
            for (int i = 0; i < n; i++) {
                var col = LootBuffer[i];
                if (col == null) continue;
                var item = col.GetComponent<Item>();
                if (item == null) item = col.GetComponentInParent<Item>();
                if (item == null) continue;
                if (item == _lootSkippedItem && now < _lootSkipUntil) continue;
                if (!CompanionInventory.IsLootable(item, ppos, minPlayerDist)) continue;
                var src = item.GetComponent<Inventory>();
                if (src == null || src.slots == null || src.slots.Count == 0) continue;
                var slot = src.slots[0];
                if (slot == null || InvItemClass.isNull(slot.invItem)) continue;
                if ((Mode == CompanionMode.Guard || Mode == CompanionMode.Stay) && Core.trueDistance(item.transform.position, GuardPosition) > 160f) continue;
                sawLootable = true;
                if (!CompanionInventory.CanAccept(inv, slot.invItem)) continue;
                Vector3 d = item.transform.position - cpos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > radius) continue;
                if (dist < bestD) {
                    Vector3 snapped;
                    if (!TrySnapWalkable(item.transform.position, out snapped)) continue;
                    bool reachable = true;
                    try { reachable = Core.canWalkFromTo(cpos, item.transform.position); } catch { }
                    if (!reachable) continue;
                    bestD = dist;
                    best = item;
                }
            }
            return best;
        }
        public void NoteEvent(string evt) {
            LastEvent = evt;
            LastEventTime = Time.time;
        }
    }
}