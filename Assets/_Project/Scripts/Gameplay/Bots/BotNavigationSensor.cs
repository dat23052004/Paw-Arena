using UnityEngine;

namespace PawArena.Gameplay.Bots
{
    /// <summary>Allocation-free ground and obstacle probes shared by the bot decision states.</summary>
    internal sealed class BotNavigationSensor
    {
        private const int EverythingMask = ~0;

        private readonly Transform _transform;
        private readonly LayerMask _navigationMask;
        private readonly float _edgeLookAhead;
        private readonly float _groundProbeHeight;
        private readonly float _groundProbeDepth;
        private readonly float _obstacleDistance;

        internal BotNavigationSensor(
            Transform transform,
            LayerMask navigationMask,
            float edgeLookAhead,
            float groundProbeHeight,
            float groundProbeDepth,
            float obstacleDistance)
        {
            _transform = transform;
            _navigationMask = ResolveNavigationMask(navigationMask);
            _edgeLookAhead = edgeLookAhead;
            _groundProbeHeight = groundProbeHeight;
            _groundProbeDepth = groundProbeDepth;
            _obstacleDistance = obstacleDistance;
        }

        internal Vector3 ResolveSafeDirection(Vector3 desiredDirection, bool preferLeft)
        {
            if (HasGroundAhead(desiredDirection)) { return desiredDirection; }
            var left = Vector3.Cross(Vector3.up, desiredDirection).normalized;
            var right = -left;
            if (preferLeft && HasGroundAhead(left)) { return left; }
            if (HasGroundAhead(right)) { return right; }
            return !preferLeft && HasGroundAhead(left) ? left : Vector3.zero;
        }

        internal bool HasObstacleAhead(Vector3 direction)
        {
            var origin = _transform.position + Vector3.up * _groundProbeHeight;
            return Physics.Raycast(
                origin,
                direction,
                _obstacleDistance,
                _navigationMask,
                QueryTriggerInteraction.Ignore);
        }

        internal static void DrawProbeGizmo(
            Transform transform,
            float edgeLookAhead,
            float groundProbeHeight,
            float groundProbeDepth)
        {
            var origin = transform.position + transform.forward * edgeLookAhead +
                         Vector3.up * groundProbeHeight;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin, origin + Vector3.down * (groundProbeHeight + groundProbeDepth));
        }

        private bool HasGroundAhead(Vector3 direction)
        {
            var origin = _transform.position + direction * _edgeLookAhead +
                         Vector3.up * _groundProbeHeight;
            return Physics.Raycast(
                origin,
                Vector3.down,
                _groundProbeHeight + _groundProbeDepth,
                _navigationMask,
                QueryTriggerInteraction.Ignore);
        }

        private static LayerMask ResolveNavigationMask(LayerMask configured)
        {
            if (configured.value != 0 && configured.value != EverythingMask) { return configured; }
            var mask = LayerMask.GetMask("Ground", "Default");
            return mask != 0 ? mask : 1;
        }
    }
}
