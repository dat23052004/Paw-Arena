using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Shop
{
    /// <summary>Moves only the preview artwork, keeping odds, labels and button hitboxes still.</summary>
    [RequireComponent(typeof(Image)), DisallowMultipleComponent]
    public sealed class EggPreviewMotion : MonoBehaviour
    {
        private Image _image;
        private Sprite[] _variants;
        private Vector3 _scale;
        private Quaternion _rotation;
        private float _start, _phase;
        private bool _isShell;

        public static void Attach(Image image, Sprite[] variants, float phase, bool shell = false)
        {
            if (!image) return;
            if (!image.TryGetComponent<EggPreviewMotion>(out var motion))
            {
                motion = image.gameObject.AddComponent<EggPreviewMotion>();
            }
            if (!motion._image)
            {
                motion._image = image;
                motion._scale = image.transform.localScale;
                motion._rotation = image.transform.localRotation;
            }
            motion._variants = variants;
            motion._phase = phase;
            motion._isShell = shell;
            motion._start = Time.unscaledTime;
            image.preserveAspect = true;
        }

        private void Update()
        {
            float t = Time.unscaledTime - _start;
            float wave = Mathf.Sin(t * 2.65f + _phase);
            float pop = Mathf.Clamp01(t * 3.6f);
            float size = 1 - .18f * (1 - pop) * Mathf.Cos(pop * 5) + .019f * wave;
            if (_variants is { Length: > 1 })
            {
                float cycle = t / 2.45f + _phase * .25f;
                int index = Mathf.FloorToInt(cycle);
                var sprite = _variants[index % _variants.Length];
                if (sprite && _image.sprite != sprite) _image.sprite = sprite;
                float fade = Mathf.Clamp01(Mathf.Min(cycle - index, 1 - cycle + index) * 12);
                if (cycle > .5f) size *= Mathf.SmoothStep(.82f, 1, fade);
            }

            float tilt = _isShell ? 6 * wave + 2 * Mathf.Sin(5.3f * t) : 2.6f * wave;
            transform.localRotation = _rotation * Quaternion.Euler(0, 0, tilt);
            transform.localScale = _scale * size;
        }
    }
}
