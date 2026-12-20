using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using static PawArena.UI.PlazaStyle;

namespace PawArena.UI
{
    /// <summary>Short, non-blocking confirmation for a completed grant.</summary>
    internal static class RewardFeedback
    {
        public static void Show(Component source, string reward, Sprite icon, Transform coinOrigin = null)
        {
            var parent = source.GetComponentInParent<Canvas>(true)?.rootCanvas;
            if (!parent) { return; }
            var canvas = parent.transform;
            if (coinOrigin)
            {
                foreach (var image in canvas.GetComponentsInChildren<Image>())
                {
                    if (image.name != "HUD_CoinIcon" || !image.isActiveAndEnabled) { continue; }
                    CoinFlight.Play(canvas, coinOrigin.position, image);
                    break;
                }
            }

            var previous = canvas.Find("RewardFeedback");
            if (previous) { previous.DOKill(); }
            var root = Rect(canvas, "RewardFeedback", 0, -126, 524, 102);
            root.anchorMin = root.anchorMax = new Vector2(.5f, 1);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = group.interactable = false;
            var rim = Graphic(root, "Gold trim", null, 0, 0, 524, 102);
            Skin(rim, "Gold", 1.8f);
            var plate = Graphic(root, "Plate", null, 0, 0, 518, 96);
            Skin(plate, "Night", 1.8f);
            var rays = Graphic(root, "Rays", Art("Rays"), -193, 0, 155, 155);
            rays.color = new Color32(255, 212, 83, 83);
            var prize = Graphic(root, "Prize", icon ? icon : Art("Star"), -193, 0, 102, 102);
            var title = Text(root, "Reward claimed!", 49, 21, 365, 36, 25);
            title.color = new Color32(255, 222, 86, 255);
            Text(root, reward, 49, -15, 373, 45, 33);

            var animation = DOTween.Sequence().SetTarget(root).SetUpdate(true)
                .SetLink(root.gameObject, LinkBehaviour.KillOnDisable);
            animation.Append(root.DOScale(1, .26f).From(.66f).SetEase(Ease.OutBack))
                .Join(DOVirtual.Float(0, 1, .13f, a => group.alpha = a))
                .Join(prize.transform.DOScale(1, .4f).From(.1f).SetEase(Ease.OutBack))
                .Join(rays.transform.DOLocalRotate(Vector3.forward * 128, 2.1f).SetEase(Ease.Linear));
            var spark = Art("FrostSpark");
            for (int i = 0; i < 9; i++)
            {
                var point = Graphic(root, "Spark", spark, -193, 0, 24, 24).rectTransform;
                Vector2 offset = Quaternion.Euler(0, 0, i * 40) * Vector3.right * (78 + i % 3 * 14);
                float start = .09f + i % 3 * .043f;
                animation.Insert(start, point.DOLocalMove(offset, .58f).SetRelative().SetEase(Ease.OutQuart))
                    .Insert(start + .19f, point.DOScale(0, .36f));
            }
            animation.Append(DOVirtual.Float(1, 0, .24f, a => group.alpha = a))
                .Join(root.DOLocalMoveY(56, .24f).SetRelative().SetEase(Ease.InQuad))
                .OnKill(() => { if (root) { Object.Destroy(root.gameObject); } });
        }
    }
}
