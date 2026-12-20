using System;
using System.Collections;
using PawArena.Core.Inventory;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace PawArena.Gameplay.Inventory
{
    /// <summary>Applies inventory skin materials in place, without touching Animator, bones or colliders.</summary>
    [DisallowMultipleComponent]
    public sealed class CatSkinController : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer _bodyRenderer = null;
        [SerializeField] private GameObject _defaultOutfitRoot = null;
        [Tooltip("Optional source mesh for a rig that accepts the same coat material in slot zero.")]
        [SerializeField] private Mesh _coatSourceMesh;
        private Material[] _fallbackMaterials = Array.Empty<Material>();
        private CatSkinLibrary _library;
        private IInventoryService _inventory;
        private AsyncOperationHandle<Material> _activeCoatHandle;
        private AsyncOperationHandle<Material> _pendingCoatHandle;
        private Coroutine _loadRoutine;
        private string _requestedSkinId;
        private int _loadVersion;
        private bool _hasActiveCoat;
        private bool _hasPendingCoat;
        private bool _subscribed;
        [SerializeField, HideInInspector] private SkinnedMeshRenderer _skinDetailRenderer;

        /// <summary>The successfully applied appearance ID, not the UI selection.</summary>
        public string CurrentSkinId { get; private set; }

        // Cosmetic meshes must bind to the visual skeleton, not the similarly named physics bodies.
        internal SkinnedMeshRenderer BodyRenderer => _bodyRenderer;

        private void Awake()
        {
            if (_bodyRenderer == null) { _bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true); }
            CacheFallbackMaterials();
        }
        private void OnEnable() { Subscribe(); Refresh(); }
        private void OnDisable()
        {
            Unsubscribe();
            ResetLoadedSkin();
        }
        private void OnDestroy()
        {
            Unsubscribe();
            ResetLoadedSkin();
        }

        /// <summary>Binds this character to a local inventory; explicit injection supports later multiplayer ownership.</summary>
        public void Initialize(CatSkinLibrary library, IInventoryService inventory)
        {
            Unsubscribe();
            ResetLoadedSkin();
            _library = library != null ? library : throw new ArgumentNullException(nameof(library));
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            if (_bodyRenderer == null) { _bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true); }
            CacheFallbackMaterials();
            if (isActiveAndEnabled) { Subscribe(); Refresh(); }
        }

        /// <summary>
        /// Applies a validated material pair. Editor previews resolve synchronously; player builds queue an
        /// Addressables request and report whether the request was accepted.
        /// </summary>
        public bool TryApply(CatSkinDefinition skin)
        {
#if UNITY_EDITOR
            if (CanApply(skin) && skin.Coat != null)
            {
                CancelPendingLoad();
                ReleaseActiveHandles(false);
                return TryApplyResolved(skin, skin.Coat);
            }
#endif
            return QueueAddressableApply(skin);
        }

        private void Subscribe()
        {
            if (_subscribed || _inventory == null) { return; }
            _inventory.ItemEquipped += HandleEquipment;
            _inventory.ItemUnequipped += HandleEquipment;
            _subscribed = true;
        }
        private void Unsubscribe()
        {
            if (!_subscribed) { return; }
            _inventory.ItemEquipped -= HandleEquipment;
            _inventory.ItemUnequipped -= HandleEquipment;
            _subscribed = false;
        }
        private void HandleEquipment(EquipmentSlotId slot, string itemId)
        {
            if (slot == SkinInventorySession.SkinSlot) { Refresh(); }
        }
        private void Refresh()
        {
            if (_inventory == null || _library == null) { return; }
            var skin = _inventory.TryGetEquipped(SkinInventorySession.SkinSlot, out var id)
                ? _library.Find(id) : _library.DefaultSkin;
            skin ??= _library.DefaultSkin;
            if (skin == null || !skin.IsValid)
            {
                Debug.LogError("Cat skin is missing or has no Addressable material pair.", this);
                return;
            }
            if (!TryApply(skin))
            {
                Debug.LogError($"Cat skin '{skin.ItemId}' is incompatible with the assigned renderer.", this);
            }
        }

        private bool QueueAddressableApply(CatSkinDefinition skin)
        {
            if (!CanApply(skin) || !isActiveAndEnabled)
            {
                return false;
            }

            if (CurrentSkinId == skin.ItemId)
            {
                CancelPendingLoad();
                return true;
            }
            if (_requestedSkinId == skin.ItemId)
            {
                return true;
            }

            CancelPendingLoad();
            _requestedSkinId = skin.ItemId;
            var version = ++_loadVersion;
            _loadRoutine = StartCoroutine(LoadAndApply(skin, version));
            return true;
        }

        private IEnumerator LoadAndApply(CatSkinDefinition skin, int version)
        {
            _pendingCoatHandle = Addressables.LoadAssetAsync<Material>(skin.CoatReference);
            _hasPendingCoat = true;

            yield return _pendingCoatHandle;

            if (version != _loadVersion || !isActiveAndEnabled)
            {
                ReleasePendingHandles();
                yield break;
            }

            if (_pendingCoatHandle.Status != AsyncOperationStatus.Succeeded ||
                !TryApplyResolved(skin, _pendingCoatHandle.Result))
            {
                Debug.LogError($"Could not load compatible skin materials for '{skin.ItemId}'.", this);
                _requestedSkinId = null;
                ReleasePendingHandles();
                _loadRoutine = null;
                yield break;
            }

            ReleaseActiveHandles(false);
            _activeCoatHandle = _pendingCoatHandle;
            _hasActiveCoat = true;
            _hasPendingCoat = false;
            _requestedSkinId = null;
            _loadRoutine = null;
        }

        private bool TryApplyResolved(CatSkinDefinition skin, Material coat)
        {
            if (_bodyRenderer == null) { _bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true); }
            if (!CanApply(skin) || coat == null)
            {
                return false;
            }

            if (!ApplyDetailGeometry(skin)) { return false; }

            var materials = _bodyRenderer.sharedMaterials;
            materials[0] = coat;
            _bodyRenderer.sharedMaterials = materials;
            if (_defaultOutfitRoot != null)
            {
                _defaultOutfitRoot.SetActive(skin.WearDefaultOutfit);
            }
            ClearOrnaments();
            skin.AttachOrnaments(_bodyRenderer, _ornaments);
            CurrentSkinId = skin.ItemId;
            BindMotion(skin);
            return true;
        }

        // Read confirmed simulation results only. Visual blend shapes never drive the rig.
        private Characters.IPhysicalActor _rig;
        private bool _animated, _twoHands, _airborne, _jumpPending;
        private int _lastHits;
        private uint _lastJump;
        private float _pulseAt;

        private readonly System.Collections.Generic.List<GameObject> _ornaments = new();
        private void ClearOrnaments()
        {
            foreach (var part in _ornaments)
            {
                if (!part) continue;
                part.SetActive(false);
                if (Application.isPlaying) Destroy(part);
                else DestroyImmediate(part);
            }
            _ornaments.Clear();
        }

        private void BindMotion(CatSkinDefinition skin)
        {
            _animated = skin.DetailMesh != null && skin.DetailMesh.blendShapeCount == 3 &&
                        skin.DetailMesh.GetBlendShapeName(2) == "FurAction";
            if (!_animated) { return; }
            _rig = GetComponent<Characters.IPhysicalActor>();
            _lastHits = _rig?.AcceptedPunchHits ?? 0;
            _lastJump = _rig?.AcceptedJumps ?? 0;
            _twoHands = _rig?.ActiveGripCount == 2;
            _jumpPending = _airborne = false;
            _pulseAt = float.NegativeInfinity;
            UpdateOrnaments();
        }

        private void LateUpdate()
        {
            if (_animated) { UpdateOrnaments(); }
        }

        private void UpdateOrnaments()
        {
            var duration = .22f;
            var now = Time.time;
            var t = now * 1.65f;
            var trigger = false;
            switch (CurrentSkinId)
            {
                case "fur_ninja":
                    var hits = _rig?.AcceptedPunchHits ?? 0;
                    trigger = hits > _lastHits;
                    _lastHits = hits;
                    break;
                case "fur_galaxy_emperor":
                    duration = .35f;
                    t = now * .92f;
                    if (_rig == null) { break; }
                    if (_rig.AcceptedJumps != _lastJump)
                    {
                        _lastJump = _rig.AcceptedJumps;
                        _jumpPending = true;
                    }
                    if (_jumpPending && !_rig.Grounded) { _airborne = true; }
                    if (_airborne && _rig.Grounded)
                    {
                        trigger = true;
                        _airborne = _jumpPending = false;
                    }
                    break;
                case "fur_cathulhu":
                    duration = .30f;
                    var held = _rig?.ActiveGripCount == 2;
                    trigger = held && !_twoHands;
                    _twoHands = held;
                    break;
            }
            if (trigger) { _pulseAt = now; }
            var progress = Mathf.Clamp01((now - _pulseAt) / duration);
            var pulse = Mathf.Sin(Mathf.PI * progress);
            var orbit = CurrentSkinId == "fur_galaxy_emperor" ? 1f - .20f * pulse : 1f;
            _skinDetailRenderer.SetBlendShapeWeight(0, 50f + 50f * Mathf.Cos(t) * orbit);
            _skinDetailRenderer.SetBlendShapeWeight(1, 50f + 50f * Mathf.Sin(t) * orbit);
            _skinDetailRenderer.SetBlendShapeWeight(2, 100f * pulse);
        }


        private bool ApplyDetailGeometry(CatSkinDefinition skin)
        {
            if (skin.DetailMesh == null)
            {
                if (_skinDetailRenderer != null) { _skinDetailRenderer.gameObject.SetActive(false); }
                return true;
            }
            if (skin.DetailMaterial == null || skin.DetailBoneNames.Count != skin.DetailMesh.bindposeCount)
            {
                Debug.LogError($"Incomplete skin geometry for '{skin.ItemId}'.", this);
                return false;
            }
            var sourceBones = _bodyRenderer.bones;
            var bones = new Transform[skin.DetailBoneNames.Count];
            for (var i = 0; i < bones.Length; i++)
            {
                foreach (var bone in sourceBones)
                {
                    if (bone != null && bone.name == skin.DetailBoneNames[i]) { bones[i] = bone; break; }
                }
                if (bones[i] == null)
                {
                    Debug.LogError($"Skin '{skin.ItemId}' requires bone '{skin.DetailBoneNames[i]}'.", this);
                    return false;
                }
            }
            if (_skinDetailRenderer == null)
            {
                var detail = new GameObject("Skin Detail Geometry");
                detail.layer = _bodyRenderer.gameObject.layer;
                detail.transform.SetParent(_bodyRenderer.transform, false);
                _skinDetailRenderer = detail.AddComponent<SkinnedMeshRenderer>();
            }
            // Invalidate the previous GPU skinning buffer before binding a different topology.
            _skinDetailRenderer.gameObject.SetActive(false);
            _skinDetailRenderer.sharedMesh = null;
            _skinDetailRenderer.sharedMesh = skin.DetailMesh;
            _skinDetailRenderer.sharedMaterial = skin.DetailMaterial;
            _skinDetailRenderer.bones = bones;
            _skinDetailRenderer.rootBone = _bodyRenderer.rootBone;
            var bounds = skin.DetailMesh.bounds;
            bounds.Encapsulate(_bodyRenderer.localBounds);
            bounds.Expand(0.5f);
            _skinDetailRenderer.localBounds = bounds;
            _skinDetailRenderer.quality = SkinQuality.Bone4;
            _skinDetailRenderer.updateWhenOffscreen = _bodyRenderer.updateWhenOffscreen;
            _skinDetailRenderer.gameObject.SetActive(true);
            return true;
        }

        private bool CanApply(CatSkinDefinition skin)
        {
            if (_bodyRenderer == null)
            {
                _bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            }

            return _bodyRenderer != null && skin != null && skin.IsValid &&
                   (_bodyRenderer.sharedMesh == skin.CompatibleMesh || _coatSourceMesh == skin.CompatibleMesh) &&
                   _bodyRenderer.sharedMaterials.Length > 0;
        }

        private void CacheFallbackMaterials()
        {
            if (_bodyRenderer == null) { return; }
            var shared = _bodyRenderer.sharedMaterials;
            _fallbackMaterials = new Material[shared.Length];
            Array.Copy(shared, _fallbackMaterials, shared.Length);
        }

        private void ResetLoadedSkin()
        {
            ClearOrnaments();
            if (_skinDetailRenderer != null) { _skinDetailRenderer.gameObject.SetActive(false); }
            _animated = false;
            CancelPendingLoad();
            ReleaseActiveHandles(true);
            CurrentSkinId = null;
            _requestedSkinId = null;
        }

        private void CancelPendingLoad()
        {
            _loadVersion++;
            if (_loadRoutine != null)
            {
                StopCoroutine(_loadRoutine);
                _loadRoutine = null;
            }
            ReleasePendingHandles();
            _requestedSkinId = null;
        }

        private void ReleasePendingHandles()
        {
            if (_hasPendingCoat && _pendingCoatHandle.IsValid())
            {
                Addressables.Release(_pendingCoatHandle);
            }
            _hasPendingCoat = false;
        }

        private void ReleaseActiveHandles(bool restoreFallback)
        {
            if (restoreFallback && _bodyRenderer != null && _fallbackMaterials.Length > 0)
            {
                _bodyRenderer.sharedMaterials = _fallbackMaterials;
            }
            if (_hasActiveCoat && _activeCoatHandle.IsValid())
            {
                Addressables.Release(_activeCoatHandle);
            }
            _hasActiveCoat = false;
        }
    }
}
