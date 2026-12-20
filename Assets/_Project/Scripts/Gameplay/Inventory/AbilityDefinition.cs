using PawArena.Core.Inventory;
using UnityEngine;
using PawArena.Gameplay.Combat;

namespace PawArena.Gameplay.Inventory
{
    /// <summary>
    /// Extends inventory metadata with active ability timing and targeting data.
    /// </summary>
    [CreateAssetMenu(fileName = "AbilityDefinition", menuName = "Paw Arena/Inventory/Ability")]
    public sealed class AbilityDefinition : ItemDefinition
    {
        [Header("Ability")]
        [SerializeField] private CatCombatSettings _combat;
        public CatAbilityTuning Tuning => _combat != null && AbilityRoster.TryResolve(ItemId, out var skill)
            ? _combat.Ability(skill) : null;
        [SerializeField] private AbilityTargetingMode _targetingMode = AbilityTargetingMode.Self;
        [SerializeField, Min(1)] private int _balanceVersion = 1;

        /// <summary>
        /// Gets the shared combat cooldown duration.
        /// </summary>
        public float CooldownSeconds => Tuning?.Cooldown ?? 0;

        /// <summary>
        /// Gets the configured active effect duration.
        /// </summary>
        public float DurationSeconds => Tuning?.Duration ?? 0;

        /// <summary>
        /// Gets the targeting mode.
        /// </summary>
        public AbilityTargetingMode TargetingMode => _targetingMode;

        /// <summary>
        /// Gets the balance revision for analytics and migrations.
        /// </summary>
        public int BalanceVersion => _balanceVersion;

        protected override void OnValidate()
        {
            base.OnValidate();
            SetCategory(ItemCategory.Ability);
            _balanceVersion = Mathf.Max(1, _balanceVersion);
        }
    }
}
