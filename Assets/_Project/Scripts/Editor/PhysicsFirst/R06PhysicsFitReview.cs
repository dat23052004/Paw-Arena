using System.Collections.Generic;
using System.IO;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Disposable neutral-mesh and exact primitive-wire review; never saves source assets.</summary>
    public static class R06PhysicsFitReview
    {
        [MenuItem("Tools/Paw Arena/R06 Physics/Render Collider Fit Review")]
        public static void Render()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var materials = new List<Material>();
            var priorAsync = ShaderUtil.allowAsyncCompilation;
            var priorBatch = GraphicsSettings.useScriptableRenderPipelineBatching;
            var rt = new RenderTexture(1000, 1000, 24);
            var pixels = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                GraphicsSettings.useScriptableRenderPipelineBatching = false;
                var mesh = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(R06PhysicsRigBuilder.VisualPath), scene);
                var gray = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                gray.color = new Color(.5f, .55f, .6f, .35f);
                gray.SetFloat("_Surface", 1); gray.SetFloat("_ZWrite", 0);
                gray.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); gray.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                gray.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); gray.SetOverrideTag("RenderType", "Transparent");
                gray.renderQueue = (int)RenderQueue.Transparent; materials.Add(gray);
                foreach (var renderer in mesh.GetComponentsInChildren<Renderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (var i = 0; i < slots.Length; i++) { slots[i] = gray; }
                    renderer.sharedMaterials = slots;
                }
                var profile = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(R06PhysicsRigBuilder.ProfilePath);
                var wires = new GameObject("ExactColliderWires"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wires, scene);
                foreach (var spec in profile.Bodies)
                {
                    var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    material.color = spec.Id.Contains("Leg") || spec.Id.Contains("Foot") ? Color.yellow : Color.cyan;
                    // Explicit x-ray review: hidden edges are intentionally visible.
                    material.SetFloat("_ZTest", (float)CompareFunction.Always); materials.Add(material);
                    DrawShape(wires.transform, spec, material);
                }
                var camera = new GameObject("ReviewCamera").AddComponent<Camera>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene; camera.orthographic = true; camera.orthographicSize = 1.3f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.07f, .09f, .12f);
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                for (var i = 0; i < 2; i++)
                {
                    var light = new GameObject("ReviewLight").AddComponent<Light>();
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(light.gameObject, scene);
                    light.type = LightType.Directional; light.intensity = i == 0 ? 1.5f : .7f;
                    light.transform.rotation = Quaternion.Euler(30, i == 0 ? 145 : -35, 0);
                }
                var names = new[] { "Front", "Side", "Back", "ThreeQuarter" };
                var directions = new[] { Vector3.forward, Vector3.right, Vector3.back, new Vector3(1, .2f, 1).normalized };
                var directory = R06PhysicsRigBuilder.Output + "/Collider_Fit_Review"; Directory.CreateDirectory(directory);
                for (var i = 0; i < names.Length; i++)
                {
                    camera.transform.position = new Vector3(0, 1.05f, 0) + directions[i] * 8;
                    camera.transform.LookAt(new Vector3(0, 1.05f, 0));
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                    RenderTexture.active = rt; pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); pixels.Apply();
                    File.WriteAllBytes(directory + "/" + names[i] + ".png", pixels.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(pixels);
                EditorSceneManager.ClosePreviewScene(scene);
                foreach (var material in materials) { Object.DestroyImmediate(material); }
                ShaderUtil.allowAsyncCompilation = priorAsync; GraphicsSettings.useScriptableRenderPipelineBatching = priorBatch;
            }
        }

        private static void DrawShape(Transform parent, CharacterRigProfile.Body spec, Material material)
        {
            var center = spec.Position + spec.Center;
            if (spec.Shape == "Box")
            {
                var corners = new Vector3[8];
                for (var i = 0; i < 8; i++)
                { corners[i] = center + spec.ColliderRotation * Vector3.Scale(spec.Size * .5f, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)); }
                for (var i = 0; i < 8; i++)
                for (var bit = 1; bit <= 4; bit *= 2)
                { if ((i & bit) == 0) { Line(parent, new[] { corners[i], corners[i | bit] }, material); } }
                return;
            }
            var radius = spec.Size.x * .5f;
            var halfCylinder = spec.Shape == "Capsule" ? Mathf.Max(0, spec.Size.y * .5f - radius) : 0;
            // Two meridians with exact hemispherical ends, plus equatorial/end rings.
            for (var plane = 0; plane < 2; plane++)
            {
                var points = new Vector3[65];
                for (var i = 0; i <= 64; i++)
                {
                    var a = i * Mathf.PI * 2 / 64; var y = Mathf.Cos(a);
                    var radial = Mathf.Sin(a) * radius;
                    var p = new Vector3(plane == 0 ? radial : 0, y * radius + (y >= 0 ? halfCylinder : -halfCylinder), plane == 1 ? radial : 0);
                    points[i] = center + spec.ColliderRotation * p;
                }
                Line(parent, points, material);
            }
            foreach (var y in new[] { -halfCylinder, halfCylinder })
            {
                var points = new Vector3[65];
                for (var i = 0; i <= 64; i++)
                { var a = i * Mathf.PI * 2 / 64; points[i] = center + spec.ColliderRotation * new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius); }
                Line(parent, points, material);
            }
        }

        private static void Line(Transform parent, Vector3[] points, Material material)
        {
            var line = new GameObject("ColliderEdge").AddComponent<LineRenderer>(); line.transform.SetParent(parent, false);
            line.sharedMaterial = material; line.useWorldSpace = true; line.positionCount = points.Length;
            line.startWidth = line.endWidth = .006f; line.SetPositions(points);
        }
    }
}
