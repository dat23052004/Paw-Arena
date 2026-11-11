using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    /// <summary>Environment objects that can react to a combat hit without being a character.</summary>
    public interface ICombatImpactReceiver
    {
        /// <summary>Receives one resolved hit with a world-space contact and impulse.</summary>
        void ApplyImpact(Vector3 worldPoint, Vector3 impulse, float damage);
    }
}
