using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Enables the map's Bloom only during its round, restoring the existing game camera afterward.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ArenaMapRuntime))]
    public sealed class CauldronGlow : MonoBehaviour
    {
        [SerializeField] private VolumeProfile _bloomProfile;
        private ArenaMapRuntime _map;
        private Volume _volume;
        private Camera _camera;
        private UniversalAdditionalCameraData _cameraData;
        private bool _previousPostProcessing, _previousHdr, _presenting;
        private LayerMask _previousVolumeMask;
        private void Awake()
        {
            _map = GetComponent<ArenaMapRuntime>();
            _volume = gameObject.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 100;
            _volume.sharedProfile = _bloomProfile;
            _volume.enabled = false;
        }
        private void OnEnable() { _map.RoundStarted += Begin; _map.RoundEnded += Restore; }
        private void OnDisable()
        {
            if (_map != null) { _map.RoundStarted -= Begin; _map.RoundEnded -= Restore; }
            Restore();
        }
        private void Begin()
        {
            if (_presenting || _bloomProfile == null) { return; }
            _camera = Camera.main;
            if (_camera == null || !_camera.TryGetComponent(out _cameraData)) { return; }
            _previousPostProcessing = _cameraData.renderPostProcessing;
            _previousVolumeMask = _cameraData.volumeLayerMask;
            _previousHdr = _camera.allowHDR;
            _cameraData.renderPostProcessing = true;
            _cameraData.volumeLayerMask = _previousVolumeMask.value | (1 << gameObject.layer);
            _camera.allowHDR = true;
            _volume.enabled = true;
            _presenting = true;
        }
        private void Restore()
        {
            if (!_presenting) { return; }
            if (_cameraData != null)
            {
                _cameraData.renderPostProcessing = _previousPostProcessing;
                _cameraData.volumeLayerMask = _previousVolumeMask;
            }
            if (_camera != null) { _camera.allowHDR = _previousHdr; }
            if (_volume != null) { _volume.enabled = false; }
            _presenting = false;
        }
    }
}
