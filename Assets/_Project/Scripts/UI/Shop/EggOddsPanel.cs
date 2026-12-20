using PawArena.Core.Eggs;
using PawArena.Core.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.UI.Shop
{
    /// <summary>Shared odds table for the lobby egg and Shop. All rates come from the hatch tier.</summary>
    public sealed class EggOddsPanel : MonoBehaviour
    {
        private RectTransform _parent;
        private RectTransform _sheet;
        private ScrollRect _scroll;
        private RectTransform _rows;
        private bool _world;

        internal static string Hue(ItemRarity rarity) => RaritySkin(rarity);

        public static void Build(RectTransform parent, EggDescriptor egg, EggTierDescriptor tier,
            IItemCatalog items, UnityAction close, bool world = false)
        {
            var rect = Rect(parent,"Odds sheet",0,0,940,804);
            var panel = rect.gameObject.AddComponent<EggOddsPanel>();
            panel._sheet = rect;
            panel._parent = parent;
            panel._world = world;
            panel.Fit();
            panel.Draw(egg, tier, items, close);
        }

        private void OnRectTransformDimensionsChange() => Fit();

        private void Fit()
        {
            if (!_parent || !_sheet) return;
            float height = _world ? 862 : 912;
            _sheet.localScale = Vector3.one * Mathf.Min(_parent.rect.width / 1020, _parent.rect.height / height);
        }

        private void Draw(EggDescriptor egg, EggTierDescriptor tier, IItemCatalog items, UnityAction close)
        {
            var bg = Graphic(_sheet,"Blue panel",null,0,-45,940,770);
            bg.preserveAspect = false;
            Skin(bg,"Panel");
            bg.raycastTarget = true;
            var title = Graphic(_sheet,"Title strip",null,-26,380,870,79);
            Skin(title,"Night",2);
            Text(title.transform, egg.DisplayName + " Odds",0,0,834,76,46);
            Close(_sheet,452,358,84,close);
            _sheet.Find("Dismiss").name = "Return to egg";
            var track = Rect(_sheet,"Scroll",0,-46,851,700);
            _scroll = track.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 38;
            var viewport = Rect(track,"Viewport",-6,0,832,700);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            _rows = Rect(viewport,"Content",0,0,832,0);
            _rows.pivot = _rows.anchorMin = _rows.anchorMax = new Vector2(.5f,1);
            var bar = Rect(track,"Scrollbar",439,0,14,698).gameObject.AddComponent<Scrollbar>();
            var thumb = Graphic(bar.transform,"Thumb",Art("Thumb"),0,0,0,0);
            thumb.preserveAspect = false;
            thumb.type = Image.Type.Sliced;
            thumb.pixelsPerUnitMultiplier = 4;
            thumb.raycastTarget = true;
            thumb.color = new Color32(134,202,255,255);
            bar.targetGraphic = thumb;
            bar.handleRect = thumb.rectTransform;
            bar.direction = Scrollbar.Direction.BottomToTop;
            _scroll.viewport = viewport;
            _scroll.content = _rows;
            _scroll.verticalScrollbar = bar;
            var note = Text(_rows,"Chances are rounded to 2 decimals to total exactly 100%.",0,-27,824,47,26);
            note.rectTransform.anchorMin = note.rectTransform.anchorMax = new Vector2(.5f,1);
            note.color = new Color32(205,229,255,255);
            float y = 53;
            for (int rarity = (int)ItemRarity.Mythic; rarity >= 0; rarity--)
            {
                foreach (var pool in tier.RarityPools)
                {
                    if ((int)pool.Rarity != rarity) continue;
                    int count = pool.ItemIds.Count;
                    int rate = pool.ChanceBasisPoints;
                    Row(ref y, $"{pool.Rarity} · {count} item{(count == 1 ? "" : "s")}", rate, Hue(pool.Rarity), Color.white);
                    for (int n = 0; n < count; n++)
                    {
                        var id = pool.ItemIds[n];
                        string name = items != null && items.TryGet(id, out var item) ? item.DisplayName : id;
                        int rounded = rate / count + (n < rate % count ? 1 : 0);
                        Row(ref y,name,rounded,null,ShopRewardCardView.Ink(pool.Rarity));
                    }
                }
            }
            Row(ref y,"Total",10000,"Navy",Color.white);
            _rows.sizeDelta = new Vector2(832,y);
            _rows.anchoredPosition = Vector2.zero;
            bar.gameObject.SetActive(y>700);
        }

        private void Row(ref float y, string label, int basisPoints, string skin, Color color)
        {
            bool heading = skin != null;
            float height = heading ? 55 : 46;
            float w = heading ? 823 : 780;
            var row = Graphic(_rows,"Odds row",null,heading ? 0 : 21,-y-height*.5f,w,height);
            row.rectTransform.anchorMin = row.rectTransform.anchorMax = new Vector2(.5f,1);
            row.preserveAspect = false;
            Skin(row,skin ?? "Night",heading ? 2.6f : 4.5f);
            var name = Text(row.transform,label,-81,0,w-208,height,heading ? 35 : 29);
            name.alignment = TextAlignmentOptions.MidlineLeft;
            name.color = color;
            Text(row.transform,(basisPoints / 100m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture) + "%",
                (w-189)*.5f,0,145,height,heading ? 35 : 29).alignment = TextAlignmentOptions.MidlineRight;
            y += height + 8;
        }
    }
}
