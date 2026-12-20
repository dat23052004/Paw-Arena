using PawArena.Gameplay.Combat;
using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    public sealed partial class CharacterSimulation
    {
        private void ApplyGesture(CatCosmetics social)
        {
            var emote = social.Emote;
            if (emote.Poses == null || emote.Poses.Length == 0) { return; }
            var pose = social.SampleGesture(out float weight);
            RotateGoal(1, Quaternion.Euler(pose.Chest * weight));
            RotateGoal(2, Quaternion.Euler(pose.Head * weight));

            for (int side = 0; side < 2; side++)
            {
                var arm = side == 0 ? pose.Left : pose.Right;
                int upper = _motionAnatomy.UpperArm[side], lower = _motionAnatomy.LowerArm[side];
                var bind = _profile.Bodies[lower].Position - _profile.Bodies[upper].Position;
                var direction = Quaternion.Euler(-arm.x, 0, 0) *
                    (Quaternion.Euler(0, 0, side == 0 ? -arm.z : arm.z) * Vector3.down);
                PoseGoal(upper, Quaternion.FromToRotation(bind, direction), weight);
                PoseGoal(lower, Quaternion.AngleAxis(arm.y, _profile.Bodies[lower].Axis), weight);

                // Split a small knee dip between hip and ankle to keep the sole level.
                // Retain the balancing targets already computed for the current floor.
                float flex = Mathf.Clamp(pose.Knees[side], 0, 24) * weight;
                if (flex <= .01f) { continue; }
                int knee = _motionAnatomy.Knee[side];
                var counter = Quaternion.Euler(-.5f * flex, 0, 0);
                RotateGoal(_motionAnatomy.Hip[side], counter);
                RotateGoal(knee, Quaternion.AngleAxis(flex, _profile.Bodies[knee].Axis));
                RotateGoal(_motionAnatomy.Foot[side], counter);
            }
        }
    }
}
