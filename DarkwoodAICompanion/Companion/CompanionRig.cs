using System;
using System.Collections.Generic;
using UnityEngine;
namespace DarkwoodAICompanion.Companion {
    internal sealed class CompanionRig {
        private static readonly Color Tint = new Color(0.84f, 0.90f, 0.95f, 1f);
        private static readonly Dictionary<string, tk2dSpriteAnimation> LibCache = new Dictionary<string, tk2dSpriteAnimation>();
        private Character _owner;
        private GameObject _torsoGo;
        private GameObject _legsGo;
        private GameObject _shadowGo;
        private tk2dSpriteAnimator _torsoAnim;
        private tk2dSpriteAnimator _legsAnim;
        private tk2dBaseSprite _torsoSprite;
        private tk2dBaseSprite _legsSprite;
        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private float _attackUntil;
        private float _reloadUntil;
        private float _throwUntil;
        private float _hitUntil;
        private string _hitClipName = "";
        private bool _meleeImpactDone;
        private bool _queuedAttack;
        private float _vaultUntil;
        private float _vaultDuration = 0.55f;
        private float _healUntil;
        private float _healDuration = 1.5f;
        private string _healAniLib = "";
        private bool _healClipLogged;
        private string _healSfxId = "";
        private float _healSfxAt;
        public bool IsHealing => Time.time < _healUntil;
        public bool IsMeleeImpactPending => Time.time < _attackUntil && !_attackSfxPlayedForSwing;
        public bool IsInBearTrap => _owner != null && (_owner.inBearTrap || _owner.startingInBearTrap || Time.time < _trapStartUntil || Time.time < _trapStopUntil);
        public float HealProgress => _healDuration > 0.01f ? Mathf.Clamp01(1f - (_healUntil - Time.time) / _healDuration) : 1f;
        private float _dragStopUntil;
        private float _dragStartUntil;
        private float _trapStartUntil;
        private float _trapStopUntil;
        private float _trapReleaseAt;
        private bool _wasInBearTrap;
        private bool _reviveAnimStarted;
        private tk2dSpriteAnimationClip _getUpClip;
        private bool _wasGettingHit;
        private float _gettingHitSince;
        private bool _wasBurning;
        private bool _wasPoisoned;
        private bool _wasGassed;
        private float _lastHitSoundAt = -999f;
        private float _attackDuration = 0.45f;
        private float _attackAimUntil;
        private float _aimHoldUntil;
        private string _shotClipName = "";
        private string _shotSoundId = "";
        private bool _animHandlersAttached;
        private float _shotClipStartedAt;
        public bool IsAiming => Time.time < _attackAimUntil || Time.time < _aimHoldUntil;
        public bool IsMeleeAiming => Time.time < _attackAimUntil && Time.time < _attackUntil;
        public bool TimingOverrideActive => Time.time < _timingOverrideUntil;
        private string _attackAimSfxId = "";
        private bool _attackAimSfxPlayed = true;
        private bool _wasAttacking;
        private bool _attackSfxPlayedForSwing = true;
        private bool _attackSoundPlayed;
        private string _attackSfxId = "";
        private int _attackTriggerFrame = -1;
        private string _attackClipName = "";
        private bool _attackSpecial;
        private float _aimReturnUntil;
        private bool _aimReturnStarted;
        private int _meleeSwingCount;
        private float _timingOverrideUntil;
        private tk2dSpriteAnimation _pendingLib;
        private float _hideUntil;
        private float _getUntil;
        private string _hideSfxId = "";
        private string _getSfxId = "";
        private float _lastTrapSoundAt = -999f;
        private float _lastStatusSoundAt = -999f;
        private float _nextStepAt;
        private Vector3 _trapLockPos;
        private bool _stepToggle;
        private AudioObject _burnSfx1;
        private AudioObject _burnSfx2;
        private AudioObject _poisonSfx;
        private bool _wasDragging;
        private string _lastTorsoClip = "";
        private string _lastLegsClip = "";
        private string _lastLibName = "";
        private tk2dSpriteAnimation _defaultLib;
        private Vector3 _lastPos;
        private bool _hasLastPos;
        private float _smoothedSpeed;
        private Vector3 _smoothedVel;
        private bool _isMoving;
        private bool _isRunning;
        private float _nextMoveStateAt;
        private bool _wasDowned;
        private string _downedRigClip = "";
        private bool _downedAnimStarted;
        private float _downedPauseAt;
        private int _standLegsOrder;
        private int _standTorsoOrder;
        private int _downedTorsoOrder;
        private float _stuckAnimSince = -999f;
        private float _stuckLegsSince = -999f;
        public bool IsAttached => _owner != null && _torsoAnim != null && _legsAnim != null;
        public string CurrentTorsoClip => _lastTorsoClip ?? "";
        public int CurrentTorsoFrame => _torsoAnim != null ? _torsoAnim.CurrentFrame : 0;
        private float _reloadStartUntil;
        private float _reloadLoopUntil;
        private bool _reloadUseSequence;
        private bool ReadyForAction() {
            if (_owner != null && (IsInBearTrap || !_owner.alive || _owner.dying)) return false;
            try {
                var mgr0 = CompanionManager.Instance;
                if (mgr0 != null) {
                    var want = ChooseLibrary(mgr0);
                    if (want != null) EnsureLibrary(want);
                }
} catch { }
            return true;
        }
        private bool PrepareReload(out float now) {
            now = Time.time;
            if (!ReadyForAction()) return false;
            _attackUntil = 0f;
            _attackAimUntil = 0f;
            return true;
        }
        public void TriggerReload(float duration = 1.2f) {
            float now;
            if (!PrepareReload(out now)) return;
            _reloadUseSequence = false;
            _reloadUntil = now + Mathf.Max(0.4f, duration);
        }
        public void TriggerReloadSequence(float startDur, float loopDur, int loops, float endDur) {
            float now;
            if (!PrepareReload(out now)) return;
            _reloadUseSequence = true;
            _reloadStartUntil = now + Mathf.Max(0.05f, startDur);
            _reloadLoopUntil = _reloadStartUntil + Mathf.Max(0.05f, loopDur) * Mathf.Max(1, loops);
            _reloadUntil = _reloadLoopUntil + Mathf.Max(0.05f, endDur);
        }
        public bool BeginAim(float aimDur) {
            if (!ReadyForAction()) return false;
            float dur = Mathf.Clamp(aimDur, 0.10f, 1.2f);
            float now = Time.time;
            _attackAimUntil = now + dur;
            _aimHoldUntil = 0f;
            _attackAimSfxPlayed = false;
            _attackAimSfxId = "";
            _attackSfxPlayedForSwing = true;
            _meleeImpactDone = false;
            _attackClipName = "";
            _attackSpecial = false;
            _aimReturnStarted = false;
            _aimReturnUntil = 0f;
            try {
                var mgr1 = CompanionManager.Instance;
                if (mgr1 != null) _attackAimSfxId = mgr1.ActiveWeaponAimSound ?? "";
                if (!string.IsNullOrEmpty(_attackAimSfxId) && _torsoAnim != null) PlaySfx(_attackAimSfxId, _torsoAnim.transform, 0.70f);
                _attackAimSfxPlayed = true;
} catch { }
            return true;
        }
        public void StashShotSound(string soundId) { _shotSoundId = soundId ?? ""; }
        public void TriggerShotStep() {
            _attackSfxId = "";
            _attackSfxPlayedForSwing = true;
            try {
                if (_torsoAnim == null) return;
                string cl = HasClip("Fire1") ? "Fire1" : (HasClip("Fire") ? "Fire" : "");
                if (!string.IsNullOrEmpty(cl)) {
                    _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play(cl);
                    _lastTorsoClip = cl;
                    _shotClipName = cl;
                    _shotClipStartedAt = Time.time;
                    _attackUntil = Time.time + Mathf.Max(_attackDuration, 0.15f);
                }
} catch { }
        }
        public void TriggerShot(float duration = 0.30f) {
            if (_owner != null && (IsInBearTrap || !_owner.alive || _owner.dying)) return;
            float now = Time.time;
            try {
                var mgr0 = CompanionManager.Instance;
                if (mgr0 != null) {
                    var want = ChooseLibrary(mgr0);
                    if (want != null) EnsureLibrary(want);
                }
} catch { }
            float clipDur = Mathf.Max(0.20f, duration);
            try {
                if (_torsoAnim != null && _torsoAnim.Library != null) {
                    var cl = _torsoAnim.GetClipByName("Fire1") ?? _torsoAnim.GetClipByName("Fire");
                    if (cl != null && cl.frames != null && cl.frames.Length > 0 && cl.fps > 0.1f) clipDur = Mathf.Clamp(cl.frames.Length / cl.fps, 0.18f, 0.85f);
                }
} catch { }
            _attackAimUntil = 0f;
            _attackAimSfxPlayed = true;
            _attackClipName = "";
            _attackSpecial = false;
            _aimReturnStarted = false;
            _aimReturnUntil = 0f;
            _attackDuration = clipDur;
            _attackUntil = now + clipDur;
            var mgrF = CompanionManager.Instance;
            if (mgrF != null && mgrF.ActiveWeaponIsFirearm && mgrF.ActiveWeaponAimDur > 0.05f) _aimHoldUntil = now + clipDur + Mathf.Max(Mathf.Clamp(mgrF.ActiveWeaponAimDur, 0.25f, 1.2f), 0.45f);
            else _aimHoldUntil = 0f;
            _attackTriggerFrame = -1;
            _attackSfxId = "";
            _meleeImpactDone = false;
            _attackSfxPlayedForSwing = true;
            _shotClipStartedAt = now;
            try {
                string cl2 = HasClip("Fire1") ? "Fire1" : (HasClip("Fire") ? "Fire" : "");
                if (!string.IsNullOrEmpty(cl2) && _torsoAnim != null) {
                    _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play(cl2);
                    _lastTorsoClip = cl2;
                    _shotClipName = cl2;
} else { _shotClipName = _lastTorsoClip; }
} catch { _shotClipName = _lastTorsoClip; }
        }
        public void TriggerAttack(float duration = 0.45f) {
            if (_owner != null && (IsInBearTrap || !_owner.alive || _owner.dying)) return;
            var mgr0 = CompanionManager.Instance;
            _shotSoundId = "";
            if (mgr0 != null && mgr0.ActiveWeaponIsFirearm) return;
            float now = Time.time;
            if (now < _attackUntil) {
                _queuedAttack = true;
                return;
            }
            _queuedAttack = false;
            CancelWeaponSwitch();
            try {
                if (mgr0 != null) {
                    var want = ChooseLibrary(mgr0);
                    if (want != null) EnsureLibrary(want);
                }
} catch { }
            bool meleeWeapon = mgr0 != null && mgr0.IsMeleeWeaponActive;
            float aimDur = (mgr0 != null && mgr0.ActiveWeaponAimDur > 0.05f) ? Mathf.Clamp(mgr0.ActiveWeaponAimDur, 0.10f, 1.8f) : 0f;
            string aimSnd = mgr0 != null ? mgr0.ActiveWeaponAimSound : "";
            string clipName = "";
            bool special = false;
            try {
                if (meleeWeapon && _owner != null) {
                    _meleeSwingCount++;
                    bool hasSpecial = mgr0.ActiveWeaponHasSpecial && HasClip("Fire2");
                    if (hasSpecial) {
                        int near = mgr0.CountHostilesNear(_owner.transform.position, Mathf.Max(60f, mgr0.ActiveWeaponReach));
                        special = near >= 2 || (_meleeSwingCount % 4 == 0);
                    }
                    bool weak = !special && _owner.maxStamina > 0f && mgr0.ActiveWeaponStaminaDrain <= _owner.maxStamina && _owner.stamina < mgr0.ActiveWeaponStaminaDrain && HasClip("Fire3");
                    if (special) clipName = "Fire2";
                    else if (weak) clipName = "Fire3";
                    else if (HasClip("Fire1")) clipName = "Fire1";
                    else if (HasClip("Fire2")) clipName = "Fire2";
                    else if (HasClip("Fire3")) clipName = "Fire3";
                    else if (HasClip("Fire")) clipName = "Fire";
} else {
                    var kl = LoadLib("PlayerKnifeAnims");
                    if (kl != null && kl.GetClipByName("Fire1") != null) clipName = "Fire1";
                    else if (HasClip("Fire1")) clipName = "Fire1";
                    else if (HasClip("Fire2")) clipName = "Fire2";
                    else if (HasClip("Fire3")) clipName = "Fire3";
                    else if (HasClip("Fire")) clipName = "Fire";
                }
} catch { }
            float clipDur = Mathf.Max(0.25f, duration);
            int fireFrame = -1;
            try {
                if (!string.IsNullOrEmpty(clipName)) {
                    tk2dSpriteAnimation clipLib = _torsoAnim != null ? _torsoAnim.Library : null;
                    if (!meleeWeapon) {
                        var kl2 = LoadLib("PlayerKnifeAnims");
                        if (kl2 != null && kl2.GetClipByName(clipName) != null) clipLib = kl2;
                    }
                    var atkClip = clipLib != null ? clipLib.GetClipByName(clipName) : null;
                    if (atkClip != null && atkClip.frames != null && atkClip.frames.Length > 0) {
                        if (atkClip.fps > 0.1f) clipDur = Mathf.Max(0.25f, atkClip.frames.Length / atkClip.fps);
                        for (int f = 0; f < atkClip.frames.Length; f++) {
                            var fr = atkClip.frames[f];
                            if (fr != null && fr.triggerEvent && fr.eventInfo == "Fire") { fireFrame = f; break; }
                        }
                    }
                }
} catch { }
            string atkSnd = "";
            try {
                if (!meleeWeapon && Player.Instance != null && Player.Instance.fists != null && Player.Instance.fists.baseClass != null) atkSnd = Player.Instance.fists.baseClass.attackSound ?? "";
} catch { }
            float atkInterval = 0f;
            if (meleeWeapon && mgr0.Companion != null && mgr0.Companion.attacks != null) {
                try {
                    float cycle = aimDur + clipDur;
                    float atkClipDur = CompanionManager.AttackClipDuration(mgr0.Companion);
                    float rec = Mathf.Clamp(cycle - atkClipDur, 0.35f, 2.6f);
                    atkInterval = Mathf.Clamp(cycle, 0.50f, 3.6f);
                    for (int i = 0; i < mgr0.Companion.attacks.Count; i++) {
                        var a = mgr0.Companion.attacks[i];
                        if (a == null) continue;
                        a.attackInterval = atkInterval;
                        a.recoverTime = rec;
                    }
                    _timingOverrideUntil = now + cycle + 0.05f;
} catch { }
            }
            _attackSpecial = special;
            _attackClipName = clipName;
            _attackAimUntil = aimDur > 0.05f ? (now + aimDur) : 0f;
            _attackAimSfxId = aimSnd ?? "";
            _attackAimSfxPlayed = string.IsNullOrEmpty(_attackAimSfxId) || _attackAimUntil <= 0f;
            _attackDuration = clipDur;
            _attackUntil = now + aimDur + clipDur;
            _attackTriggerFrame = fireFrame;
            _attackSfxId = atkSnd ?? "";
            _attackSfxPlayedForSwing = false;
            _attackSoundPlayed = false;
            _meleeImpactDone = false;
            _aimReturnStarted = false;
            _aimReturnUntil = 0f;
        }
        public void TriggerVault(float duration = 0.55f) {
            _vaultDuration = Mathf.Max(0.25f, duration);
            _vaultUntil = Mathf.Max(_vaultUntil, Time.time + _vaultDuration);
            Transform p = _torsoAnim != null ? _torsoAnim.transform : null;
            PlaySfx("walk_clothes_noises", p, 0.35f);
            PlaySfx("footstep_branches_add", p, 0.28f);
            PlaySfx("woodenObject_hit", p, 0.30f);
        }
        public void TriggerHeal(float duration = 1.5f, string aniLib = "", string soundId = "") {
            _aimHoldUntil = 0f;
            _healDuration = Mathf.Max(0.6f, duration);
            _healUntil = Mathf.Max(_healUntil, Time.time + _healDuration);
            _healAniLib = aniLib ?? "";
            _healClipLogged = false;
            _healSfxId = soundId ?? "";
            _healSfxAt = _healUntil;
        }
        public void PlayDeferredHealSfx() {
            string id = _healSfxId ?? "";
            _healSfxId = "";
            _healSfxAt = 0f;
            try {
                Transform p = _torsoAnim != null ? _torsoAnim.transform : null;
                AudioObject ao = !string.IsNullOrEmpty(id) ? PlaySfx(id, p, 0.85f) : null;
                if (ao == null) PlaySfx("UI_consumeItem", p, 0.7f);
} catch { }
        }
        public void ClearDeferredHealSfx() { _healSfxId = ""; _healSfxAt = 0f; }
        public void TriggerThrow(float duration = 0.45f, string soundId = "") {
            if (_owner != null && (IsInBearTrap || !_owner.alive || _owner.dying)) return;
            _throwUntil = Mathf.Max(_throwUntil, Time.time + duration);
            Transform p = _torsoAnim != null ? _torsoAnim.transform : null;
            AudioObject ao = !string.IsNullOrEmpty(soundId) ? PlaySfx(soundId, p, 0.85f) : null;
            if (ao == null) PlaySfx("walk_clothes_noises", p, 0.65f);
        }
        private string PickHitClip() {
            int count = 0;
            for (int i = 1; i <= 3; i++) if (HasClip("Hit" + i)) count++;
            if (count > 0) {
                int want = UnityEngine.Random.Range(1, count + 1);
                for (int i = 1; i <= 3; i++) {
                    if (!HasClip("Hit" + i)) continue;
                    if (--want == 0) return "Hit" + i;
                }
            }
            return HasClip("Hit") ? "Hit" : "";
        }
        private void TriggerHitAnim(Character c, float now) {
            string pick = PickHitClip();
            if (string.IsNullOrEmpty(pick)) return;
            float dur = ClipDuration(pick, 0.25f, 1.0f);
            if (dur <= 0.01f) dur = 0.45f;
            _hitClipName = pick;
            _hitUntil = Mathf.Max(_hitUntil, now + dur);
            var mgr = CompanionManager.Instance;
            if (now >= _attackAimUntil && now < _attackUntil) {
                if (!_meleeImpactDone && !_attackSfxPlayedForSwing && mgr != null && mgr.IsMeleeWeaponActive) TriggerMeleeImpact(0f);
                _attackUntil = 0f;
                _attackAimUntil = 0f;
                _queuedAttack = false;
} else if (now < _attackAimUntil) { _attackUntil = Mathf.Max(_attackUntil, now + dur + Mathf.Max(0.25f, _attackDuration)); }
        }
        public void TriggerDragStart(float duration = 0.30f) { _dragStartUntil = Mathf.Max(_dragStartUntil, Time.time + duration); }
        public void TriggerDragStop(float duration = 0.28f) { _dragStopUntil = Mathf.Max(_dragStopUntil, Time.time + duration); }
        public void Attach(Character companion) {
            Dispose();
            if (companion == null) return;
            var p = Player.Instance;
            if (p == null || p.torsoAnimator == null || p.legs == null) return;
            var pLegsAnim = p.legs.GetComponent<tk2dSpriteAnimator>();
            var pTorsoSprite = p.torsoAnimator.GetComponent<tk2dBaseSprite>();
            var pLegsSprite = p.legs.GetComponent<tk2dBaseSprite>();
            if (pLegsAnim == null || pTorsoSprite == null || pLegsSprite == null) return;
            try {
                _hiddenRenderers.Clear();
                var rens = companion.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rens.Length; i++) {
                    var r = rens[i];
                    if (r == null) continue;
                    if (r.GetComponent<tk2dBaseSprite>() != null || r is MeshRenderer) {
                        if (r.enabled) {
                            r.enabled = false;
                            _hiddenRenderers.Add(r);
                        }
                    }
                }
                _legsGo = new GameObject("DWAI_Legs");
                _legsGo.layer = p.legs.layer;
                _legsGo.transform.SetParent(companion.transform, false);
                _legsGo.transform.localPosition = Vector3.zero;
                _legsGo.transform.localRotation = Quaternion.identity;
                _legsGo.transform.localScale = p.legs.transform.localScale;
                _legsSprite = AddMatchingSprite(_legsGo, pLegsSprite);
                _legsAnim = _legsGo.AddComponent<tk2dSpriteAnimator>();
                _legsAnim.Library = pLegsAnim.Library;
                _legsAnim.IgnoreCameraVisibility = true;
                var pLegsRen = p.legs.GetComponent<Renderer>();
                var pTorsoRen = p.torsoAnimator.GetComponent<Renderer>();
                var legsRenNew = _legsGo.GetComponent<Renderer>();
                CopyRendererSettings(legsRenNew, pLegsRen);
                int pLegsOrder = pLegsRen != null ? pLegsRen.sortingOrder : 0;
                int pTorsoOrder = pTorsoRen != null ? pTorsoRen.sortingOrder : pLegsOrder;
                int baseOrder = Mathf.Max(0, Mathf.Min(pLegsOrder, pTorsoOrder));
                _standLegsOrder = baseOrder;
                _standTorsoOrder = baseOrder + 1;
                _downedTorsoOrder = baseOrder;
                if (legsRenNew != null) legsRenNew.sortingOrder = _standLegsOrder;
                if (_legsSprite != null) _legsSprite.color = Tint;
                _torsoGo = new GameObject("DWAI_Torso");
                _torsoGo.layer = p.torsoAnimator.gameObject.layer;
                _torsoGo.transform.SetParent(companion.transform, false);
                Vector3 torsoOff = p.torsoAnimator.transform.localPosition - p.legs.transform.localPosition;
                if (torsoOff.sqrMagnitude > 4f) torsoOff = Vector3.zero;
                _torsoGo.transform.localPosition = torsoOff;
                _torsoGo.transform.localRotation = Quaternion.identity;
                _torsoGo.transform.localScale = p.torsoAnimator.transform.localScale;
                _torsoSprite = AddMatchingSprite(_torsoGo, pTorsoSprite);
                _torsoAnim = _torsoGo.AddComponent<tk2dSpriteAnimator>();
                _defaultLib = LoadLib("PlayerNoneAnims") ?? p.torsoAnimator.Library;
                _torsoAnim.Library = _defaultLib;
                _torsoAnim.IgnoreCameraVisibility = true;
                try {
                    _torsoAnim.AnimationEventTriggered += OnTorsoAnimationEvent;
                    _torsoAnim.AnimationCompleted += OnTorsoAnimationCompleted;
                    _animHandlersAttached = true;
} catch { }
                var torsoRenNew = _torsoGo.GetComponent<Renderer>();
                CopyRendererSettings(torsoRenNew, pTorsoRen);
                if (torsoRenNew != null) torsoRenNew.sortingOrder = _standTorsoOrder;
                if (_torsoSprite != null) _torsoSprite.color = Tint;
                if (p.shadow != null) {
                    try {
                        _shadowGo = UnityEngine.Object.Instantiate(p.shadow);
                        _shadowGo.name = "DWAI_Shadow";
                        _shadowGo.transform.SetParent(companion.transform, false);
                        _shadowGo.transform.localPosition = p.shadow.transform.localPosition;
                        _shadowGo.transform.localRotation = p.shadow.transform.localRotation;
                        _shadowGo.transform.localScale = p.shadow.transform.localScale;
                        _shadowGo.layer = p.shadow.layer;
                        _shadowGo.SetActive(true);
                        var shRen = _shadowGo.GetComponent<Renderer>();
                        var pShRen = p.shadow.GetComponent<Renderer>();
                        if (shRen != null && pShRen != null) {
                            shRen.enabled = true;
                            CopyRendererSettings(shRen, pShRen);
                        }
} catch (Exception se) { Plugin.Log.LogWarning("[Rig] shadow clone failed: " + se.Message); }
                }
                _owner = companion;
                _lastTorsoClip = "";
                _lastLegsClip = "";
                _lastLibName = _defaultLib != null ? _defaultLib.name : "";
                _wasDragging = false;
                PlayTorso("Idle");
                PlayLegs("LegsWalk", 17f, true);
} catch (Exception e) {
                Plugin.Log.LogWarning("[Rig] attach failed: " + e.Message);
                Dispose();
            }
        }
        public void Dispose() {
            try {
                if (_animHandlersAttached && _torsoAnim != null) {
                    _torsoAnim.AnimationEventTriggered -= OnTorsoAnimationEvent;
                    _torsoAnim.AnimationCompleted -= OnTorsoAnimationCompleted;
                }
} catch { }
            _animHandlersAttached = false;
            for (int i = 0; i < _hiddenRenderers.Count; i++) { if (_hiddenRenderers[i] != null) _hiddenRenderers[i].enabled = true; }
            _hiddenRenderers.Clear();
            if (_torsoGo != null) { UnityEngine.Object.Destroy(_torsoGo); _torsoGo = null; }
            if (_legsGo != null) { UnityEngine.Object.Destroy(_legsGo); _legsGo = null; }
            if (_shadowGo != null) { UnityEngine.Object.Destroy(_shadowGo); _shadowGo = null; }
            _torsoAnim = null;
            _legsAnim = null;
            _torsoSprite = null;
            _legsSprite = null;
            _owner = null;
            _lastTorsoClip = "";
            _lastLegsClip = "";
            _lastLibName = "";
            _hasLastPos = false;
            _smoothedSpeed = 0f;
            _smoothedVel = Vector3.zero;
            _isMoving = false;
            _isRunning = false;
            _nextMoveStateAt = 0f;
            _wasDowned = false;
            _downedRigClip = "";
            _downedAnimStarted = false;
            _downedPauseAt = 0f;
        }
        public void Update(Character c, CompanionManager mgr) {
            if (c == null || mgr == null) return;
            if (!IsAttached) {
                if (Player.Instance != null && Player.Instance.torsoAnimator != null) Attach(c);
                return;
            }
            float now = Time.time;
            bool downed = mgr.IsDowned || !c.alive;
            bool dragging = mgr.IsDragging;
            if (dragging && !_wasDragging) TriggerDragStart(0.30f);
            _wasDragging = dragging;
            var legsRen = _legsGo != null ? _legsGo.GetComponent<Renderer>() : null;
            var torsoRen = _torsoGo != null ? _torsoGo.GetComponent<Renderer>() : null;
            if (downed) {
                if (legsRen != null) legsRen.enabled = false;
                EnsureLibrary(_defaultLib);
                if (!_wasDowned) {
                    _wasDowned = true;
                    _downedAnimStarted = false;
                    _downedPauseAt = 0f;
                    StopLoopingStatusAudio();
                    PlaySfx("player_melee_hit", c.transform, 0.95f);
                    _downedRigClip = FindDownedClip(_defaultLib);
                }
                if (!string.IsNullOrEmpty(_downedRigClip)) {
                    SetOriginalHidden(true);
                    if (torsoRen != null) {
                        torsoRen.enabled = true;
                        torsoRen.sortingOrder = _downedTorsoOrder;
                    }
                    if (_torsoSprite != null) _torsoSprite.color = new Color(0.76f, 0.76f, 0.80f, 1f);
                    if (_torsoGo != null) {
                        _torsoGo.transform.localPosition = Vector3.zero;
                        _torsoGo.transform.localRotation = Quaternion.identity;
                    }
                    if (!_downedAnimStarted && _torsoAnim != null) {
                        var dc = _torsoAnim.GetClipByName(_downedRigClip);
                        if (dc != null) {
                            _downedAnimStarted = true;
                            _lastTorsoClip = _downedRigClip;
                            float dur = dc.fps > 0.01f ? (dc.frames.Length / dc.fps) : 0.6f;
                            _downedPauseAt = now + Mathf.Max(0.15f, dur - 0.04f);
                            _torsoAnim.Resume();
                            _torsoAnim.Play(dc);
                        }
} else if (_torsoAnim != null && (_downedPauseAt > 0f && now >= _downedPauseAt || !_torsoAnim.Playing)) {
                        var dc = _torsoAnim.GetClipByName(_downedRigClip);
                        if (dc != null && dc.frames != null && dc.frames.Length > 0) {
                            _torsoAnim.PlayFromFrame(dc, dc.frames.Length - 1);
                            _torsoAnim.Pause();
                        }
                        _downedPauseAt = 0f;
                    }
} else {
                    if (torsoRen != null) torsoRen.enabled = false;
                    SetOriginalHidden(false);
                }
                _isMoving = false;
                _isRunning = false;
                _smoothedSpeed = 0f;
                return;
            }
            if (_wasDowned) {
                _wasDowned = false;
                _downedAnimStarted = false;
                _downedPauseAt = 0f;
                _lastTorsoClip = "";
                _lastLegsClip = "";
                if (_torsoGo != null) {
                    if (!_torsoGo.activeSelf) _torsoGo.SetActive(true);
                    _torsoGo.transform.localPosition = Vector3.zero;
                    _torsoGo.transform.localRotation = Quaternion.identity;
                    _torsoGo.transform.localScale = Vector3.one;
                }
                if (_legsGo != null && !_legsGo.activeSelf) _legsGo.SetActive(true);
                if (_torsoAnim != null) { try { _torsoAnim.Resume(); } catch { } }
                if (_legsAnim != null) { try { _legsAnim.Resume(); } catch { } }
                if (_torsoSprite != null) _torsoSprite.color = Tint;
                if (_legsSprite != null) _legsSprite.color = Tint;
                if (torsoRen != null) {
                    torsoRen.enabled = true;
                    torsoRen.sortingOrder = _standTorsoOrder;
                }
                if (legsRen != null) {
                    legsRen.enabled = true;
                    legsRen.sortingOrder = _standLegsOrder;
                }
            }
            if (mgr.IsReviving) {
                if (_getUpClip == null) _getUpClip = BuildGetUpClip(_defaultLib ?? LoadLib("PlayerNoneAnims"));
                if (legsRen != null) legsRen.enabled = false;
                SetOriginalHidden(true);
                if (torsoRen != null) { torsoRen.enabled = true; torsoRen.sortingOrder = _standTorsoOrder; }
                if (_torsoSprite != null) _torsoSprite.color = Tint;
                if (_torsoGo != null) {
                    _torsoGo.transform.localPosition = Vector3.zero;
                    _torsoGo.transform.localRotation = Quaternion.identity;
                    _torsoGo.transform.localScale = Vector3.one;
                }
                if (!_reviveAnimStarted) {
                    _reviveAnimStarted = true;
                    _lastTorsoClip = "";
                    if (_getUpClip != null && _torsoAnim != null) {
                        try { _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play(_getUpClip); } catch { }
} else { PlayTorso("Idle"); }
                    PlaySfx("walk_clothes_noises", c.transform, 0.9f);
                    PlaySfx("player_jump", c.transform, 0.6f);
                }
                _isMoving = false;
                _isRunning = false;
                _smoothedSpeed = 0f;
                return;
            }
            if (_reviveAnimStarted) {
                _reviveAnimStarted = false;
                _lastTorsoClip = "";
                if (legsRen != null) legsRen.enabled = true;
            }
            if (_torsoAnim != null && !string.IsNullOrEmpty(_shotClipName)
                && (_lastTorsoClip == "Fire1" || _lastTorsoClip == "Fire2" || _lastTorsoClip == "Fire3" || _lastTorsoClip == "Fire") && !_torsoAnim.Playing) {
                bool onLastFrame = false;
                try {
                    var cl = _torsoAnim.GetClipByName(_lastTorsoClip);
                    onLastFrame = cl != null && cl.frames != null && cl.frames.Length > 0 && _torsoAnim.CurrentFrame >= cl.frames.Length - 1;
} catch { }
                if (onLastFrame) {
                    string doneClip = _lastTorsoClip;
                    _shotClipName = "";
                    _lastTorsoClip = "";
                    try { var m0 = CompanionManager.Instance; if (m0 != null) m0.OnNativeShotAnimFinished(); } catch { }
                    string nextClip = Time.time < _aimHoldUntil && HasClip("AimLoop") ? "AimLoop" : "Idle";
                    try {
                        var m1 = CompanionManager.Instance;
                        if (nextClip == "Idle" && m1 != null && !m1.ActiveWeaponIsFirearm && !_aimReturnStarted) {
                            _aimReturnStarted = true;
                            float arDur = ClipDuration("AimReturn", 0.15f, 0.9f);
                            if (arDur > 0.05f) {
                                _aimReturnUntil = Time.time + arDur;
                                string arSnd = m1.ActiveWeaponAimReturnSound ?? "";
                                if (!string.IsNullOrEmpty(arSnd)) PlaySfx(arSnd, _torsoAnim != null ? _torsoAnim.transform : _owner.transform, 0.70f);
                                nextClip = "AimReturn";
                            }
                        }
} catch { }
                    try { _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play(nextClip); _lastTorsoClip = nextClip; } catch { }
                }
            }
            SetOriginalHidden(true);
            if (_torsoGo != null && !_torsoGo.activeSelf) _torsoGo.SetActive(true);
            if (_legsGo != null && !_legsGo.activeSelf) _legsGo.SetActive(true);
            if (torsoRen != null && !torsoRen.enabled) {
                torsoRen.enabled = true;
                Plugin.Log.LogWarning("[Rig] torsoRen was disabled while alive — re-enabled");
            }
            if (legsRen != null) legsRen.enabled = true;
            if (_torsoAnim != null && !_torsoAnim.Playing) {
                if (_stuckAnimSince < 0f) _stuckAnimSince = now;
                if (now - _stuckAnimSince > 0.35f) {
                    string diag = "[Rig] INVIS-WATCHDOG torso stopped clip=" + _lastTorsoClip
                        + " lib=" + (_torsoAnim.Library != null ? _torsoAnim.Library.name : "null") + " frame=" + _torsoAnim.CurrentFrame
                        + " torsoActive=" + (_torsoGo != null && _torsoGo.activeInHierarchy) + " legsActive=" + (_legsGo != null && _legsGo.activeInHierarchy)
                        + " torsoRen=" + (torsoRen != null ? torsoRen.enabled.ToString() : "null") + " legsRen=" + (legsRen != null ? legsRen.enabled.ToString() : "null")
                        + " torsoColor=" + (_torsoSprite != null ? _torsoSprite.color.ToString() : "null")
                        + " alive=" + c.alive + " downed=" + downed + " inTrap=" + c.inBearTrap + " attacking=" + c.attacking + " behaviour=" + c.behaviour;
                    Plugin.Log.LogWarning(diag);
                    _lastTorsoClip = "";
                    _lastLegsClip = "";
                    try { _torsoAnim.Resume(); } catch { }
                    try { if (torsoRen != null) torsoRen.enabled = true; if (_torsoSprite != null) { Color tc = _torsoSprite.color; tc.a = 1f; _torsoSprite.color = tc; } } catch { }
                    try { if (_torsoGo != null) _torsoGo.SetActive(true); } catch { }
                    Plugin.Log.LogWarning("[Rig] watchdog healed torso renderer (clip reset)");
                    if (_legsAnim != null) { try { _legsAnim.Resume(); } catch { } }
                    _stuckAnimSince = -999f;
                }
} else { _stuckAnimSince = -999f; }
            if (_legsAnim != null && _legsGo != null && _legsGo.activeInHierarchy) {
                bool legsShouldPlay = _isMoving || _isRunning || c.attacking || c.jumping || c.wantToJumpThroughWindow;
                bool legsDead = !_legsAnim.Playing && _legsAnim.Paused;
                if (legsShouldPlay && legsDead) {
                    if (_stuckLegsSince < 0f) _stuckLegsSince = now;
                    if (now - _stuckLegsSince > 0.35f) {
                        Plugin.Log.LogWarning("[Rig] LEGS-WATCHDOG legs stopped/paused clip=" + _lastLegsClip + " frame=" + _legsAnim.CurrentFrame + " moving=" + _isMoving + " running=" + _isRunning + " attacking=" + c.attacking + " -> Resume");
                        _lastLegsClip = "";
                        try { _legsAnim.Resume(); } catch { }
                        _stuckLegsSince = -999f;
                    }
} else if (_legsAnim != null && !_legsAnim.Playing && !legsShouldPlay) {
                    _stuckLegsSince = -999f;
} else { _stuckLegsSince = -999f; }
            }
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 pos = c.transform.position;
            Vector3 deltaVel = _hasLastPos ? (pos - _lastPos) / dt : Vector3.zero;
            _lastPos = pos;
            _hasLastPos = true;
            Vector3 vel = Vector3.zero;
            var rb = c.GetComponent<Rigidbody>();
            if (rb != null) vel = rb.velocity;
            float speed = new Vector2(vel.x, vel.z).magnitude;
            float dSpeed = new Vector2(deltaVel.x, deltaVel.z).magnitude;
            if (dSpeed > speed && dSpeed < 600f) { vel = deltaVel; speed = dSpeed; }
            float alpha = Mathf.Clamp01(dt * 8f);
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, alpha);
            _smoothedVel = Vector3.Lerp(_smoothedVel, vel, alpha);
            if (now >= _nextMoveStateAt) {
                bool prevMoving = _isMoving;
                bool prevRunning = _isRunning;
                if (!_isMoving && _smoothedSpeed > 20f) _isMoving = true;
                else if (_isMoving && _smoothedSpeed < 8f) _isMoving = false;
                bool wantsRun = c.behaviour == Character.Behaviour.running || c.behaviour == Character.Behaviour.chasingTarget || c.behaviour == Character.Behaviour.escaping;
                if (dragging || !_isMoving) _isRunning = false;
                else _isRunning = wantsRun;
                if (prevMoving != _isMoving || prevRunning != _isRunning) _nextMoveStateAt = now + 0.28f;
            }
            bool isImmobilised = c.immobilised || (c.effects != null && c.effects.hasEffectType(CharacterEffectType.immobilise));
            bool moving = !isImmobilised && _isMoving;
            bool running = !isImmobilised && _isRunning;
            vel = _smoothedVel;
            bool hitNow = c.gettingHit;
            if (hitNow && !_wasGettingHit) {
                _gettingHitSince = now;
                if (now - _lastHitSoundAt > 0.20f) {
                    _lastHitSoundAt = now;
                    PlaySfx("player_melee_hit", c.transform, 0.85f);
                }
                TriggerHitAnim(c, now);
} else if (hitNow && IsInBearTrap && _gettingHitSince > 0f && now - _gettingHitSince > 0.35f) {
                c.gettingHit = false;
                hitNow = false;
            }
            _wasGettingHit = hitNow;
            bool atkNow = c.attacking && !IsInBearTrap && !mgr.ActiveWeaponIsFirearm;
            if (atkNow && !_wasAttacking) TriggerAttack(0.45f);
            _wasAttacking = atkNow;
            if (_queuedAttack && now >= _attackUntil && !IsInBearTrap && c.alive && !c.dying && !mgr.ActiveWeaponIsFirearm) {
                _queuedAttack = false;
                TriggerAttack(0.45f);
            }
            SyncStatusAudio(c, now);
            bool trapEnter = c.startingInBearTrap || (c.inBearTrap && !_wasInBearTrap);
            if (trapEnter) {
                _trapStartUntil = now + 0.55f;
                _trapStopUntil = 0f;
                _trapReleaseAt = now + 8f;
                _trapLockPos = c.transform.position;
                c.startingInBearTrap = false;
                c.diesOnBeartrap = false;
                _attackUntil = 0f;
                _throwUntil = 0f;
                _attackSfxPlayedForSwing = true;
                if (now - _lastTrapSoundAt > 1.5f) {
                    _lastTrapSoundAt = now;
                    PlaySfx("door_hit_metal", c.transform, 0.9f);
                }
            }
            if (c.inBearTrap && _wasInBearTrap) {
                if (c.endingInBearTrap || (_trapReleaseAt > 0f && now >= _trapReleaseAt)) {
                    bool nativeEnd = c.endingInBearTrap;
                    _trapReleaseAt = 0f;
                    c.inBearTrap = false;
                    try { c.stopImmobilise(); } catch { c.immobilised = false; }
                    c.endingInBearTrap = true;
                    try { if (c.effects != null) c.effects.deleteThisTypeOfEffect(CharacterEffectType.immobilise); } catch { }
} else {
                    var trb = c.GetComponent<Rigidbody>();
                    if (trb != null) { trb.velocity = Vector3.zero; trb.angularVelocity = Vector3.zero; }
                    Vector3 cur = c.transform.position;
                    if ((cur - _trapLockPos).sqrMagnitude > 0.25f) c.transform.position = new Vector3(_trapLockPos.x, cur.y, _trapLockPos.z);
                }
            }
            if (c.endingInBearTrap || (!c.inBearTrap && _wasInBearTrap)) {
                _trapStopUntil = now + 0.55f;
                _trapStartUntil = 0f;
                c.endingInBearTrap = false;
            }
            bool inTrap = c.inBearTrap || now < _trapStartUntil || now < _trapStopUntil;
            if (inTrap || c.gettingHit || !c.alive || c.dying) {
                if (inTrap) {
                    _attackUntil = 0f;
                    _attackAimUntil = 0f;
                    _aimHoldUntil = 0f;
                    _throwUntil = 0f;
                    if (c.attacking) c.attacking = false;
                    if (mgr != null) mgr.ClearPendingMeleeHit();
                }
                _attackSfxPlayedForSwing = true;
                _attackAimSfxPlayed = true;
} else if (now < _attackAimUntil && !_attackAimSfxPlayed) {
                _attackAimSfxPlayed = true;
                Transform ap = _torsoAnim != null ? _torsoAnim.transform : c.transform;
                PlaySfx(_attackAimSfxId, ap, 0.70f);
} else if (!_attackSfxPlayedForSwing && now >= _attackAimUntil && now < _attackUntil && _attackTriggerFrame < 0) {
                bool onAttackClip = _lastTorsoClip == "Fire1" || _lastTorsoClip == "Fire2" || _lastTorsoClip == "Fire3" || _lastTorsoClip == "Fire";
                float progress = 1f - Mathf.Clamp01((_attackUntil - now) / Mathf.Max(0.01f, _attackDuration));
                if (!onAttackClip && progress >= 0.45f) {
                    _attackSfxPlayedForSwing = true;
                    Transform p = _torsoAnim != null ? _torsoAnim.transform : c.transform;
                    string atkSnd = _attackSfxId;
                    if (!string.IsNullOrEmpty(atkSnd)) PlaySfx(atkSnd, p, 0.85f);
                    if (mgr != null) {
                        if (mgr.IsMeleeWeaponActive) TriggerMeleeImpact(0f);
                        else mgr.FlushPendingMeleeHit();
                    }
                }
            }
            tk2dSpriteAnimation wantLib = inTrap && _defaultLib != null ? _defaultLib : ChooseLibrary(mgr);
            EnsureLibrary(wantLib);
            if (_pendingLib != null && now >= _hideUntil) {
                var nl = _pendingLib;
                _pendingLib = null;
                _hideUntil = 0f;
                _torsoAnim.Library = nl;
                _lastLibName = nl.name;
                _lastTorsoClip = "";
                float getDur = ClipDuration("Get", 0.15f, 0.9f);
                _getUntil = getDur > 0.05f ? now + getDur : 0f;
                if (!string.IsNullOrEmpty(_getSfxId)) PlaySfx(_getSfxId, _torsoAnim.transform, 0.75f);
                try { _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play("Get"); _lastTorsoClip = "Get"; } catch { }
            }
            if (trapEnter) {
            }
            _wasInBearTrap = c.inBearTrap;
            string torsoClip = "Idle";
            bool bareHandsLunge = false;
            bool isVaulting = now < _vaultUntil || c.jumping || c.wantToJumpThroughWindow;
            if (isVaulting) {
                if (legsRen != null) legsRen.enabled = false;
                if (HasClip("JumpWindow")) torsoClip = "JumpWindow";
                else if (HasClip("Jump")) torsoClip = "Jump";
                else if (HasClip("JumpOver")) torsoClip = "JumpOver";
                else if (HasClip("Climb")) torsoClip = "Climb";
                else if (HasClip("Run")) torsoClip = "Run";
                else torsoClip = "Idle";
                if (torsoRen != null) torsoRen.enabled = true;
                SetOriginalHidden(true);
} else if (torsoRen != null) { torsoRen.enabled = true; }
            if (!isVaulting && inTrap) {
                if (legsRen != null) legsRen.enabled = false;
                if (now < _trapStopUntil && HasClip("BeartrapStop")) torsoClip = "BeartrapStop";
                else if (now < _trapStartUntil && HasClip("BeartrapStart")) torsoClip = "BeartrapStart";
                else if (c.inBearTrap && HasClip("BeartrapLoop")) torsoClip = "BeartrapLoop";
                else if (HasClip("BeartrapLoop")) torsoClip = "BeartrapLoop";
                else torsoClip = "Idle";
                moving = false;
                running = false;
} else if (!isVaulting && now < _hitUntil && !string.IsNullOrEmpty(_hitClipName) && HasClip(_hitClipName)) torsoClip = _hitClipName;
            else if (!isVaulting && now < _healUntil) { _healSfxAt = _healUntil; }
            if (!isVaulting && now >= _healUntil && now >= _healSfxAt && _healSfxAt > 0f && !string.IsNullOrEmpty(_healSfxId)) { ClearDeferredHealSfx(); }
            if (!isVaulting && !inTrap && now < _healUntil) {
                if (HasClip("Bandage")) torsoClip = "Bandage";
                else if (HasClip("Bandaging")) torsoClip = "Bandaging";
                else if (HasClip("Heal")) torsoClip = "Heal";
                else if (HasClip("Use")) torsoClip = "Use";
                else if (HasClip("Fire1")) torsoClip = "Fire1";
                else if (HasClip("Fire")) torsoClip = "Fire";
                else torsoClip = "Idle";
                if (!_healClipLogged) {
                    _healClipLogged = true;
                    string allClips = "";
                    try {
                        if (_torsoAnim != null && _torsoAnim.Library != null && _torsoAnim.Library.clips != null) {
                            for (int i = 0; i < _torsoAnim.Library.clips.Length; i++) {
                                var cl = _torsoAnim.Library.clips[i];
                                if (cl != null && !string.IsNullOrEmpty(cl.name)) allClips += (allClips.Length > 0 ? "," : "") + cl.name;
                            }
                        }
} catch { }
                }
} else if (!isVaulting && !inTrap && now < _reloadUntil) {
                if (_reloadUseSequence && HasClip("ReloadStart") && HasClip("ReloadLoop") && HasClip("ReloadEnd")) {
                    if (now < _reloadStartUntil) torsoClip = "ReloadStart";
                    else if (now < _reloadLoopUntil) torsoClip = "ReloadLoop";
                    else torsoClip = "ReloadEnd";
} else if (HasClip("Reload")) torsoClip = "Reload";
                else if (HasClip("ReloadLoop")) torsoClip = "ReloadLoop";
                else if (HasClip("ReloadStart")) torsoClip = "ReloadStart";
                else torsoClip = "Idle";
} else if (!isVaulting && !inTrap && now < _throwUntil) {
                if (HasClip("Throw")) torsoClip = "Throw";
                else if (HasClip("Fire1")) torsoClip = "Fire1";
                else if (HasClip("Fire")) torsoClip = "Fire";
                else torsoClip = "Idle";
} else if (!isVaulting && !inTrap && now >= _attackAimUntil && now < _attackUntil) {
                string wantAtk = !string.IsNullOrEmpty(_attackClipName) && HasClip(_attackClipName) ? _attackClipName : "";
                if (string.IsNullOrEmpty(wantAtk)) {
                    if (HasClip("Fire1")) wantAtk = "Fire1";
                    else if (HasClip("Fire2")) wantAtk = "Fire2";
                    else if (HasClip("Fire3")) wantAtk = "Fire3";
                    else if (HasClip("Fire")) wantAtk = "Fire";
                }
                if (!string.IsNullOrEmpty(wantAtk)) torsoClip = wantAtk;
                else { torsoClip = "Idle"; bareHandsLunge = true; }
} else if (!isVaulting && !inTrap && now < _attackAimUntil) {
                if (HasClip("Aim")) torsoClip = "Aim";
                else if (HasClip("Prepare")) torsoClip = "Prepare";
                else if (HasClip("Charge")) torsoClip = "Charge";
                else if (HasClip("Windup")) torsoClip = "Windup";
                else if (HasClip("AimLoop")) torsoClip = "AimLoop";
                else torsoClip = "Idle";
} else if (!isVaulting && !inTrap && now < _aimHoldUntil) {
                if (HasClip("AimLoop")) torsoClip = "AimLoop";
                else if (HasClip("Aim")) torsoClip = "Aim";
                else torsoClip = "Idle";
} else if (!isVaulting && !inTrap && now < _aimReturnUntil && HasClip("AimReturn")) {
                torsoClip = "AimReturn";
} else if (!isVaulting && !inTrap && now < _hideUntil && HasClip("Hide")) {
                torsoClip = "Hide";
} else if (!isVaulting && !inTrap && now < _getUntil && HasClip("Get")) {
                torsoClip = "Get";
} else if (!isVaulting && !inTrap && dragging) {
                if (now < _dragStartUntil && HasClip("PushingStart")) torsoClip = "PushingStart";
                else if (HasClip("PushingLoop")) torsoClip = "PushingLoop";
                else torsoClip = "Idle";
} else if (!isVaulting && !inTrap && now < _dragStopUntil && HasClip("PushingStop")) torsoClip = "PushingStop";
            else if (!isVaulting && !inTrap && running && HasClip("Run")) torsoClip = "Run";
            else if (!isVaulting && !inTrap) torsoClip = "Idle";
            if (!isVaulting && !inTrap && now < _hitUntil && !string.IsNullOrEmpty(_hitClipName) && HasClip(_hitClipName)) {
                torsoClip = _hitClipName;
                bareHandsLunge = false;
            }
            if (_torsoGo != null) {
                if (bareHandsLunge) {
                    float p = 1f - Mathf.Clamp01((_attackUntil - now) / Mathf.Max(0.01f, _attackDuration));
                    float swing = Mathf.Sin(p * Mathf.PI);
                    _torsoGo.transform.localPosition = new Vector3(0f, swing * 8f, 0f);
                    _torsoGo.transform.localRotation = Quaternion.Euler(0f, 0f, swing * -38f);
} else if (isVaulting) {
                    float remain = Mathf.Clamp01((_vaultUntil - now) / Mathf.Max(0.01f, _vaultDuration));
                    float arc = Mathf.Sin((1f - remain) * Mathf.PI);
                    float s = 1f + arc * 0.16f;
                    _torsoGo.transform.localPosition = new Vector3(0f, arc * 10f, 0f);
                    _torsoGo.transform.localRotation = Quaternion.identity;
                    _torsoGo.transform.localScale = new Vector3(s, s, 1f);
} else {
                    _torsoGo.transform.localPosition = Vector3.zero;
                    _torsoGo.transform.localRotation = Quaternion.identity;
                    _torsoGo.transform.localScale = Vector3.one;
                    Color targetTint = ComputeStatusTint(c, now);
                    if (_torsoSprite != null && _torsoSprite.color != targetTint) _torsoSprite.color = targetTint;
                    if (_legsSprite != null && _legsSprite.color != targetTint) _legsSprite.color = targetTint;
                }
            }
            PlayTorso(torsoClip);
            if ((_lastTorsoClip == "Fire1" || _lastTorsoClip == "Fire2" || _lastTorsoClip == "Fire3" || _lastTorsoClip == "Fire") && string.IsNullOrEmpty(_shotClipName)) _shotClipName = _lastTorsoClip;
            float legsFps = dragging ? 10f : (running ? 20f : 15f);
            if (!moving) {
                PlayLegs("LegsWalk", legsFps, true);
                if (_legsGo != null) _legsGo.transform.localRotation = Quaternion.identity;
} else {
                Vector3 fwd = c.transform.forward;
                Vector2 fwdXZ = new Vector2(fwd.x, fwd.z);
                if (fwdXZ.sqrMagnitude < 0.001f) fwdXZ = new Vector2(c.transform.up.x, c.transform.up.z);
                if (fwdXZ.sqrMagnitude > 0.001f) fwdXZ.Normalize();
                Vector2 velXZ = new Vector2(vel.x, vel.z);
                if (velXZ.sqrMagnitude > 0.01f) velXZ.Normalize();
                float dot = Vector2.Dot(fwdXZ, velXZ);
                string legsClip = running ? "LegsRun" : (dot < -0.35f ? "LegsWalkReverse" : "LegsWalk");
                PlayLegs(legsClip, legsFps, false);
                SyncFootstepAudio(c, true, running, dragging, now);
                if (_legsGo != null && velXZ.sqrMagnitude > 0.01f) {
                    float targetYaw = Mathf.Atan2(velXZ.x, velXZ.y) * Mathf.Rad2Deg;
                    if (dot < -0.35f) targetYaw += 180f;
                    Quaternion targetRot = Quaternion.Euler(90f, targetYaw, 0f);
                    _legsGo.transform.rotation = Quaternion.Slerp(_legsGo.transform.rotation, targetRot, Time.deltaTime * 10f);
                }
            }
        }
        private tk2dSpriteAnimation ChooseLibrary(CompanionManager mgr) {
            if (mgr.IsDragging) return _defaultLib;
            if (mgr.IsTorchLit) {
                var t = LoadLib(mgr.ActiveTorchAniLib) ?? LoadLib("PlayerTorchAnims");
                if (t != null) return t;
            }
            if (Time.time < _healUntil) {
                if (!string.IsNullOrEmpty(_healAniLib) && _healAniLib != "PlayerNoneAnims") {
                    var hl = LoadLib(_healAniLib);
                    if (hl != null) return hl;
                }
                var bl = LoadLib("PlayerBandageAnims") ?? LoadLib("PlayerBandagesAnims") ?? LoadLib("PlayerHealAnims");
                if (bl != null) return bl;
            }
            if (Time.time < _throwUntil) {
                var ml = LoadLib("PlayerMolotovAnims") ?? LoadLib("PlayerFlareAnims") ?? LoadLib("PlayerThrowAnims");
                if (ml != null) return ml;
            }
            string wLib = mgr.ActiveWeaponAniLib;
            if (!string.IsNullOrEmpty(wLib)) {
                var wl = LoadLib(wLib);
                if (wl != null) return wl;
            }
            string hint = mgr.EquippedWeaponHint();
            if (!string.IsNullOrEmpty(hint)) {
                var hl = LoadLib(hint);
                if (hl != null) return hl;
            }
            if (Time.time < _attackUntil && !mgr.ActiveWeaponIsFirearm && Time.time >= _reloadUntil) {
                var kl = LoadLib("PlayerKnifeAnims");
                if (kl != null) return kl;
            }
            return _defaultLib;
        }
        private void EnsureLibrary(tk2dSpriteAnimation lib) {
            if (_torsoAnim == null || lib == null) return;
            if (_pendingLib != null) {
                if (_pendingLib == lib) return;
                CancelWeaponSwitch();
            }
            if (_lastLibName == lib.name && _torsoAnim.Library == lib) return;
            try {
                var mgrS = CompanionManager.Instance;
                string oldName = _torsoAnim.Library != null ? _torsoAnim.Library.name : "";
                bool idleOk = mgrS != null && mgrS.Companion != null && mgrS.Companion.alive && !mgrS.IsDowned && !mgrS.IsReviving && !mgrS.IsDragging
                    && !mgrS.IsHealing && !mgrS.IsReloading && !mgrS.IsInBearTrap && !mgrS.Companion.attacking
                    && Time.time >= _attackUntil && Time.time >= _healUntil && Time.time >= _throwUntil && Time.time >= _reloadUntil && Time.time >= _vaultUntil && Time.time >= _hitUntil;
                if (idleOk && IsMeleeWeaponLib(lib.name) && oldName != lib.name) {
                    if (IsMeleeWeaponLib(oldName)) {
                        float hideDur = ClipDuration("Hide", 0.15f, 0.9f);
                        if (hideDur > 0.05f) {
                            _pendingLib = lib;
                            _hideUntil = Time.time + hideDur;
                            _getUntil = 0f;
                            _hideSfxId = mgrS.ActiveWeaponHideSound ?? "";
                            _getSfxId = mgrS.ActiveWeaponGetSound ?? "";
                            if (!string.IsNullOrEmpty(_hideSfxId)) PlaySfx(_hideSfxId, _torsoAnim.transform, 0.75f);
                            return;
                        }
} else if (oldName == "PlayerNoneAnims" || string.IsNullOrEmpty(oldName)) {
                        _torsoAnim.Library = lib;
                        _lastLibName = lib.name;
                        _lastTorsoClip = "";
                        float getDur = ClipDuration("Get", 0.15f, 0.9f);
                        _getUntil = getDur > 0.05f ? Time.time + getDur : 0f;
                        _getSfxId = mgrS.ActiveWeaponGetSound ?? "";
                        if (!string.IsNullOrEmpty(_getSfxId)) PlaySfx(_getSfxId, _torsoAnim.transform, 0.75f);
                        try { _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play("Get"); _lastTorsoClip = "Get"; } catch { }
                        return;
                    }
                }
} catch { }
            _torsoAnim.Library = lib;
            _lastLibName = lib.name;
            _lastTorsoClip = "";
            string clipList = "";
            try {
                if (lib.clips != null) {
                    for (int i = 0; i < lib.clips.Length; i++) {
                        var cl = lib.clips[i];
                        if (cl != null && !string.IsNullOrEmpty(cl.name)) clipList += (clipList.Length > 0 ? "," : "") + cl.name;
                    }
                }
} catch { }
        }
        private void SetOriginalHidden(bool hidden) {
            for (int i = 0; i < _hiddenRenderers.Count; i++) {
                var r = _hiddenRenderers[i];
                if (r != null && r.enabled == hidden) r.enabled = !hidden;
            }
        }
        private static string FindDownedClip(tk2dSpriteAnimation lib) {
            if (lib == null || lib.clips == null) return "";
            string[] exact = { "Death1", "Death2", "Death3", "Death", "Die", "Dead", "Downed", "Collapse", "Fall" };
            for (int i = 0; i < exact.Length; i++) { if (lib.GetClipByName(exact[i]) != null) return exact[i]; }
            for (int i = 0; i < lib.clips.Length; i++) {
                var cl = lib.clips[i];
                if (cl == null || string.IsNullOrEmpty(cl.name)) continue;
                string n = cl.name.ToLowerInvariant();
                if (n.Contains("death") || n.Contains("die") || n.Contains("dead") || n.Contains("down")) return cl.name;
            }
            return "";
        }
        private bool HasClip(string clip) { return _torsoAnim != null && _torsoAnim.Library != null && _torsoAnim.GetClipByName(clip) != null; }
        private static Color ComputeStatusTint(Character c, float now) {
            if (c == null) return Tint;
            try {
                bool burning = c.effects != null && (c.effects.hasEffectType(CharacterEffectType.burn) || c.effects.hasEffectType(CharacterEffectType.burnSpecial));
                if (burning) {
                    float f = 0.55f + 0.45f * Mathf.Sin(now * 16f);
                    return Color.Lerp(Tint, new Color(1f, 0.42f, 0.14f, 1f), f * 0.65f);
                }
                bool poisoned = c.poisoned || (c.effects != null && (c.effects.hasEffectType(CharacterEffectType.poison) || c.effects.hasEffectType(CharacterEffectType.gas)));
                if (poisoned) {
                    float f = 0.5f + 0.5f * Mathf.Sin(now * 5f);
                    return Color.Lerp(Tint, new Color(0.58f, 0.92f, 0.42f, 1f), f * 0.45f);
                }
                bool bleeding = c.bleeding || (c.effects != null && c.effects.hasEffectType(CharacterEffectType.bleeding));
                if (bleeding) {
                    float f = 0.5f + 0.5f * Mathf.Sin(now * 7f);
                    return Color.Lerp(Tint, new Color(0.95f, 0.35f, 0.35f, 1f), f * 0.35f);
                }
} catch { }
            return Tint;
        }
        private void SyncStatusAudio(Character c, float now) {
            if (c == null) return;
            bool burning = false;
            bool poisoned = c.poisoned;
            bool gassed = false;
            try {
                if (c.effects != null) {
                    burning = c.effects.hasEffectType(CharacterEffectType.burn) || c.effects.hasEffectType(CharacterEffectType.burnSpecial);
                    if (c.effects.hasEffectType(CharacterEffectType.poison)) poisoned = true;
                    gassed = c.effects.hasEffectType(CharacterEffectType.gas);
                }
} catch { }
            if (burning && !_wasBurning && now - _lastStatusSoundAt > 0.6f) {
                _lastStatusSoundAt = now;
                StopAudioObj(ref _burnSfx1);
                StopAudioObj(ref _burnSfx2);
                _burnSfx1 = PlaySfx("burn_overlay_sound", c.transform, 0.70f);
                _burnSfx2 = PlaySfx("fire_loop_01", c.transform, 0.35f);
} else if (!burning && _wasBurning) {
                StopAudioObj(ref _burnSfx1);
                StopAudioObj(ref _burnSfx2);
            }
            bool toxic = poisoned || gassed;
            bool wasToxic = _wasPoisoned || _wasGassed;
            if (toxic && !wasToxic && now - _lastStatusSoundAt > 0.8f) {
                _lastStatusSoundAt = now;
                StopAudioObj(ref _poisonSfx);
                _poisonSfx = PlaySfx("poison_nois", c.transform, 0.75f);
} else if (!toxic && wasToxic) { StopAudioObj(ref _poisonSfx); }
            _wasBurning = burning;
            _wasPoisoned = poisoned;
            _wasGassed = gassed;
        }
        private void SyncFootstepAudio(Character c, bool moving, bool running, bool dragging, float now) {
            if (c == null || !moving || !c.alive || c.dying || c.inBearTrap) return;
            if (now < _nextStepAt) return;
            var p = Player.Instance;
            if (p != null) {
                Vector3 d = c.transform.position - p.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 600f * 600f) return;
            }
            _stepToggle = !_stepToggle;
            if (dragging) {
                _nextStepAt = now + 0.56f;
                PlaySfx("hit_carfulStep", c.transform, 0.10f);
                if (_stepToggle) PlaySfx("walk_clothes_noises", c.transform, 0.05f);
                return;
            }
            _nextStepAt = now + (running ? 0.30f : 0.48f);
            float vol = running ? 0.12f : 0.07f;
            PlaySfx(_stepToggle ? "footstep_branches_add" : "footsteps_wood_add", c.transform, vol);
            if (running || _stepToggle) PlaySfx("walk_clothes_noises", c.transform, running ? 0.07f : 0.04f);
        }
        private void StopLoopingStatusAudio() {
            StopAudioObj(ref _burnSfx1);
            StopAudioObj(ref _burnSfx2);
            StopAudioObj(ref _poisonSfx);
            _wasBurning = false;
            _wasPoisoned = false;
            _wasGassed = false;
        }
        private static void StopAudioObj(ref AudioObject obj) {
            if (obj == null) return;
            try { obj.Stop(0.25f); } catch { }
            obj = null;
        }
        public static AudioObject PlaySfx(string audioId, Transform parent, float volume) {
            if (string.IsNullOrEmpty(audioId)) return null;
            try {
                if (parent != null) return AudioController.Play(audioId, parent, volume, 0f, 0f);
                return AudioController.Play(audioId, volume, 0f, 0f);
} catch { return null; }
        }
        private void OnTorsoAnimationEvent(tk2dSpriteAnimator animator, tk2dSpriteAnimationClip clip, int frameNum) {
            try {
                if (clip == null || frameNum < 0 || frameNum >= clip.frames.Length) return;
                var fr = clip.GetFrame(frameNum);
                if (fr == null) return;
                string ev = fr.eventInfo ?? "";
                var mgrE = CompanionManager.Instance;
                bool firearm = mgrE != null && mgrE.ActiveWeaponIsFirearm;
                if (ev == "Attack1Sound" || ev == "Attack2Sound") {
                    if (firearm) {
                        bool shotActive = !string.IsNullOrEmpty(_shotClipName) || Time.time < _attackUntil;
                        string sndId = shotActive ? (_shotSoundId ?? "") : "";
                        _shotSoundId = "";
                        if (!string.IsNullOrEmpty(sndId) && _owner != null) {
                            var snd = _owner.GetComponent<CharacterSounds>();
                            if (snd != null) snd.play(sndId);
                            else AudioController.Play(sndId, _owner.transform, 1f, 0f, 0f);
                        }
} else if (_owner != null && !_attackSoundPlayed && Time.time >= _attackAimUntil && Time.time < _attackUntil
                        && (_lastTorsoClip == "Fire1" || _lastTorsoClip == "Fire2" || _lastTorsoClip == "Fire3" || _lastTorsoClip == "Fire")) {
                        string sndId = "";
                        try {
                            if (mgrE != null && mgrE.IsMeleeWeaponActive) sndId = ev == "Attack1Sound" ? (mgrE.ActiveWeaponAttackSound ?? "") : (mgrE.ActiveWeaponAttack2Sound ?? "");
                            if (string.IsNullOrEmpty(sndId) && Player.Instance != null && Player.Instance.fists != null && Player.Instance.fists.baseClass != null) {
                                var fb = Player.Instance.fists.baseClass;
                                sndId = ev == "Attack1Sound" ? (fb.attackSound ?? "") : (!string.IsNullOrEmpty(fb.attack2Sound) ? fb.attack2Sound : (fb.attackSound ?? ""));
                            }
} catch { }
                        if (!string.IsNullOrEmpty(sndId)) {
                            _attackSoundPlayed = true;
                            var snd = _owner.GetComponent<CharacterSounds>();
                            if (snd != null) snd.play(sndId);
                            else AudioController.Play(sndId, _owner.transform, 1f, 0f, 0f);
                        }
                    }
} else if (ev == "Fire") {
                    bool onSwing = !firearm && _owner != null && mgrE != null && Time.time >= _attackAimUntil && Time.time < _attackUntil
                        && (_lastTorsoClip == "Fire1" || _lastTorsoClip == "Fire2" || _lastTorsoClip == "Fire3" || _lastTorsoClip == "Fire");
                    if (onSwing && !_meleeImpactDone) TriggerMeleeImpact(fr.eventFloat);
} else if (fr.eventInt == 999 || fr.eventInt == 998) {
                    if (!string.IsNullOrEmpty(ev) && _owner != null) {
                        var snd = _owner.GetComponent<CharacterSounds>();
                        if (snd != null) {
                            if (fr.eventInt == 998) snd.playSingleInstance(ev);
                            else snd.play(ev);
} else AudioController.Play(ev, _owner.transform, 1f, 0f, 0f);
                    }
                }
} catch { }
        }
        private void TriggerMeleeImpact(float staminaMod) {
            var mgr = CompanionManager.Instance;
            if (mgr == null || _owner == null) return;
            _attackSfxPlayedForSwing = true;
            _meleeImpactDone = true;
            if (staminaMod <= 0f) staminaMod = 1f;
            var bc = mgr.ActiveWeaponBaseClass;
            if (bc == null || !bc.isMelee) {
                mgr.FlushPendingMeleeHit();
                return;
            }
            bool special = _attackSpecial;
            var prefab = special ? bc.meleeSensorSpecial : bc.meleeSensor;
            if (prefab == null) prefab = bc.meleeSensor != null ? bc.meleeSensor : bc.meleeSensorSpecial;
            if (prefab == null) {
                mgr.FlushPendingMeleeHit();
                return;
            }
            int dmg = special ? mgr.ActiveWeaponSpecialDamage : mgr.ActiveWeaponDamage;
            if (dmg <= 0) dmg = mgr.ActiveWeaponDamage;
            dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * staminaMod));
            int barr = special ? mgr.ActiveWeaponSpecialBarricadeDamage : mgr.ActiveWeaponBarricadeDamage;
            try {
                var tr = Core.AddPooledPrefab("Sensors", prefab.name, _owner.transform.position, Quaternion.Euler(90f, _owner.transform.eulerAngles.y, 0f));
                var sensor = tr != null ? tr.GetComponent<MeleeSensor>() : null;
                if (sensor == null) {
                    Plugin.Log.LogWarning("[Melee] Fire frame sensor spawn failed prefab=" + prefab.name);
                    mgr.FlushPendingMeleeHit();
                    return;
                }
                mgr.ClearPendingMeleeHit();
                sensor.attackerTransform = _owner.transform;
                sensor.type = MeleeSensor.MeleeSensorType.character;
                sensor.damage = dmg;
                sensor.barricadeDamage = barr;
                sensor.canInterrupt = !bc.attackDoesNotInterrupt;
                sensor.itemDurabilityDrain = special ? mgr.ActiveWeaponSpecialDurabilityDrain : mgr.ActiveWeaponDurabilityDrain;
                sensor.itemBarricadeDurabilityDrain = mgr.ActiveWeaponBarricadeDurabilityDrain;
} catch (Exception e) {
                Plugin.Log.LogWarning("[Melee] Fire frame sensor failed: " + e.Message);
                mgr.FlushPendingMeleeHit();
            }
        }
        private float ClipDuration(string clipName, float min, float max) {
            try {
                if (_torsoAnim == null || _torsoAnim.Library == null) return 0f;
                var cl = _torsoAnim.GetClipByName(clipName);
                if (cl == null || cl.frames == null || cl.frames.Length == 0 || cl.fps <= 0.1f) return 0f;
                return Mathf.Clamp(cl.frames.Length / cl.fps, min, max);
} catch { return 0f; }
        }
        private static bool IsMeleeWeaponLib(string name) {
            if (string.IsNullOrEmpty(name)) return false;
            return name == "PlayerAxeAnims" || name == "PlayerKnifeAnims" || name == "PlayerPitchforkAnims" || name == "PlayerPlankAnims"
                || name == "PlayerShovelAnims" || name == "PlayerSickleAnims" || name == "PlayerStickAnims" || name == "PlayerTorchAnims";
        }
        private void CancelWeaponSwitch() {
            if (_pendingLib == null) return;
            var lib = _pendingLib;
            _pendingLib = null;
            _hideUntil = 0f;
            _getUntil = 0f;
            if (_torsoAnim != null && lib != null && _torsoAnim.Library != lib) {
                _torsoAnim.Library = lib;
                _lastLibName = lib.name;
                _lastTorsoClip = "";
            }
        }
        private void OnTorsoAnimationCompleted(tk2dSpriteAnimator animator, tk2dSpriteAnimationClip clip) {
            try {
                if (clip == null) return;
                string cn = clip.name ?? "";
                if (cn != "Fire1" && cn != "Fire" && cn != "Fire2" && cn != "Fire3") return;
                var mgr = CompanionManager.Instance;
                if (mgr == null) return;
                mgr.OnNativeShotAnimFinished();
} catch { }
        }
        private void PlayTorso(string clip) {
            if (_torsoAnim == null || string.IsNullOrEmpty(clip)) return;
            if (!HasClip(clip)) clip = "Idle";
            if (!HasClip(clip)) return;
            if (_lastTorsoClip == clip && !_torsoAnim.Playing) {
                try { _torsoAnim.Resume(); _torsoAnim.Stop(); _torsoAnim.Play(clip); } catch { }
                return;
            }
            if (_lastTorsoClip == clip && _torsoAnim.Playing) return;
            _lastTorsoClip = clip;
            try {
                _torsoAnim.Resume();
                _torsoAnim.Play(clip);
} catch { }
        }
        private void PlayLegs(string clip, float fps, bool pauseAtIdle) {
            if (_legsAnim == null || _legsAnim.Library == null) return;
            var c = _legsAnim.GetClipByName(clip);
            if (c == null) c = _legsAnim.GetClipByName("LegsWalk");
            if (c == null) return;
            try {
                c.fps = fps;
                if (pauseAtIdle) {
                    if (_lastLegsClip != c.name || _legsAnim.Playing) {
                        _lastLegsClip = c.name;
                        _legsAnim.PlayFromFrame(c, 0);
                        _legsAnim.Pause();
                    }
                    return;
                }
                if (_lastLegsClip != c.name || _legsAnim.Paused || !_legsAnim.Playing) {
                    _lastLegsClip = c.name;
                    try { _legsAnim.Resume(); _legsAnim.Stop(); } catch { }
                    _legsAnim.Play(c);
                }
                _legsAnim.ClipFps = fps;
} catch { }
        }
        private const int GetUpFrameCount = 34;
        private static tk2dSpriteAnimationClip FindGetUpSource(tk2dSpriteAnimation lib) {
            if (lib == null) return null;
            var src = lib.GetClipByName("DeathFake");
            if (src == null) src = lib.GetClipByName("Death1");
            if (src == null || src.frames == null || src.frames.Length == 0) return null;
            return src;
        }
        private static tk2dSpriteAnimationClip BuildGetUpClip(tk2dSpriteAnimation lib) {
            try {
                var src = FindGetUpSource(lib);
                if (src == null) return null;
                int last = Mathf.Min(src.frames.Length - 1, GetUpFrameCount - 1);
                var frames = new tk2dSpriteAnimationFrame[last + 1];
                for (int i = 0; i <= last; i++) {
                    var f = src.frames[last - i];
                    var nf = new tk2dSpriteAnimationFrame();
                    if (f != null) {
                        nf.spriteCollection = f.spriteCollection;
                        nf.spriteId = f.spriteId;
                    }
                    nf.ClearTrigger();
                    frames[i] = nf;
                }
                var clip = new tk2dSpriteAnimationClip();
                clip.name = "GetUpFromGround";
                clip.frames = frames;
                clip.fps = src.fps > 0.01f ? src.fps : 16f;
                clip.loopStart = 0;
                clip.wrapMode = tk2dSpriteAnimationClip.WrapMode.Once;
                return clip;
} catch { return null; }
        }
        public static float GetUpFromGroundDuration() {
            try {
                var src = FindGetUpSource(LoadLib("PlayerNoneAnims"));
                if (src != null && src.fps > 0.01f) {
                    int n = Mathf.Min(src.frames.Length, GetUpFrameCount);
                    if (n > 0) return n / src.fps;
                }
} catch { }
            return GetUpFrameCount / 16f;
        }
        private static tk2dSpriteAnimation LoadLib(string name) {
            if (string.IsNullOrEmpty(name)) return null;
            tk2dSpriteAnimation cached;
            if (LibCache.TryGetValue(name, out cached)) return cached;
            tk2dSpriteAnimation loaded = null;
            try { loaded = Resources.Load(name, typeof(tk2dSpriteAnimation)) as tk2dSpriteAnimation; } catch { }
            LibCache[name] = loaded;
            return loaded;
        }
        private static tk2dBaseSprite AddMatchingSprite(GameObject go, tk2dBaseSprite src) {
            if (src is tk2dSprite) {
                var sp = go.AddComponent<tk2dSprite>();
                sp.SetSprite(src.Collection, src.spriteId);
                sp.scale = src.scale;
                return sp;
            }
            var fallback = go.AddComponent<tk2dSprite>();
            fallback.SetSprite(src.Collection, src.spriteId);
            fallback.scale = src.scale;
            return fallback;
        }
        private static void CopyRendererSettings(Renderer dst, Renderer src) {
            if (dst == null || src == null) return;
            try {
                dst.sortingLayerID = src.sortingLayerID;
                dst.sortingOrder = src.sortingOrder;
                dst.shadowCastingMode = src.shadowCastingMode;
                dst.receiveShadows = src.receiveShadows;
} catch { }
        }
    }
}