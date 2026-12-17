using System;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Pure rotation math for child-attached, local-space, non-swapped structural joints.</summary>
    public static class JointTargetMath
    {
        public static Quaternion Frame(Vector3 axis, Vector3 secondary)
        {
            if (!CharacterRigProfile.Finite(axis) || !CharacterRigProfile.Finite(secondary) || axis.sqrMagnitude < 1e-8f)
            { throw new ArgumentException("Invalid joint axes."); }
            var x = axis.normalized;
            var y = secondary - x * Vector3.Dot(x, secondary);
            if (y.sqrMagnitude < 1e-8f) { throw new ArgumentException("Collinear joint axes."); }
            y.Normalize();
            return Quaternion.LookRotation(Vector3.Cross(x, y), y);
        }

        /// <summary>Convert desired parent-relative body rotation; never a visual bone local rotation.</summary>
        public static Quaternion ToTarget(Quaternion frame, Quaternion restRelative, Quaternion desiredRelative)
        {
            return Quaternion.Normalize(Quaternion.Inverse(frame) * Quaternion.Inverse(desiredRelative) * restRelative * frame);
        }

        /// <summary>Clamp the logical target, not the actual physical pose. Swing uses a tangent-quarter ellipse.</summary>
        public static Quaternion Clamp(Quaternion desired, Quaternion rest, Quaternion frame, Vector4 limits,
            bool hinge, float marginDegrees, out bool clamped)
        {
            if (!Finite(desired) || Quaternion.Dot(desired, desired) < 1e-8f)
            { throw new ArgumentException("Invalid desired rotation."); }
            var q = Quaternion.Normalize(Quaternion.Inverse(frame) * Quaternion.Inverse(rest) * desired * frame);
            if (q.w < 0) { q = new Quaternion(-q.x, -q.y, -q.z, -q.w); }
            var twistLength = Mathf.Sqrt(q.x * q.x + q.w * q.w);
            var twist = twistLength > 1e-6f ? new Quaternion(q.x / twistLength, 0, 0, q.w / twistLength) : Quaternion.identity;
            var swing = q * Quaternion.Inverse(twist);
            var angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(twist.x, twist.w) * Mathf.Rad2Deg);
            var margin = Mathf.Min(Mathf.Max(0, marginDegrees), (limits.y - limits.x) * .2f);
            var limitedAngle = Mathf.Clamp(angle, limits.x + margin, limits.y - margin);
            // A margin must not move a valid neutral rest pose at a one-sided hinge limit.
            limitedAngle = Mathf.Clamp(limitedAngle, Mathf.Min(0, limits.x + margin), Mathf.Max(0, limits.y - margin));
            if (angle == 0 && limits.x <= 0 && limits.y >= 0) { limitedAngle = 0; }
            Quaternion limitedSwing;
            if (hinge) { limitedSwing = Quaternion.identity; }
            else
            {
                if (swing.w < 0) { swing = new Quaternion(-swing.x, -swing.y, -swing.z, -swing.w); }
                var u = swing.y / Mathf.Max(1e-6f, 1 + swing.w);
                var v = swing.z / Mathf.Max(1e-6f, 1 + swing.w);
                var ry = Mathf.Tan(Mathf.Max(.01f, limits.z - marginDegrees) * Mathf.Deg2Rad * .25f);
                var rz = Mathf.Tan(Mathf.Max(.01f, limits.w - marginDegrees) * Mathf.Deg2Rad * .25f);
                var ellipse = Mathf.Sqrt(u * u / (ry * ry) + v * v / (rz * rz));
                if (ellipse > 1) { u /= ellipse; v /= ellipse; }
                var denominator = 1 + u * u + v * v;
                limitedSwing = new Quaternion(0, 2 * u / denominator, 2 * v / denominator, (1 - u * u - v * v) / denominator);
            }
            var result = Quaternion.Normalize(rest * frame * limitedSwing * Quaternion.AngleAxis(limitedAngle, Vector3.right) * Quaternion.Inverse(frame));
            clamped = Quaternion.Angle(result, desired) > .01f;
            return result;
        }

        /// <summary>Two unequal segments, clamped reach, explicit pole. Outputs only a virtual knee/elbow.</summary>
        public static Vector3 SolveBend(Vector3 origin, Vector3 target, Vector3 poleDirection, float upper, float lower,
            out Vector3 reachableTarget)
        {
            if (upper <= 0 || lower <= 0 || !float.IsFinite(upper + lower) ||
                !CharacterRigProfile.Finite(origin) || !CharacterRigProfile.Finite(target) || !CharacterRigProfile.Finite(poleDirection))
            { throw new ArgumentException("Invalid IK chain."); }
            var offset = target - origin;
            var direction = offset.sqrMagnitude > 1e-10f ? offset.normalized : Vector3.down;
            var distance = Mathf.Clamp(offset.magnitude, Mathf.Abs(upper - lower) + .0001f, upper + lower - .0001f);
            reachableTarget = origin + direction * distance;
            var pole = Vector3.ProjectOnPlane(poleDirection, direction);
            if (pole.sqrMagnitude < 1e-8f)
            { pole = Vector3.ProjectOnPlane(Mathf.Abs(direction.y) < .9f ? Vector3.up : Vector3.forward, direction); }
            var along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
            var height = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
            return origin + direction * along + pole.normalized * height;
        }

        /// <summary>Solves a leg using its real knee hinge, retaining the lateral hinge direction.</summary>
        public static Quaternion SolveHingedLeg(Vector3 origin, Vector3 target, Quaternion facing,
            Vector3 upper, Vector3 lower, Vector3 hingeAxis, float minimumBend, float maximumBend,
            out Quaternion kneeRotation, out Vector3 reachableTarget)
        {
            var axis = hingeAxis.normalized;
            var upperPerpendicular = Vector3.ProjectOnPlane(upper, axis);
            var lowerPerpendicular = Vector3.ProjectOnPlane(lower, axis);
            var cosine = Vector3.Dot(upperPerpendicular, lowerPerpendicular);
            var sine = Vector3.Dot(upperPerpendicular, Vector3.Cross(axis, lowerPerpendicular));
            var amplitude = Mathf.Sqrt(cosine * cosine + sine * sine);
            var offset = target - origin;
            var direction = offset.sqrMagnitude > 1e-8f ? offset.normalized : Vector3.down;
            var constant = upper.sqrMagnitude + lower.sqrMagnitude +
                2 * Vector3.Dot(upper, axis) * Vector3.Dot(lower, axis);
            var angle = Mathf.Atan2(sine, cosine) + Mathf.Acos(Mathf.Clamp(
                (offset.sqrMagnitude - constant) / Mathf.Max(1e-8f, 2 * amplitude), -1, 1));
            kneeRotation = Quaternion.AngleAxis(Mathf.Clamp(angle * Mathf.Rad2Deg, minimumBend, maximumBend), axis);
            var reach = upper + kneeRotation * lower;
            var upperRotation = Quaternion.FromToRotation(reach, direction);
            var currentAxis = Vector3.ProjectOnPlane(upperRotation * axis, direction);
            var wantedAxis = Vector3.ProjectOnPlane(facing * axis, direction);
            if (currentAxis.sqrMagnitude > 1e-8f && wantedAxis.sqrMagnitude > 1e-8f)
            { upperRotation = Quaternion.AngleAxis(Vector3.SignedAngle(currentAxis, wantedAxis, direction), direction) * upperRotation; }
            reachableTarget = origin + direction * reach.magnitude;
            return upperRotation;
        }

        public static bool Finite(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);
    }
}
