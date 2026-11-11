using UnityEngine;
using UnityEngine.Rendering;

namespace PawArena.Gameplay.Maps
{
    /// <summary>Bounded spill visuals and wet-roof traction; never seals the skylight with collision.</summary>
    [DisallowMultipleComponent]
    public sealed class WaterTowerSpill : MonoBehaviour
    {
        private const int RingSegments = 64;
        private static readonly int WorldToMapId = Shader.PropertyToID("_WorldToMap");
        private static readonly int HoleRectId = Shader.PropertyToID("_HoleRect");
        private static readonly int ClipOpeningId = Shader.PropertyToID("_ClipOpening");
        private static readonly int FoamId = Shader.PropertyToID("_Foam");
        private readonly Mesh[] _meshes = new Mesh[4];
        private GameObject _root;
        private Transform _spread, _reservoir, _sheet, _foam;
        private Material _material;
        private ArenaMapRuntime _map;
        private Vector4 _opening;
        private Vector3 _source, _tankCenter;
        private float _spreadSeconds, _drainSeconds, _startedAt;
        private float _areaScale, _wetAcceleration, _wetBraking;
        private bool _playing;

        /// <summary>Builds four small meshes once in arena-local coordinates, hidden until Sudden Death.</summary>
        public void Initialize(ArenaMapRuntime map, Vector3 worldCenter, Vector3 worldForward,
            Material material, float spreadSeconds, float drainSeconds, float areaMultiplier,
            float wetAcceleration, float wetBraking)
        {
            if (material == null)
            {
                Debug.LogError("Water Tower spill material is not assigned on the arena prefab.", this);
                return;
            }
            _map = map;
            _opening = FindOpening(map);
            _areaScale = Mathf.Sqrt(Mathf.Clamp(areaMultiplier, .05f, 1));
            _wetAcceleration = Mathf.Clamp(wetAcceleration, .1f, 1);
            _wetBraking = Mathf.Clamp(wetBraking, .1f, 1);
            _material = new Material(material);
            _material.SetMatrix(WorldToMapId, map.transform.worldToLocalMatrix);
            _material.SetVector(HoleRectId, _opening);
            _tankCenter = map.transform.InverseTransformPoint(worldCenter);
            _tankCenter.y = 0;
            var forward = map.transform.InverseTransformDirection(worldForward).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            _source = _tankCenter + forward * 2.1f;
            _source.y = .14f;
            _spreadSeconds = Mathf.Max(1, spreadSeconds);
            _drainSeconds = Mathf.Max(_spreadSeconds, drainSeconds);

            _root = new GameObject("SD_Water_Runtime");
            _root.transform.SetParent(map.transform, false);
            _root.SetActive(false);
            _meshes[0] = BuildRoofSpread();
            _meshes[1] = BuildReservoir();
            _meshes[2] = BuildSheet(forward, right);
            _meshes[3] = BuildFoam();
            _spread = CreateSurface("SD_Water_RoofSpread", _meshes[0], true, false);
            _reservoir = CreateSurface("SD_Water_InsideTank", _meshes[1], false, false);
            _sheet = CreateSurface("SD_Water_SpillSheet", _meshes[2], false, false);
            _foam = CreateSurface("SD_Foam_ExpandingRing", _meshes[3], true, true);
        }

        /// <summary>Starts the reservoir, outward sheet, spreading pool and foam together.</summary>
        public void BeginSpill()
        {
            if (_root == null || _playing) { return; }
            _startedAt = Time.time;
            _playing = true;
            _root.SetActive(true);
            Present(0);
        }

        /// <summary>Stops and hides presentation when the round ends.</summary>
        public void StopSpill()
        {
            _playing = false;
            if (_root != null) { _root.SetActive(false); }
            if (_map == null) { return; }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var motor = _map.Actors[i].Motor;
                if (motor != null) { motor.ClearSurfaceTraction(this); }
            }
        }

        private void Update()
        {
            if (_playing) { Present(Time.time - _startedAt); }
        }

