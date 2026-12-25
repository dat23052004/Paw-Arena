using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Shared combat balance. Runtime components copy state and never mutate this asset.</summary>
    [CreateAssetMenu(fileName = "CatCombat", menuName = "Paw Arena/Combat/Cat Combat Settings")]
    public sealed class CatCombatSettings : ScriptableObject
    {
        [Header("Health / recovery")]
        [SerializeField, Min(1)] private float _maxHealth = 100;
        [SerializeField, Min(.02f)] private float _hitStunSeconds = .1f;
        [SerializeField, Min(.1f)] private float _knockoutSeconds = 1.8f;
        [SerializeField, Min(0)] private float _hitImmunitySeconds = .05f;
        [SerializeField] private float _ringOutY = -3;

        [Header("Punch")]
        [SerializeField, Min(0)] private float _punchDamage = 6;
        [SerializeField, Min(0)] private float _punchImpulse = 2.6f;
        [SerializeField, Min(0)] private float _punchLiftImpulse = .35f;

        [Header("Grab stamina")]
        [SerializeField, Min(.25f)] private float _gripHoldSeconds = 8f;
        [SerializeField, Min(.25f)] private float _gripLiftSeconds = 6f;
        [SerializeField, Min(.1f)] private float _gripRefillSeconds = 1.8f;
        [SerializeField, Range(.1f, 1f)] private float _gripRestartFraction = .35f;

        [Header("Grab / throw")]
        [SerializeField, Range(.5f, 1)] private float _carrySpeedScale = .8f;
        [SerializeField, Range(1, 2)] private float _carryDriveScale = 1.4f;
        [SerializeField, Range(2, 12)] private int _strugglePresses = 6;
        [SerializeField, Min(.2f)] private float _struggleResetSeconds = .85f;
        [SerializeField, Min(0)] private float _escapeGraceSeconds = .85f;
        [SerializeField, Min(.1f)] private float _throwImpulse = 6;

        [Header("Abilities")]
        [SerializeField] private Material _abilityInk;
        public Material AbilityInk => _abilityInk;
        [SerializeField] private DashTuning _dash;
        public DashTuning Dash => _dash;
        [SerializeField] private PounceTuning _pounce;
        public PounceTuning Pounce => _pounce;
        [SerializeField] private HissTuning _hiss;
        public HissTuning Hiss => _hiss;
        [SerializeField] private AnchorTuning _anchor;
        public AnchorTuning Anchor => _anchor;
        [SerializeField] private StompTuning _stomp;
        public StompTuning Stomp => _stomp;
        [SerializeField] private CatnipTuning _catnip;
        public CatnipTuning Catnip => _catnip;
        [SerializeField] private FluffUpTuning _fluffUp;
        public FluffUpTuning FluffUp => _fluffUp;
        [SerializeField] private HairballTuning _hairball;
        public HairballTuning Hairball => _hairball;
        [SerializeField] private NineLivesTuning _nineLives;
        public NineLivesTuning NineLives => _nineLives;
        [SerializeField] private SharkAttackTuning _sharkAttack;
        public SharkAttackTuning SharkAttack => _sharkAttack;
        [SerializeField] private WindShurikensTuning _windShurikens;
        public WindShurikensTuning WindShurikens => _windShurikens;

        [SerializeField] private CandyHookTuning _candyHook;
        [SerializeField] private NoelAbilityTuning _snowballCannon;
        [SerializeField] private NoelAbilityTuning _frostBreath;
        [SerializeField] private NoelAbilityTuning _bassDrop;
        public float MaxHealth => _maxHealth;
        public float HitStunSeconds => _hitStunSeconds;
        public float KnockoutSeconds => _knockoutSeconds;
        public float HitImmunitySeconds => _hitImmunitySeconds;
        public float RingOutY => _ringOutY;
        public float PunchDamage => _punchDamage;
        public float PunchImpulse => _punchImpulse;
        public float PunchLiftImpulse => _punchLiftImpulse;
        public float GripHoldSeconds => Mathf.Max(.25f, _gripHoldSeconds);
        public float GripLiftSeconds => Mathf.Max(.25f, _gripLiftSeconds);
        public float GripRefillSeconds => Mathf.Max(.1f, _gripRefillSeconds);
        public float GripRestartFraction => _gripRestartFraction;
        public float CarrySpeedScale => _carrySpeedScale;
        public float CarryDriveScale => _carryDriveScale;
        public int StrugglePresses => _strugglePresses;
        public float StruggleResetSeconds => _struggleResetSeconds;
        public float EscapeGraceSeconds => _escapeGraceSeconds;
        public float ThrowImpulse => _throwImpulse;

        public CatAbilityTuning Ability(CatCombatAbility ability) => ability switch
        {
            CatCombatAbility.Dash => _dash,
            CatCombatAbility.NineLives => _nineLives,
            CatCombatAbility.Hiss => _hiss,
            CatCombatAbility.Pounce => _pounce,
            CatCombatAbility.Anchor => _anchor,
            CatCombatAbility.Stomp => _stomp,
            CatCombatAbility.Catnip => _catnip,
            CatCombatAbility.FluffUp => _fluffUp,
            CatCombatAbility.Hairball => _hairball,
            CatCombatAbility.CandyHook => _candyHook,
            CatCombatAbility.SnowballCannon => _snowballCannon,
            CatCombatAbility.FrostBreath => _frostBreath,
            CatCombatAbility.BassDrop => _bassDrop,
            CatCombatAbility.SharkAttack => _sharkAttack,
            CatCombatAbility.WindShurikens => _windShurikens,
            _ => null
        };
    }
}
