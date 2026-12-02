using System;
using PawArena.Core.Audio;
using PawArena.Core.Settings;
using PawArena.UI.Navigation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Settings
{
    /// <summary>Connects the authored settings controls to persisted player settings.</summary>
    [DisallowMultipleComponent]
    public sealed class SettingsView : MonoBehaviour
    {
        private const int AudioBusCount = 3;
        private const float ToggleHandleInset = 27f;
        private const float ToggleStateLabelOffset = 18f;
        private static readonly Color ToggleOnColor = new(0.28f, 0.9f, 0.42f, 1f);
        private static readonly Color ToggleOffColor = new(0.22f, 0.31f, 0.47f, 1f);

        [Header("Screen")]
        [SerializeField] private UIScreen _screen = null;

        [Header("Volume")]
        [SerializeField] private Slider[] _volumeSliders = new Slider[AudioBusCount];
        [SerializeField] private TMP_Text[] _volumePercentLabels = new TMP_Text[AudioBusCount];

        [Header("Preferences")]
        [SerializeField] private Button _screenShakeButton = null;
        [SerializeField] private TMP_Text _screenShakeLabel = null;
        [SerializeField] private RectTransform _screenShakeHandle = null;
        [SerializeField] private Image _screenShakeBackground = null;
        [SerializeField] private Button _copyrightedMusicButton = null;
        [SerializeField] private TMP_Text _copyrightedMusicLabel = null;
        [SerializeField] private RectTransform _copyrightedMusicHandle = null;
        [SerializeField] private Image _copyrightedMusicBackground = null;
        [SerializeField] private Sprite _toggleOnSprite = null;
        [SerializeField] private Sprite _toggleOffSprite = null;

        private ISettingsService _settings;
        private bool _isBound;
        private bool _isRefreshing;

        /// <summary>Binds the view to the settings source owned by the application profile.</summary>
        public void Bind(ISettingsService settings)
        {
            Unbind();
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            ResolveFallbackReferences();
            AddListeners();
            _settings.Changed += HandleSettingsChanged;
            if (_screen != null)
            {
                _screen.Shown += Refresh;
            }

            _isBound = true;
            Refresh();
        }

        /// <summary>Removes runtime listeners while leaving the shared settings service alive.</summary>
        public void Unbind()
        {
            if (!_isBound)
            {
                return;
            }

            RemoveListeners();
            if (_settings != null)
            {
                _settings.Changed -= HandleSettingsChanged;
            }

            if (_screen != null)
            {
                _screen.Shown -= Refresh;
            }

            _settings = null;
            _isBound = false;
        }

        private void OnDestroy() => Unbind();

        private void AddListeners()
        {
            VolumeSlider(0)?.onValueChanged.AddListener(HandleMusicVolumeChanged);
            VolumeSlider(1)?.onValueChanged.AddListener(HandleSoundsVolumeChanged);
            VolumeSlider(2)?.onValueChanged.AddListener(HandleInterfaceVolumeChanged);
            _screenShakeButton?.onClick.AddListener(HandleScreenShakeRequested);
            _copyrightedMusicButton?.onClick.AddListener(HandleCopyrightedMusicRequested);
        }

        private void RemoveListeners()
        {
            VolumeSlider(0)?.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            VolumeSlider(1)?.onValueChanged.RemoveListener(HandleSoundsVolumeChanged);
            VolumeSlider(2)?.onValueChanged.RemoveListener(HandleInterfaceVolumeChanged);
            _screenShakeButton?.onClick.RemoveListener(HandleScreenShakeRequested);
            _copyrightedMusicButton?.onClick.RemoveListener(HandleCopyrightedMusicRequested);
        }

        private void HandleMusicVolumeChanged(float value) => SetVolume(AudioBus.Music, value);
        private void HandleSoundsVolumeChanged(float value) => SetVolume(AudioBus.Sounds, value);
        private void HandleInterfaceVolumeChanged(float value) => SetVolume(AudioBus.Interface, value);

        private void SetVolume(AudioBus bus, float value)
        {
            if (!_isRefreshing)
            {
                _settings?.SetVolume(bus, value);
            }
        }

        private void HandleScreenShakeRequested()
        {
            if (_settings != null && !_isRefreshing)
            {
                _settings.SetScreenShakeEnabled(!_settings.Current.ScreenShakeEnabled);
            }
        }

        private void HandleCopyrightedMusicRequested()
        {
            if (_settings != null && !_isRefreshing)
            {
                _settings.SetCopyrightedMusicEnabled(!_settings.Current.CopyrightedMusicEnabled);
            }
        }

        private void HandleSettingsChanged(PlayerSettingsData settings) => Refresh(settings);

        private void Refresh()
        {
            if (_settings != null)
            {
                Refresh(_settings.Current);
            }
        }

        private void Refresh(PlayerSettingsData settings)
        {
            if (settings == null)
            {
                return;
            }

            _isRefreshing = true;
            SetVolumePresentation(0, settings.MusicVolume);
            SetVolumePresentation(1, settings.SoundsVolume);
            SetVolumePresentation(2, settings.InterfaceVolume);
            SetTogglePresentation(
                settings.ScreenShakeEnabled,
                _screenShakeLabel,
                _screenShakeHandle,
                _screenShakeBackground);
            SetTogglePresentation(
                settings.CopyrightedMusicEnabled,
                _copyrightedMusicLabel,
                _copyrightedMusicHandle,
                _copyrightedMusicBackground);

            _isRefreshing = false;
        }

        private void SetTogglePresentation(
            bool isEnabled,
            TMP_Text label,
            RectTransform handle,
            Image background)
        {
            if (label != null)
            {
                label.text = isEnabled ? "On" : "Off";
                var labelPosition = label.rectTransform.anchoredPosition;
                labelPosition.x = isEnabled
                    ? -ToggleStateLabelOffset
                    : ToggleStateLabelOffset;
                label.rectTransform.anchoredPosition = labelPosition;
            }

            if (background != null)
            {
                var sprite = isEnabled
                    ? _toggleOnSprite ?? _toggleOffSprite
                    : _toggleOffSprite ?? _toggleOnSprite;
                if (sprite != null)
                {
                    background.sprite = sprite;
                }

                background.color = isEnabled ? ToggleOnColor : ToggleOffColor;
            }

            if (handle == null)
            {
                return;
            }

            var anchorX = isEnabled ? 1f : 0f;
            handle.anchorMin = new Vector2(anchorX, 0.5f);
            handle.anchorMax = new Vector2(anchorX, 0.5f);
            handle.anchoredPosition = new Vector2(
                isEnabled ? -ToggleHandleInset : ToggleHandleInset,
                0f);
        }

        private void SetVolumePresentation(int index, float value)
        {
            var normalized = Mathf.Clamp01(value);
            VolumeSlider(index)?.SetValueWithoutNotify(normalized);
            var label = VolumeLabel(index);
            if (label != null)
            {
                label.text = Mathf.RoundToInt(normalized * 100f) + "%";
            }
        }

        private Slider VolumeSlider(int index) =>
            _volumeSliders != null && index >= 0 && index < _volumeSliders.Length
                ? _volumeSliders[index]
                : null;

        private TMP_Text VolumeLabel(int index) =>
            _volumePercentLabels != null && index >= 0 && index < _volumePercentLabels.Length
                ? _volumePercentLabels[index]
                : null;

        private void ResolveFallbackReferences()
        {
            _screen ??= FindComponent<UIScreen>("Window_Settings");
            EnsureArraySize(ref _volumeSliders);
            EnsureArraySize(ref _volumePercentLabels);
            for (var i = 0; i < AudioBusCount; i++)
            {
                _volumeSliders[i] ??= FindComponent<Slider>("Slider_" + i);
                _volumePercentLabels[i] ??= FindComponent<TMP_Text>("SliderPercent_" + i);
            }

            _screenShakeButton ??= FindComponent<Button>("Btn_ShakeToggle");
            _screenShakeLabel ??= FindComponent<TMP_Text>("ShakeToggleLabel");
            _screenShakeHandle ??= FindComponent<RectTransform>("Btn_ShakeToggle_Handle");
            _screenShakeBackground ??= _screenShakeButton?.GetComponent<Image>();
            _copyrightedMusicButton ??= FindComponent<Button>("Btn_MusicToggle");
            _copyrightedMusicLabel ??= FindComponent<TMP_Text>("CopyrightMusicToggleLabel");
            _copyrightedMusicHandle ??= FindComponent<RectTransform>("Btn_MusicToggle_Handle");
            _copyrightedMusicBackground ??= _copyrightedMusicButton?.GetComponent<Image>();

            _toggleOnSprite ??= _copyrightedMusicBackground != null
                ? _copyrightedMusicBackground.sprite
                : _screenShakeBackground?.sprite;
        }

        private T FindComponent<T>(string objectName) where T : Component
        {
            var descendants = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < descendants.Length; i++)
            {
                if (descendants[i].name == objectName)
                {
                    return descendants[i].GetComponent<T>();
                }
            }

            return null;
        }

        private static void EnsureArraySize<T>(ref T[] array) where T : UnityEngine.Object
        {
            if (array != null && array.Length == AudioBusCount)
            {
                return;
            }

            var resized = new T[AudioBusCount];
            if (array != null)
            {
                Array.Copy(array, resized, Mathf.Min(array.Length, resized.Length));
            }

            array = resized;
        }
    }
}
