using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Actual PhysX whole-rig P02 validation. Failed runs are never replaced or reclassified.</summary>
    public static class R06PassiveValidation
    {
        private const string Pending = "R06P02.Pending";
        public static float StepDuration => Environment.GetCommandLineArgs().Contains("-r06Fixed100") ? .01f : .02f;
        [Serializable] public sealed class Metric
        {
            public string scenario; public bool passed, collisionPolicyPassed, effectiveSettingsPassed; public int samples, nonfinite, persistentPenetrations, worstAnchorStep, effectiveSolverIterations, effectiveVelocityIterations;
            public float bindAnchor, maxAnchor, settledAnchor, maxPenetration, settledPenetration, maxSpeed, maxAngularSpeed;
            public float energyFirstHalf, energyLastHalf, maxHingeLimitViolationDegrees;
            public float settledHingeLimitViolationDegrees, maxLockedSwingDegrees, settledLockedSwingDegrees;
            public float maxAllJointTwistViolationDegrees, settledAllJointTwistViolationDegrees;
            public string worstAllJointTwistJoint, worstLockedSwingJoint;
            public int worstAllJointTwistStep, worstLockedSwingStep;
            public string worstHingeJoint; public int worstHingeStep;
            public string worstAnchorJoint, worstPenetrationPair, persistentPairs, traceFile;
        }
        [Serializable] public sealed class Results
        {
            public string run, unity, profileHash, scope, builderRevision, runtimeRevision; public float step = .02f; public Vector3 gravity;
            public bool allPassed, lifecyclePassed; public int lifecycleCycles; public Metric[] scenarios;
        }
        [Serializable] private sealed class Inventory
        { public string unity, profileHash; public int dynamicBodies, joints, colliders, expectedEnabledPairs, expectedIgnoredPairs; public float mass, bindAnchor; public BodyRecord[] bodies; public bool valid; }
        [Serializable] private sealed class BodyRecord
        { public string id, parent, shape; public int prefabLoadSolverIterations, prefabLoadVelocityIterations; public float mass, connectedMassRatio; public Vector3 centerOfMass, inertiaTensor, anchor, connectedAnchor, axis, secondaryAxis; public Quaternion inertiaRotation; }
        [Serializable] private sealed class RuntimeBodyState
        { public string id; public Vector3 position, centerOfMass, inertia, velocity, angularVelocity; public Quaternion rotation, inertiaRotation; }
        [Serializable] private sealed class RuntimeState
        { public string scenario; public int step; public RuntimeBodyState[] bodies; }

        public static void BuildAndRunBatch()
        {
            R06PhysicsRigBuilder.Build();
            ValidateEditMode();
            R06PhysicsFitReview.Render();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
        }

        public static void BuildAndRunSolverCandidate()
        {
            var profile = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath);
            R06PhysicsRigBuilder.Write("Profile_" + profile.Fingerprint + ".json", profile);
            Undo.RecordObject(profile, "P02 restore measured baseline for contact isolation");
            profile.SetSolverAuthoring(24, 8, "P02-fit01-solver24-8-baselineRestored", true);
            profile.SetSafetyAuthoring(50, 10, .005f);
            EditorUtility.SetDirty(profile); AssetDatabase.SaveAssets();
            BuildAndRunBatch();
        }

        [InitializeOnLoadMethod]
        private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) { return; }
                SessionState.SetBool(Pending, false);
                try
                {
                    if (Environment.GetCommandLineArgs().Contains("-r06ContactIsolation"))
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
                        foreach (var diagnostic in new[] { "HandImpulse", "HandImpulseNoContacts", "HandImpulseLow", "HandImpulseNoContactsLow" })
                        { R06PhysicsRigBuilder.Write("Diagnostic_" + diagnostic + ".json", Test(prefab, diagnostic)); }
                        EditorApplication.Exit(0); return;
                    }
                    ProbeLimitConvention(); Run();
                    var results = JsonUtility.FromJson<Results>(File.ReadAllText(R06PhysicsRigBuilder.Output + "/Passive_Ragdoll_Test_Results.json"));
                    R06AutomaticPassiveProbe.Start(results.allPassed);
                }
                catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
            };
        }

        public static void ValidateEditMode()
        {
            var root = PrefabUtility.LoadPrefabContents(R06PhysicsRigBuilder.PrefabPath);
            try
            {
                var sim = root.GetComponent<CharacterSimulation>(); var profile = sim.Profile;
                var bodies = root.GetComponentsInChildren<Rigidbody>(); var joints = root.GetComponentsInChildren<ConfigurableJoint>();
                var result = new Inventory { unity = Application.unityVersion, profileHash = profile.Fingerprint,
                    dynamicBodies = bodies.Count(b => !b.isKinematic), joints = joints.Length, colliders = root.GetComponentsInChildren<Collider>().Length,
                    mass = bodies.Sum(b => b.mass), bindAnchor = sim.MeasureAnchorError(), expectedEnabledPairs = 91, expectedIgnoredPairs = 14 };
                var records = new List<BodyRecord>();
                foreach (var body in bodies)
                {
                    var joint = body.GetComponent<ConfigurableJoint>();
                    records.Add(new BodyRecord { id = body.name, parent = joint == null ? "" : joint.connectedBody.name,
                        prefabLoadSolverIterations = body.solverIterations, prefabLoadVelocityIterations = body.solverVelocityIterations,
                        mass = body.mass, shape = body.GetComponentInChildren<Collider>().GetType().Name,
                        centerOfMass = body.centerOfMass, inertiaTensor = body.inertiaTensor, inertiaRotation = body.inertiaTensorRotation,
                        connectedMassRatio = joint == null ? 0 : Mathf.Max(body.mass, joint.connectedBody.mass) / Mathf.Min(body.mass, joint.connectedBody.mass),
                        anchor = joint == null ? Vector3.zero : joint.anchor, connectedAnchor = joint == null ? Vector3.zero : joint.connectedAnchor,
                        axis = joint == null ? Vector3.zero : joint.axis, secondaryAxis = joint == null ? Vector3.zero : joint.secondaryAxis });
                }
                result.bodies = records.ToArray();
                result.valid = result.dynamicBodies == 15 && result.joints == 14 && result.colliders == 15 && Mathf.Abs(result.mass - 12) < .001f &&
                    result.bindAnchor <= .0001f && joints.All(j => j.connectedBody != null && !j.configuredInWorldSpace && !j.swapBodies &&
                    !j.autoConfigureConnectedAnchor && j.projectionMode == JointProjectionMode.None && j.slerpDrive.maximumForce == 0 &&
                    j.angularXDrive.maximumForce == 0 && Mathf.Abs(Vector3.Dot(j.axis, j.secondaryAxis)) < .001f);
                R06PhysicsRigBuilder.Write("Physics_Body_And_Joint_Inventory.json", result);
                if (!result.valid) { throw new InvalidOperationException("P02 static rig gate failed."); }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath);
            var scenarios = new[] { "NeutralRelease", "RelaxedRelease", "FlatFall", "SideFall", "BackFall", "ForwardFall", "Drop1m",
                "WallImpact", "PelvisImpulse", "TorsoImpulse", "HandImpulse", "HeadImpulse", "GroundCompression", "LimbContact", "SequentialImpacts", "TwoRagdolls", "ResetAfterFall", "NoGravityInitialization" };
            var results = new Results { run = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"), unity = Application.unityVersion,
                profileHash = prefab.GetComponent<CharacterSimulation>().Profile.Fingerprint, gravity = Physics.gravity, builderRevision = R06PhysicsRigBuilder.Revision, runtimeRevision = CharacterSimulation.RuntimeRevision,
                step = StepDuration,
                scope = "Whole 15-body rig; PlayMode local PhysicsScene manually stepped at " + (1 / StepDuration) + " Hz, not automatic gameplay or visual/corrective acceptance." };
            var tests = new List<Metric>();
            foreach (var scenario in scenarios) { tests.Add(Test(prefab, scenario)); }
            results.scenarios = tests.ToArray(); results.lifecyclePassed = Lifecycle(prefab); results.lifecycleCycles = 100;
            results.allPassed = tests.All(t => t.passed) && results.lifecyclePassed;
            R06PhysicsRigBuilder.Write("Passive_Ragdoll_" + results.run + ".json", results);
            R06PhysicsRigBuilder.Write("Passive_Ragdoll_Test_Results.json", results);
            Debug.Log("P02 actual physics: " + tests.Count(t => t.passed) + "/" + tests.Count + "; lifecycle=" + results.lifecyclePassed);
        }

        [Serializable] private sealed class LimitProbe
        { public string purpose = "Isolated convention diagnostic only; kinematic parent is NOT a character configuration"; public float positiveTorqueAngle, negativeTorqueAngle; }

        private static void ProbeLimitConvention()
        {
            var result = new LimitProbe();
            foreach (var sign in new[] { 1f, -1f })
            {
                var scene = SceneManager.CreateScene("LimitSignProbe_" + sign, new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                var parent = new GameObject("ProbeParent"); SceneManager.MoveGameObjectToScene(parent, scene);
                var p = parent.AddComponent<Rigidbody>(); p.isKinematic = true;
                var child = new GameObject("ProbeChild"); SceneManager.MoveGameObjectToScene(child, scene);
                child.AddComponent<SphereCollider>().radius = .1f;
                var b = child.AddComponent<Rigidbody>(); b.useGravity = false; b.angularDamping = 1;
                Physics.SyncTransforms();
                var j = child.AddComponent<ConfigurableJoint>(); j.connectedBody = p; j.autoConfigureConnectedAnchor = false;
                j.anchor = j.connectedAnchor = Vector3.zero;
                j.axis = Vector3.right; j.secondaryAxis = Vector3.up;
                j.xMotion = j.yMotion = j.zMotion = ConfigurableJointMotion.Locked;
                j.angularXMotion = ConfigurableJointMotion.Limited; j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
                j.lowAngularXLimit = new SoftJointLimit { limit = 0 }; j.highAngularXLimit = new SoftJointLimit { limit = 105 };
                for (var i = 0; i < 300; i++) { b.AddTorque(Vector3.right * sign * .01f); scene.GetPhysicsScene().Simulate(.02f); }
                var q = b.rotation;
                var angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg);
                if (sign > 0) { result.positiveTorqueAngle = angle; } else { result.negativeTorqueAngle = angle; }
                Object.DestroyImmediate(child); Object.DestroyImmediate(parent); SceneManager.UnloadSceneAsync(scene);
            }
            R06PhysicsRigBuilder.Write("Joint_Limit_Sign_Probe.json", result);
        }

        public static Metric Test(GameObject prefab, string name, Action<CharacterSimulation> configure = null, string eventDirectory = null,
            Action<CharacterSimulation, int> beforeStep = null)
        {
            // UnloadSceneAsync completes after the synchronous sweep yields; repeated variants need unique scenes.
            var scene = SceneManager.CreateScene("P02_" + name + "_" + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
            var sim = root.GetComponent<CharacterSimulation>();
            var floor = new GameObject("Ground"); SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0, -.25f, 0); var ground = floor.AddComponent<BoxCollider>(); ground.size = new Vector3(40, .5f, 40);
            var colliders = new List<Collider>(root.GetComponentsInChildren<Collider>()) { ground };
            var simulations = new List<CharacterSimulation> { sim };
            var rotation = name.StartsWith("SideFall") ? Quaternion.Euler(0, 0, 80) : name == "BackFall" ? Quaternion.Euler(-80, 0, 0) :
                name == "ForwardFall" || name == "FlatFall" ? Quaternion.Euler(80, 0, 0) : Quaternion.identity;
            var offset = name.Contains("Fall") ? Vector3.up * 1.5f : Vector3.up * .05f;
            if (name == "GroundCompression") { offset = Vector3.down * .03f; }
            sim.ResetPhysicalState(offset, rotation);
            if (name.StartsWith("Drop1m"))
            {
                var lowestPoint = root.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
                sim.ResetPhysicalState(offset + Vector3.up * (1 - lowestPoint), rotation);
            }
            if (name == "WallImpact")
            {
                var wall = new GameObject("Wall"); SceneManager.MoveGameObjectToScene(wall, scene); wall.transform.position = new Vector3(0, 1, .7f);
                var box = wall.AddComponent<BoxCollider>(); box.size = new Vector3(5, 3, .2f); colliders.Add(box);
            }
            if (name == "TwoRagdolls")
            {
                var other = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(other, scene);
                var second = other.GetComponent<CharacterSimulation>(); simulations.Add(second);
                second.ResetPhysicalState(new Vector3(0, 2.5f, 0), Quaternion.Euler(0, 0, 80));
                colliders.AddRange(other.GetComponentsInChildren<Collider>());
            }
            var bodies = simulations.SelectMany(s => s.GetComponentsInChildren<Rigidbody>()).ToArray();
            var joints = simulations.SelectMany(s => s.GetComponentsInChildren<ConfigurableJoint>()).ToArray();
            foreach (var b in bodies) { b.interpolation = RigidbodyInterpolation.None; if (name == "NoGravityInitialization") { b.useGravity = false; } }
            foreach (var body in bodies)
            {
                if (name.Contains("NoContacts")) { body.detectCollisions = false; body.useGravity = false; }
                if (name.EndsWith("SweepCCD")) { body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; }
                if (name.EndsWith("Discrete")) { body.collisionDetectionMode = CollisionDetectionMode.Discrete; }
            }
            // Diagnostic released poses change only a disposable fixture before simulation, not authoring/rest skeleton.
            if (name == "RelaxedRelease" || name == "LimbContact") { FoldFixture(sim, name == "RelaxedRelease"); }
            foreach (var simulation in simulations) { configure?.Invoke(simulation); }
            Physics.SyncTransforms();
            var metric = new Metric { scenario = name, bindAnchor = simulations.Max(s => s.MeasureAnchorError()),
                collisionPolicyPassed = simulations.All(ValidateCollisionPolicy), persistentPairs = "",
                effectiveSolverIterations = bodies[0].solverIterations, effectiveVelocityIterations = bodies[0].solverVelocityIterations,
                effectiveSettingsPassed = bodies.All(b => b.solverIterations == sim.Profile.SolverIterations && b.solverVelocityIterations == sim.Profile.SolverVelocityIterations) };
            var pairs = new List<(Collider a, Collider b)>();
            for (var a = 0; a < colliders.Count; a++)
            for (var b = a + 1; b < colliders.Count; b++)
            {
                if (colliders[a].attachedRigidbody == null && colliders[b].attachedRigidbody == null || Physics.GetIgnoreCollision(colliders[a], colliders[b])) { continue; }
                pairs.Add((colliders[a], colliders[b]));
            }
            var durations = new int[pairs.Count];
            var sampleCount = Mathf.RoundToInt(20 / StepDuration);
            var settledStart = Mathf.RoundToInt(15 / StepDuration);
            var energyMiddle = Mathf.RoundToInt(17.5f / StepDuration);
            var energyWindowSamples = Mathf.RoundToInt(2.5f / StepDuration);
            var impulseStep = Mathf.RoundToInt(.4f / StepDuration);
            using var trace = Environment.GetCommandLineArgs().Contains("-r06JointTrace") &&
                (name == "HandImpulse" || name == "SideFall" || name == "TwoRagdolls") ? new R06JointTrace(name, joints) : null;
            using var events = eventDirectory == null ? null : new R06StructuralEventTrace(eventDirectory, name, joints, StepDuration);
            metric.traceFile = trace?.Path;
            if (name.StartsWith("HandImpulse") && eventDirectory == null) { SaveRuntimeState(name, -1, bodies); }
            for (var step = 0; step < sampleCount; step++)
            {
                foreach (var simulation in simulations) { beforeStep?.Invoke(simulation, step); }
                if (step == impulseStep || name == "SequentialImpacts" && (step == Mathf.RoundToInt(2 / StepDuration) || step == Mathf.RoundToInt(4 / StepDuration) || step == Mathf.RoundToInt(6 / StepDuration)))
                {
                    var body = name.StartsWith("HandImpulse") ? 5 : name == "HeadImpulse" ? 2 : name == "PelvisImpulse" ? 0 : 1;
                    if (name.Contains("Impulse") || name == "WallImpact" || name == "SequentialImpacts") { sim.RequestImpulse(body, Vector3.forward * (name.EndsWith("Low") ? 1 : 10)); }
                }
                if (step == Mathf.RoundToInt(10 / StepDuration) && name == "ResetAfterFall") { sim.ResetPhysicalState(Vector3.up, Quaternion.identity); }
                foreach (var simulation in simulations) { simulation.StepIsolatedTest(); }
                trace?.PrepareStep(step);
                events?.PrepareStep(step);
                var substeps = name.EndsWith("Substeps4") ? 4 : 1;
                for (var substep = 0; substep < substeps; substep++) { scene.GetPhysicsScene().Simulate(StepDuration / substeps); }
                metric.samples++;
                trace?.Sample(step);
                events?.Sample(step);
                if (name.StartsWith("HandImpulse") && eventDirectory == null && (step == 0 || step == 20 || step == 26)) { SaveRuntimeState(name, step, bodies); }
                foreach (var joint in joints)
                {
                    var error = Vector3.Distance(joint.transform.TransformPoint(joint.anchor), joint.connectedBody.transform.TransformPoint(joint.connectedAnchor));
                    if (error > metric.maxAnchor) { metric.maxAnchor = error; metric.worstAnchorJoint = joint.name; metric.worstAnchorStep = step; }
                    if (step >= settledStart) { metric.settledAnchor = Mathf.Max(metric.settledAnchor, error); }
                    // This diagnostic rig has identity relative rest rotations; X is the profile's local twist axis.
                    // Observe every limited-X joint, not only hinges. Positional pass is NOT angular acceptance.
                    var relative = Quaternion.Inverse(joint.connectedBody.rotation) * joint.transform.rotation;
                    var qv = new Vector3(relative.x, relative.y, relative.z);
                    var angle = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(qv, joint.axis), relative.w) * Mathf.Rad2Deg);
                    var violation = Mathf.Max(0, Mathf.Max(-joint.highAngularXLimit.limit - angle, angle + joint.lowAngularXLimit.limit));
                    if (joint.angularXMotion == ConfigurableJointMotion.Limited)
                    {
                        if (violation > metric.maxAllJointTwistViolationDegrees)
                        {
                            metric.maxAllJointTwistViolationDegrees = violation;
                            metric.worstAllJointTwistJoint = joint.name; metric.worstAllJointTwistStep = step;
                        }
                        if (step >= settledStart)
                        { metric.settledAllJointTwistViolationDegrees = Mathf.Max(metric.settledAllJointTwistViolationDegrees, violation); }
                    }
                    if (joint.angularYMotion == ConfigurableJointMotion.Locked)
                    {
                        // Relative rotation about X preserves the hinge axis. Any deflection is locked Y/Z swing.
                        var lockedSwing = Vector3.Angle(joint.axis, relative * joint.axis);
                        if (violation > metric.maxHingeLimitViolationDegrees)
                        { metric.maxHingeLimitViolationDegrees = violation; metric.worstHingeJoint = joint.name; metric.worstHingeStep = step; }
                        if (lockedSwing > metric.maxLockedSwingDegrees)
                        { metric.maxLockedSwingDegrees = lockedSwing; metric.worstLockedSwingJoint = joint.name; metric.worstLockedSwingStep = step; }
                        if (step >= settledStart)
                        {
                            metric.settledHingeLimitViolationDegrees = Mathf.Max(metric.settledHingeLimitViolationDegrees, violation);
                            metric.settledLockedSwingDegrees = Mathf.Max(metric.settledLockedSwingDegrees, lockedSwing);
                        }
                    }
                }
                var energy = 0f;
                foreach (var body in bodies)
                {
                    var omega = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * body.angularVelocity;
                    energy += .5f * (body.mass * body.linearVelocity.sqrMagnitude + Vector3.Dot(Vector3.Scale(body.inertiaTensor, omega), omega));
                    metric.maxSpeed = Mathf.Max(metric.maxSpeed, body.linearVelocity.magnitude); metric.maxAngularSpeed = Mathf.Max(metric.maxAngularSpeed, body.angularVelocity.magnitude);
                    if (!CharacterRigProfile.Finite(body.position) || !CharacterRigProfile.Finite(body.linearVelocity) || !CharacterRigProfile.Finite(body.angularVelocity) || !float.IsFinite(Quaternion.Dot(body.rotation, body.rotation))) { metric.nonfinite++; }
                }
                if (step >= settledStart && step < energyMiddle) { metric.energyFirstHalf += energy / energyWindowSamples; }
                if (step >= energyMiddle) { metric.energyLastHalf += energy / energyWindowSamples; }
                for (var p = 0; p < pairs.Count; p++)
                {
                    var pair = pairs[p];
                    var overlap = Physics.ComputePenetration(pair.a, pair.a.transform.position, pair.a.transform.rotation,
                        pair.b, pair.b.transform.position, pair.b.transform.rotation, out _, out var depth);
                    if (!overlap) { depth = 0; }
                    if (depth > metric.maxPenetration) { metric.maxPenetration = depth; metric.worstPenetrationPair = pair.a.transform.parent?.name + "/" + pair.b.transform.parent?.name; }
                    if (step >= settledStart) { metric.settledPenetration = Mathf.Max(metric.settledPenetration, depth); }
                    durations[p] = depth > .02f ? durations[p] + 1 : 0;
                    if (durations[p] == Mathf.RoundToInt(.5f / StepDuration)) { metric.persistentPenetrations++; metric.persistentPairs += pair.a.transform.parent?.name + "/" + (pair.b.transform.parent?.name ?? pair.b.name) + "@" + step + "; "; }
                }
            }
            metric.passed = metric.effectiveSettingsPassed && metric.collisionPolicyPassed && metric.bindAnchor <= .0001f && metric.maxAnchor <= .03f && metric.settledAnchor <= .01f && metric.settledPenetration <= .01f &&
                metric.persistentPenetrations == 0 && metric.nonfinite == 0 && metric.maxSpeed <= 100 && metric.maxAngularSpeed <= 500 &&
                metric.energyLastHalf <= metric.energyFirstHalf * 1.05f + .001f;
            foreach (var simulation in simulations) { Object.DestroyImmediate(simulation.gameObject); }
            SceneManager.UnloadSceneAsync(scene);
            return metric;
        }

        private static void FoldFixture(CharacterSimulation simulation, bool relaxed)
        {
            var bodies = simulation.GetComponentsInChildren<Rigidbody>(); var profile = simulation.Profile;
            for (var i = 1; i < bodies.Length; i++)
            {
                var spec = profile.Bodies[i]; var parent = bodies[spec.Parent];
                var relative = Quaternion.identity;
                if (spec.Id.Contains("UpperArm")) { relative = Quaternion.AngleAxis(spec.Id.StartsWith("Left") ? 30 : -30, Vector3.forward); }
                if (!relaxed && (spec.Id.Contains("LowerArm") || spec.Id.Contains("LowerLeg"))) { relative = Quaternion.AngleAxis(70, spec.Axis); }
                bodies[i].position = parent.position + parent.rotation * (spec.Position - profile.Bodies[spec.Parent].Position);
                bodies[i].rotation = parent.rotation * relative;
            }
        }

        [Serializable] private sealed class LifecycleCycle
        { public int cycle; public uint generation; public float resetAnchor, simulatedAnchor, maximumSpeed; public bool passed; }
        [Serializable] private sealed class LifecycleReport
        { public bool passed; public string scope = "100 disable/enable/reset transactions; one actual local PhysX step after each reset; original passive prefab with gravity."; public LifecycleCycle[] cycles; }

        public static bool Lifecycle(GameObject prefab, string outputPath = null)
        {
            var scene = SceneManager.CreateScene("P02_Lifecycle_" + Guid.NewGuid().ToString("N"), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(root, scene);
            var sim = root.GetComponent<CharacterSimulation>(); var valid = true;
            var bodies = root.GetComponentsInChildren<Rigidbody>(); var joints = root.GetComponentsInChildren<ConfigurableJoint>();
            foreach (var body in bodies) { body.interpolation = RigidbodyInterpolation.None; }
            var rows = new LifecycleCycle[100];
            for (var i = 0; i < 100; i++)
            {
                sim.RequestImpulse(1, Vector3.up); root.SetActive(false); root.SetActive(true);
                sim.ResetPhysicalState(new Vector3(i % 3, 1, 0), Quaternion.Euler(0, i * 13, 0));
                sim.StepIsolatedTest();
                var row = new LifecycleCycle { cycle = i + 1, generation = sim.Generation, resetAnchor = sim.MeasureAnchorError() };
                row.passed = ValidateCollisionPolicy(sim) && row.resetAnchor <= .0001f &&
                    root.GetComponentsInChildren<Rigidbody>().Length == 15 && root.GetComponentsInChildren<Joint>().Length == 14 &&
                    bodies.All(b => !b.isKinematic && b.useGravity && b.linearVelocity.sqrMagnitude < 1e-10f && b.angularVelocity.sqrMagnitude < 1e-10f);
                scene.GetPhysicsScene().Simulate(StepDuration);
                row.simulatedAnchor = sim.MeasureAnchorError(); row.maximumSpeed = bodies.Max(b => b.linearVelocity.magnitude);
                row.passed &= row.simulatedAnchor <= .03f && row.maximumSpeed < 1 &&
                    bodies.All(b => CharacterRigProfile.Finite(b.position) && CharacterRigProfile.Finite(b.angularVelocity)) &&
                    joints.All(j => j.slerpDrive.maximumForce + j.angularXDrive.maximumForce + j.angularYZDrive.maximumForce == 0);
                rows[i] = row; valid &= row.passed;
            }
            Object.DestroyImmediate(root); SceneManager.UnloadSceneAsync(scene);
            if (outputPath != null) { File.WriteAllText(outputPath, JsonUtility.ToJson(new LifecycleReport { passed = valid, cycles = rows }, true)); }
            return valid;
        }

        private static bool ValidateCollisionPolicy(CharacterSimulation simulation)
        {
            var colliders = simulation.GetComponentsInChildren<Collider>();
            var ignored = 0; var enabled = 0;
            for (var i = 0; i < colliders.Length; i++)
            for (var j = i + 1; j < colliders.Length; j++)
            {
                var adjacent = simulation.Profile.Bodies[j].Parent == i;
                var excluded = Physics.GetIgnoreCollision(colliders[i], colliders[j]);
                if (excluded != adjacent || Physics.GetIgnoreLayerCollision(colliders[i].gameObject.layer, colliders[j].gameObject.layer)) { return false; }
                if (excluded) { ignored++; } else { enabled++; }
            }
            return ignored == 14 && enabled == 91;
        }

        private static void SaveRuntimeState(string scenario, int step, Rigidbody[] bodies)
        {
            R06PhysicsRigBuilder.Write("State_" + scenario + "_" + step + ".json", new RuntimeState { scenario = scenario, step = step,
                bodies = bodies.Select(b => new RuntimeBodyState { id = b.name, position = b.position, rotation = b.rotation,
                    centerOfMass = b.centerOfMass, inertia = b.inertiaTensor, inertiaRotation = b.inertiaTensorRotation,
                    velocity = b.linearVelocity, angularVelocity = b.angularVelocity }).ToArray() });
        }
    }
}
