using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PawArena.UI.Updates
{
    /// <summary>Controls version selection inside the authored update log window.</summary>
    [DisallowMultipleComponent]
    public sealed class UpdateLogView : MonoBehaviour
    {
        private const int VersionCount = 5;
        private const string SelectedSpriteMarker = "Selected";
        private const string DefaultSpriteMarker = "Default";

        private static readonly UpdateSample[] Samples =
        {
            new(
                "Arena Update 4 — Shop & UI refresh",
                "Shop cards now use reusable prefabs and catalog data.",
                "Settings, AFK and missing UI icons now show their correct states."),
            new(
                "Update 3 — Event rewards",
                "Added rarity presentation to event and inventory rewards.",
                "Event currency remains isolated from Coins and Premium currency."),
            new(
                "Update 2 — Inventory improvements",
                "Inventory tabs now keep the selected category visible.",
                "Abilities and effects consistently show both information rows."),
            new(
                "Update 1 — Lobby polish",
                "Improved AFK feedback and lobby HUD readability.",
                "Updated several navigation and reward icons."),
            new(
                "Update 0.5 — First public test",
                "Added the initial arena, inventory and emote systems.",
                "Prepared the first Shop and update-log preview content.")
        };

        private readonly Button[] _versionButtons = new Button[VersionCount];
        private readonly UnityAction[] _versionActions = new UnityAction[VersionCount];
        private Button _previousButton;
        private Button _nextButton;
        private TMP_Text _bannerDay;
        private TMP_Text _bannerText;
        private readonly List<TMP_Text> _fixDescriptions = new();
        private ScrollRect _scrollRect;
        private Sprite _defaultSprite;
        private Sprite _selectedSprite;
        private int _selectedIndex;
        private bool _initialized;

        private void Awake() => Initialize();

        private void OnDestroy() => RemoveListeners();

        /// <summary>Resolves authored controls and enables version tab navigation.</summary>
        public bool Initialize()
        {
            if (_initialized)
            {
                return true;
            }

            var window = transform.name == "Window_Updates"
                ? transform
                : FindDescendant(transform, "Window_Updates");
            var sidebar = FindDescendant(window, "UpdateSidebar");
            if (sidebar == null)
            {
                return false;
            }

            for (var index = 0; index < VersionCount; index++)
            {
                var version = FindDescendant(sidebar, $"VersionButton_{index}");
                _versionButtons[index] = version?.GetComponent<Button>();
                if (_versionButtons[index] == null)
                {
                    return false;
                }

                _versionButtons[index].transition = Selectable.Transition.ColorTint;
            }

            _previousButton = FindDescendant(window, "Btn_PreviousUpdates")?.GetComponent<Button>();
            _nextButton = FindDescendant(window, "Btn_NextUpdates")?.GetComponent<Button>();
            _bannerDay = FindDescendant(window, "BannerDay")?.GetComponent<TMP_Text>();
            _bannerText = FindDescendant(window, "BannerText")?.GetComponent<TMP_Text>();
            ResolveFixDescriptions(window);
            _scrollRect = window.GetComponentInChildren<ScrollRect>(true);

            ResolveTabSprites();
            AddListeners();
            _initialized = true;
            SelectVersion(0);
            return true;
        }

        private void AddListeners()
        {
            for (var index = 0; index < VersionCount; index++)
            {
                var capturedIndex = index;
                _versionActions[index] = () => SelectVersion(capturedIndex);
                _versionButtons[index].onClick.AddListener(_versionActions[index]);
            }

            _previousButton?.onClick.AddListener(SelectPrevious);
            _nextButton?.onClick.AddListener(SelectNext);
        }

        private void RemoveListeners()
        {
            for (var index = 0; index < VersionCount; index++)
            {
                if (_versionButtons[index] != null && _versionActions[index] != null)
                {
                    _versionButtons[index].onClick.RemoveListener(_versionActions[index]);
                }
            }

            _previousButton?.onClick.RemoveListener(SelectPrevious);
            _nextButton?.onClick.RemoveListener(SelectNext);
            _initialized = false;
        }

        private void SelectPrevious() => SelectVersion((_selectedIndex - 1 + VersionCount) % VersionCount);

        private void SelectNext() => SelectVersion((_selectedIndex + 1) % VersionCount);

        private void SelectVersion(int index)
        {
            if (index < 0 || index >= VersionCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            _selectedIndex = index;
            for (var buttonIndex = 0; buttonIndex < VersionCount; buttonIndex++)
            {
                var image = _versionButtons[buttonIndex].image;
                if (image != null)
                {
                    image.sprite = buttonIndex == index ? _selectedSprite : _defaultSprite;
                }
            }

            RefreshBannerDay(_versionButtons[index]);
            RefreshSampleContent(index);
            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void ResolveFixDescriptions(Transform window)
        {
            _fixDescriptions.Clear();
            var descriptions = window.GetComponentsInChildren<TMP_Text>(true);
            for (var index = 0; index < descriptions.Length; index++)
            {
                if (descriptions[index].transform.name == "FixDescription")
                {
                    _fixDescriptions.Add(descriptions[index]);
                }
            }
        }

        private void RefreshSampleContent(int index)
        {
            if (index < 0 || index >= Samples.Length)
            {
                return;
            }

            var sample = Samples[index];
            if (_bannerText != null)
            {
                if (_bannerText.font == null)
                {
                    _bannerText.font = TMP_Settings.defaultFontAsset;
                }

                _bannerText.fontSize = 28f;
                _bannerText.text = sample.Title;
            }

            for (var descriptionIndex = 0;
                 descriptionIndex < _fixDescriptions.Count;
                 descriptionIndex++)
            {
                var description = _fixDescriptions[descriptionIndex];
                description.text = descriptionIndex switch
                {
                    0 => sample.FirstFix,
                    1 => sample.SecondFix,
                    _ => string.Empty
                };
            }
        }

        private void ResolveTabSprites()
        {
            for (var index = 0; index < VersionCount; index++)
            {
                var sprite = _versionButtons[index].image?.sprite;
                if (sprite == null)
                {
                    continue;
                }

                if (sprite.name.Contains(SelectedSpriteMarker, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedSprite = sprite;
                }
                else if (sprite.name.Contains(DefaultSpriteMarker, StringComparison.OrdinalIgnoreCase))
                {
                    _defaultSprite = sprite;
                }
            }

            _selectedSprite ??= _versionButtons[0].image?.sprite;
            _defaultSprite ??= _versionButtons[1].image?.sprite;
        }

        private void RefreshBannerDay(Button selectedButton)
        {
            if (_bannerDay == null || selectedButton == null)
            {
                return;
            }

            var label = selectedButton.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                return;
            }

            var text = label.text;
            var lineBreak = text.IndexOf('\n');
            if (lineBreak < 0 || lineBreak >= text.Length - 1)
            {
                return;
            }

            _bannerDay.text = text[(lineBreak + 1)..]
                .Replace("<size=18>", string.Empty)
                .Replace("</size>", string.Empty)
                .Trim();
        }

        private static Transform FindDescendant(Transform root, string objectName)
        {
            if (root == null)
            {
                return null;
            }

            var descendants = root.GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < descendants.Length; index++)
            {
                if (descendants[index].name == objectName)
                {
                    return descendants[index];
                }
            }

            return null;
        }

        private readonly struct UpdateSample
        {
            public UpdateSample(string title, string firstFix, string secondFix)
            {
                Title = title;
                FirstFix = firstFix;
                SecondFix = secondFix;
            }

            public string Title { get; }
            public string FirstFix { get; }
            public string SecondFix { get; }
        }
    }
}
