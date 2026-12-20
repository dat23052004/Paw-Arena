using DG.Tweening;
using PawArena.Core.Economy;
using PawArena.LiveEvents;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI.Events
{
    public sealed partial class EventScreenView
    {
        private Image _wheelCoins;
        private TMP_Text _wheelBalance;
        private Image _winterFrame;
        private Tween _coinFlight;
        private bool _claimOpen;

        private static bool IsCoinPrize(LiveEventWheelPrizeDefinition prize) =>
            prize.Grant != null && prize.Grant.Kind == LiveEventGrantKind.Currency &&
            prize.Grant.Currency == CurrencyType.Coins;

        private void BuildWheelTrim(Transform panel, bool winter)
        {
            if (!_wheelBalance)
            {
                var wallet = PlazaStyle.Graphic(panel, "WheelWallet", null, -738, 421, 308, 83);
                wallet.preserveAspect = false;
                PlazaStyle.Skin(wallet, "Wallet", 1.6f);
                _wheelCoins = PlazaStyle.Graphic(wallet.transform, "BalanceIcon", _shopCoinIcon, -112, 0, 75, 75);
                _wheelBalance = MakeLabel(wallet.transform, "Balance", "", 34, 0, 210, 65, 43);
                _wheelBalance.color = new Color32(255,217,65,255);
                if (_primeBalance)
                {
                    var prime = PlazaStyle.Graphic(panel, "PrimeWallet", null, -738, 338, 258, 62);
                    prime.preserveAspect = false;
                    PlazaStyle.Skin(prime, "Wallet", 2);
                    PlazaStyle.Graphic(prime.transform, "Prime", _shopPremiumIcon, -89, 0, 45, 45);
                    var label = _primeBalance.rectTransform;
                    label.SetParent(prime.transform, false);
                    label.anchoredPosition = new Vector2(29, 0);
                    label.sizeDelta = new Vector2(180, 54);
                    _primeBalance.color = Color.white;
                }
            }
            if (_wheelDecoration) _wheelDecoration.gameObject.SetActive(!winter && _wheelDecoration.sprite);
            if (winter && !_winterFrame)
            {
                var area = panel.Find("EventWheelArea");
                if (!area) return;
                _winterFrame = PlazaStyle.Graphic(area, "WinterTrim", PlazaStyle.Art("YuleFrame"), 0, 22, 1240, 940);
                area.Find("EventWheelHeader")?.SetAsLastSibling();
                var pointer = area.Find("EventWheelSelectionPointer");
                if (pointer)
                {
                    pointer.SetAsLastSibling();
                    var star = PlazaStyle.Graphic(pointer,"PointerStar",PlazaStyle.Art("Star"),0,34,84,84);
                    star.color = new Color32(255,213,46,255);
                }
            }
            if (_winterFrame)
            {
                _winterFrame.gameObject.SetActive(winter);
                var star = _winterFrame.transform.parent.Find("EventWheelSelectionPointer/PointerStar");
                if (star) star.gameObject.SetActive(winter);
            }
            if (winter && _wheelTitle) _wheelTitle.color = Color.white;
        }

        private void StyleFeaturedPrize()
        {
            var card = _wheelPreviewImage.transform.parent.GetComponent<Image>();
            card.type = Image.Type.Simple;
            card.rectTransform.sizeDelta = new Vector2(171,171);
            card.rectTransform.anchoredPosition = new Vector2(0,246);
            _wheelPreviewImage.rectTransform.sizeDelta = new Vector2(155,155);
            _wheelPreviewImage.rectTransform.anchoredPosition = new Vector2(0,17);
            _wheelRewardName.rectTransform.anchoredPosition = new Vector2(0,177);
            _wheelRewardName.rectTransform.sizeDelta = new Vector2(204,43);
            _wheelRewardName.fontSizeMax = 29;
            _wheelRewardName.transform.SetAsLastSibling();
            var button = _wheelPreviewButton;
            button.image.color = new Color32(73,138,255,255);
            button.image.type = Image.Type.Simple;
            button.image.rectTransform.sizeDelta = new Vector2(68,68);
            button.image.rectTransform.anchoredPosition = new Vector2(-11,-14);
            button.transform.SetAsLastSibling();
            var icon = PlazaStyle.Rect(button.transform, "Play", 0,0,66,66);
            icon.gameObject.AddComponent<CanvasRenderer>();
            var play = icon.gameObject.AddComponent<EventWheelGraphic>();
            play.Configure(EventWheelGraphicLayer.Play, Color.white, Color.white, Color.white, Color.white);
        }

        private void ShowFeaturedPrize(LiveEventWheelPrizeDefinition prize)
        {
            if (!IsEventWindowVisible() || _message) return;
            var page = _tabPanels[3].transform;
            var screen = PlazaStyle.Rect(page, "WheelShowcase", 0,0,4600,2600);
            _message = screen.gameObject;
            var dim = _message.AddComponent<Image>();
            dim.color = new Color(.008f,.022f,.085f,.87f);
            var stage = PlazaStyle.Rect(screen, "Spotlight", 0,0,1280,920);
            var halo = PlazaStyle.Graphic(stage,"Aurora",PlazaStyle.Art("Halo"),0,0,900,900);
            halo.color = new Color(.08f,.65f,1,.48f);
            var rays = PlazaStyle.Graphic(stage,"Rays",PlazaStyle.Art("Rays"),0,0,875,875);
            rays.color = new Color(.62f,.93f,1,.14f);
            rays.rectTransform.DOLocalRotate(new Vector3(0,0,-360),32,RotateMode.FastBeyond360)
                .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(_message);
            if (prize.Grant == null || CreateFurPreview?.Invoke(stage,prize.Grant.ItemId) != true)
                PlazaStyle.Graphic(stage,"Prize",prize.Icon,0,0,486,486);
            MakeLabel(stage,"PrizeName",prize.Title,0,393,955,92,69);
            var badge = PlazaStyle.Graphic(stage,"Rarity",null,0,313,319,57);
            badge.preserveAspect=false;
            PlazaStyle.Skin(badge,"Pink",2.8f);
            MakeLabel(badge.transform,"Category",prize.TypeLabel,0,0,298,47,31);
            var back = PlazaStyle.Action(stage,"BackToWheel","Blue",0,-398,311,86,DismissMessage);
            MakeLabel(back.transform,"Back","Back",0,0,283,74,40);
            PlazaStyle.Close(stage,601,413,80,DismissMessage);
            stage.DOScale(1,.28f).From(.88f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(_message);
        }

        private void SyncWheelBalance()
        {
            if (_wheelBalance && _wallet != null)
                _wheelBalance.text = _wallet.GetBalance(CurrencyType.Coins).ToString("N0");
        }

        private static void PaintPrize(Image icon, LiveEventWheelPrizeDefinition prize)
        {
            if (!icon) return;
            if (!IsCoinPrize(prize))
            {
                icon.rectTransform.sizeDelta *= 1.24f;
                return;
            }
            long amount = prize.Grant.Amount;
            if (amount >= 250)
            {
                icon.sprite = PlazaStyle.Art("Coins");
                return;
            }
            int count = amount >= 100 ? 5 : amount >= 50 ? 3 : 2;
            float size = icon.rectTransform.sizeDelta.y;
            float d = size * (count == 5 ? .53f : .71f);
            icon.enabled = false;
            for (int i = 0; i < count; i++)
            {
                float x = i == 0 ? -.18f : i == 1 ? .18f : i == 2 ? 0 : i == 3 ? -.28f : .28f;
                float y = i == 0 ? .13f : i == 1 ? -.09f : i == 2 ? -.19f : -.24f;
                var coin = PlazaStyle.Graphic(icon.transform, "Gold", prize.Icon, x * size, y * size, d, d);
                coin.rectTransform.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? 16 : -12);
            }
        }

        private void RevealPrize(LiveEventWheelPrizeDefinition prize)
        {
            DismissMessage();
            _claimOpen = true;
            var page = _tabPanels[3].transform;
            var screen = PlazaStyle.Rect(page,"WheelWin",0,0,4600,2600);
            _message = screen.gameObject;
            var shade = _message.AddComponent<Image>();
            shade.color = new Color(.01f,.03f,.08f,.32f);
            var flare = PlazaStyle.Graphic(screen, "Flash", PlazaStyle.Art("GoldFlare"), 0, 0, 1920, 1080);
            DOVirtual.Float(1, 0, .82f, alpha => flare.color = new Color(1,1,1,alpha))
                .SetEase(Ease.InQuad).SetUpdate(true).SetLink(_message);
            var box = PlazaStyle.Graphic(screen,"Award",null,0,-37,780,548);
            box.preserveAspect = false;
            PlazaStyle.Skin(box, "Panel");
            var panel = box.rectTransform;
            bool gold = IsCoinPrize(prize);
            string title = gold ? $"You won {prize.Grant.Amount:N0} coins!" : "You won!";
            MakeLabel(panel,"Title",title,0,202,687,82,57);
            var rays = PlazaStyle.Graphic(panel,"Sunburst",PlazaStyle.Art("Rays"),0,38,283,283);
            rays.color = new Color(1,.88f,.45f,.20f);
            rays.rectTransform.DOLocalRotate(new Vector3(0,0,-360),16,RotateMode.FastBeyond360)
                .SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true).SetLink(_message);
            var icon = PlazaStyle.Graphic(panel,"Prize",prize.Icon,0,42,189,189);
            PaintPrize(icon,prize);
            var caption = gold ? $"x{prize.Grant.Amount:N0}" : prize.Title;
            MakeLabel(panel,"Reward",caption,0,-103,667,64,43).color = new Color32(255,225,78,255);
            var claim = PlazaStyle.Action(panel,"ClaimPrize","Green",0,-197,324,84,DismissMessage);
            MakeLabel(claim.transform,"Label","Claim",0,0,304,76,44);
            PlazaStyle.Close(panel,377,268,74,DismissMessage);
            if (gold && _wheelCoins)
            {
                long balance = _wallet.GetBalance(CurrencyType.Coins);
                long amount = prize.Grant.Amount;
                _coinFlight = CoinFlight.Play(page,icon.transform.position,_wheelCoins,(n,total) =>
                {
                    _wheelBalance.text = (balance - amount + (long)(amount * ((double)n / total))).ToString("N0");
                    if (n < total) return;
                    _coinFlight = null;
                    SyncWheelBalance();
                    if (!_claimOpen) ReleaseWheel();
                });
            }
            panel.DOScale(1,.26f).From(.73f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(_message);
        }

        private void ReleaseWheel()
        {
            _wheelInteractionLocked = false;
            if (_service != null && _wallet != null && isActiveAndEnabled) RefreshWheel();
        }
    }
}
