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

        private ISettingsService _settings;
        private bool _isBound;
        private bool _isRefreshing;

        /// <summary>Binds the view to the settings source owned by the application profile.</summary>
        public void Bind(ISettingsService settings)
        {
            Unbind();
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            ResolveFallbackReferences();
            StyleWindow();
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
            _sensitivity?.onValueChanged.AddListener(ChangeSensitivity);
            _giftButton?.onClick.AddListener(ChangeGifts);
            _partyButton?.onClick.AddListener(ChangeParty);
            _screenShakeButton?.onClick.AddListener(HandleScreenShakeRequested);
            _copyrightedMusicButton?.onClick.AddListener(HandleCopyrightedMusicRequested);
        }

        private void RemoveListeners()
        {
            VolumeSlider(0)?.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            VolumeSlider(1)?.onValueChanged.RemoveListener(HandleSoundsVolumeChanged);
            VolumeSlider(2)?.onValueChanged.RemoveListener(HandleInterfaceVolumeChanged);
            _sensitivity?.onValueChanged.RemoveListener(ChangeSensitivity);
            _giftButton?.onClick.RemoveListener(ChangeGifts);
            _partyButton?.onClick.RemoveListener(ChangeParty);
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
            LobbySwitch.Set(_screenShakeButton, _screenShakeBackground, _screenShakeHandle,
                _screenShakeLabel, settings.ScreenShakeEnabled);
            LobbySwitch.Set(_copyrightedMusicButton, _copyrightedMusicBackground, _copyrightedMusicHandle,
                _copyrightedMusicLabel, settings.CopyrightedMusicEnabled);
            if (_sensitivity) _sensitivity.SetValueWithoutNotify(settings.LookMultiplier);
            if (_speed) _speed.text = settings.LookMultiplier.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"x";
            if (_gifts) _gifts.text = PolicyName(settings.GiftsPolicy);
            if (_party) _party.text = PolicyName(settings.InvitePolicy);
            _isRefreshing = false;
        }

        private Slider _sensitivity;
        private TMP_Text _speed, _gifts, _party;
        private Button _giftButton, _partyButton;
        private bool _styled;

        private static void Place(Transform tr, float x,float y,float w,float h)
        {
            var rect = (RectTransform)tr;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one*.5f;
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,y);
        }

        private static void Type(TMP_Text text,float size,TextAlignmentOptions align)
        {
            text.enabled = true;
            text.alignment = align;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSize = text.fontSizeMax = size;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = Color.white;
            text.characterSpacing = 0;
        }

        private void StyleWindow()
        {
            if (!_screen || _styled) return;
            _styled = true;
            var root = _screen.transform;
            var content = root.Find("SettingsContentPanel");
            if (!content) return;
            var outside = root.GetComponent<Image>();
            if (outside) outside.enabled = false;
            Place(content,0,-35,494,600);
            PlazaStyle.Skin(content.GetComponent<Image>(),"Panel",1.7f);
            var title = root.Find("SettingsHeaderPanel/Title_Settings").GetComponent<TMP_Text>();
            title.gameObject.SetActive(true);
            Place(title.transform,-65,322,360,63);
            Type(title,42,TextAlignmentOptions.Left);
            Place(root.Find("SettingsHeaderPanel/Close_Settings"),238,283,56,56);
            var rows = new[] {"SettingsMusicVolumeRow","SettingsSoundsVolumeRow","SettingsInterfaceVolumeRow",
                "SettingsSensitivityRow","SettingsShakeRow","SettingsCopyrightMusicRow","SettingsGiftsRow",
                "SettingsPartyRow","SettingsCodeRow"};
            for (int i=0;i<rows.Length;i++)
            {
                var panel = content.Find(i<4?"SettingsAudioPanel":i<8?"SettingsPreferencesPanel":"SettingsRedeemPanel");
                var row = panel.Find(rows[i]);
                Place(row,0,251-i*62.75f-(i==8?4:0),467,54);
                var bg = row.GetComponent<Image>();
                PlazaStyle.Skin(bg,"Frame",2.65f);
                bg.color = new Color32(20,41,86,255);
                if (i==8) { StyleCode(row); continue; }
                var label = row.GetChild(0).GetComponent<TMP_Text>();
                if (label)
                {
                    float width=i<4?153:i<6?330:289;
                    Place(label.transform,-219+width*.5f,0,width,49);
                    Type(label,25,TextAlignmentOptions.Left);
                }
            }
            _sensitivity = FindComponent<Slider>("Slider_3");
            _speed = FindComponent<TMP_Text>("SliderPercent_3");
            _sensitivity.minValue = .1f;
            _sensitivity.maxValue = 3;
            _sensitivity.wholeNumbers = false;
            for (int i=0;i<4;i++)
            {
                var slider = i<3 ? VolumeSlider(i) : _sensitivity;
                var value = i<3 ? VolumeLabel(i) : _speed;
                Place(slider.transform,36,0,183,13);
                slider.transition = Selectable.Transition.None;
                var track = slider.GetComponent<Image>();
                track.raycastPadding = new Vector4(-9,-17,-9,-17);
                PlazaStyle.Skin(track,"Frame",4);
                track.color = new Color32(5,14,37,255);
                var fill = slider.fillRect.GetComponent<Image>();
                PlazaStyle.Skin(fill,"Frame",4);
                fill.color = new Color32(89,226,60,255);
                slider.fillRect.sizeDelta = Vector2.zero;
                slider.fillRect.anchoredPosition = Vector2.zero;
                var handle = slider.handleRect.GetComponent<Image>();
                handle.sprite = _screenShakeHandle.GetComponent<Image>().sprite;
                handle.canvasRenderer.SetColor(Color.white);
                handle.color = Color.white;
                handle.type = Image.Type.Simple;
                slider.handleRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,30);
                slider.handleRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,30);
                Place(value.transform,184,0,74,48);
                Type(value,24,TextAlignmentOptions.Right);
            }
            Place(_screenShakeButton.transform,175,0,93,47);
            Place(_copyrightedMusicButton.transform,175,0,93,47);
            _giftButton = FindComponent<Button>("Btn_GiftSetting");
            _partyButton = FindComponent<Button>("Btn_PartySetting");
            _gifts = StylePolicy(_giftButton);
            _party = StylePolicy(_partyButton);
        }

        private static TMP_Text StylePolicy(Button button)
        {
            Place(button.transform,145,0,151,43);
            PlazaStyle.Skin(button.image,"Blue",3.2f);
            var label=button.GetComponentInChildren<TMP_Text>(true);
            Place(label.transform,0,0,138,42);
            Type(label,20,TextAlignmentOptions.Center);
            return label;
        }

        private static void StyleCode(Transform row)
        {
            var field = row.Find("CodeInputBackground").GetComponent<Image>();
            Place(field.transform,-65,0,312,43);
            PlazaStyle.Skin(field,"Frame",3.3f);
            field.color = new Color32(6,13,33,255);
            var hint = row.Find("CodeHint").GetComponent<TMP_Text>();
            Place(hint.transform,-63,0,288,41);
            Type(hint,19,TextAlignmentOptions.Left);
            hint.color = new Color32(149,174,213,255);
            var redeem = row.Find("Btn_Redeem").GetComponent<Button>();
            Place(redeem.transform,160,0,123,43);
            PlazaStyle.Skin(redeem.image,"Gray",3.25f);
            var label = redeem.GetComponentInChildren<TMP_Text>(true);
            Place(label.transform,0,0,120,41);
            Type(label,21,TextAlignmentOptions.Center);
            // No live redemption endpoint is configured for this build.
            redeem.interactable = false;
            hint.text = "No active codes";
        }

        private void ChangeSensitivity(float value)
        {
            if (_isRefreshing || _settings==null) return;
            var next = _settings.Current;
            next.LookMultiplier = Mathf.Round(value*10)/10;
            _settings.Apply(next);
        }

        private void ChangeGifts() => _settings.SetGiftsPolicy(Next(_settings.Current.GiftsPolicy));
        private void ChangeParty()
        {
            var next = _settings.Current;
            next.InvitePolicy = Next(next.InvitePolicy);
            _settings.Apply(next);
        }

        private static GiftsPolicy Next(GiftsPolicy value) => value switch
        {
            GiftsPolicy.Everyone => GiftsPolicy.FriendsOnly,
            GiftsPolicy.FriendsOnly => GiftsPolicy.Nobody,
            _ => GiftsPolicy.Everyone
        };

        private static string PolicyName(GiftsPolicy value) =>
            value == GiftsPolicy.FriendsOnly ? "Friends" : value.ToString();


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
