using UnityEngine;
using UnityEngine.UI;

namespace PawArena.Gameplay.Match
{
    /// <summary>Displays a non-interactive world-space marker above a team member.</summary>
    [DisallowMultipleComponent]
    public sealed class TeamMemberIndicator : MonoBehaviour
    {
        private const string VisualRootName = "TeammateIndicator";
        private const string LabelText = "TEAM";

        private static readonly Color32 MarkerColor = new(19, 183, 92, 249);
        private static readonly Color32 ShadowColor = new(7, 16, 42, 220);
        private static readonly Color32[] OpponentColors =
        {
            new(225, 53, 78, 245), new(42, 114, 225, 245), new(228, 119, 18, 245),
            new(152, 69, 221, 245), new(10, 154, 175, 245), new(219, 62, 159, 245)
        };

        [Header("World Marker")]
        [SerializeField] private Vector3 _localOffset = new(0f, 2.34f, 0f);
        [SerializeField] private Vector2 _size = new(140f, 39f);
        [SerializeField, Min(0.001f)] private float _worldScale = 0.006f;

        private RectTransform _visualRoot;
        private Camera _camera;
        private bool _initialized;

        /// <summary>Gets whether the team marker is currently visible.</summary>
        public bool IsVisible => _visualRoot != null && _visualRoot.gameObject.activeSelf;

        private void Awake()
        {
            _camera = Camera.main;
            Initialize();
            SetVisible(false);
        }

        // Cinemachine can switch views later in the same frame as the arena spawn.
        private void OnEnable() => Canvas.preWillRenderCanvases += FaceCamera;

        private void OnDisable() => Canvas.preWillRenderCanvases -= FaceCamera;

        private void FaceCamera()
        {
            if (!IsVisible || _camera == null)
            {
                return;
            }

            _visualRoot.rotation = _camera.transform.rotation;
        }

        private void OnValidate()
        {
            _size.x = Mathf.Max(100f, _size.x);
            _size.y = Mathf.Max(28f, _size.y);
            _worldScale = Mathf.Max(0.001f, _worldScale);
        }

        /// <summary>Creates or binds the world-space presentation.</summary>
        public bool Initialize()
        {
            if (_initialized)
            {
                return true;
            }

            _visualRoot = transform.Find(VisualRootName) as RectTransform;
            if (_visualRoot == null)
            {
                BuildView();
            }

            if (_visualRoot == null)
            {
                return false;
            }

            ConfigureRoot();
            _initialized = true;
            return true;
        }

        /// <summary>Shows or hides the marker without affecting the actor.</summary>
        public void SetVisible(bool visible)
        {
            if (!Initialize())
            {
                return;
            }

            _visualRoot.gameObject.SetActive(visible);
            if (visible) { FaceCamera(); }
        }

        public void ShowTeam(int teamIndex, bool teammate)
        {
            if (!Initialize()) { return; }
            var color = teammate ? MarkerColor : OpponentColors[teamIndex % OpponentColors.Length];
            _visualRoot.Find("Background").GetComponent<Image>().color = color;
            _visualRoot.Find("Pointer").GetComponent<Image>().color = color;
            _visualRoot.Find("Label").GetComponent<Text>().text = $"{LabelText} {teamIndex + 1}";
            SetVisible(true);
        }

        private void BuildView()
        {
            var root = new GameObject(
                VisualRootName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasGroup));
            root.transform.SetParent(transform, false);
            _visualRoot = root.GetComponent<RectTransform>();

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;

            var group = root.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            var background = CreateImage(root.transform, "Background", MarkerColor);
            background.sprite = Resources.Load<Sprite>("Plaza/Frame");
            background.type = Image.Type.Sliced;
            background.pixelsPerUnitMultiplier = 1.55f;
            Stretch(background.rectTransform, Vector2.zero, Vector2.zero);

            var shadow = background.gameObject.AddComponent<Outline>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(2f, -2f);
            shadow.useGraphicAlpha = true;

            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(root.transform, false);
            var labelRect = labelObject.GetComponent<RectTransform>();
            var label = labelObject.GetComponent<Text>();
            label.text = LabelText;
            label.font = Resources.Load<Font>("Fonts/Fredoka-SemiBold");
            // Rasterize at double density so the small world label stays legible at a distance.
            labelRect.anchorMin = labelRect.anchorMax = new Vector2(.5f, .5f);
            labelRect.sizeDelta = (_size - new Vector2(12, 4)) * 2;
            labelRect.localScale = Vector3.one * .5f;
            label.fontStyle = FontStyle.Normal;
            label.fontSize = 52;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 52;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.raycastTarget = false;

            var pointer = CreateImage(root.transform, "Pointer", MarkerColor);
            var pointerRect = pointer.rectTransform;
            pointerRect.anchorMin = new Vector2(0.5f, 0f);
            pointerRect.anchorMax = new Vector2(0.5f, 0f);
            pointerRect.pivot = new Vector2(0.5f, 0.5f);
            pointerRect.sizeDelta = new Vector2(13f, 13f);
            pointerRect.anchoredPosition = new Vector2(0f, -5f);
            pointerRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        private void ConfigureRoot()
        {
            _visualRoot.sizeDelta = _size;
            _visualRoot.localPosition = _localOffset;
            _visualRoot.localScale = Vector3.one * _worldScale;
            _visualRoot.localRotation = Quaternion.identity;
        }

        private static Image CreateImage(Transform parent, string objectName, Color color)
        {
            var imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(parent, false);
            var image = imageObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
