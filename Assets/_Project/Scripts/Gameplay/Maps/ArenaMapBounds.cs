using UnityEngine;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Map-local elimination bounds, independent of visual and physics colliders.</summary>
    [DisallowMultipleComponent]
    public sealed class ArenaMapBounds : MonoBehaviour
    {
        [SerializeField] private float _minimumLocalY = -5;
        [SerializeField] private bool _useHorizontalLimits;
        [SerializeField] private Vector2 _horizontalCenter;
        [SerializeField] private Vector2 _horizontalHalfSize = new(50, 50);

        /// <summary>Compatibility height for upright map placements.</summary>
        public float WorldRingOutY => transform.TransformPoint(new Vector3(0, _minimumLocalY, 0)).y;

        /// <summary>Checks bounds in map space so translation and yaw do not change the rules.</summary>
        public bool IsOutside(Vector3 worldPosition)
        {
            var point = transform.InverseTransformPoint(worldPosition);
            return point.y < _minimumLocalY || (_useHorizontalLimits &&
                (Mathf.Abs(point.x - _horizontalCenter.x) > _horizontalHalfSize.x ||
                 Mathf.Abs(point.z - _horizontalCenter.y) > _horizontalHalfSize.y));
        }

        /// <summary>Checks authored scalar values before the map is activated.</summary>
        public bool IsValid => float.IsFinite(_minimumLocalY) &&
            (!_useHorizontalLimits || (float.IsFinite(_horizontalCenter.x) && float.IsFinite(_horizontalCenter.y) &&
             float.IsFinite(_horizontalHalfSize.x) && float.IsFinite(_horizontalHalfSize.y) &&
             _horizontalHalfSize.x > 0 && _horizontalHalfSize.y > 0));

        private void OnDrawGizmosSelected()
        {
            var oldMatrix = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(new Vector3(_horizontalCenter.x, _minimumLocalY, _horizontalCenter.y),
                new Vector3(_horizontalHalfSize.x * 2, 0, _horizontalHalfSize.y * 2));
            Gizmos.matrix = oldMatrix;
        }
    }
}
