using System;
using System.Collections.Generic;
using PawArena.Core.Economy;
using PawArena.Core.Inventory;
using PawArena.Core.Profiles;
using PawArena.Core.Services;
using PawArena.Gameplay.Inventory;
using PawArena.Gameplay.Combat;
using PawArena.Gameplay.Player;
using PawArena.Infrastructure.Persistence;
using PawArena.Infrastructure.Time;
using PawArena.LiveEvents;
using PawArena.UI.Navigation;
using PawArena.UI.Hud;
using PawArena.UI.Inventory;
using UnityEngine;

namespace PawArena.Bootstrap
{
    /// <summary>Connects the inventory presentation to the application profile and character visuals.</summary>
    [DisallowMultipleComponent]
    public sealed class InventoryBootstrap : MonoBehaviour
    {
        [SerializeField] private InventoryView _view = null;
        [SerializeField] private EmoteWheelView _emoteView = null;
        [SerializeField] private LobbyHudView _hudView = null;
        [Tooltip("Used by the standalone UI showcase when the application composition root is absent.")]
        [SerializeField] private ItemCatalog _fallbackCatalog = null;
        [SerializeField] private CatSkinLibrary _skinLibrary = null;
        [SerializeField] private CatGearLibrary _gearLibrary = null;
        [SerializeField] private string _standaloneProfileId = "paw-arena-ui-preview";
        [SerializeField, Min(0)] private long _standaloneStartingCoins = 10000L;

        private readonly Dictionary<string, Sprite> _generatedSprites = new(StringComparer.Ordinal);
        private InventorySession _session;
        private ItemCatalog _presentationCatalog;
        private CatPlayerCombat _combat;
        private CatPlayerController _player;
        private CatCosmetics _cosmetics;
        private UIManager _navigation;
        private static readonly EquipmentSlotId AbilitySlot = new(EquipmentSlotType.Ability, 0);

        /// <summary>The active inventory session after scene composition completes.</summary>
        public InventorySession Session => _session;

        private void Start()
        {
            if (_session != null)
            {
                return;
            }

            _view ??= GetComponent<InventoryView>();
            ResolveEmoteView();
            _hudView ??= GetComponent<LobbyHudView>();
            if (_view == null)
            {
                Debug.LogError($"{nameof(InventoryView)} is required on the inventory canvas.", this);
                enabled = false;
                return;
            }

            var phase = "resolving inventory services";
            try
            {
                ResolveServices(out var profile, out var catalog);
                phase = "creating the inventory session";
                _presentationCatalog = catalog as ItemCatalog ?? _fallbackCatalog;
                _session = new InventorySession(profile, catalog);
                phase = "binding the inventory view";
                _view.Bind(_session, ResolveIcon, ResolveDescription, ResolveDetailStats);

                // Character, emote-wheel and HUD presentation are optional consumers of the
                // shared session. A broken optional view must not disable the inventory screen.
                TryBindOptional("character presentation", () => BindCharacter(profile.Inventory));
                TryBindOptional("emote wheel", () => _emoteView?.Bind(_session, ResolveIcon));
                TryBindOptional("lobby HUD", () => _hudView?.Bind(_session.Wallet, () => _session.Save()));
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"Inventory UI could not start while {phase}: {exception.Message}",
                    this);
                Debug.LogException(exception, this);
                enabled = false;
            }
        }

