using TMPro;
using PawArena.UI.Inventory;
using PawArena.Core.Eggs;
using PawArena.Core.Inventory;
using PawArena.UI.Events;
using static PawArena.UI.PlazaStyle;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Shop
{
    /// <summary>Renders one reward preview without owning reward or probability logic.</summary>
    [DisallowMultipleComponent]
    public sealed class ShopRewardCardView : MonoBehaviour
    {
        [SerializeField] private Image _background = null;
        [SerializeField] private Image _icon = null;
        [SerializeField] private TMP_Text _title = null;
        [SerializeField] private TMP_Text _subtitle = null;
        [SerializeField] private TMP_Text _chance = null;
        [Tooltip("Optional help/odds button. Its onClick event can be wired by the parent view.")]
        [SerializeField] private Button _helpButton = null;
        [SerializeField] private GameObject _lockedOverlay = null;

        /// <summary>Button used to open reward details or odds information.</summary>
        public Button HelpButton => _helpButton;

        /// <summary>Applies immutable catalog data to this reward card.</summary>
        public void Bind(ShopCatalog.RewardDefinition reward)
        {
            if (reward == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            if (_background != null && reward.RarityBackground != null)
            {
                _background.sprite = reward.RarityBackground;
            }

            if (_icon != null)
            {
                _icon.sprite = reward.Icon;
                _icon.enabled = reward.Icon != null;
                if (reward.PreviewIcons is { Length: > 0 })
                {
                    if (_helpButton) _helpButton.gameObject.SetActive(false);
                    LayoutLabel(_title, new Vector2(.5f,0), new Vector2(0,12), new Vector2(157,37), 24);
                    LayoutChance();
                    _icon.rectTransform.anchoredPosition = new Vector2(0, 14);
                    EggPreviewMotion.Attach(_icon, reward.PreviewIcons, (int)reward.Rarity * 1.5f);
                }
            }

            SetText(_title, reward.Title);
            SetText(_subtitle, reward.Subtitle);
            SetText(_chance, reward.ChancePercent > 0f ? $"{reward.ChancePercent:0.#}%" : string.Empty);
            if (_lockedOverlay != null)
            {
                _lockedOverlay.SetActive(reward.Locked);
            }
        }

        internal static Color32 Ink(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Mythic => new Color32(255,77,139,255),
            ItemRarity.Legendary => new Color32(255,194,33,255),
            ItemRarity.Epic => new Color32(201,110,255,255),
            ItemRarity.Rare => RareInk,
            _ => CommonInk
        };

        internal void ShowPool(EggRarityPoolDescriptor pool, IItemCatalog catalog, SeasonHud hud, Transform owner, bool fur)
        {
            int count = pool.ItemIds.Count;
            if (count == 0 || !_icon) return;
            var icons = new Sprite[count];
            var names = new string[count];
            for (int i = 0; i < count; i++)
            {
                string id = pool.ItemIds[i];
                icons[i] = hud.ItemIcon(id);
                names[i] = catalog.TryGet(id, out var item) ? item.DisplayName : id;
            }
            if (!icons[0]) return;
            _icon.sprite = icons[0];
            _icon.enabled = true;
            int rank = Mathf.Clamp((int)pool.Rarity - (int)ItemRarity.Rare, 0, 3);
            var cardRect = (RectTransform)transform;
            float width = rank == 3 ? 186 : 166;
            float height = 166 + (rank == 3 ? 46 : rank * 10);
            cardRect.sizeDelta = new Vector2(width, height);
            _icon.rectTransform.sizeDelta = Vector2.one * (height - 32);
            _icon.rectTransform.anchoredPosition = new Vector2(0, -1);
            EggPreviewMotion.Attach(_icon, icons, rank * 1.5f);

            var inventory = fur ? null : owner.GetComponentInParent<Canvas>()?.rootCanvas.GetComponentInChildren<InventoryView>(true);
            if (inventory && count == 1 && AddMotion(_icon.transform, inventory, pool.ItemIds[0], height - 21, 0))
                _icon.enabled = false;

            var skin = "Card"+EggOddsPanel.Hue(pool.Rarity);
            _background.sprite = Art(skin);
            _title.text = count == 1 ? names[0] : count + (fur ? " Skins" : " Items");
            _chance.text = (pool.ChanceBasisPoints / 100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"%";
            LayoutLabel(_title, new Vector2(.5f,0), new Vector2(0,17), new Vector2(width-10,31), 23);
            LayoutChance();
            if (!_helpButton) return;
            bool hasPreview = !fur || count > 1;
            _helpButton.gameObject.SetActive(hasPreview);
            if (!hasPreview) return;
            var rt = (RectTransform)_helpButton.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f,1);
            rt.pivot = Vector2.one * .5f;
            rt.anchoredPosition = new Vector2(0, 33);
            rt.sizeDelta = new Vector2(48,48);
            var bg = _helpButton.GetComponent<Image>();
            Skin(bg,"Navy",3);
            bg.raycastTarget = true;
            _helpButton.targetGraphic = bg;
            _helpButton.interactable = true;
            Text(rt, "?", 0, 0, 44, 44, 31);
            _helpButton.onClick.AddListener(() =>
            {
                var shop = owner.GetComponentInParent<ShopScreenView>();
                if (!shop) return;
                int columns = Mathf.Min(6, count);
                int rows = Mathf.CeilToInt((float)count / columns);
                float pitch = count == 1 ? 190 : count <= 4 ? 151 : 136;
                float panelWidth = Mathf.Max(318, 30 + columns * pitch);
                float panelHeight = 94 + rows * (pitch + 8);
                var overlay = shop.OpenGroup(rt, panelWidth, panelHeight);
                if (!overlay) return;
                var outline = Graphic(overlay, "Highlight", null, 0, 0, panelWidth+8, panelHeight+8);
                Skin(outline, "Frame", 1.2f);
                outline.color = Ink(pool.Rarity);
                var panel = Graphic(overlay, "Popup " + pool.Rarity, null, 0, 0, panelWidth, panelHeight);
                panel.raycastTarget = true;
                Skin(panel, "Night", 1.6f);
                float top = panelHeight * .5f;
                var header = Text(panel.transform, pool.Rarity + (fur ? " skins" : count == 1 ? " emote" : " emotes"), -22, top-39, panelWidth-88, 48, 30);
                header.alignment = TextAlignmentOptions.MidlineLeft;
                Close(panel.transform, panelWidth*.5f-37, top-39, 48, shop.CloseGroup);
                for (int n = 0; n < count; n++)
                {
                    int row = n / columns;
                    int inRow = Mathf.Min(columns, count - row * columns);
                    float x = (n % columns - (inRow-1)*.5f) * pitch;
                    float y = top - 78 - pitch * .5f - row * (pitch + 8);
                    float side = pitch - 10;
                    var card = Graphic(panel.transform, "Preview card", Art(skin), x, y, side, side);
                    if (!inventory || !AddMotion(card.transform, inventory, pool.ItemIds[n], side, 9))
                        Graphic(card.transform, "Item", icons[n], 0, 9, side-13, side-13);
                    Text(card.transform, names[n], 0, 15-side*.5f, side-6, 29, 21);
                }
            });
        }

        private static bool AddMotion(Transform parent, InventoryView inventory, string itemId, float size, float y)
        {
            var details = inventory.GetDetailStats(itemId);
            if (!details.Preview) return false;
            var preview = Rect(parent, "Emote motion", 0, y, size, size);
            preview.gameObject.AddComponent<InventoryMotionPreview>().Show(details.Preview, details.PreviewSeconds);
            return true;
        }

        private void LayoutChance()
        {
            if (!_chance) return;
            LayoutLabel(_chance, Vector2.one, new Vector2(-50, -26), new Vector2(78, 34), 27);
            _chance.alignment = TextAlignmentOptions.MidlineRight;
        }

        private static void LayoutLabel(TMP_Text label, Vector2 anchor, Vector2 offset, Vector2 size, float fontSize)
        {
            if (!label) return;
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            rect.SetAsLastSibling();
            label.enableAutoSizing = true;
            label.fontSizeMin = 13;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.alignment = TextAlignmentOptions.Center;
            label.extraPadding = true;
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null)
            {
                target.text = value ?? string.Empty;
            }
        }
    }
}
