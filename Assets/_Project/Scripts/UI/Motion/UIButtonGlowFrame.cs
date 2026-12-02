using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PawArena.UI.Motion
{
    /// <summary>Adds a soft outer glow by reusing the button Image's own generated mesh.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Graphic), typeof(Selectable))]
    public sealed class UIButtonGlowFrame : BaseMeshEffect,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        ISelectHandler,
        IDeselectHandler
    {
        private const float TransitionDuration = 0.18f;
        private const float PressTransitionDuration = 0.07f;
        private const float RestStrength = 0.28f;
        private const float HoverStrength = 0.78f;
        private const float SelectedStrength = 1f;
        private const float PressedStrength = 0.58f;
        private const float DisabledStrength = 0.08f;
        private const float MarkerOriginal = 0f;
        private const float MarkerGlow = 1f;

        private static readonly Vector2[] GlowDirections =
        {
            new(1f, 0f),
            new(0.9238795f, 0.3826834f),
            new(0.7071068f, 0.7071068f),
            new(0.3826834f, 0.9238795f),
            new(0f, 1f),
            new(-0.3826834f, 0.9238795f),
            new(-0.7071068f, 0.7071068f),
            new(-0.9238795f, 0.3826834f),
            new(-1f, 0f),
            new(-0.9238795f, -0.3826834f),
            new(-0.7071068f, -0.7071068f),
            new(-0.3826834f, -0.9238795f),
            new(0f, -1f),
            new(0.3826834f, -0.9238795f),
            new(0.7071068f, -0.7071068f),
            new(0.9238795f, -0.3826834f)
        };

        private static readonly GlowRing[] GlowRings =
        {
            new(9.5f, 0.025f),
            new(5.5f, 0.05f),
            new(2.5f, 0.08f)
        };

        [Header("References")]
        [SerializeField] private Selectable _selectable = null;

        [Header("Appearance")]
        [SerializeField] private Color _accentColor = new(0.44f, 0.89f, 0.99f, 1f);
        [SerializeField, Range(0.5f, 2f)] private float _radiusScale = 1f;

        private readonly List<UIVertex> _sourceVertices = new(64);
        private readonly List<UIVertex> _outputVertices = new(4096);
        private Tween _transition;
        private float _animatedStrength = RestStrength;
        private bool _isPointerInside;
        private bool _isPressed;
        private bool _isSelected;

        /// <summary>Configures the source selectable and the halo accent used by its own Image.</summary>
        public void Configure(Selectable selectable, Color accentColor, float radiusScale = 1f)
        {
            _selectable = selectable;
            _accentColor = accentColor;
            _radiusScale = Mathf.Clamp(radiusScale, 0.5f, 2f);
            ApplyImmediate();
        }

        /// <inheritdoc />
        public override void ModifyMesh(VertexHelper vertexHelper)
        {
            if (!IsActive() || vertexHelper.currentVertCount == 0)
            {
                return;
            }

            _sourceVertices.Clear();
            vertexHelper.GetUIVertexStream(_sourceVertices);
            if (_sourceVertices.Count == 0)
            {
                return;
            }

            var copiesPerVertex = GlowRings.Length * GlowDirections.Length + 1;
            var requiredCapacity = _sourceVertices.Count * copiesPerVertex;
            if (_outputVertices.Capacity < requiredCapacity)
            {
                _outputVertices.Capacity = requiredCapacity;
            }

            _outputVertices.Clear();
            AddGlowGeometry();
            AddOriginalGeometry();

            vertexHelper.Clear();
            vertexHelper.AddUIVertexTriangleStream(_outputVertices);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isPointerInside = true;
            AnimateToCurrentState();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPointerInside = false;
            _isPressed = false;
            AnimateToCurrentState();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!CanInteract())
            {
                return;
            }

            _isPressed = true;
            AnimateToCurrentState();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            AnimateToCurrentState();
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isSelected = true;
            AnimateToCurrentState();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            AnimateToCurrentState();
        }

        protected override void Awake()
        {
            base.Awake();
            EnsureReferences();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            EnsureReferences();
            ApplyImmediate();
        }

        protected override void OnDisable()
        {
            KillTransition();
            _isPointerInside = false;
            _isPressed = false;
            _isSelected = false;
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            KillTransition();
            base.OnDestroy();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            EnsureReferences();
            _radiusScale = Mathf.Clamp(_radiusScale, 0.5f, 2f);
            if (!Application.isPlaying)
            {
                ApplyImmediate();
            }
        }
#endif

        private void AddGlowGeometry()
        {
            for (var ringIndex = 0; ringIndex < GlowRings.Length; ringIndex++)
            {
                var ring = GlowRings[ringIndex];
                var alpha = Mathf.Clamp01(_animatedStrength * ring.Alpha);
                var glowColor = (Color32)_accentColor;
                glowColor.a = (byte)Mathf.RoundToInt(alpha * byte.MaxValue);

                for (var directionIndex = 0; directionIndex < GlowDirections.Length; directionIndex++)
                {
                    var offset = GlowDirections[directionIndex] * ring.Radius * _radiusScale;
                    for (var vertexIndex = 0; vertexIndex < _sourceVertices.Count; vertexIndex++)
                    {
                        var vertex = _sourceVertices[vertexIndex];
                        var position = vertex.position;
                        position.x += offset.x;
                        position.y += offset.y;
                        vertex.position = position;
                        vertex.color = glowColor;
                        var textureCoordinate = vertex.uv0;
                        textureCoordinate.z = MarkerGlow;
                        vertex.uv0 = textureCoordinate;
                        _outputVertices.Add(vertex);
                    }
                }
            }
        }

        private void AddOriginalGeometry()
        {
            for (var vertexIndex = 0; vertexIndex < _sourceVertices.Count; vertexIndex++)
            {
                var vertex = _sourceVertices[vertexIndex];
                var textureCoordinate = vertex.uv0;
                textureCoordinate.z = MarkerOriginal;
                vertex.uv0 = textureCoordinate;
                _outputVertices.Add(vertex);
            }
        }

        private void AnimateToCurrentState()
        {
            if (!isActiveAndEnabled || graphic == null)
            {
                return;
            }

            var targetStrength = ResolveStrength();
            var duration = _isPressed ? PressTransitionDuration : TransitionDuration;

            KillTransition();
            _transition = DOTween.To(
                    () => _animatedStrength,
                    SetAnimatedStrength,
                    targetStrength,
                    duration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetRecyclable(true)
                .SetTarget(this)
                .SetLink(gameObject, LinkBehaviour.KillOnDestroy)
                .OnComplete(() => _transition = null);
        }

        private void ApplyImmediate()
        {
            SetAnimatedStrength(ResolveStrength());
        }

        private void SetAnimatedStrength(float strength)
        {
            _animatedStrength = strength;
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        private float ResolveStrength()
        {
            if (!CanInteract())
            {
                return DisabledStrength;
            }

            if (_isPressed)
            {
                return PressedStrength;
            }

            if (_isSelected)
            {
                return SelectedStrength;
            }

            return _isPointerInside ? HoverStrength : RestStrength;
        }

        private void EnsureReferences()
        {
            _selectable ??= GetComponent<Selectable>();
        }

        private bool CanInteract() => _selectable == null || _selectable.IsInteractable();

        private void KillTransition()
        {
            if (_transition != null && _transition.IsActive())
            {
                _transition.Kill(false);
            }

            _transition = null;
        }

        private readonly struct GlowRing
        {
            public GlowRing(float radius, float alpha)
            {
                Radius = radius;
                Alpha = alpha;
            }

            public float Radius { get; }
            public float Alpha { get; }
        }
    }
}
