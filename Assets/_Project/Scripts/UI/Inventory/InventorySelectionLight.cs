using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Inventory
{
    /// <summary>A luminous rim with a transparent center.</summary>
    public sealed class InventorySelectionLight : MaskableGraphic
    {
        public void ShowOn(RectTransform card)
        {
            if (transform.parent == card && gameObject.activeSelf) { return; }

            raycastTarget = false;
            rectTransform.SetParent(card, false);
            rectTransform.SetAsLastSibling();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
            gameObject.SetActive(true);

            // Brief flash on selection, then keep the card lit without looping.
            canvasRenderer.SetAlpha(1f);
            CrossFadeAlpha(.98f, .16f, true);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            if (rect.width <= 0f || rect.height <= 0f) { return; }

            const int segments = 6;
            const int points = (segments + 1) * 4;
            // A narrow white core fades toward the inside, leaving the icon and rarity fill intact.
            for (var ring = 0; ring < 5; ring++)
            {
                var inset = ring switch { 0 => 12f, 1 => 6f, 2 => 4f, 3 => 1f, _ => -1f };
                byte alpha = ring switch { 0 => 0, 1 => 115, 2 => 255, 3 => 255, _ => 0 };
                var tint = new Color32(255, 255, 255, alpha);
                var half = rect.size * .5f - Vector2.one * inset;
                var radius = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * .135f - inset);
                var first = mesh.currentVertCount;
                for (var corner = 0; corner < 4; corner++)
                {
                    var origin = rect.center + new Vector2(
                        (corner == 0 || corner == 3 ? 1 : -1) * (half.x - radius),
                        (corner < 2 ? 1 : -1) * (half.y - radius));
                    for (var i = 0; i <= segments; i++)
                    {
                        var angle = (corner + i / (float)segments) * Mathf.PI * .5f;
                        var point = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                        mesh.AddVert(point, tint, Vector2.zero);
                    }
                }

                if (ring == 0) { continue; }
                for (var i = 0; i < points; i++)
                {
                    var a = first + i;
                    var b = first + (i + 1) % points;
                    mesh.AddTriangle(a - points, b, a);
                    mesh.AddTriangle(a - points, b - points, b);
                }
            }
        }
    }
}
