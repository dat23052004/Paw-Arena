using System;
using System.IO;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    public static class R06ExperimentalMotionCapture
    {
        [Serializable] private sealed class BodyFrame
        { public string id; public Vector3 position; public Quaternion rotation, actualRelative, desiredRelative, serializedTarget; public float spring, damping, cap; }
        [Serializable] private sealed class PoseFrame
        { public string scope = "Actual physics body snapshot; CPU-baked skin capture, not art acceptance."; public BodyFrame[] bodies; }
        public static void Capture(GameObject actor, string directory, string name)
        {
            actor.GetComponent<ExperimentalPhysicsPresentation>().Present(true);
            var sim = actor.GetComponent<CharacterSimulation>(); var physical = actor.GetComponentsInChildren<Rigidbody>();
            var poseFrame = new PoseFrame { bodies = new BodyFrame[15] };
            for (var i = 0; i < 15; i++)
            {
                var spec = sim.Profile.Bodies[i]; var joint = physical[i].GetComponent<ConfigurableJoint>();
                var drive = joint == null ? default : spec.Hinge ? joint.angularXDrive : joint.slerpDrive;
                poseFrame.bodies[i] = new BodyFrame { id = spec.Id, position = physical[i].position, rotation = physical[i].rotation,
                    actualRelative = i == 0 ? Quaternion.identity : Quaternion.Inverse(physical[spec.Parent].rotation) * physical[i].rotation,
                    desiredRelative = sim.Motion.DesiredRelative[i], serializedTarget = joint == null ? Quaternion.identity : joint.targetRotation,
                    spring = drive.positionSpring, damping = drive.positionDamper, cap = drive.maximumForce };
            }
            Directory.CreateDirectory(directory); File.WriteAllText(directory + "/" + name + ".json", JsonUtility.ToJson(poseFrame, true));
            // Multiple manual physics steps can share one render frame. Bake a disposable
            // snapshot so the GPU skin cache cannot show an earlier pose as current evidence.
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh(); skin.BakeMesh(baked);
            var snapshot = new GameObject("DisposableCpuSkinSnapshot"); snapshot.transform.SetParent(skin.transform, false);
            snapshot.AddComponent<MeshFilter>().sharedMesh = baked;
            snapshot.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
            var skinEnabled = skin.enabled; skin.enabled = false;
            var camera = new GameObject("DisposableMotionCapture").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(camera.gameObject, actor.scene); camera.scene = actor.scene;
            var target = actor.GetComponent<CharacterSimulation>().PelvisPosition + Vector3.up * .35f;
            camera.transform.position = target + new Vector3(3, 1.2f, 5); camera.transform.LookAt(target);
            camera.orthographic = true; camera.orthographicSize = 1.5f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .15f, .18f);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var light = new GameObject("DisposableMotionLight").AddComponent<Light>();
            SceneManager.MoveGameObjectToScene(light.gameObject, actor.scene);
            light.type = LightType.Directional; light.intensity = 2; light.transform.rotation = Quaternion.Euler(35, -130, 0);
            var rt = new RenderTexture(900, 900, 24); var pixels = new Texture2D(900, 900, TextureFormat.RGB24, false);
            var previous = RenderTexture.active; var async = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt; pixels.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); pixels.Apply();
                Directory.CreateDirectory(directory); File.WriteAllBytes(directory + "/" + name + ".png", pixels.EncodeToPNG());
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async; RenderTexture.active = previous;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(pixels); Object.DestroyImmediate(camera.gameObject); Object.DestroyImmediate(light.gameObject);
                skin.enabled = skinEnabled; Object.DestroyImmediate(snapshot); Object.DestroyImmediate(baked);
            }
        }
    }
}
