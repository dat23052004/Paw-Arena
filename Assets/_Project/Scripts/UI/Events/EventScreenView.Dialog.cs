using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Events
{
    public sealed partial class EventScreenView
    {
        private GameObject _message;
        private TMP_Text _primeBalance;

        private void DismissMessage()
        {
            if (_message == null) { return; }
            _message.SetActive(false);
            Destroy(_message);
            _message = null;
            if (!_claimOpen) return;
            _claimOpen = false;
            if (_coinFlight == null) ReleaseWheel();
        }

        private TMP_Text MakeLabel(Transform parent, string name, string text,
            float x, float y, float w, float h, float size)
        {
            var label = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = _eventTitle.font;
            label.fontSharedMaterial = _eventTitle.fontSharedMaterial;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .65f;
            label.fontSizeMax = size;
            label.text = text;
            label.rectTransform.sizeDelta = new Vector2(w,h);
            label.rectTransform.anchoredPosition = new Vector2(x,y);
            return label;
        }

        private void ShowOdds()
        {
            float total = 0;
            foreach (var prize in _wheelDisplayPrizes) { total += prize.Weight; }
            if (total <= 0) { return; }
            var lines = new System.Text.StringBuilder();
            foreach (var prize in _wheelDisplayPrizes)
            {
                lines.AppendLine(prize.Title + "    <color=#FFE085>" +
                    (prize.Weight * 100 / total).ToString("0.#") + "%</color>");
            }
            ShowMessage("Spin odds", lines.ToString().TrimEnd(), null);
        }

        private void ShowMessage(string title, string text, Sprite sprite)
        {
            if (_visibilityRoot == null || !IsEventWindowVisible()) { return; }
            DismissMessage();
            var screen = CreateRect("EventMessage", _visibilityRoot.transform);
            _message = screen.gameObject;
            screen.anchorMin = Vector2.zero;
            screen.anchorMax = Vector2.one;
            screen.offsetMin = screen.offsetMax = Vector2.zero;
            var dim = _message.AddComponent<Image>();
            dim.color = new Color(.005f,.022f,.08f,.77f);
            var holder = CreateRect("Frame", screen);
            _starPassLayout?.FitOverlay(holder, true);
            var panel = CreateRect("Receipt", holder);
            panel.sizeDelta = new Vector2(635,550);
            var bg = panel.gameObject.AddComponent<Image>();
            bg.sprite = _shopRarePreviewSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(.58f,.89f,1);
            MakeLabel(panel,"Title",title,0,200,575,75,49).color = new Color32(255,228,118,255);
            if (sprite != null)
            {
                var icon = CreateRect("Prize",panel).gameObject.AddComponent<Image>();
                icon.rectTransform.sizeDelta = new Vector2(205,205);
                icon.rectTransform.anchoredPosition = new Vector2(0,45);
                SetImage(icon,sprite);
            }
            MakeLabel(panel,"Details",text,0,sprite != null ? -104 : 0,575,sprite != null ? 77 : 310,35);
            var ok = CreateRect("Continue",panel);
            ok.anchoredPosition = new Vector2(0,-201);
            ok.sizeDelta = new Vector2(305,78);
            var art = ok.gameObject.AddComponent<Image>();
            art.sprite = _freeSpinButton.image.sprite;
            art.type = Image.Type.Sliced;
            art.pixelsPerUnitMultiplier = 2;
            MakeLabel(ok,"Label","OK",0,0,270,65,38);
            var button = ok.gameObject.AddComponent<Button>();
            button.targetGraphic = art;
            button.onClick.AddListener(DismissMessage);
            panel.DOScale(1f,.24f).From(.8f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(_message);
        }
    }
}
