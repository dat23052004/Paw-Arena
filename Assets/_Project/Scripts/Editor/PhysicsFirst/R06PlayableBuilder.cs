using System;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Separate playable copy of the retained recovery masses and existing character implementation.</summary>
    public static class R06PlayableBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/Tests/PawArena_R06_PlayablePrototype.unity";
        public const string RigPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableRig.asset";
        public const string MotionPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableMotion.asset";
        public const string ArmsPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableArms.asset";
        public const string Evidence = "Docs/Character/ActiveRagdoll/Implementation/Playable";

        [MenuItem("Tools/Paw Arena/R06 Physics/Build Playable Prototype")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Exit Play Mode before building."); }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(RigPath);
            if (rig == null)
            {
                rig = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath));
                var reference = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/Recovery/PF_R06_HeavyExtremities.prefab");
                var masses = reference.GetComponentsInChildren<Rigidbody>().ToDictionary(b => b.name, b => b.mass);
                rig.SetAuthoringData(rig.Bodies.Select(b => new CharacterRigProfile.Body(b.Id, b.Bone, b.Parent, b.Position, masses[b.Id],
                    b.Shape, b.Center, b.ColliderRotation, b.Size, b.Axis, b.SecondaryAxis, b.Limits, b.Hinge)).ToArray(),
                    "Playable copy of immutable HeavyExtremities diagnostic reference; original geometry and visual mapping.");
                rig.SetSolverAuthoring(24, 8, "PLAYABLE-HeavyExtremities-01-ENGINEERING-PENDING");
                AssetDatabase.CreateAsset(rig, RigPath);
            }
            var motion = CopyProfile<ExperimentalMotionProfile>(R06ExperimentalMotionBuilder.ProfilePath, MotionPath);
            var arms = CopyProfile<ArmActionProfile>("Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/ArmActions.asset", ArmsPath);
            rig.Validate(); motion.Validate(); arms.Validate();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(R06ExperimentalMotionBuilder.PrefabPath), scene);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "PlayerA_R06";
            var sim = root.GetComponent<CharacterSimulation>();
            var bodies = rig.Bodies.Select(s => root.GetComponentsInChildren<Rigidbody>().Single(b => b.name == s.Id)).ToArray();
            var colliders = bodies.Select(b => b.GetComponentInChildren<Collider>()).ToArray();
            var joints = bodies.Skip(1).Select(b => b.GetComponent<ConfigurableJoint>()).ToArray();
            for (var i = 0; i < bodies.Length; i++) { bodies[i].mass = rig.Bodies[i].Mass; bodies[i].ResetInertiaTensor(); }
            for (var i = 0; i < joints.Length; i++)
            {
                var j = joints[i]; var limits = rig.Bodies[i + 1].Limits;
                j.xDrive = j.yDrive = j.zDrive = j.slerpDrive = j.angularXDrive = j.angularYZDrive = default;
                j.projectionMode = JointProjectionMode.None;
                j.lowAngularXLimit = new SoftJointLimit { limit = -limits.y }; j.highAngularXLimit = new SoftJointLimit { limit = -limits.x };
                j.angularYLimit = new SoftJointLimit { limit = limits.z }; j.angularZLimit = new SoftJointLimit { limit = limits.w };
            }
            sim.SetEditorBindings(rig, bodies, colliders, joints); sim.SetExperimentalMotionAuthoring(motion, true); sim.SetArmAuthoring(arms);
            sim.ValidateEditorBindings();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Physics.SyncTransforms();
            var spawn = Vector3.up * (.003f - colliders.Min(c => c.bounds.min.y));
            root.transform.position = spawn;
            var target = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            target.name = "PlayerB_R06"; target.transform.SetPositionAndRotation(spawn + new Vector3(2, 0, 1.4f), Quaternion.Euler(0, 180, 0));
            Box("ArenaGround", new Vector3(0, -.2f, 0), new Vector3(20, .4f, 20));
            Box("WallNorth", new Vector3(0, 1, 9), new Vector3(18, 2, .3f));
            Box("WallWest", new Vector3(-9, 1, 0), new Vector3(.3f, 2, 18));
            Box("WallEast", new Vector3(9, 1, 0), new Vector3(.3f, 2, 18));
            Box("StepObstacle", new Vector3(3, .08f, 3), new Vector3(1.5f, .16f, 1));
            Box("LowBarrier", new Vector3(-3, .35f, 3), new Vector3(1.5f, .7f, .4f));
            var camera = new GameObject("PrototypeCamera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.transform.position = new Vector3(3.6f, 2.8f, -5); camera.transform.LookAt(Vector3.up * .8f);
            camera.nearClipPlane = .05f; camera.farClipPlane = 60;
            camera.gameObject.AddComponent<AudioListener>();
            var light = new GameObject("PrototypeLight").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
            light.transform.rotation = Quaternion.Euler(45, -25, 0);
            new GameObject("PlayableControls").AddComponent<PlayablePrototypeControls>().Bind(sim, target.GetComponent<CharacterSimulation>(), camera);
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Evidence);
            File.WriteAllText(Evidence + "/Asset_Paths.json", JsonUtility.ToJson(new AssetPaths(), true));
            Debug.Log("Playable R06 scene and prefab saved; engineering gates remain open.");
        }
        private static T CopyProfile<T>(string source, string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) { return asset; }
            asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<T>(source));
            AssetDatabase.CreateAsset(asset, path); return asset;
        }
        public static void TuneLocomotion()
        {
            var tuning = new SerializedObject(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(MotionPath));
            tuning.FindProperty("_swingFootStiffness").floatValue = 600;
            tuning.FindProperty("_swingFootDamping").floatValue = 22;
            tuning.FindProperty("_swingFootForceCap").floatValue = 90;
            tuning.FindProperty("_cadence").floatValue = 3.2f;
            tuning.FindProperty("_stepLength").floatValue = .13f;
            tuning.FindProperty("_targetRadiansPerSecond").floatValue = 10;
            tuning.FindProperty("_uprightStiffness").floatValue = 360;
            tuning.FindProperty("_uprightDamping").floatValue = 40;
            tuning.FindProperty("_uprightTorque").floatValue = 100;
            tuning.FindProperty("_responseSeconds").floatValue = .16f;
            tuning.FindProperty("_motorForce").floatValue = 90;
            tuning.FindProperty("_motorIntegralGain").floatValue = 100;
            tuning.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            R06PlayableProbe.RunBatch();
        }
        public static void BuildAndObserve() { Build(); R06PlayableProbe.RunBatch(); }
        public static void TuneLoadedInteractions()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(RigPath);
            rig.SetSolverAuthoring(64, 16, "PLAYABLE-HeavyExtremities-03-LOADED-SOLVER-ENGINEERING-PENDING");
            EditorUtility.SetDirty(rig);
            var motion = new SerializedObject(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(MotionPath));
            motion.FindProperty("_airBalanceFraction").floatValue = .3f;
            motion.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        public static void TunePunchContactWindow()
        {
            var tuning = new SerializedObject(AssetDatabase.LoadAssetAtPath<ArmActionProfile>(ArmsPath));
            tuning.FindProperty("<StrikeSeconds>k__BackingField").floatValue = .5f;
            tuning.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        public static void TuneFullArmReach()
        {
            var tuning = new SerializedObject(AssetDatabase.LoadAssetAtPath<ArmActionProfile>(ArmsPath));
            tuning.FindProperty("<ReachMetres>k__BackingField").floatValue = .72f;
            tuning.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        public static void ConfigurePlayableFaultRelease()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(RigPath);
            rig.SetSolverAuthoring(24, 8, "PLAYABLE-HeavyExtremities-04-ANKLE-REACH-ENGINEERING-PENDING");
            EditorUtility.SetDirty(rig);
            var motion = new SerializedObject(AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(MotionPath));
            motion.FindProperty("_structuralAbortDistance").floatValue = .08f;
            motion.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        [MenuItem("Tools/Paw Arena/R06 Physics/Open Playable Prototype")]
        public static void OpenPlayable()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { return; }
            EditorSceneManager.OpenScene(ScenePath);
        }
        public static void TuneCharacterActions()
        {
            var tuning = new SerializedObject(AssetDatabase.LoadAssetAtPath<ArmActionProfile>(ArmsPath));
            tuning.FindProperty("<CharacterReachAssist>k__BackingField").boolValue = true;
            tuning.FindProperty("<Version>k__BackingField").stringValue = "PLAYABLE-character-actions-01-ENGINEERING-PENDING";
            tuning.FindProperty("<GripSpring>k__BackingField").floatValue = 4000;
            tuning.FindProperty("<GripDamping>k__BackingField").floatValue = 100;
            tuning.FindProperty("<GripForceCap>k__BackingField").floatValue = 240;
            tuning.FindProperty("<GripBreakForce>k__BackingField").floatValue = 300;
            tuning.FindProperty("<LiftHeightMetres>k__BackingField").floatValue = .9f;
            tuning.FindProperty("<WindupSeconds>k__BackingField").floatValue = .32f;
            tuning.FindProperty("<StrikeSeconds>k__BackingField").floatValue = .35f;
            tuning.FindProperty("<HandMuscleStiffness>k__BackingField").floatValue = 900;
            tuning.FindProperty("<HandMuscleDamping>k__BackingField").floatValue = 30;
            tuning.FindProperty("<HandMuscleForceCap>k__BackingField").floatValue = 130;
            SetMuscle(tuning, "Shoulder", 420, 14, 65); SetMuscle(tuning, "Elbow", 300, 10, 35);
            tuning.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        private static void SetMuscle(SerializedObject tuning, string name, float spring, float damping, float cap)
        {
            var muscle = tuning.FindProperty("<" + name + ">k__BackingField");
            muscle.FindPropertyRelative("<Stiffness>k__BackingField").floatValue = spring;
            muscle.FindPropertyRelative("<Damping>k__BackingField").floatValue = damping;
            muscle.FindPropertyRelative("<TorqueCap>k__BackingField").floatValue = cap;
        }
        public static void TuneAnkleReach()
        {
            var rig = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(RigPath);
            rig.SetAuthoringData(rig.Bodies.Select(b => new CharacterRigProfile.Body(b.Id, b.Bone, b.Parent, b.Position, b.Mass,
                b.Shape, b.Center, b.ColliderRotation, b.Size, b.Axis, b.SecondaryAxis,
                b.Id.EndsWith("Foot", StringComparison.Ordinal) ? new Vector4(-75, 45, b.Limits.z, b.Limits.w) : b.Limits, b.Hinge)).ToArray(),
                "Playable HeavyExtremities masses; ankle pitch -75/+45 permits a flat foot with the short-shin knee bend. Immutable recovery reference unchanged.");
            rig.SetSolverAuthoring(24, 8, "PLAYABLE-HeavyExtremities-02-ANKLE-REACH-ENGINEERING-PENDING");
            EditorUtility.SetDirty(rig); AssetDatabase.SaveAssets(); BuildAndObserve();
        }
        private static void Box(string name, Vector3 position, Vector3 size)
        { var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.position = position; box.transform.localScale = size; }
        [Serializable] private sealed class AssetPaths
        { public string scene = ScenePath, prefab = PrefabPath, rig = RigPath, motion = MotionPath, arms = ArmsPath, status = "EXPERIMENTAL_GAMEPLAY_ENGINEERING_PENDING"; }
    }
}