        private void FixedUpdate()
        {
            if (!_playing || _map == null || !_map.HasRoundStarted) { return; }
            for (var i = 0; i < _map.Actors.Count; i++)
            {
                var actor = _map.Actors[i];
                var motor = actor.Motor;
                if (motor == null) { continue; }
                var capsule = actor.Combatant != null ? actor.Combatant.Capsule : null;
                if (actor.IsEliminated || !motor.Grounded || capsule == null || !capsule.enabled)
                {
                    motor.ClearSurfaceTraction(this);
                    continue;
                }
                var foot = capsule.bounds.center;
                foot.y = capsule.bounds.min.y;
                if (IsWetRoof(foot)) { motor.RefreshSurfaceTraction(this, _wetAcceleration, _wetBraking); }
                else { motor.ClearSurfaceTraction(this); }
            }
        }

        private bool IsWetRoof(Vector3 worldFoot)
        {
            var roof = _map.transform.InverseTransformPoint(worldFoot);
            // Match the shader's roof/hole clipping; do not affect people below the roof or airborne.
            if (roof.y < -.15f || roof.y > .35f || Mathf.Abs(roof.x) > 9.72f || Mathf.Abs(roof.z) > 9.72f ||
                (roof.x >= _opening.x && roof.x <= _opening.z && roof.z >= _opening.y && roof.z <= _opening.w))
            { return false; }
            var pool = _spread.InverseTransformPoint(worldFoot);
            // Same rounded-square contour as BuildRoofSpread, in the animated pool's local frame.
            return Mathf.Pow(Mathf.Abs(pool.x) / 9.7f, 2f / .35f) +
                Mathf.Pow(Mathf.Abs(pool.z) / 9.7f, 2f / .35f) <= 1;
        }

        private void OnDisable() => StopSpill();

        private void OnDestroy()
        {
            if (_root != null) { Destroy(_root); }
            if (_material != null) { Destroy(_material); }
            foreach (var mesh in _meshes) { if (mesh != null) { Destroy(mesh); } }
        }

