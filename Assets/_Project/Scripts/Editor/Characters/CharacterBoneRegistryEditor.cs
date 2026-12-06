using PawArena.Gameplay.Characters;
using UnityEditor;
using UnityEngine;

namespace PawArena.Editor.Characters
{
    [CustomEditor(typeof(CharacterBoneRegistry))]
    public sealed class CharacterBoneRegistryEditor : UnityEditor.Editor
    {
        private bool _showMorphs, _showSkeleton = true, _showAxes, _showBounds=true;
        public override void OnInspectorGUI()
        {
            var registry = (CharacterBoneRegistry)target;
            var valid = registry.TryValidate(out var issue);
            EditorGUILayout.HelpBox(valid ? "22 original bones validated. Candidate only; no physics/corrective runtime evaluator." : issue,
                valid ? MessageType.Info : MessageType.Error);
            DrawDefaultInspector();
            _showSkeleton = EditorGUILayout.Toggle("Show joint pivots", _showSkeleton);
            _showAxes = EditorGUILayout.Toggle("Show bone local XYZ", _showAxes);
            _showBounds = EditorGUILayout.Toggle("Show renderer bounds", _showBounds);
            _showMorphs = EditorGUILayout.Foldout(_showMorphs, "Manual corrective preview (0–100)", true);
            if (!_showMorphs || registry.Renderer == null || registry.Renderer.sharedMesh == null) { return; }
            var renderer = registry.Renderer; var mesh = renderer.sharedMesh;
            EditorGUILayout.HelpBox("Editor-only manual preview. Restore zero before saving neutral; these sliders are not runtime activation rules.", MessageType.Warning);
            if (GUILayout.Button("Restore all corrective weights to zero"))
            {
                Undo.RecordObject(renderer, "Restore neutral corrective weights");
                for(var i=0;i<mesh.blendShapeCount;i++) renderer.SetBlendShapeWeight(i,0);
                EditorUtility.SetDirty(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            for(var i=0;i<mesh.blendShapeCount;i++)
            {
                EditorGUI.BeginChangeCheck();
                var weight=EditorGUILayout.Slider(mesh.GetBlendShapeName(i),renderer.GetBlendShapeWeight(i),0,100);
                if(!EditorGUI.EndChangeCheck()) continue;
                Undo.RecordObject(renderer,"Preview corrective"); renderer.SetBlendShapeWeight(i,weight); EditorUtility.SetDirty(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }
        private void OnSceneGUI()
        {
            var registry=(CharacterBoneRegistry)target;
            if(_showBounds && registry.Renderer!=null)
            { Handles.color=Color.yellow;var bounds=registry.Renderer.bounds;Handles.DrawWireCube(bounds.center,bounds.size); }
            if(!_showSkeleton && !_showAxes) return;
            foreach(var b in registry.Bindings)
            {
                if(b?.Bone==null) continue;
                var bone=b.Bone;
                if(_showSkeleton)
                {
                    Handles.color=Color.cyan;
                    if(!string.IsNullOrEmpty(b.ParentName)) Handles.DrawLine(bone.parent.position,bone.position);
                    Handles.SphereHandleCap(0,bone.position,Quaternion.identity,.018f,EventType.Repaint);
                    Handles.Label(bone.position,b.Name);
                }
                if(!_showAxes) continue;
                Handles.color=Color.red;Handles.DrawLine(bone.position,bone.position+bone.right*.1f);
                Handles.color=Color.green;Handles.DrawLine(bone.position,bone.position+bone.up*.1f);
                Handles.color=Color.blue;Handles.DrawLine(bone.position,bone.position+bone.forward*.1f);
            }
        }
    }
}
