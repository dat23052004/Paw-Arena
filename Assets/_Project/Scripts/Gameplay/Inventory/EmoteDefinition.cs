using PawArena.Core.Inventory;
using UnityEngine;

namespace PawArena.Gameplay.Inventory
{
    public enum CatGesture { Wave, Stretch, LickPaw, NapAttack, TeaCeremony, BeamMeUp, NineLives,
        Loaf, SaltThrow, FishShred, BumperCart, BoxPeek, SuperCat, WaveRider, BoxSurprise, FlyingLeap }

    [CreateAssetMenu(fileName = "Emote", menuName = "Paw Arena/Inventory/Emote")]
    public sealed class EmoteDefinition : ItemDefinition
    {
        public CatGesture Gesture;
        [Range(.1f, 1)] public float ArmDrive = .52f;
        [Range(.25f, 1.3f)] public float Amplitude = 1;
        [Min(.04f)] public float BlendSeconds = .22f;

        [System.Serializable]
        public struct Pose
        {
            [Range(0, 1)] public float Time;
            [Tooltip("Degrees. X lifts the shoulder, Y bends the elbow, Z opens the arm outward.")]
            public Vector3 Left, Right;
            [Tooltip("Local pitch, yaw and roll in degrees.")]
            public Vector3 Chest, Head;
            [Tooltip("Additional flex in degrees, left and right.")]
            public Vector2 Knees;
        }

        [Header("Motion • normalized time, in ascending order")]
        public Pose[] Poses = System.Array.Empty<Pose>();
        [Range(0, .12f), Tooltip("Delay from the shoulders to the elbows and head in seconds.")]
        public float FollowThrough = .048f;

        // Cubic interpolation with zero velocity at a change of direction. Limiting
        // each tangent to the slower adjacent slope keeps elbows inside authored peaks.
        private static float Tangent(float a, float b) =>
            a * b <= 0 ? 0 : Mathf.Sign(a) * Mathf.Min(Mathf.Abs(a), Mathf.Abs(b));

        public Pose Sample(float time)
        {
            if (Poses == null || Poses.Length == 0) { return default; }
            int i = 0;
            while (i < Poses.Length && time > Poses[i].Time) { i++; }
            if (i == 0) { return Poses[0]; }
            if (i == Poses.Length) { return Poses[i - 1]; }
            var a = Poses[Mathf.Max(0, i - 2)];
            var b = Poses[i - 1];
            var c = Poses[i];
            var d = Poses[Mathf.Min(Poses.Length - 1, i + 1)];
            float span = Mathf.Max(.001f, c.Time - b.Time);
            float before = span / Mathf.Max(.001f, b.Time - a.Time);
            float after = span / Mathf.Max(.001f, d.Time - c.Time);
            float u = Mathf.Clamp01((time - b.Time) / span);
            float v = 1 - u;

            float Blend(float w, float x, float y, float z)
            {
                float m = Tangent((x - w) * before, y - x);
                float n = Tangent(y - x, (z - y) * after);
                return x + (y - x) * u * u * (1 + 2 * v) + u * v * (v * m - u * n);
            }
            Vector3 Curve(Vector3 w, Vector3 x, Vector3 y, Vector3 z) => new(
                Blend(w.x, x.x, y.x, z.x), Blend(w.y, x.y, y.y, z.y), Blend(w.z, x.z, y.z, z.z));

            return new Pose
            {
                Time = time,
                Left = Curve(a.Left, b.Left, c.Left, d.Left),
                Right = Curve(a.Right, b.Right, c.Right, d.Right),
                Chest = Curve(a.Chest, b.Chest, c.Chest, d.Chest),
                Head = Curve(a.Head, b.Head, c.Head, d.Head),
                Knees = Curve(a.Knees, b.Knees, c.Knees, d.Knees)
            };
        }

        [Range(0, 1.5f)] public float TailMotion = 1;
        [Range(0, 1)] public float PawTrail;

        [Header("Presentation")]
        [Min(.1f)] public float Duration = 1;
        [Range(.25f, 2)] public float Size = 1;
        public Color Primary = Color.cyan;
        public Color Highlight = Color.white;
        public SocialPresentation Media = new();
        [Tooltip("Available for testing in the Editor and development builds. Ownership is not saved.")]
        [SerializeField] private bool _previewForTesting;
        protected override bool DevelopmentPreview => _previewForTesting;

        protected override void OnValidate()
        {
            base.OnValidate();
            SetCategory(ItemCategory.Emote);
        }
    }
}
