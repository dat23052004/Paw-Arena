using UnityEngine;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Opt-in prototype interaction identity. Generation prevents stale contacts across pooling.</summary>
    [DisallowMultipleComponent]
    public sealed class PhysicalGrabbable : MonoBehaviour
    {
        public uint Generation { get; private set; }
        private void OnEnable() { Generation++; }
    }
}
