using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using PawArena.Gameplay.Characters;
using PawArena.Gameplay.Characters.PhysicsFirst;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PawArena.Editor.PhysicsFirst
{
    /// <summary>Reproducible P02-only authoring. Never mutates source visual assets or production scenes.</summary>
    public static class R06PhysicsRigBuilder
    {
        public const string Revision = "P02-builder03-profile-preprocessing";
        public const string Output = "Docs/Character/ActiveRagdoll/Implementation";
        public const string PrefabPath = "Assets/_Project/Prefabs/Characters/Cat/R06/PhysicsFirst/PF_Cat_R06_PhysicsPrototype.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/Tests/PawArena_R06_PassiveFoundation.unity";
        public const string ProfilePath = "Assets/_Project/ScriptableObjects/Characters/R06/PhysicsFirst/Balanced15.asset";
        public const string VisualPath = "Assets/_Project/Prefabs/Characters/Cat/R06/PF_Cat_R06_Visual.prefab";
        private const string Architecture = "Docs/Character/ActiveRagdoll/";
        [Serializable] private sealed class BodyFile { public BodyData data; }
        [Serializable] private sealed class BodyData { public BodySeed[] bodies; }
        [Serializable] private sealed class BodySeed { public string id, parent, visual_seed; public float prototype_mass_kg; }
        [Serializable] private sealed class FrameFile { public FrameData data; }
        [Serializable] private sealed class FrameData { public Frame[] frames; }
        [Serializable] private sealed class Frame
        { public string child, drive_mode; public float[] axis, secondary_axis; public Limits hard_limit_degrees; }
        [Serializable] private sealed class Limits { public float lowX, highX, Y, Z; }
        [Serializable] private sealed class AnatomyFile { public AnatomyData data; }
        [Serializable] private sealed class AnatomyData { public Bone[] bones; }
        [Serializable] private sealed class Bone { public string name; public float[] head_metres, tail_metres; }
        [Serializable] private sealed class AssetCheck
        { public int vertices, triangles, bones, shapes, materials, maxInfluences; public float height; public bool valid; }
        [Serializable] private sealed class FitEvidence { public FitRegion[] regions; }
        [Serializable] private sealed class FitRegion { public string body, method; public int vertices; public float boneLength; public Vector3 size, center; }

        [MenuItem("Tools/Paw Arena/R06 Physics/Build Passive Foundation")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { throw new InvalidOperationException("Exit Play Mode first."); }
            Directory.CreateDirectory(Output);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
            AssetDatabase.Refresh();
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath), preview);
                var registry = visual.GetComponent<CharacterBoneRegistry>();
                if (!registry.TryValidate(out var issue)) { throw new InvalidOperationException(issue); }
                var mesh = registry.Renderer.sharedMesh;
                var baked = new Mesh(); registry.Renderer.BakeMesh(baked);
                var points = baked.vertices.Select(v => registry.Renderer.transform.TransformPoint(v)).ToArray();
                Object.DestroyImmediate(baked);
                var check = new AssetCheck { vertices = mesh.vertexCount, triangles = mesh.triangles.Length / 3,
                    bones = registry.Bindings.Count, shapes = mesh.blendShapeCount, materials = registry.Renderer.sharedMaterials.Length,
                    height = points.Max(v => v.y) - points.Min(v => v.y) };
                using (var counts = mesh.GetBonesPerVertex()) { foreach (var count in counts) { check.maxInfluences = Math.Max(check.maxInfluences, count); } }
                check.valid = check.vertices == 14698 && check.triangles == 24384 && check.bones == 22 &&
                    check.shapes == 72 && check.materials == 4 && check.maxInfluences <= 4 && Mathf.Abs(check.height - 2.121281f) < .001f;
                Write("Imported_Asset_Verification.json", check);
                if (!check.valid) { throw new InvalidOperationException("Actual R06 import differs from locked contract."); }
                var profile = AssetDatabase.LoadAssetAtPath<CharacterRigProfile>(ProfilePath);
                if (profile == null)
                {
                    profile = FitProfile(registry, points);
                    AssetDatabase.CreateAsset(profile, ProfilePath);
                }
                profile.Validate();
                var rig = Construct(profile, preview, true);
                Write("Generated_Profile.json", profile);
                Write("Profile_" + profile.Fingerprint + ".json", profile);
                PrefabUtility.SaveAsPrefabAsset(rig, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            BuildScene();
            AssetDatabase.SaveAssets();
            Debug.Log("R06 P02 assets saved. No active gameplay implementation claimed.");
        }

        private static CharacterRigProfile FitProfile(CharacterBoneRegistry registry, Vector3[] vertices)
        {
            var seeds = JsonUtility.FromJson<BodyFile>(File.ReadAllText(Architecture + "Physics_Body_Candidates.json")).data.bodies;
            var frames = JsonUtility.FromJson<FrameFile>(File.ReadAllText(Architecture + "Joint_Frame_Contract.json")).data.frames;
            var anatomy = JsonUtility.FromJson<AnatomyFile>(File.ReadAllText(Architecture + "R06_Physics_Anatomy.json")).data.bones;
            var boneMap = registry.Bindings.ToDictionary(b => b.Name, b => b.Bone);
            var weights = registry.Renderer.sharedMesh.boneWeights;
            var skinBones = registry.Renderer.bones;
            var specs = new CharacterRigProfile.Body[15];
            var fitRegions = new List<FitRegion>();
            for (var i = 0; i < seeds.Length; i++)
            {
                var s = seeds[i]; var origin = boneMap[s.visual_seed].position;
                var anatomical = anatomy.Single(b => b.name == s.visual_seed);
                if (Vector3.Distance(origin, V(anatomical.head_metres)) > .0001f)
                { throw new InvalidOperationException("Imported bone/architecture mismatch: " + s.id); }
                var end = s.id == "UpperTorso" ? boneMap["Head"].position : V(anatomical.tail_metres);
                var direction = (end - origin).normalized; var length = Vector3.Distance(origin, end);
                var samples = new List<Vector3>();
                for (var v = 0; v < vertices.Length; v++)
                {
                    var w = weights[v]; var weight = 0f;
                    var indices = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
                    var values = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
                    for (var k = 0; k < 4; k++)
                    {
                        var name = skinBones[indices[k]].name;
                        var sameShinChain = s.id.Contains("LowerLeg") && name.StartsWith(s.id.StartsWith("Left") ? "Left" : "Right") &&
                            (name.Contains("Leg") || name.Contains("Foot"));
                        if (name == s.visual_seed || s.id == "UpperTorso" && name == "Chest" || sameShinChain) { weight += values[k]; }
                    }
                    var local = vertices[v] - origin;
                    var along = Vector3.Dot(local, direction);
                    if (weight >= .5f && (!s.id.Contains("LowerLeg") || along >= 0 && along <= length)) { samples.Add(local); }
                }
                if (samples.Count < 10) { throw new InvalidOperationException("Insufficient fitted region: " + s.id); }
                var lo = new Vector3(Quantile(samples.Select(v => v.x), .05f), Quantile(samples.Select(v => v.y), .05f), Quantile(samples.Select(v => v.z), .05f));
                var hi = new Vector3(Quantile(samples.Select(v => v.x), .95f), Quantile(samples.Select(v => v.y), .95f), Quantile(samples.Select(v => v.z), .95f));
                var size = hi - lo; var center = (hi + lo) * .5f; var rotation = Quaternion.identity; var shape = "Box";
                if (s.id.Contains("UpperArm") || s.id.Contains("LowerArm") || s.id.Contains("UpperLeg"))
                {
                    var radial = Quantile(samples.Select(v => Vector3.ProjectOnPlane(v, direction).magnitude), .6f);
                    var radius = Mathf.Min(radial * .85f, length * .39f);
                    shape = "Capsule"; size = new Vector3(radius * 2, length * .94f, radius * 2);
                    center = direction * length * .5f; rotation = Quaternion.FromToRotation(Vector3.up, direction);
                }
                else if (s.id.Contains("Hand") || s.id == "Head")
                {
                    shape = "Sphere"; var diameter = Mathf.Min(size.x, size.y, size.z) * .92f;
                    size = Vector3.one * diameter;
                }
                else if (s.id.Contains("LowerLeg"))
                {
                    size = new Vector3(Mathf.Min(size.x * .8f, .24f), length * .65f, Mathf.Min(size.z * .8f, .24f));
                    center = direction * length * .5f; rotation = Quaternion.FromToRotation(Vector3.up, direction);
                }
                else if (s.id.Contains("Foot"))
                { size = Vector3.Scale(size, new Vector3(.88f, .75f, .88f)); }
                else
                { size = Vector3.Scale(size, new Vector3(.82f, .82f, .82f)); }
                var f = frames.SingleOrDefault(x => x.child == s.id);
                specs[i] = new CharacterRigProfile.Body(s.id, s.visual_seed, Array.FindIndex(seeds, x => x.id == s.parent), origin,
                    s.prototype_mass_kg, shape, center, rotation, size, f == null ? Vector3.right : V(f.axis),
                    f == null ? Vector3.up : V(f.secondary_axis), f == null ? Vector4.zero :
                    new Vector4(f.hard_limit_degrees.lowX, f.hard_limit_degrees.highX, f.hard_limit_degrees.Y, f.hard_limit_degrees.Z), f?.drive_mode == "XYAndZ");
                fitRegions.Add(new FitRegion { body = s.id, vertices = samples.Count, boneLength = length, size = size, center = center,
                    method = s.id.Contains("LowerLeg") ? "Same-side leg+foot weight sum >= .5; geometric slice between knee and ankle; no weight edits" : "Body weight >= .5; bounds/quantiles" });
            }
            Write("Collider_Fit_Evidence.json", new FitEvidence { regions = fitRegions.ToArray() });
            var profile = ScriptableObject.CreateInstance<CharacterRigProfile>();
            profile.SetAuthoringData(specs, "Actual imported neutral vertices/weights >= .5; central region 5–95% bounds; limb radial p60 x .85, capped .39 bone span. PROVISIONAL fit01; no mesh modification.");
            return profile;
        }

        public static GameObject Construct(CharacterRigProfile profile, Scene scene, bool render)
        {
            profile.Validate();
            var root = new GameObject("R06_PhysicsPrototype_P02"); SceneManager.MoveGameObjectToScene(root, scene);
            var container = new GameObject("PhysicsBodies"); container.transform.SetParent(root.transform, false);
            var bodies = new Rigidbody[15]; var colliders = new Collider[15]; var joints = new ConfigurableJoint[14];
            for (var i = 0; i < bodies.Length; i++)
            {
                var s = profile.Bodies[i]; var go = new GameObject(s.Id); go.transform.SetParent(container.transform, false); go.transform.localPosition = s.Position;
                var body = go.AddComponent<Rigidbody>(); bodies[i] = body; body.mass = s.Mass;
                body.interpolation = RigidbodyInterpolation.Interpolate; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.solverIterations = profile.SolverIterations; body.solverVelocityIterations = profile.SolverVelocityIterations;
                body.maxAngularVelocity = profile.MaxAngularVelocity; body.maxDepenetrationVelocity = profile.MaxDepenetrationVelocity;
                body.sleepThreshold = profile.SleepThreshold; body.linearDamping = .05f; body.angularDamping = .05f;
                var shape = new GameObject("Collider"); shape.transform.SetParent(go.transform, false);
                shape.transform.localPosition = s.Center; shape.transform.localRotation = s.ColliderRotation;
                if (s.Shape == "Sphere") { var c = shape.AddComponent<SphereCollider>(); c.radius = s.Size.x * .5f; colliders[i] = c; }
                else if (s.Shape == "Capsule") { var c = shape.AddComponent<CapsuleCollider>(); c.radius = s.Size.x * .5f; c.height = s.Size.y; colliders[i] = c; }
                else { var c = shape.AddComponent<BoxCollider>(); c.size = s.Size; colliders[i] = c; }
                colliders[i].contactOffset = .002f;
                if (render) { AddShapeVisual(shape.transform, s, i); }
            }
            Physics.SyncTransforms();
            for (var i = 1; i < bodies.Length; i++)
            {
                var s = profile.Bodies[i]; var joint = bodies[i].gameObject.AddComponent<ConfigurableJoint>(); joints[i - 1] = joint;
                joint.connectedBody = bodies[s.Parent]; joint.autoConfigureConnectedAnchor = false;
                joint.anchor = Vector3.zero; joint.connectedAnchor = bodies[s.Parent].transform.InverseTransformPoint(bodies[i].position);
                joint.axis = s.Axis; joint.secondaryAxis = s.SecondaryAxis; joint.configuredInWorldSpace = false; joint.swapBodies = false;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = ConfigurableJointMotion.Limited;
                joint.angularYMotion = joint.angularZMotion = s.Hinge ? ConfigurableJointMotion.Locked : ConfigurableJointMotion.Limited;
                // Profile bounds describe physical child-relative twist. Unity's serialized
                // limit coordinate has the opposite sign, measured by the isolated limit probe.
                joint.lowAngularXLimit = new SoftJointLimit { limit = -s.Limits.y };
                joint.highAngularXLimit = new SoftJointLimit { limit = -s.Limits.x };
                joint.angularYLimit = new SoftJointLimit { limit = s.Limits.z };
                joint.angularZLimit = new SoftJointLimit { limit = s.Limits.w };
                joint.rotationDriveMode = s.Hinge ? RotationDriveMode.XYAndZ : RotationDriveMode.Slerp;
                joint.slerpDrive = joint.angularXDrive = joint.angularYZDrive = default;
                joint.projectionMode = JointProjectionMode.None; joint.enableCollision = false;
                joint.enablePreprocessing = profile.JointPreprocessing;
            }
            var simulation = root.AddComponent<CharacterSimulation>(); simulation.SetEditorBindings(profile, bodies, colliders, joints);
            return root;
        }

        private static void AddShapeVisual(Transform parent, CharacterRigProfile.Body body, int index)
        {
            var type = body.Shape == "Sphere" ? PrimitiveType.Sphere : body.Shape == "Capsule" ? PrimitiveType.Capsule : PrimitiveType.Cube;
            var visual = GameObject.CreatePrimitive(type); Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.name = "PhysicalShapePreview"; visual.transform.SetParent(parent, false);
            visual.transform.localScale = body.Shape == "Capsule" ? new Vector3(body.Size.x, body.Size.y * .5f, body.Size.z) : body.Size;
            var path = Path.GetDirectoryName(ProfilePath) + "/M_Physics_" + index + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.color = Color.HSVToRGB(index / 15f, .5f, .8f); AssetDatabase.CreateAsset(material, path);
            }
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void BuildScene()
        {
            var old = SceneManager.GetActiveScene();
            // A fresh batch editor has an untitled scene; Unity rejects additive creation in that state.
            // Interactive sessions must keep their unsaved work, so only the disposable batch scene is replaced.
            if (!Application.isBatchMode && string.IsNullOrEmpty(old.path))
            { throw new InvalidOperationException("Save the current untitled scene before building the test scene."); }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                Application.isBatchMode && string.IsNullOrEmpty(old.path) ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                rig.transform.position = Vector3.up;
                rig.AddComponent<PassivePrototypeControls>().Bind(rig.GetComponent<CharacterSimulation>());
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Ground";
                floor.transform.position = new Vector3(0, -.25f, 0); floor.transform.localScale = new Vector3(15, .5f, 15);
                var camera = new GameObject("Camera").AddComponent<Camera>(); camera.transform.position = new Vector3(4, 3, 6);
                camera.transform.LookAt(new Vector3(0, 1, 0)); camera.tag = "MainCamera";
                var light = new GameObject("Light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 2;
                light.transform.rotation = Quaternion.Euler(45, -30, 0);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally { if (old.IsValid() && old.isLoaded) { EditorSceneManager.CloseScene(scene, true); SceneManager.SetActiveScene(old); } }
        }

        public static void Write(string name, object data) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/" + name, JsonUtility.ToJson(data, true)); }
        private static Vector3 V(float[] a) => new(a[0], a[1], a[2]);
        private static float Quantile(IEnumerable<float> values, float quantile)
        { var ordered = values.OrderBy(x => x).ToArray(); return ordered[Mathf.RoundToInt((ordered.Length - 1) * quantile)]; }
    }
}
