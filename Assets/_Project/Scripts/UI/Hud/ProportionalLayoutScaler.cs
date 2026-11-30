using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Hud
{
    /// <summary>
    /// Uniformly scales the direct children of a layout container when its RectTransform size changes.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ProportionalLayoutScaler : MonoBehaviour
    {
        [Header("Scale Reference")]
        [SerializeField] private Vector2 _referenceSize = new Vector2(110f, 111f);
        [SerializeField, Min(0.01f)] private float _minimumScale = 0.25f;
        [SerializeField, Min(0.01f)] private float _maximumScale = 4f;

        private RectTransform _rectTransform;
        private float _appliedScale = -1f;

        private void OnEnable()
        {
            CacheReferences();
            ApplyScale();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            CacheReferences();
            ApplyScale();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _referenceSize.x = Mathf.Max(0.01f, _referenceSize.x);
            _referenceSize.y = Mathf.Max(0.01f, _referenceSize.y);
            _minimumScale = Mathf.Max(0.01f, _minimumScale);
            _maximumScale = Mathf.Max(_minimumScale, _maximumScale);

            CacheReferences();
            ApplyScale();
        }
#endif

        private void CacheReferences()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }
        }

        private void ApplyScale()
        {
            if (_rectTransform == null || _referenceSize.x <= 0f || _referenceSize.y <= 0f)
            {
                return;
            }

            var currentSize = _rectTransform.rect.size;
            var widthScale = currentSize.x / _referenceSize.x;
            var heightScale = currentSize.y / _referenceSize.y;
            var scale = Mathf.Clamp(Mathf.Min(widthScale, heightScale), _minimumScale, _maximumScale);

            if (Mathf.Approximately(scale, _appliedScale))
            {
                return;
            }

            _appliedScale = scale;
            var childScale = new Vector3(scale, scale, 1f);

            for (var index = 0; index < _rectTransform.childCount; index++)
            {
                _rectTransform.GetChild(index).localScale = childScale;
            }

            LayoutRebuilder.MarkLayoutForRebuild(_rectTransform);
        }
    }
}
