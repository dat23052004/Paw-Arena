using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    // Assets are shared by players, bots and Inventory. Per-use state belongs to the actor.
    public abstract class CatAbilityTuning : ScriptableObject
    {
        public abstract CatCombatAbility Ability { get; }
        [Header("Timing (seconds)")]
        [Min(0)] public float Cooldown;
        [Tooltip("Action lock. For instant Catnip this controls the breath animation only.")]
        [Min(.01f)] public float CastSeconds;
        public virtual float Duration => 0;
        public virtual float ActionSeconds => CastSeconds;

        public AbilityCue Effects = new();
        public AbilityPresentation Presentation = new();
    }

    [System.Serializable]
    public sealed class AbilityPresentation
    {
        [Header("Animation accents")]
        [Range(0, 1.5f)] public float Motion = 1;
        [Range(0, 1.5f)] public float FollowThrough = 1;
        [Header("Signature effects")]
        public bool Enabled = true;
        [ColorUsage(true, true)] public Color Primary = Color.cyan;
        [ColorUsage(true, true)] public Color Highlight = Color.white;
        [Range(.25f, 2)] public float Scale = 1;
        [Range(.25f, 2)] public float Stroke = 1;
        [Min(.05f)] public float BurstSeconds = .45f;
        [Range(0, 3)] public float Spin = 1;
        [Range(0, 1)] public float Opacity = 1;
    }

    [System.Serializable]
    public sealed class AbilityCue
    {
        [Range(0, 24)] public int Count = 9;
        public Color Tint = Color.white;
        public Color TintEnd = Color.white;
        public Vector3 Size = new(.095f, .03f, .18f);
        [Min(.01f)] public float Life = .21f;
        [Min(.001f)] public float FadeSeconds = 1f / 9;
        [Range(0, 360)] public float Arc = 360;
        public float Height;
        public float Radius = .32f;
        [Tooltip("Metres per second. For Stomp this multiplies the wave speed needed to reach the damage radius.")]
        public float Speed = 1.6f;
        public float Rise = .65f;
        public float RiseVariation;
        public float PitchDegrees;
        public float SpinStep;
        [Tooltip("Played at release. Leave empty for a silent ability.")]
        public AudioClip Sound;
        [Range(0, 1)] public float Volume = .26f;
        [Range(0, 1)] public float SpatialBlend = .85f;
        [Min(.01f)] public float Near = 3;
        [Min(.01f)] public float Far = 16;
    }

    public abstract class PoseAbilityTuning : CatAbilityTuning
    {
        [Header("Active ragdoll")]
        [Range(0, 1)] public float ArmDrive = .27f;
        [Range(0, .99f)] public float ArmFadeStart = .8f;
        [Range(0, 1)] public float HeadCounter = .65f;
        [Range(0, 1)] public float LegFlex = .5f;
        public float LegSpread = 3;
        [Min(.001f)] public float FadeOut = .14f;
    }

    public abstract class TravelAbilityTuning : PoseAbilityTuning
    {
        [Header("Launch")]
        [Min(0)] public float Windup;
        [Tooltip("Initial horizontal speed in m/s. Friction and contacts can shorten the burst.")]
        [Min(0)] public float Power;
        [Tooltip("Maximum travel before braking, in metres.")]
        [Min(.01f)] public float Range;
        [Min(0)] public float BrakeMargin;
        [Min(.01f)] public float TravelSeconds;
        public override float Duration => TravelSeconds;
        public override float ActionSeconds => Mathf.Max(CastSeconds, Windup + TravelSeconds);

        [Header("Lobby test only")]
        public bool LongRangeInLobby = true;
        [Min(.1f)] public float LobbyRangeScale = 1;
        [Min(.1f)] public float LobbySpeedScale = 1;
        [Min(.1f)] public float LobbyTimeScale = 1;

        [Header("Travel streaks")]
        public bool ShowTrail;
        public bool TrailInLobby = true;
        public Color TrailTint = Color.white;
        public Vector3 TrailSize = new(.045f, .045f, .65f);
        [Min(.001f)] public float TrailSpacing = .42f;
        [Min(.01f)] public float TrailLife = .12f;
        public float TrailWidth = .32f;
        public float TrailHeight;
    }
}
