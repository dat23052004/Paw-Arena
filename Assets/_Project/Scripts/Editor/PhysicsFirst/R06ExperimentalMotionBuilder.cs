using System;
using System.IO;
using System.Linq;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Separate opt-in sandbox authorized by the user; does not overwrite the P02 baseline or production.</summary>
    public static class R06ExperimentalMotionBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_Cat_R06_MotionExperimental.prefab";
        public const string ProfilePath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/MotionExperimental.asset";

        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Exit Play Mode before building."); }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var tuning = AssetDatabase.LoadAssetAtPath<ExperimentalMotionProfile>(ProfilePath);
            if (tuning == null)
            { tuning = ScriptableObject.CreateInstance<ExperimentalMotionProfile>(); AssetDatabase.CreateAsset(tuning, ProfilePath); }
            tuning.Validate();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.PrefabPath), scene);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "R06_Motion_EXPERIMENTAL_NOT_ACCEPTED";
            Undo.RegisterCreatedObjectUndo(root, "Create isolated R06 motion sandbox");
            var simulation = root.GetComponent<CharacterSimulation>();
            Undo.RecordObject(simulation, "Enable experimental motion on copy only");
            simulation.SetExperimentalMotionAuthoring(tuning, true);
            const string armsPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/ArmActions.asset";
            var arms = AssetDatabase.LoadAssetAtPath<ArmActionProfile>(armsPath);
            if (arms == null) { arms = ScriptableObject.CreateInstance<ArmActionProfile>(); AssetDatabase.CreateAsset(arms, armsPath); }
            arms.Validate(); simulation.SetArmAuthoring(arms);
            var physical = root.GetComponentsInChildren<Rigidbody>();
            var anatomy = new MotionAnatomy(simulation.Profile);
            for (var i = 0; i < physical.Length; i++)
            { if (physical[i].name != simulation.Profile.Bodies[i].Id) { throw new InvalidOperationException("Physical body order differs from profile: " + physical[i].name); } }
            for (var side = 0; side < 2; side++)
            {
                Undo.AddComponent<ExperimentalFootContact>(physical[anatomy.Foot[side]].gameObject).Bind(simulation, side);
                Undo.AddComponent<ExperimentalHandContact>(physical[anatomy.Hand[side]].gameObject).Bind(simulation, side);
            }
            var previews = root.GetComponentsInChildren<MeshRenderer>();
            foreach (var preview in previews) { Undo.RecordObject(preview, "Hide diagnostic primitives"); preview.enabled = false; }

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.VisualPath), scene);
            visual.transform.SetParent(root.transform, false);
            foreach (var animator in visual.GetComponentsInChildren<Animator>())
            { Undo.RecordObject(animator, "Disable Animator only on experimental instance"); animator.enabled = false; }
            var registry = visual.GetComponent<CharacterBoneRegistry>();
            if (!registry.TryValidate(out var issue)) { throw new InvalidOperationException(issue); }
            var bindings = registry.Bindings.OrderBy(b => Depth(b.Bone)).Select(b =>
            {
                var index = b.Name == "Root" ? 0 : b.Name == "Chest" ? 1 : -1;
                for (var i = 0; i < simulation.Profile.Bodies.Count; i++)
                { if (simulation.Profile.Bodies[i].Bone == b.Name) { index = i; } }
                return new ExperimentalPhysicsPresentation.Binding(b.Bone, index,
                    index >= 0 ? physical[index].transform.InverseTransformPoint(b.Bone.position) : Vector3.zero,
                    index >= 0 ? Quaternion.Inverse(physical[index].rotation) * b.Bone.rotation : Quaternion.identity);
            }).ToArray();
            var presentation = Undo.AddComponent<ExperimentalPhysicsPresentation>(root);
            presentation.Bind(simulation, registry.Renderer, bindings);
            var correctives = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/CorrectiveSource.json");
            if (correctives == null) { throw new InvalidOperationException("Export authoritative corrective profile first."); }
            presentation.BindCorrectiveSource(correctives);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            UnityEngine.Object.DestroyImmediate(root);
        }
        private static int Depth(Transform bone) { var depth = 0; while (bone.parent != null) { depth++; bone = bone.parent; } return depth; }
    }
}