        private void TryBindOptional(string consumerName, Action bind)
        {
            try
            {
                bind();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"Inventory {consumerName} could not start: {exception.Message}",
                    this);
                Debug.LogException(exception, this);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                _session?.Save();
            }
        }

        private void OnApplicationQuit() => _session?.Save();

        private void OnDestroy()
        {
            if (_session != null) { _session.Inventory.ItemEquipped -= OnAbilityEquipped; }
            if (_view != null)
            {
                _view.Unbind();
            }

            if (_emoteView != null) { _emoteView.EmoteRequested -= PlayEmote; }
            if (_player != null)
            {
                _player.EmoteWheelRequested -= ToggleEmotes;
                _player.FavoriteEmoteRequested -= PlayFavorite;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _player.PreviewEffectRequested -= PreviewEffect;
#endif
            }
            if (_cosmetics != null) { _cosmetics.Unbind(); }
            _emoteView?.Unbind();
            _hudView?.Unbind();

            _session?.Dispose();
            foreach (var sprite in _generatedSprites.Values)
            {
                if (sprite != null)
                {
                    Destroy(sprite);
                }
            }

            _generatedSprites.Clear();
        }

        private void ResolveServices(out IProfileService profile, out IItemCatalog catalog)
        {
            if (ServiceRegistry.TryGet<IProfileService>(out profile) &&
                ServiceRegistry.TryGet<IItemCatalog>(out catalog))
            {
                return;
            }

            if (_fallbackCatalog == null)
            {
                throw new InvalidOperationException(
                    "No application profile is registered and no fallback catalog is assigned.");
            }

            catalog = _fallbackCatalog;
            var profileId = string.IsNullOrWhiteSpace(_standaloneProfileId)
                ? "paw-arena-ui-preview"
                : _standaloneProfileId.Trim();
            var standaloneProfile = new ProfileService(
                profileId,
                new JsonProfileStore(),
                catalog,
                new SystemClock());
            if (_standaloneStartingCoins > 0L)
            {
                standaloneProfile.Wallet.TryApply(
                    "starter-coins-v1:" + profileId,
                    CurrencyType.Coins,
                    _standaloneStartingCoins,
                    "starter_balance",
                    string.Empty,
                    out _);
                standaloneProfile.Save();
            }

            profile = standaloneProfile;
        }

        private void BindCharacter(IInventoryService inventory)
        {
            var player = FindAnyObjectByType<CatPlayerController>();
            _combat = player != null ? player.GetComponent<CatPlayerCombat>() : null;
            if (_combat != null)
            {
                if (!inventory.TryGetEquipped(AbilitySlot, out var id) || !AbilityRoster.TryResolve(id, out var skill))
                {
                    skill = CatCombatAbility.Dash;
                    inventory.TryEquip(AbilityRoster.ItemId(skill), AbilitySlot);
                }
                _combat.SetLoadout(skill);
                inventory.ItemEquipped += OnAbilityEquipped;
                if (_presentationCatalog != null)
                {
                    _player = player;
                    _cosmetics = player.GetComponent<CatCosmetics>();
                    if (_cosmetics == null) { _cosmetics = player.gameObject.AddComponent<CatCosmetics>(); }
                    _cosmetics.Bind(inventory, _presentationCatalog);
                    _navigation = GetComponentInParent<UIManager>(true) ?? FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
                    if (_emoteView != null) { _emoteView.EmoteRequested += PlayEmote; }
                    _player.EmoteWheelRequested += ToggleEmotes;
                    _player.FavoriteEmoteRequested += PlayFavorite;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    _player.PreviewEffectRequested += PreviewEffect;
#endif
                }
            }
            var skinController = player != null
                ? player.GetComponentInChildren<CatSkinController>(true)
                : FindAnyObjectByType<CatSkinController>();

            if (_skinLibrary != null && skinController != null)
            {
                skinController.Initialize(_skinLibrary, inventory);
            }

            if (_gearLibrary == null || skinController == null)
            {
                return;
            }

            var gearController = skinController.GetComponent<CatGearController>();
            if (gearController == null)
            {
                gearController = skinController.gameObject.AddComponent<CatGearController>();
            }

            gearController.Initialize(_gearLibrary, inventory);
        }

        private void ToggleEmotes()
        {
            if (_navigation != null && _emoteView != null &&
                _navigation.CurrentScreen is UIScreenId.None or UIScreenId.Emote)
            { _navigation.Toggle(UIScreenId.Emote); }
        }

        private void PlayFavorite()
        {
            if (_session.Inventory.TryGetEquipped(new EquipmentSlotId(EquipmentSlotType.Emote), out var id))
            { PlayEmote(id); }
            else { ToggleEmotes(); }
        }

        private void PlayEmote(string id)
        {
            if (_navigation != null && _navigation.CurrentScreen == UIScreenId.Emote) { _navigation.CloseAll(); }
            if (_player == null || !_player.InputEnabled || _cosmetics == null || !_cosmetics.TryPlay(id)) { return; }
            if (ServiceRegistry.TryGet<ILiveEventService>(out var service))
            { service.ReportProgress(LiveEventQuestMetric.UseEmote); }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void PreviewEffect()
        {
            if (_cosmetics != null) { _cosmetics.PreviewNextEffect(); }
        }
#endif

        private void OnAbilityEquipped(EquipmentSlotId slot, string id)
        {
            if (_combat != null && slot.Equals(AbilitySlot) && AbilityRoster.TryResolve(id, out var skill))
            { _combat.SetLoadout(skill); }
        }

        private Sprite ResolveIcon(string itemId)
        {
            if (_presentationCatalog == null ||
                !_presentationCatalog.TryGetDefinition(itemId, out var definition))
            {
                return null;
            }

            if (definition.Icon != null)
            {
                return definition.Icon;
            }

            if (_generatedSprites.TryGetValue(itemId, out var cached))
            {
                return cached;
            }

            var texture = definition switch
            {
                CatSkinDefinition skin => skin.Thumbnail,
                CatGearDefinition gear => gear.Thumbnail,
                _ => null
            };
            if (texture == null)
            {
                return null;
            }

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = itemId + "_InventoryIcon";
            _generatedSprites.Add(itemId, sprite);
            return sprite;
        }

        private string ResolveDescription(string itemId)
        {
            return _presentationCatalog != null &&
                _presentationCatalog.TryGetDefinition(itemId, out var definition)
                    ? definition.Description
                    : string.Empty;
        }

        private InventoryView.DetailStats ResolveDetailStats(string itemId)
        {
            if (_presentationCatalog == null ||
                !_presentationCatalog.TryGetDefinition(itemId, out var definition))
            {
                return default;
            }

            if (definition is AbilityDefinition ability && ability.Tuning != null)
            {
                bool once = ability.Tuning is NineLivesTuning { OncePerRound: true };
                return new InventoryView.DetailStats(
                    once ? "Per round" : "Cooldown",
                    once ? "1" : FormatSeconds(ability.CooldownSeconds),
                    ability.DurationSeconds > 0 ? "Lasts" : "Action",
                    FormatSeconds(ability.DurationSeconds > 0 ? ability.DurationSeconds : ability.Tuning.ActionSeconds));
            }

            if (definition is EmoteDefinition emote)
            {
                return new InventoryView.DetailStats("Duration", FormatSeconds(emote.Duration), "Play", "G / V",
                    emote.Media?.Preview, emote.Media?.PreviewSeconds ?? 0);
            }

            if (definition is EffectDefinition effect)
            {
                return new InventoryView.DetailStats(
                    "Type",
                    effect.TriggerType.ToString(),
                    "Plays",
                    EffectTriggerLabel(effect.TriggerType), effect.Media?.Preview, effect.Media?.PreviewSeconds ?? 0);
            }

            return default;
        }

        private static string FormatSeconds(float seconds) =>
            seconds.ToString(seconds % 1f == 0f ? "0" : "0.#") + "s";

        private static string EffectTriggerLabel(EffectTriggerType triggerType) => triggerType switch
        {
            EffectTriggerType.Win => "When you win",
            EffectTriggerType.Knockout => "When knocked out",
            EffectTriggerType.Footsteps => "As you move",
            EffectTriggerType.Kill => "When you score",
            EffectTriggerType.Hit => "When you hit",
            EffectTriggerType.Trail => "Behind you as you move",
            _ => triggerType.ToString()
        };

        private void ResolveEmoteView()
        {
            _emoteView ??= GetComponentInChildren<EmoteWheelView>(true);
            if (_emoteView != null || !Application.isPlaying)
            {
                return;
            }

            var transforms = GetComponentsInChildren<Transform>(true);
            for (var index = 0; index < transforms.Length; index++)
            {
                if (!string.Equals(transforms[index].name, "Window_Emotes", StringComparison.Ordinal))
                {
                    continue;
                }

                _emoteView = transforms[index].gameObject.AddComponent<EmoteWheelView>();
                return;
            }
        }

        private void OnValidate()
        {
            _view ??= GetComponent<InventoryView>();
            _emoteView ??= GetComponentInChildren<EmoteWheelView>(true);
            _hudView ??= GetComponent<LobbyHudView>();
            _standaloneProfileId = string.IsNullOrWhiteSpace(_standaloneProfileId)
                ? "paw-arena-ui-preview"
                : _standaloneProfileId.Trim();
            _standaloneStartingCoins = Math.Max(0L, _standaloneStartingCoins);
        }
    }
}
