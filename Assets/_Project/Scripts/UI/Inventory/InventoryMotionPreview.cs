using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Inventory
{
    /// <summary>One silent sheet animation for the selected item. No live character, camera or player input.</summary>
    public sealed class InventoryMotionPreview : RawImage
    {
        private const int Columns = 6;
        private float _seconds;
        private double _start;
        private int _frame = -1;

        public void Show(Texture2D sheet, float seconds)
        {
            if (texture == sheet && gameObject.activeSelf) { return; }
            texture = sheet;
            raycastTarget = false;
            _seconds = Mathf.Max(.1f, seconds);
            gameObject.SetActive(sheet != null);
            if (sheet == null) { return; }
            _start = Time.unscaledTimeAsDouble;
            _frame = -1;
            Update();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            // Rounded window using the same material and UVs as the atlas.
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width <= 0 || rect.height <= 0) { return; }
            var radius = Mathf.Min(rect.width, rect.height) * .105f;
            mesh.AddVert(rect.center, color, uvRect.center);
            for (int corner = 0; corner < 4; corner++)
            {
                var origin = new Vector2(corner == 0 || corner == 3 ? rect.xMax - radius : rect.xMin + radius,
                    corner < 2 ? rect.yMax - radius : rect.yMin + radius);
                for (int i = 0; i <= 6; i++)
                {
                    float a = (corner + i / 6f) * Mathf.PI * .5f;
                    var p = origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    var uv = Rect.NormalizedToPoint(uvRect, Rect.PointToNormalized(rect, p));
                    mesh.AddVert(p, color, uv);
                    int last = mesh.currentVertCount - 1;
                    if (last > 1) { mesh.AddTriangle(0, last, last - 1); }
                }
            }
            mesh.AddTriangle(0, 1, mesh.currentVertCount - 1);
        }

        private void Update()
        {
            if (texture == null) { return; }
            float progress = (float)((Time.unscaledTimeAsDouble - _start) % _seconds) / _seconds;
            int frame = Mathf.Min(Columns * Columns - 1, (int)(progress * Columns * Columns));
            if (_frame == frame) { return; }
            _frame = frame;
            const float cell = 1f / Columns;
            float inset = .5f / texture.width;
            uvRect = new Rect(frame % Columns * cell + inset, 1 - (frame / Columns + 1) * cell + inset,
                cell - 2 * inset, cell - 2 * inset);
        }
    }
}
