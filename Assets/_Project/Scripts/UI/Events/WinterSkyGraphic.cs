using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Events
{
    /// <summary>Single static mesh behind the holiday Pass. Regenerated only when the window changes size.</summary>
    public sealed class WinterSkyGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            var low = new Color32(4, 17, 49, 222);
            var high = new Color32(6, 51, 79, 226);
            mesh.AddVert(r.min, low, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMin,r.yMax), high, Vector2.zero);
            mesh.AddVert(r.max, high, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax,r.yMin), low, Vector2.zero);
            mesh.AddTriangle(0,1,2);
            mesh.AddTriangle(0,2,3);

            var random = new System.Random(2412);
            float Sample() => (float)random.NextDouble();
            float scale = Mathf.Min(r.width / 1920, r.height / 1080);
            if (scale <= 0) return;
            for (int i = 0; i < 165; i++)
            {
                var p = r.min + new Vector2(Sample() * r.width, Sample() * r.height);
                var size = scale * (1 + Sample() * 3);
                var snow = new Color(0.76f, .95f, 1, .3f + .52f * Sample());
                Disc(mesh, p, size, snow, false);
                if (i % 7 != 0) continue;
                for (int j = 0; j < 3; j++)
                {
                    float a = j * Mathf.PI / 3;
                    var arm = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (size * 4);
                    Line(mesh, p - arm, p + arm, scale * 1.8f, snow);
                }
            }

            var cord = new Color32(12, 38, 53, 255);
            var last = Vector2.zero;
            for (int i = 0; i <= 48; i++)
            {
                float t = i / 48f;
                var p = new Vector2(r.xMin + r.width * t, r.yMax - scale * (14 - 24 * Mathf.Cos(t * Mathf.PI * 8)));
                if (i != 0) Line(mesh, last, p, scale * 3, cord);
                last = p;
                var bulb = p - Vector2.up * (13 * scale);
                var tint = (i % 3) switch
                {
                    0 => new Color32(255, 66, 90, 255),
                    1 => new Color32(255, 210, 91, 255),
                    _ => new Color32(47, 255, 199, 255)
                };
                Line(mesh, p, bulb, 6 * scale, cord);
                Disc(mesh, bulb, 29 * scale, tint, true);
                Disc(mesh, bulb, 8 * scale, tint, false);
                Disc(mesh, bulb + Vector2.up * 2 * scale, 3 * scale, Color.white, false);
            }
        }

        private static void Disc(VertexHelper mesh, Vector2 p, float radius, Color tint, bool glow)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(p, tint, Vector2.zero);
            if (glow) tint.a = 0;
            for (int i = 0; i <= 12; i++)
            {
                float a = i * Mathf.PI / 6;
                mesh.AddVert(p + radius * new Vector2(Mathf.Sin(a), Mathf.Cos(a)), tint, Vector2.zero);
                if (i > 0) mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
        {
            var d = Vector2.Perpendicular(b - a).normalized * (.5f * width);
            int i = mesh.currentVertCount;
            mesh.AddVert(a - d,tint,Vector2.zero);
            mesh.AddVert(a + d,tint,Vector2.zero);
            mesh.AddVert(b + d,tint,Vector2.zero);
            mesh.AddVert(b - d,tint,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2);
            mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