        private void Present(float elapsed)
        {
            var spread = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / _spreadSeconds));
            // Shrink about the outlet, keeping the smaller pool connected to the tank's spill sheet.
            _spread.localPosition = Vector3.Lerp(_source, Vector3.up * .14f, spread * _areaScale);
            var scale = Mathf.Lerp(.04f, _areaScale, spread);
            _spread.localScale = new Vector3(scale, 1, scale);
            var remaining = 1 - Mathf.Clamp01(elapsed / _drainSeconds);
            _reservoir.gameObject.SetActive(remaining > .01f);
            _reservoir.localPosition = _tankCenter + Vector3.up * .8f;
            _reservoir.localScale = new Vector3(1, remaining, 1);
            _sheet.gameObject.SetActive(remaining > .01f);
            _sheet.localPosition = Vector3.up * (.08f * Mathf.Sin(elapsed * 4) + .14f * (1 - remaining));
            _sheet.localScale = new Vector3(1, remaining, 1);
            _foam.gameObject.SetActive(elapsed < _spreadSeconds);
            _foam.localPosition = _source + Vector3.up * .025f;
            var radius = Mathf.Lerp(.35f, 4.8f * _areaScale, Mathf.Clamp01(elapsed / _spreadSeconds));
            _foam.localScale = new Vector3(radius, 1, radius);
        }

        private Transform CreateSurface(string name, Mesh mesh, bool clipOpening, bool foam)
        {
            var node = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            node.transform.SetParent(_root.transform, false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat(ClipOpeningId, clipOpening ? 1 : 0);
            properties.SetFloat(FoamId, foam ? 1 : 0);
            renderer.SetPropertyBlock(properties);
            return node.transform;
        }

        private static Vector4 FindOpening(ArenaMapRuntime map)
        {
            foreach (var filter in map.Geometry.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.name != "Skylight_InteriorReveal" || filter.sharedMesh == null) { continue; }
                var bounds = filter.sharedMesh.bounds;
                var min = new Vector3(float.PositiveInfinity, 0, float.PositiveInfinity);
                var max = new Vector3(float.NegativeInfinity, 0, float.NegativeInfinity);
                for (var i = 0; i < 8; i++)
                {
                    var local = bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var point = map.transform.InverseTransformPoint(filter.transform.TransformPoint(local));
                    min = Vector3.Min(min, point);
                    max = Vector3.Max(max, point);
                }
                return new Vector4(min.x, min.z, max.x, max.z);
            }
            // Authored footprint, used only when the reveal was renamed on a replacement model.
            return new Vector4(-7.1f, -2.1f, -3.5f, 4.9f);
        }

        private static Mesh BuildRoofSpread()
        {
            var vertices = new Vector3[RingSegments + 1];
            var triangles = new int[RingSegments * 3];
            for (var i = 0; i < RingSegments; i++)
            {
                var angle = i * Mathf.PI * 2 / RingSegments;
                var x = Mathf.Cos(angle);
                var z = Mathf.Sin(angle);
                vertices[i + 1] = new Vector3(9.7f * Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), .35f), 0,
                    9.7f * Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), .35f));
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % RingSegments + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            return CreateMesh("WaterRoofSpread", vertices, triangles);
        }

        private static Mesh BuildReservoir()
        {
            var vertices = new Vector3[RingSegments * 2 + 1];
            var triangles = new int[RingSegments * 9];
            vertices[RingSegments * 2] = Vector3.up * 2;
            for (var i = 0; i < RingSegments; i++)
            {
                var angle = i * Mathf.PI * 2 / RingSegments;
                vertices[i] = new Vector3(Mathf.Cos(angle) * 1.98f, 0, Mathf.Sin(angle) * 1.98f);
                vertices[i + RingSegments] = vertices[i] + Vector3.up * 2;
                var next = (i + 1) % RingSegments;
                var n = i * 9;
                triangles[n] = i; triangles[n + 1] = next; triangles[n + 2] = i + RingSegments;
                triangles[n + 3] = next; triangles[n + 4] = next + RingSegments; triangles[n + 5] = i + RingSegments;
                triangles[n + 6] = RingSegments * 2; triangles[n + 7] = next + RingSegments; triangles[n + 8] = i + RingSegments;
            }
            return CreateMesh("WaterReservoir", vertices, triangles);
        }

        private Mesh BuildSheet(Vector3 forward, Vector3 right)
        {
            const int rows = 16;
            const int columns = 8;
            var vertices = new Vector3[(rows + 1) * (columns + 1)];
            var triangles = new int[rows * columns * 6];
            for (var row = 0; row <= rows; row++)
            {
                var t = (float)row / rows;
                var center = _tankCenter + forward * Mathf.Lerp(1.65f, 5.4f, t);
                center.y = Mathf.Lerp(2.65f, .17f, t * t);
                for (var col = 0; col <= columns; col++)
                {
                    var index = row * (columns + 1) + col;
                    vertices[index] = center + right * ((col / (float)columns * 2 - 1) * Mathf.Lerp(1.35f, 2.6f, t));
                    if (row == rows || col == columns) { continue; }
                    var n = (row * columns + col) * 6;
                    triangles[n] = index; triangles[n + 1] = index + columns + 1; triangles[n + 2] = index + 1;
                    triangles[n + 3] = index + 1; triangles[n + 4] = index + columns + 1; triangles[n + 5] = index + columns + 2;
                }
            }
            return CreateMesh("WaterSpillSheet", vertices, triangles);
        }

        private static Mesh BuildFoam()
        {
            var vertices = new Vector3[RingSegments * 2];
            var triangles = new int[RingSegments * 6];
            for (var i = 0; i < RingSegments; i++)
            {
                var angle = i * Mathf.PI * 2 / RingSegments;
                var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                vertices[i * 2] = direction * .94f;
                vertices[i * 2 + 1] = direction;
                var next = (i + 1) % RingSegments * 2;
                var n = i * 6;
                triangles[n] = i * 2; triangles[n + 1] = next; triangles[n + 2] = i * 2 + 1;
                triangles[n + 3] = i * 2 + 1; triangles[n + 4] = next; triangles[n + 5] = next + 1;
            }
            return CreateMesh("WaterFoam", vertices, triangles);
        }

        private static Mesh CreateMesh(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
