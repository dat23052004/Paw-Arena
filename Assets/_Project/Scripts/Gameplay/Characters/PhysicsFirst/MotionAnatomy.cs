using System;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Resolve semantic roles once; the serialized tree is side-interleaved, not grouped by limb kind.</summary>
    public sealed class MotionAnatomy
    {
        public readonly int[] UpperArm = new int[2], LowerArm = new int[2], Hand = new int[2];
        public readonly int[] Hip = new int[2], Knee = new int[2], Foot = new int[2];
        public readonly bool[] IsLeg = new bool[15];
        public MotionAnatomy(CharacterRigProfile rig)
        {
            if (rig.Bodies.Count != 15 || rig.Bodies[0].Id != "Pelvis" || rig.Bodies[1].Id != "UpperTorso" || rig.Bodies[2].Id != "Head")
            { throw new ArgumentException("Unsupported central body layout."); }
            for (var side = 0; side < 2; side++)
            {
                var prefix = side == 0 ? "Left" : "Right";
                UpperArm[side] = Find(rig, prefix + "UpperArm"); LowerArm[side] = Find(rig, prefix + "LowerArm"); Hand[side] = Find(rig, prefix + "Hand");
                Hip[side] = Find(rig, prefix + "UpperLeg"); Knee[side] = Find(rig, prefix + "LowerLeg"); Foot[side] = Find(rig, prefix + "Foot");
                if (rig.Bodies[UpperArm[side]].Parent != 1 || rig.Bodies[LowerArm[side]].Parent != UpperArm[side] || rig.Bodies[Hand[side]].Parent != LowerArm[side] ||
                    rig.Bodies[Hip[side]].Parent != 0 || rig.Bodies[Knee[side]].Parent != Hip[side] || rig.Bodies[Foot[side]].Parent != Knee[side])
                { throw new ArgumentException("Invalid semantic limb chain: " + prefix); }
                IsLeg[Hip[side]] = IsLeg[Knee[side]] = IsLeg[Foot[side]] = true;
            }
        }
        private static int Find(CharacterRigProfile rig, string id)
        {
            for (var i = 0; i < rig.Bodies.Count; i++) { if (rig.Bodies[i].Id == id) { return i; } }
            throw new ArgumentException("Missing physical body: " + id);
        }
    }
}
