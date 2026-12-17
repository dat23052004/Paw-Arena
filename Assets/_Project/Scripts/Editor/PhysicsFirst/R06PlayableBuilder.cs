using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PawArena.Gameplay.Characters.PhysicsFirst;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Main and isolated physics checks share one authored Playable rig.</summary>
    public static class R06PlayableBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_R06_PlayableCandidate.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/Main.unity";
        public const string RigPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableRig.asset";
        public const string MotionPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableMotion.asset";
        public const string ArmsPath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/PlayableArms.asset";
        public const string Evidence = "Docs/Character/ActiveRagdoll/Implementation/Playable";

        internal static MeshCollider AddRoundedSole(GameObject shape, CharacterRigProfile.Body body)
        {
            var path = $"Assets/_Project/Models/Characters/Cat/R06/{body.Id}Sole.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh || Vector3.Distance(mesh.bounds.size, body.Size) > .0001f)
            { throw new System.InvalidOperationException($"Missing or mismatched sole mesh at {path}"); }
            var collider = shape.AddComponent<MeshCollider>();
            collider.convex = true;
            collider.sharedMesh = mesh;
            return collider;
        }

        [MenuItem("Tools/Paw Arena/R06 Physics/Open Main")]
        public static void OpenMain()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            { EditorSceneManager.OpenScene(ScenePath); }
        }

        [MenuItem("Tools/Paw Arena/R06 Physics/Select Playable")]
        public static void SelectPlayable() => Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }
}
