using UnityEngine;
using UnityEngine.InputSystem;

namespace PawArena.Gameplay.Characters.PhysicsFirst
{
    /// <summary>Diagnostic input only; sends requests to the sole authority, never writes bodies.</summary>
    public sealed class PassivePrototypeControls : MonoBehaviour
    {
        [SerializeField] private CharacterSimulation _simulation;
        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || _simulation == null) { return; }
            if (keyboard.rKey.wasPressedThisFrame) { _simulation.ResetPhysicalState(Vector3.up, Quaternion.identity); }
            if (keyboard.iKey.wasPressedThisFrame) { _simulation.RequestImpulse(1, new Vector3(0, 4, 8)); }
        }
        private void OnGUI()
        {
            GUI.Label(new Rect(16, 16, 900, 80), "R06 / PHASE 02 PASSIVE FOUNDATION — NOT ACTIVE GAMEPLAY\n" +
                "R: reset + 1 m drop    I: torso impulse (8.94 N.s)\n" +
                "Colored primitives = actual physical bodies. No standing/run/jump/punch/grip yet.");
        }
#if UNITY_EDITOR
        public void Bind(CharacterSimulation simulation) { _simulation = simulation; }
#endif
    }
}
