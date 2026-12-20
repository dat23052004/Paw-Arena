using PawArena.Core.Inventory;
using UnityEngine;

namespace PawArena.Gameplay.Inventory
{
    public enum EffectStyle { Confetti, Fireworks, DizzyStars, DustPuffs, Sparks, Poof, PawPrints, FishBones,
        GoldRain, RainbowBurst, CloseEncounter, BirdFlock, Petrified, GoneBatty, CrimsonBloom, DraggedUnder,
        Explosion, Shattered, SkullMark, Bullseye, RaijinsClaw, SparkleSteps, CometTrail, RainbowTrail, SakuraTrail }

    /// <summary>
    /// Extends inventory metadata with the gameplay event that triggers an effect.
    /// </summary>
    [CreateAssetMenu(fileName = "EffectDefinition", menuName = "Paw Arena/Inventory/Effect")]
    public sealed class EffectDefinition : ItemDefinition
    {
        [SerializeField] private EffectTriggerType _triggerType = EffectTriggerType.Hit;

        public EffectStyle Style;

        [Header("Presentation")]
        [Min(.1f)] public float Duration = 1;
        [Range(.25f, 2)] public float Size = 1;
        public Color Primary = Color.cyan;
        public Color Highlight = Color.white;
        public SocialPresentation Media = new();
        [Tooltip("Available for testing in the Editor and development builds. Ownership is not saved.")]
        [SerializeField] private bool _previewForTesting;
        protected override bool DevelopmentPreview => _previewForTesting && UnlockType != UnlockType.Default;

        /// <summary>
        /// Gets the event that should play this effect.
        /// </summary>
        public EffectTriggerType TriggerType => _triggerType;

        protected override void OnValidate()
        {
            base.OnValidate();
            SetCategory(ItemCategory.Effect);
        }
    }
}
