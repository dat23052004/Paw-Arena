using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PawArena.Gameplay.Combat
{
    // One dynamic, unlit draw per active actor. World-space strokes are converted
    // to local coordinates at render time, including for projectiles left behind.
    internal sealed class AbilityInk
    {
        private readonly List<Vector3> _points = new(4096);
        private readonly List<Color> _colors = new(4096);
        private readonly List<int> _triangles = new(8192);
        private readonly MeshRenderer _renderer;
        private readonly Mesh _mesh;
        private Matrix4x4 _toLocal;
        private float _opacity, _width;

        public AbilityInk(GameObject root, Material material)
        {
            _mesh = new Mesh { name = "Ability accents" };
            _mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = root.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.enabled = false;
        }

        public void Dispose()
        {
            if (Application.isPlaying) { Object.Destroy(_mesh); }
            else { Object.DestroyImmediate(_mesh); }
        }

        public void Begin()
        {
            _points.Clear();
            _colors.Clear();
            _triangles.Clear();
            _toLocal = _renderer.transform.worldToLocalMatrix;
        }

        public void Style(AbilityPresentation style, float fade = 1)
        {
            _opacity = Mathf.Clamp01(fade * style.Opacity);
            _width = style.Stroke;
        }

        public void Style(float opacity)
        {
            _opacity = Mathf.Clamp01(opacity);
            _width = 1;
        }

        public void Hide() => _renderer.enabled = false;
        public void End()
        {
            _renderer.enabled = _points.Count != 0;
            if (!_renderer.enabled) { return; }
            _mesh.Clear(false);
            _mesh.SetVertices(_points);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
        }

        private void Vertex(Vector3 point, Color color)
        {
            _points.Add(_toLocal.MultiplyPoint3x4(point));
            color.a *= _opacity;
            _colors.Add(color);
        }

        private void Triangle(int a, int b, int c)
        {
            _triangles.Add(a); _triangles.Add(b); _triangles.Add(c);
        }

        public static Color Alpha(Color color, float amount)
        {
            color.a *= Mathf.Clamp01(amount);
            return color;
        }

        public void Line(Vector3 start, Vector3 end, Vector3 halfWidth, Color from, Color to)
        {
            int i = _points.Count;
            halfWidth *= _width;
            Vertex(start - halfWidth, from);
            Vertex(start + halfWidth, from);
            Vertex(end + halfWidth, to);
            Vertex(end - halfWidth, to);
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        public void Kite(Vector3 start, Vector3 tip, Vector3 halfWidth, Color edge, Color center, float peak = .5f)
        {
            int i = _points.Count;
            var mid = Vector3.Lerp(start, tip, peak);
            halfWidth *= _width;
            Vertex(start, edge); Vertex(mid - halfWidth, edge); Vertex(tip, center);
            Vertex(mid + halfWidth, edge); Vertex(mid, center);
            Triangle(i, i + 1, i + 4); Triangle(i + 1, i + 2, i + 4);
            Triangle(i + 2, i + 3, i + 4); Triangle(i + 3, i, i + 4);
        }

        public void Star(Vector3 center, Vector3 x, Vector3 y, Color color, Color highlight)
        {
            Kite(center - x, center + x, y * .19f, color, highlight);
            Kite(center - y, center + y, x * .23f, color, highlight);
        }

        // A three-band stroke with a transparent fringe and a bright leading edge.
        public void Arc(Vector3 center, Vector3 x, Vector3 y, float radius, float width,
            float start, float degrees, Color color, Color highlight, float rise = 0, int segments = 32)
        {
            bool closed = Mathf.Abs(degrees) >= 359.9f && rise == 0;
            int steps = Mathf.Max(4, Mathf.CeilToInt(segments * Mathf.Abs(degrees) / 360f));
            width *= _width;
            for (int j = 0; j <= steps; j++)
            {
                float t = (float)j / steps;
                float angle = (start + degrees * t) * Mathf.Deg2Rad;
                var ray = x * Mathf.Cos(angle) + y * Mathf.Sin(angle);
                float w = closed ? width : width * Mathf.Sin(t * Mathf.PI);
                var p = center + ray * radius + Vector3.up * (t * rise);
                int i = _points.Count;
                Vertex(p - ray * (w * 1.7f), Alpha(color, 0));
                Vertex(p - ray * (w * .35f), color);
                Vertex(p, highlight);
                Vertex(p + ray * (w * .22f), Alpha(highlight, 0));
                if (j == 0) { continue; }
                for (int a = i; a < i + 3; a++)
                {
                    Triangle(a - 4, a - 3, a);
                    Triangle(a, a - 3, a + 1);
                }
            }
        }

        // A solid star with alternating inner and outer points.
        public void Badge(Vector3 center, Vector3 x, Vector3 y, int rays, float inner, Color core, Color rim)
        {
            int first = _points.Count;
            Vertex(center, core);
            for (int i = 0; i <= rays * 2; i++)
            {
                float a = i * Mathf.PI / rays;
                Vertex(center + (x * Mathf.Sin(a) + y * Mathf.Cos(a)) * (i % 2 == 0 ? 1 : inner), rim);
                if (i > 0) { Triangle(first, first + i, first + i + 1); }
            }
        }

        // Connect two circular rims. Orient the seam away from the visible lip.
        public void Frustum(Vector3 center, Vector3 x, Vector3 y, Vector3 rise,
            float bottom, float top, Color low, Color high)
        {
            for (int j = 0; j <= 24; j++)
            {
                float angle = j * Mathf.PI / 12;
                var dir = x * Mathf.Cos(angle) + y * Mathf.Sin(angle);
                int i = _points.Count;
                Vertex(center + dir * bottom, low);
                Vertex(center + rise + dir * top, high);
                if (j == 0) { continue; }
                Triangle(i - 2, i - 1, i);
                Triangle(i - 1, i + 1, i);
            }
        }

        public void Disc(Vector3 p, Vector3 x, Vector3 y, Color center, Color edge, int sides = 12)
        {
            int first = _points.Count;
            Vertex(p, center);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * (2 * Mathf.PI / sides);
                Vertex(p + x * Mathf.Cos(a) + y * Mathf.Sin(a), edge);
                if (i > 0) { Triangle(first, first + i, first + i + 1); }
            }
        }

        public void Heart(Vector3 center, Vector3 x, Vector3 y, Color edge, Color fill)
        {
            int first = _points.Count;
            Vertex(center, fill);
            for (int i = 0; i <= 24; i++)
            {
                float t = i * Mathf.PI / 12;
                float a = Mathf.Sin(t);
                float b = (13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t)) / 16;
                Vertex(center + x * (a * a * a) + y * b, edge);
                if (i > 0) { Triangle(first, first + i, first + i + 1); }
            }
            Star(center + y * .37f - x * .41f, x * .2f, y * .26f, fill, Color.white);
        }
    }
}
