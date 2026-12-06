using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Checks the saved scene's real Update input path using queued Input System device events.</summary>
    public static class R06PlayableInputProbe
    {
        private const string Pending = "R06.PlayableInputProbe";

        /// <summary>Batch-only integration check; does not certify physical keyboard or loaded interaction stability.</summary>
        public static void RunBatch()
        {
            if (!Application.isBatchMode) { throw new InvalidOperationException("Input probe is batch-only."); }
            EditorSceneManager.OpenScene(R06PlayableBuilder.ScenePath);
            SessionState.SetBool(Pending, true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod] private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                var controls = Object.FindFirstObjectByType<PlayablePrototypeControls>();
                controls.StartCoroutine(Run(controls));
            };
        }

        private static IEnumerator Run(PlayablePrototypeControls controls)
        {
            yield return null;
            var result = new Result { revision = CharacterSimulation.RuntimeRevision };
            var originalSettings = InputSystem.settings;
            var settings = Object.Instantiate(originalSettings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var sequence = Exercise(controls, keyboard, mouse, result);
            // Catch coroutine exceptions without allowing a failed batch to remain in Play Mode indefinitely.
            while (true)
            {
                bool next;
                try { next = sequence.MoveNext(); }
                catch (Exception exception) { result.error = exception.ToString(); break; }
                if (!next) { break; }
                yield return sequence.Current;
            }
            (sequence as IDisposable)?.Dispose();
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            InputSystem.settings = originalSettings;
            Object.Destroy(settings);
            result.passed = result.error == null && result.checks.All(c => c.passed);
            Directory.CreateDirectory(R06PlayableBuilder.Evidence);
            File.WriteAllText(R06PlayableBuilder.Evidence + "/Input_Integration.json", JsonUtility.ToJson(result, true));
            Debug.Log($"Playable input integration: {result.checks.Count(c => c.passed)}/{result.checks.Count}; passed={result.passed}");
            EditorApplication.Exit(result.passed ? 0 : 1);
        }

        private static IEnumerator Exercise(PlayablePrototypeControls controls, Keyboard keyboard, Mouse mouse, Result result)
        {
            var player = controls.Player; var target = controls.Target;
            var wait = new WaitForSeconds(.12f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(2);
            var spawn = player.PelvisPosition;
            Check(result, "Saved controls enabled", controls.enabled && player.MotionActive, "No direct simulation requests in this check.");

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(2);
            var travelled = player.PelvisPosition.z - spawn.z;
            Check(result, "W moves the dynamic character", travelled > .5f && player.Motion.State == ProceduralMotion.MotionState.Run, $"Forward travel {travelled:F3}m");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.8f);
            Check(result, "Key release stops running", player.Motion.State == ProceduralMotion.MotionState.Idle, player.Motion.State.ToString());

            var jumps = player.Motion.AcceptedJumps;
            var startHeight = player.Motion.CenterOfMass.y;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return new WaitForSeconds(.24f);
            Check(result, "Space produces one physical jump", player.Motion.AcceptedJumps == jumps + 1 && player.Motion.CenterOfMass.y > startHeight + .1f,
                $"Count {player.Motion.AcceptedJumps - jumps}; rise {player.Motion.CenterOfMass.y - startHeight:F3}m");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(1.2f);

            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            yield return wait;
            Check(result, "Left mouse starts only left punch", player.Arm(0).State == ArmActionState.Phase.PunchWindup && player.Arm(1).State == ArmActionState.Phase.Relaxed,
                player.Arm(0).State + "/" + player.Arm(1).State);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(1.3f);
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            yield return wait;
            Check(result, "Right mouse starts only right punch", player.Arm(1).State == ArmActionState.Phase.PunchWindup && player.Arm(0).State == ArmActionState.Phase.Relaxed,
                player.Arm(0).State + "/" + player.Arm(1).State);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(1.3f);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
            yield return wait;
            Check(result, "Q reaches with left hand only", player.Arm(0).State == ArmActionState.Phase.GrabReach && player.Arm(1).State == ArmActionState.Phase.Relaxed,
                player.Arm(0).State + "/" + player.Arm(1).State);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q, Key.E));
            yield return wait;
            Check(result, "Q and E reach independently together", player.Arm(0).State == ArmActionState.Phase.GrabReach && player.Arm(1).State == ArmActionState.Phase.GrabReach,
                "Reach is not proof of contact or grip.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.6f);
            Check(result, "Q and E release returns both hands", player.Arm(0).State == ArmActionState.Phase.Relaxed && player.Arm(1).State == ArmActionState.Phase.Relaxed,
                player.Arm(0).State + "/" + player.Arm(1).State);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F5));
            yield return wait;
            Check(result, "F5 knocks target out", target.BodyCondition == BodyInterruptionState.Phase.Knockout, target.BodyCondition.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F3));
            yield return wait;
            Check(result, "F3 restores target active", target.BodyCondition == BodyInterruptionState.Phase.Active, target.BodyCondition.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F4));
            yield return wait;
            Check(result, "F4 stuns target", target.BodyCondition == BodyInterruptionState.Phase.Stunned, target.BodyCondition.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return new WaitForSeconds(.8f);
            Check(result, "R restores both actors and spawn", target.BodyCondition == BodyInterruptionState.Phase.Active && player.BodyCondition == BodyInterruptionState.Phase.Active &&
                Vector3.ProjectOnPlane(player.PelvisPosition - spawn, Vector3.up).magnitude < .1f, $"Player reset distance {Vector3.ProjectOnPlane(player.PelvisPosition - spawn, Vector3.up).magnitude:F3}m");

            var skin = player.GetComponentInChildren<SkinnedMeshRenderer>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
            yield return wait;
            Check(result, "F2 shows physics primitives", !skin.enabled && player.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled), "Mesh visibility and primitive renderers checked.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return wait;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F2));
            yield return wait;
            Check(result, "F2 restores character mesh", skin.enabled, "Character mesh restored.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
            yield return wait;
            Check(result, "P removes active control", !player.MotionActive, player.Motion.State.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return wait;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.P));
            yield return wait;
            Check(result, "P restores active control", player.MotionActive, player.Motion.State.ToString());
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return new WaitForSeconds(.8f);
            var targetStart = target.PelvisPosition;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F6));
            yield return new WaitForSeconds(1.2f);
            Check(result, "F6 makes target resist by moving", Vector3.ProjectOnPlane(target.PelvisPosition - targetStart, Vector3.up).magnitude > .15f,
                $"Target travel {Vector3.ProjectOnPlane(target.PelvisPosition - targetStart, Vector3.up).magnitude:F3}m");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return wait;
            Check(result, "Reset leaves no latched physics fault", !player.PhysicsFaulted && !target.PhysicsFaulted, "Loaded drag/lift is outside this check.");
        }

        private static void Check(Result result, string name, bool passed, string detail)
        { result.checks.Add(new CheckResult { name = name, passed = passed, detail = detail }); }

        [Serializable] private sealed class Result
        {
            public string revision, error;
            public string scope = "Queued synthetic Input System keyboard/mouse events through enabled PlayablePrototypeControls.Update in saved-scene automatic Play Mode. Not physical keyboard verification, contact-hit proof, or loaded lift acceptance.";
            public bool passed;
            public List<CheckResult> checks = new();
        }
        [Serializable] private sealed class CheckResult { public string name, detail; public bool passed; }
    }
}
