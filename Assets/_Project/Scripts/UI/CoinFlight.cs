using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace PawArena.UI
{
    /// <summary>Presentation only. The quest or wheel has already granted the coins.</summary>
    internal static class CoinFlight
    {
        private const int Count = 11;

        public static Tween Play(Transform parent, Vector3 origin, Image wallet, Action<int, int> onArrival = null)
        {
            var layer = PlazaStyle.Rect(parent, "CoinFlight", 0, 0, 0, 0);
            Vector2 start = layer.InverseTransformPoint(origin);
            var coins = new RectTransform[Count];
            var scatter = new Vector2[Count];
            for (int i = 0; i < Count; i++)
            {
                var coin = PlazaStyle.Graphic(layer, "FlyingCoin", wallet.sprite, start.x, start.y, 58, 58);
                coins[i] = coin.rectTransform;
                coins[i].localScale = Vector3.zero;
                float angle = i * 2.4f + .1f;
                scatter[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .43f) * (162 + i % 4 * 54);
            }

            int arrived = 0;
            return DOVirtual.Float(0, 1.08f, 1.08f, elapsed =>
            {
                if (!wallet || !layer) return;
                Vector2 end = layer.InverseTransformPoint(wallet.transform.position);
                int delivered = 0;
                for (int i = 0; i < Count; i++)
                {
                    float t = Mathf.Clamp01((elapsed - i * .025f) / .83f);
                    float burst = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / .38f), 3);
                    float fly = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, 1, t));
                    var arc = Vector2.up * ((125 + i * 10) * 4 * fly * (1 - fly));
                    coins[i].anchoredPosition = Vector2.Lerp(start + scatter[i] * burst, end, fly) + arc;
                    float scale = t >= 1 ? 0 : burst * (1 - .39f * fly);
                    float flip = Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2 + i * .32f));
                    coins[i].localScale = new Vector3(scale * (.35f + .65f * flip), scale, 1);
                    if (t >= 1) delivered++;
                }
                if (arrived == delivered) return;
                arrived = delivered;
                onArrival?.Invoke(arrived, Count);
            }).SetEase(Ease.Linear).SetUpdate(true).SetLink(layer.gameObject, LinkBehaviour.KillOnDisable)
              .OnKill(() => { if (layer) UnityEngine.Object.Destroy(layer.gameObject); });
        }
    }
}
