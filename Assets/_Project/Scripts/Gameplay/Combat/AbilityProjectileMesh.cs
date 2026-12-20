using System.Collections.Generic;
using UnityEngine;

namespace PawArena.Gameplay.Combat
{
    // Local +Z is flight. The sweep radius is independent of these silhouettes.
    internal sealed class AbilityProjectileMesh
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<int> _indices = new();

        public static Mesh Shark()
        {
            var mesh = new AbilityProjectileMesh();
            const int sides = 10;
            var rings = new (float z, float radius)[]
                { (-.40f,.075f), (-.19f,.32f), (.14f,.46f), (.36f,.32f), (.49f,.09f) };
            Vector3 Point(int ring, int i)
            {
                float angle = i * (Mathf.PI * 2 / sides);
                var (z, radius) = rings[ring];
                return new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);
            }
            for (int i = 0; i < sides; i++)
            {
                for (int r = 0; r < rings.Length - 1; r++)
                {
                    var a = Point(r, i);
                    var b = Point(r, i + 1);
                    var c = Point(r + 1, i + 1);
                    var d = Point(r + 1, i);
                    mesh.Triangle(a, b, c);
                    mesh.Triangle(a, c, d);
                }
                mesh.Triangle(Vector3.forward * .52f, Point(4, i), Point(4, i + 1));
                mesh.Triangle(Vector3.back * .44f, Point(0, i + 1), Point(0, i));
            }
            mesh.Fin(new(0,.26f,.17f), new(0,.29f,-.16f), new(0,.89f,-.15f), Vector3.right * .07f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                mesh.Fin(new(0,0,-.28f), new(0,0,-.43f), new(0,.49f * sign,-.55f), Vector3.right * .05f);
                mesh.Fin(new(.2f * sign,0,.2f), new(.22f * sign,0,-.14f),
                    new(.92f * sign,-.09f,-.22f), Vector3.up * .065f);
            }
            return mesh.Build("Shark");
        }

        public static Mesh Blades()
        {
            var mesh = new AbilityProjectileMesh();
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, 90 * i, 0);
                mesh.Fin(q * new Vector3(-.18f,0,.05f), q * new Vector3(.21f,0,-.07f),
                    q * new Vector3(.12f,0,.56f), Vector3.up * .24f);
            }
            return mesh.Build("Wind blades");
        }

        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _indices.Add(i); _indices.Add(i + 1); _indices.Add(i + 2);
        }

        private void Fin(Vector3 a, Vector3 b, Vector3 tip, Vector3 thickness)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, tip - a), thickness) < 0) { thickness = -thickness; }
            var center = (a + b + tip) / 3;
            var upper = center + thickness;
            var lower = center - thickness;
            Triangle(a, b, upper); Triangle(b, tip, upper); Triangle(tip, a, upper);
            Triangle(b, a, lower); Triangle(tip, b, lower); Triangle(a, tip, lower);
        }

        private Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
