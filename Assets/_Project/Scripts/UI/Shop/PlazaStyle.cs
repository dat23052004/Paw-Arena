using TMPro;
using PawArena.Core.Inventory;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

namespace PawArena.UI
{
    /// <summary>Shared 9-slice artwork for authored and runtime-built controls.</summary>
    public static class PlazaStyle
    {
        // Legacy resource names describe the original order. The darker blue is Common.
        public static string RaritySkin(ItemRarity rarity) => rarity switch
        {
            ItemRarity.Common => "Rare",
            ItemRarity.Rare => "Ice",
            _ => rarity.ToString()
        };

        public static readonly Color32 CommonInk = new(80, 125, 255, 255);
        public static readonly Color32 RareInk = new(81, 224, 255, 255);

        public static Sprite Art(string name) => Resources.Load<Sprite>("Plaza/" + name);

        public static void Skin(Image image, string sprite, float multiplier = 1)
        {
            image.sprite = Art(sprite);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = multiplier;
            image.color = Color.white;
        }

        public static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,height);
            return rect;
        }

        public static Image Graphic(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var image = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = true;
            return image;
        }

        public static TMP_Text Text(Transform parent, string text, float x, float y, float w, float h, float size)
        {
            var label = Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            // Match the Fredoka labels authored in the HUD and menu prefabs.
            label.fontStyle = FontStyles.Bold;
            label.characterSpacing = 0;
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.fontSizeMax = label.fontSize = size;
            label.fontSizeMin = Mathf.Min(13, size);
            label.enableAutoSizing = true;
            label.extraPadding = true;
            return label;
        }

        public static Button Action(Transform parent,string name,string skin,float x,float y,float w,float h,UnityAction action)
        {
            var image = Graphic(parent,name,null,x,y,w,h);
            image.preserveAspect = false;
            Skin(image,skin,Mathf.Max(1, 148f / h));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            image.raycastTarget = true;
            button.onClick.AddListener(action);
            return button;
        }

        public static void Close(Transform parent, float x, float y, float size, UnityAction action)
        {
            var close = Action(parent,"Dismiss","Red",x,y,size,size,action);
            Graphic(close.transform,"Cross",Art("Cross"),0,0,size*.69f,size*.69f);
        }
    }
}
