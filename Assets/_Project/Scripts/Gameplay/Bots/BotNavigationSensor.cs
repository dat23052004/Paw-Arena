using UnityEngine;
using UnityEngine.SceneManagement;
using PawArena.Gameplay.Maps;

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

        // Keep an actor's probes in its own physics scene. Moving lift decks are valid support.
        private bool Floor(Vector3 direction, float distance)
        {
            var origin = _transform.position + direction * distance + Vector3.up * _groundProbeHeight;
            if (!_transform.gameObject.scene.GetPhysicsScene().Raycast(origin, Vector3.down, out var hit,
                _groundProbeHeight + Mathf.Min(_groundProbeDepth, .92f), _navigationMask, QueryTriggerInteraction.Ignore))
            { return false; }
            if (hit.normal.y < .64f || hit.collider.transform.IsChildOf(_transform)) { return false; }
            if (hit.rigidbody && (!hit.rigidbody.isKinematic || hit.rigidbody.TryGetComponent<GrinderRotorContact>(out _)))
            { return false; }
            return !hit.collider.TryGetComponent<CauldronFallingTile>(out var tile) || !tile.Activated;
        }

        internal bool SafeLanding(Vector3 direction, float distance) =>
            Floor(direction, distance) && Floor(direction, distance + .38f);

        private bool Blocked(Vector3 direction, float height, float distance)
        {
            return _transform.gameObject.scene.GetPhysicsScene().Raycast(_transform.position + Vector3.up * height,
                direction, out _, distance, _navigationMask, QueryTriggerInteraction.Ignore);
        }

        internal bool HasClimbableStep(Vector3 direction)
        {
            return Blocked(direction, .64f, 1.15f) && !Blocked(direction, 1.46f, 1.15f);
        }

        internal bool ClearShot(Vector3 direction, float distance) =>
            !Blocked(direction, .82f, distance);

        internal Vector3 ResolveSafeDirection(Vector3 desired, bool preferLeft, bool allowJump, out bool jump)
        {
            jump = false;
            if (desired.sqrMagnitude < .001f) { return Vector3.zero; }
            desired.Normalize();
            var near = _edgeLookAhead * .56f;
            if (Floor(desired, near) && Floor(desired, _edgeLookAhead))
            {
                if (!Blocked(desired, .23f, _obstacleDistance)) { return desired; }
                if (allowJump && !Blocked(desired, .45f, _obstacleDistance) && SafeLanding(desired, 1.8f))
                { jump = true; return desired; }
            }
            else if (allowJump && SafeLanding(desired, 2.18f) && !Blocked(desired, .89f, 1.8f))
            {
                // Commit to a short gap only with a solid landing on the far side.
                jump = true;
                return desired;
            }
            // Try a shallow detour first. Preserve the preferred side across decision ticks.
            for (int i = 0; i < 6; i++)
            {
                var angle = (i / 2 + 1) * 43f * ((i % 2 == 0) == preferLeft ? -1 : 1);
                var candidate = Quaternion.AngleAxis(angle, Vector3.up) * desired;
                if (Floor(candidate, near) && Floor(candidate, _edgeLookAhead) &&
                    !Blocked(candidate, .23f, _obstacleDistance)) { return candidate; }
            }
            return Vector3.zero;
        }

        internal Vector3 FindThrowDirection(Vector3 facing)
        {
            // Prefer a reachable drop in front over a long turn with a struggling opponent.
            var best = facing;
            float bestCost = float.PositiveInfinity;
            for (int i = 0; i < 8; i++)
            {
                var dir = Quaternion.AngleAxis(i * 45, Vector3.up) * facing;
                if (!ClearShot(dir, 1.6f)) { continue; }
                for (float d = 1.3f; d < 5; d += .85f)
                {
                    if (Floor(dir, d)) { continue; }
                    float cost = d + (1 - Vector3.Dot(dir, facing)) * 1.2f;
                    if (cost < bestCost) { best = dir; bestCost = cost; }
                    break;
                }
            }
            return best;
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

        private static LayerMask ResolveNavigationMask(LayerMask configured)
        {
            if (configured.value != 0 && configured.value != EverythingMask) { return configured; }
            var mask = LayerMask.GetMask("Ground", "Default");
            return mask != 0 ? mask : 1;
        }
    }
}
