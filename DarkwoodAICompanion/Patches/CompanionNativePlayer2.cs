using System;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using UnityEngine;
namespace DarkwoodAICompanion.Patches {
    internal static class CompanionNativePlayer2 {
        public static bool InNativeFireCall;
        public static int TransformRedirects;
        public static Player ShellRef => _shell;
        public static InvItemClass ShellItem {
            get {
                try { return (object)_shell != null && _fCurrentItem != null ? _fCurrentItem.GetValue(_shell) as InvItemClass : null; }
                catch { return null; }
            }
        }
        public static Transform ShellTransform {
            get {
                try { return (object)_shell != null && _fTransform != null ? _fTransform.GetValue(_shell) as Transform : null; }
                catch { return null; }
            }
        }
        private static readonly System.Collections.Generic.Dictionary<int, float> _companionFlames = new System.Collections.Generic.Dictionary<int, float>();
        public static void RegisterCompanionFlame(GameObject go) {
            if (go == null) return;
            try {
                float now = Time.time;
                if (_companionFlames.Count > 128) {
                    var stale = new System.Collections.Generic.List<int>();
                    foreach (var kv in _companionFlames) if (now - kv.Value > 5f) stale.Add(kv.Key);
                    for (int i = 0; i < stale.Count; i++) _companionFlames.Remove(stale[i]);
                    if (_companionFlames.Count > 512) _companionFlames.Clear();
                }
                _companionFlames[go.GetInstanceID()] = now;
} catch { }
        }
        public static bool IsCompanionFlame(GameObject go) {
            if (go == null) return false;
            try { return _companionFlames.ContainsKey(go.GetInstanceID()); }
            catch { return false; }
        }
        private static Player _shell;
        private static tk2dSpriteAnimator _dummyTorso;
        private static bool _probed;
        private static tk2dSpriteAnimator GetDummyTorso() {
            if ((object)_dummyTorso == null) {
                try { _dummyTorso = (tk2dSpriteAnimator)FormatterServices.GetUninitializedObject(typeof(tk2dSpriteAnimator)); } catch { }
            }
            return _dummyTorso;
        }
        private static readonly BindingFlags BF =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly System.Reflection.MethodInfo _fireWeaponMethod = typeof(Player).GetMethod("fireWeapon", BF);
        private static readonly System.Reflection.FieldInfo _fCurrentItem = typeof(Player).GetField("currentItem", BF);
        private static readonly System.Reflection.FieldInfo _fTransform = typeof(Player).GetField("_transform", BF);
        private static readonly System.Reflection.FieldInfo _fTorso = typeof(Player).GetField("torsoAnimator", BF);
        private static readonly System.Reflection.FieldInfo _fAimFinished = typeof(Player).GetField("aimFinished", BF);
        private static readonly System.Reflection.FieldInfo _fAttacking = typeof(Player).GetField("attacking", BF);
        private static readonly System.Reflection.FieldInfo _fCurrentAim = typeof(Player).GetField("currentAim", BF);
        private static readonly System.Reflection.FieldInfo _fLastTimeFired = typeof(Player).GetField("lastTimeFired", BF);
        private static readonly System.Reflection.FieldInfo _fFiredBurst = typeof(Player).GetField("firedBurstAmount", BF);
        private static readonly System.Reflection.FieldInfo _fAiming = typeof(Player).GetField("aiming", BF);
        public static void SetF(object o, string name, object v) {
            try {
                System.Reflection.FieldInfo f = null;
                switch (name) {
                    case "currentItem": f = _fCurrentItem; break;
                    case "torsoAnimator": f = _fTorso; break;
                    case "aimFinished": f = _fAimFinished; break;
                    case "attacking": f = _fAttacking; break;
                    case "currentAim": f = _fCurrentAim; break;
                    case "lastTimeFired": f = _fLastTimeFired; break;
                    case "firedBurstAmount": f = _fFiredBurst; break;
                    case "aiming": f = _fAiming; break;
                    case "_transform": f = _fTransform; break;
                }
                if (f != null) f.SetValue(o, v);
                else o.GetType().GetField(name, BF)?.SetValue(o, v);
} catch { }
        }
        public static bool InvokeFireWeapon() {
            if ((object)_shell == null) return false;
            InNativeFireCall = true;
            try {
                if (_fireWeaponMethod == null) return false;
                _fireWeaponMethod.Invoke(_shell, null);
                return true;
} catch (System.Exception e) { var ie = e.InnerException ?? e; Plugin.Log.LogWarning("[NativeFire2] fireWeapon threw: " + ie.GetType().Name + " " + ie.Message + " | stack: " + (ie.StackTrace ?? "no-stack").Replace("\n"," / ")); return false; }
            finally { InNativeFireCall = false; }
        }
        public static bool NativeFire(InvItemClass gun, Transform tf, float aimValue) {
            if (gun == null || tf == null) return false;
            if ((object)_shell == null) {
                try { _shell = (Player)FormatterServices.GetUninitializedObject(typeof(Player)); }
                catch { return false; }
                if ((object)_shell == null) return false;
            }
            var bc = gun.baseClass;
            SetF(_shell, "currentItem", gun);
            SetF(_shell, "_transform", tf);
            SetF(_shell, "torsoAnimator", GetDummyTorso());
            SetF(_shell, "aimFinished", true);
            SetF(_shell, "attacking", true);
            SetF(_shell, "currentAim", aimValue);
            SetF(_shell, "lastTimeFired", Time.time - 10f);
            SetF(_shell, "firedBurstAmount", 0);
            SetF(_shell, "aiming", true);
            return InvokeFireWeapon();
        }
        public static bool ProbeShell(Transform tf) {
            if (_probed) return true;
            _probed = true;
            try {
                if ((object)_shell == null) { _shell = (Player)FormatterServices.GetUninitializedObject(typeof(Player)); }
                if ((object)_shell == null) { Plugin.Log.LogWarning("[NativeProbe] shell null"); return false; }
                SetF(_shell, "currentItem", null);
                SetF(_shell, "_transform", tf);
                SetF(_shell, "torsoAnimator", GetDummyTorso());
                SetF(_shell, "aimFinished", true);
                SetF(_shell, "attacking", false);
                SetF(_shell, "currentAim", 0f);
                SetF(_shell, "lastTimeFired", Time.time - 10f);
                SetF(_shell, "firedBurstAmount", 0);
                SetF(_shell, "aiming", true);
                return true;
} catch (System.Exception e) { Plugin.Log.LogWarning("[NativeProbe] threw: " + e.GetType().Name + " " + e.Message); return false; }
        }
    }
    internal static class CompanionNativeTransformPatch {
        private static readonly System.Reflection.FieldInfo _fTransformCached =
            typeof(Player).GetField("_transform", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        public static Transform Resolve(Player inst) {
            if ((object)inst == null) return null;
            try { if (Player.Instance != null && inst == Player.Instance) return null; } catch { }
            try {
                var tf = _fTransformCached != null ? _fTransformCached.GetValue(inst) as Transform : null;
                if (tf != null) return tf;
            } catch { }
            return null;
        }
    }
    [HarmonyPatch(typeof(Component), "get_transform")] internal static class CompanionNativeGetTransformPatch {
        static bool Prefix(Component __instance, ref Transform __result) {
            if (!CompanionNativePlayer2.InNativeFireCall) return true;
            var pl = __instance as Player;
            if ((object)pl == null) return true;
            if ((object)pl != (object)CompanionNativePlayer2.ShellRef) return true;
            var tf = CompanionNativeTransformPatch.Resolve(pl);
            if ((object)tf == null) return true;
            __result = tf;
            CompanionNativePlayer2.TransformRedirects++;
            return false;
        }
    }
    [HarmonyPatch(typeof(CamMain), "shake")] internal static class CompanionNativeShakePatch {
        static bool Prefix() {
            if (CompanionNativePlayer2.InNativeFireCall) return false;
            return true;
        }
    }
    [HarmonyPatch(typeof(Player), "spawnBullet")] internal static class CompanionNativeFlameSpawnPatch {
        static bool Prefix(Player __instance, float aim) {
            if (!CompanionNativePlayer2.InNativeFireCall) return true;
            if ((object)__instance != (object)CompanionNativePlayer2.ShellRef) return true;
            var gun = CompanionNativePlayer2.ShellItem;
            var bc = gun != null ? gun.baseClass : null;
            if (bc == null || bc.item == null) return true;
            var tf = CompanionNativePlayer2.ShellTransform;
            if (tf == null) return true;
            try {
                float num = UnityEngine.Random.Range(0f - aim, aim);
                Vector3 fwd = tf.up;
                Vector3 right = tf.right;
                float fwdOff = Mathf.Clamp(Mathf.Abs(bc.muzzleOffset.y) * 0.25f, 8f, 20f);
                Vector3 pos = tf.position + fwd * fwdOff + right * (bc.muzzleOffset.x * 0.25f);
                GameObject obj = Core.AddPrefab(bc.item, pos, Quaternion.Euler(90f, tf.eulerAngles.y + num, 0f), null);
                if (obj == null) return false;
                var rb = obj.GetComponent<Rigidbody>();
                if (rb != null) rb.velocity = Quaternion.Euler(0f, num, 0f) * fwd * 700f;
                var flameCol = obj.GetComponent<Collider>();
                if (flameCol != null) IgnoreOwnerColliders(flameCol);
                CompanionNativePlayer2.RegisterCompanionFlame(obj);
                return false;
} catch (Exception e) {
                Plugin.Log.LogWarning("[NativeFire2] flame spawn failed: " + e.Message);
                return false;
            }
        }
        private static Collider[] _compCols;
        private static Collider[] _playerCols;
        private static float _nextColCacheAt;
        private static void RefreshColliderCache() {
            float now = Time.time;
            if (now < _nextColCacheAt && _compCols != null && _playerCols != null) return;
            _nextColCacheAt = now + 2f;
            try {
                var mgr = Companion.CompanionManager.Instance;
                var comp = mgr != null ? mgr.Companion : null;
                _compCols = comp != null ? comp.GetComponentsInChildren<Collider>(true) : new Collider[0];
} catch { _compCols = new Collider[0]; }
            try { _playerCols = Player.Instance != null ? Player.Instance.GetComponentsInChildren<Collider>(true) : new Collider[0]; } catch { _playerCols = new Collider[0]; }
        }
        private static void IgnoreOwnerColliders(Collider flameCol) {
            if (flameCol == null) return;
            try {
                RefreshColliderCache();
                for (int i = 0; i < _compCols.Length; i++) if (_compCols[i] != null && _compCols[i] != flameCol) Physics.IgnoreCollision(flameCol, _compCols[i], true);
                for (int i = 0; i < _playerCols.Length; i++) if (_playerCols[i] != null && _playerCols[i] != flameCol) Physics.IgnoreCollision(flameCol, _playerCols[i], true);
} catch { }
        }
    }
    [HarmonyPatch(typeof(Flame), "onCollideWith")] internal static class CompanionFlameSelfBurnPatch {
        static bool Prefix(Flame __instance, Transform _transform, Collider _collider) {
            try {
                if (__instance == null || _transform == null) return true;
                if (!CompanionNativePlayer2.IsCompanionFlame(__instance.gameObject)) return true;
                var mgr = Companion.CompanionManager.Instance;
                var comp = mgr != null ? mgr.Companion : null;
                if (comp == null) return true;
                var ct = comp.transform;
                if (_transform == ct || _transform.IsChildOf(ct)) return false;
                if (_collider != null && (_collider.transform == ct || _collider.transform.IsChildOf(ct))) return false;
} catch { }
            return true;
        }
    }
}