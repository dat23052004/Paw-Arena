using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Events
{
    /// <summary>Draws code-authored circular layers for a themed Event Wheel.</summary>
    [DisallowMultipleComponent]
    public class EventWheelGraphic : MaskableGraphic
    {
        private const int SectorCount = 6;
        private const int ArcSubdivisions = 10;
        private const int RingSegmentCount = 24;

        [SerializeField] private EventWheelGraphicLayer _layer = EventWheelGraphicLayer.Disc;
        [SerializeField] private Color _primaryColor = new(0.11f, 0.055f, 0.18f, 1f);
        [SerializeField] private Color _secondaryColor = new(0.16f, 0.08f, 0.25f, 1f);
        [SerializeField] private Color _accentColor = new(0.64f, 0.12f, 1f, 1f);
        [SerializeField] private Color _specialColor = new(1f, 0.62f, 0.04f, 1f);
        [SerializeField, Range(0, SectorCount - 1)] private int _specialSectorIndex = 1;

        /// <summary>Applies the visual role and palette for this graphic layer.</summary>
        public void Configure(
            EventWheelGraphicLayer layer,
            Color primaryColor,
            Color secondaryColor,
            Color accentColor,
            Color specialColor,
            int specialSectorIndex = 1)
        {
            _layer = layer;
            _primaryColor = primaryColor;
            _secondaryColor = secondaryColor;
            _accentColor = accentColor;
            _specialColor = specialColor;
            _specialSectorIndex = Mathf.Clamp(specialSectorIndex, 0, SectorCount - 1);
            raycastTarget = false;
            SetVerticesDirty();
        }

        /// <summary>Applies a reusable Wheel presentation without changing this layer's role.</summary>
        public void ApplyPalette(
            Color primaryColor,
            Color secondaryColor,
            Color accentColor,
            Color specialColor)
        {
            _primaryColor = primaryColor;
            _secondaryColor = secondaryColor;
            _accentColor = accentColor;
            _specialColor = specialColor;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            var size = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height);
            if (size <= 0f)
            {
                return;
            }

            var radius = size * 0.5f;
            switch (_layer)
            {
                case EventWheelGraphicLayer.RuneRing:
                    DrawRuneRing(vertexHelper, radius);
                    break;
                case EventWheelGraphicLayer.Hub:
                    DrawHub(vertexHelper, radius);
                    break;
                case EventWheelGraphicLayer.Play:
                    var ink = new Color32(8, 23, 54, 255);
                    AddCircle(vertexHelper, radius, ink, 48);
                    AddCircle(vertexHelper, radius - 3, new Color32(76, 137, 255, 255), 48);
                    AddTriangle(vertexHelper, new Vector2(-.33f,.54f)*radius, new Vector2(.62f,0)*radius,
                        new Vector2(-.33f,-.54f)*radius, ink);
                    AddTriangle(vertexHelper, new Vector2(-.22f,.36f)*radius, new Vector2(.41f,0)*radius,
                        new Vector2(-.22f,-.36f)*radius, Color.white);
                    break;
                case EventWheelGraphicLayer.Pointer:
                    DrawPointer(vertexHelper);
                    break;
                default:
                    DrawDisc(vertexHelper, radius);
                    break;
            }
        }

        private void DrawDisc(VertexHelper vertexHelper, float radius)
        {
            var discRadius = radius * 0.96f;
            for (var sectorIndex = 0; sectorIndex < SectorCount; sectorIndex++)
            {
                var sectorColor = sectorIndex == _specialSectorIndex
                    ? _specialColor
                    : sectorIndex % 2 == 0 ? _primaryColor : _secondaryColor;
                if (_holiday)
                {
                    sectorColor = sectorIndex == _specialSectorIndex ? new Color32(238,142,8,255)
                        : sectorIndex == 5 ? new Color32(173,12,74,255)
                        : sectorIndex % 2 == 0 ? new Color32(5,30,102,255) : new Color32(3,81,151,255);
                }
                var centerAngle = 90f - sectorIndex * 60f;
                AddSector(
                    vertexHelper,
                    Vector2.zero,
                    discRadius,
                    centerAngle + 30f,
                    centerAngle - 30f,
                    sectorColor);
                if (_holiday)
                {
                    for (int j = -1; j <= 1; j += 2)
                    {
                        float a = (centerAngle + j * 21) * Mathf.Deg2Rad;
                        var pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * discRadius * (j < 0 ? .57f : .81f);
                        var vertical = Vector2.up * 8;
                        var horizontal = Vector2.right * 6;
                        Color tint = new Color32(255, 237, 158, 210);
                        AddQuad(vertexHelper, pos + vertical, pos + horizontal * .28f, pos - vertical, pos - horizontal * .28f, tint);
                        AddQuad(vertexHelper, pos + vertical * .2f, pos + horizontal, pos - vertical * .2f, pos - horizontal, tint);
                    }
                }
            }

            AddAnnulus(vertexHelper, discRadius, discRadius * 0.965f, _holiday ? new Color32(245,181,46,255) : new Color(0.025f, 0.012f, 0.05f, 1f), 72);
            for (var boundaryIndex = 0; boundaryIndex < SectorCount; boundaryIndex++)
            {
                var angle = 120f - boundaryIndex * 60f;
                AddRadialSeparator(vertexHelper, angle, discRadius * 0.18f, discRadius, 5f);
            }
        }

        private void DrawRuneRing(VertexHelper vertexHelper, float radius)
        {
            if (_holiday)
            {
                Color gold = new Color32(255, 202, 75, 255);
                AddAnnulus(vertexHelper, radius * .973f, radius * .816f, new Color32(49,13,34,255), 144);
                AddAnnulus(vertexHelper, radius * .96f, radius * .824f, gold, 144);
                for (int i = 0; i < 144; i++)
                    AddRingSlice(vertexHelper, radius * .948f, radius * .836f, i * 2.5f, (i + 1) * 2.5f,
                        i >= 36 && i < 108 ? new Color32(160, 15, 46, 255) : new Color32(51, 21, 57, 255));
                for (int i = 0; i < 30; i++)
                {
                    float angle = (i + .5f) * Mathf.PI / 15;
                    var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * .892f);
                    Color bulb = center.x < 0 ? new Color32(255,228,66,255) : new Color32(255,85,24,255);
                    float light = .5f + .5f * Mathf.Cos(angle * 3 + _lightPhase);
                    var halo = bulb;
                    halo.a = .10f + light * .21f;
                    AddSector(vertexHelper, center, radius * (.037f + .021f * light), 360, 0, halo);
                    AddSector(vertexHelper, center, radius * .029f, 360, 0, gold);
                    AddSector(vertexHelper, center, radius * .024f, 360, 0, Color.Lerp(bulb * .7f + new Color(0,0,0,.3f), bulb, light));
                    AddSector(vertexHelper, center, radius * (.008f + light * .012f), 360, 0, Color.Lerp(bulb,Color.white,light));
                }
                return;
            }
            AddAnnulus(vertexHelper, radius, radius * 0.88f, new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.32f), 72);
            AddAnnulus(vertexHelper, radius * 0.965f, radius * 0.925f, _accentColor, 72);
            AddAnnulus(vertexHelper, radius * 0.90f, radius * 0.86f, new Color(0.05f, 0.01f, 0.09f, 1f), 72);

            for (var segmentIndex = 0; segmentIndex < RingSegmentCount; segmentIndex++)
            {
                var centerAngle = 90f - segmentIndex * (360f / RingSegmentCount);
                var halfWidth = segmentIndex % 2 == 0 ? 3.8f : 2.4f;
                var color = segmentIndex % 2 == 0 ? Color.white : _accentColor;
                color.a = segmentIndex % 2 == 0 ? 0.92f : 0.72f;
                AddRingSlice(
                    vertexHelper,
                    radius * 0.91f,
                    radius * 0.875f,
                    centerAngle + halfWidth,
                    centerAngle - halfWidth,
                    color);
            }
        }

        private bool _holiday;
        public void SetHoliday(bool value) { _holiday = value; SetVerticesDirty(); }

        private float _lightPhase;
        private float _nextLightUpdate;
        private void Update()
        {
            if (!_holiday || _layer != EventWheelGraphicLayer.RuneRing || Time.unscaledTime < _nextLightUpdate) return;
            _nextLightUpdate = Time.unscaledTime + 1f / 24f;
            _lightPhase = Time.unscaledTime * 4.6f;
            SetVerticesDirty();
        }

        private void DrawHub(VertexHelper vertexHelper, float radius)
        {
            if (_holiday)
            {
                AddCircle(vertexHelper,radius*.93f,new Color32(255,209,96,255),64);
                AddCircle(vertexHelper,radius*.84f,_specialColor,64);
                AddCircle(vertexHelper,radius*.72f,new Color32(175,10,46,255),64);
                Color pad = new Color32(255,211,68,255);
                AddSector(vertexHelper, Vector2.down * radius * .15f, radius * .255f, 360, 0, pad);
                for (int side = -1; side <= 1; side += 2)
                {
                    AddSector(vertexHelper, new Vector2(.19f * side, -.28f) * radius, radius*.182f, 360, 0, pad);
                    AddSector(vertexHelper, new Vector2(.17f * side, .36f) * radius, radius*.148f, 360, 0, pad);
                    AddSector(vertexHelper, new Vector2(.45f * side, .13f) * radius, radius*.126f, 360, 0, pad);
                }
                return;
            }
            AddCircle(vertexHelper, radius, new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.22f), 48);
            AddCircle(vertexHelper, radius * 0.78f, new Color(0.22f, 0.03f, 0.42f, 1f), 48);
            AddAnnulus(vertexHelper, radius * 0.92f, radius * 0.76f, _accentColor, 48);
            AddCircle(vertexHelper, radius * 0.52f, new Color(0.78f, 0.48f, 1f, 1f), 48);
            AddCircle(vertexHelper, radius * 0.25f, Color.white, 32);
        }

        private void DrawPointer(VertexHelper vertexHelper)
        {
            var rect = rectTransform.rect;
            var top = rect.yMax;
            var bottom = rect.yMin;
            var halfWidth = rect.width * 0.46f;
            AddTriangle(
                vertexHelper,
                new Vector2(-halfWidth, top),
                new Vector2(halfWidth, top),
                new Vector2(0f, bottom),
                _holiday ? new Color32(255,179,14,255) : _accentColor);
            AddTriangle(
                vertexHelper,
                new Vector2(-halfWidth * 0.55f, top * 0.7f),
                new Vector2(halfWidth * 0.55f, top * 0.7f),
                new Vector2(0f, bottom * 0.62f),
                Color.white);
        }

        private static void AddSector(
            VertexHelper vertexHelper,
            Vector2 center,
            float radius,
            float startAngle,
            float endAngle,
            Color color)
        {
            var centerIndex = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, center, color);
            for (var arcIndex = 0; arcIndex <= ArcSubdivisions; arcIndex++)
            {
                var progress = arcIndex / (float)ArcSubdivisions;
                var angle = Mathf.Lerp(startAngle, endAngle, progress) * Mathf.Deg2Rad;
                AddVertex(
                    vertexHelper,
                    center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                    color);
                if (arcIndex > 0)
                {
                    vertexHelper.AddTriangle(centerIndex, centerIndex + arcIndex, centerIndex + arcIndex + 1);
                }
            }
        }

        private static void AddCircle(VertexHelper vertexHelper, float radius, Color color, int segments)
        {
            var centerIndex = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, Vector2.zero, color);
            for (var index = 0; index <= segments; index++)
            {
                var angle = index * 360f / segments * Mathf.Deg2Rad;
                AddVertex(vertexHelper, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, color);
                if (index > 0)
                {
                    vertexHelper.AddTriangle(centerIndex, centerIndex + index, centerIndex + index + 1);
                }
            }
        }

        private static void AddAnnulus(
            VertexHelper vertexHelper,
            float outerRadius,
            float innerRadius,
            Color color,
            int segments)
        {
            for (var index = 0; index < segments; index++)
            {
                var startAngle = index * 360f / segments;
                var endAngle = (index + 1) * 360f / segments;
                AddRingSlice(vertexHelper, outerRadius, innerRadius, startAngle, endAngle, color);
            }
        }

        private static void AddRingSlice(
            VertexHelper vertexHelper,
            float outerRadius,
            float innerRadius,
            float startAngle,
            float endAngle,
            Color color)
        {
            var startRadians = startAngle * Mathf.Deg2Rad;
            var endRadians = endAngle * Mathf.Deg2Rad;
            var startDirection = new Vector2(Mathf.Cos(startRadians), Mathf.Sin(startRadians));
            var endDirection = new Vector2(Mathf.Cos(endRadians), Mathf.Sin(endRadians));
            AddQuad(
                vertexHelper,
                startDirection * innerRadius,
                startDirection * outerRadius,
                endDirection * outerRadius,
                endDirection * innerRadius,
                color);
        }

        private void AddRadialSeparator(
            VertexHelper vertexHelper,
            float angle,
            float innerRadius,
            float outerRadius,
            float width)
        {
            var radians = angle * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            var perpendicular = new Vector2(-direction.y, direction.x) * width * 0.5f;
            Color color = _holiday ? (Color)new Color32(255,203,65,255) : new Color(0.015f, 0.008f, 0.03f, 1f);
            AddQuad(
                vertexHelper,
                direction * innerRadius - perpendicular,
                direction * outerRadius - perpendicular,
                direction * outerRadius + perpendicular,
                direction * innerRadius + perpendicular,
                color);
        }

        private static void AddTriangle(
            VertexHelper vertexHelper,
            Vector2 first,
            Vector2 second,
            Vector2 third,
            Color color)
        {
            var firstIndex = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, first, color);
            AddVertex(vertexHelper, second, color);
            AddVertex(vertexHelper, third, color);
            vertexHelper.AddTriangle(firstIndex, firstIndex + 1, firstIndex + 2);
        }

        private static void AddQuad(
            VertexHelper vertexHelper,
            Vector2 first,
            Vector2 second,
            Vector2 third,
            Vector2 fourth,
            Color color)
        {
            var firstIndex = vertexHelper.currentVertCount;
            AddVertex(vertexHelper, first, color);
            AddVertex(vertexHelper, second, color);
            AddVertex(vertexHelper, third, color);
            AddVertex(vertexHelper, fourth, color);
            vertexHelper.AddTriangle(firstIndex, firstIndex + 1, firstIndex + 2);
            vertexHelper.AddTriangle(firstIndex, firstIndex + 2, firstIndex + 3);
        }

        private static void AddVertex(VertexHelper vertexHelper, Vector2 position, Color color)
        {
            var vertex = UIVertex.simpleVert;
            vertex.position = position;
            vertex.color = color;
            vertexHelper.AddVert(vertex);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            raycastTarget = false;
            SetVerticesDirty();
        }
#endif
    }

    /// <summary>Identifies one code-authored layer of an Event Wheel.</summary>
    public enum EventWheelGraphicLayer
    {
        Disc,
        RuneRing,
        Hub,
        Pointer,
        Play
    }
}
