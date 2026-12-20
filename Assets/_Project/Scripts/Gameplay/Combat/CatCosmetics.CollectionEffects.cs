using PawArena.Gameplay.Inventory;
using UnityEngine;
using static PawArena.Gameplay.Combat.AbilityInk;

namespace PawArena.Gameplay.Combat
{
    public sealed partial class CatCosmetics
    {
        private static Color Spectrum(int band, Color start, Color end) =>
            Color.Lerp(Color.HSVToRGB((.98f + band * .14f) % 1, .93f, 1), band == 0 ? start : end, .12f);

        private void DrawCollectionEffect(Mark mark, float t, Vector3 r, Vector3 f)
        {
            var item = mark.Item;
            var c = item.Primary;
            var h = item.Highlight;
            var p = mark.Point;
            float s = item.Size;
            var x = _viewRight * s;
            var y = _viewUp * s;
            var u = mark.Normal * s;
            float open = Ease(t * 5);
            switch (item.Style)
            {
                case EffectStyle.GoldRain:
                    for (int i = 0; i < 34; i++)
                    {
                        float a = (t - i * .014f) * 1.95f;
                        if (a <= 0 || a > 1) { continue; }
                        var q = p + x * (1.48f * Mathf.Sin(i * 2.4f) + .18f * Mathf.Sin(6 * a))
                            + u * (2.46f - 3.26f * a * a) + f * Mathf.Cos(i * 7);
                        float spin = .11f * (.16f + Mathf.Abs(Mathf.Cos(a * 14 + i)));
                        _ink.Disc(q, x * spin, y * .126f, h, c);
                        _ink.Arc(q, x * (spin * 8), y, .093f, .014f, 0, 360, h, h, 0, 12);
                        Shine(q + x * spin, Beat(a, .45f, .18f) * .092f * s, Color.white);
                    }
                    break;

                case EffectStyle.RainbowBurst:
                    p += u * .5f;
                    for (int i = 0; i < 6; i++)
                    {
                        var tone = Spectrum(i, c, h);
                        _ink.Arc(p, x, y, 1.75f - i * .096f, .102f, 0, 180 * Ease(t * 2.7f - i * .07f), tone, Color.Lerp(tone, h, .32f));
                    }
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var cloud = p + x * (side * 1.5f);
                        for (int j = -2; j <= 2; j++)
                        {
                            float width = (.36f - .046f * Mathf.Abs(j)) * Ease((t - (side < 0 ? .29f : 0)) * 7);
                            _ink.Disc(cloud + x * (j * .2f) + y * (.07f * Mathf.Cos(j * 2 + t * 11)),
                                x * width, y * width, Color.white, h);
                        }
                        Burst(cloud, 9, (t - (side < 0 ? .38f : .13f)) * 2.4f, .76f * s, c, h);
                    }
                    for (int j = 0; j < 12; j++)
                    {
                        Shine(p + Ray(x, y, .14f + j * .26f) * 1.88f, s * .136f * Beat(t, .18f + j * .053f, .17f), h, t * 3);
                    }
                    break;

                case EffectStyle.CloseEncounter:
                {
                    float scan = Ease((t - .18f) * 7) * Ease((.84f - t) * 7);
                    var ship = p + u * (1.84f + .11f * Mathf.Sin(t * 15) + Ease((t - .76f) * 4) * 1.3f)
                        + x * (2.75f * (1 - open) - 2 * Ease((t - .81f) * 6));
                    _ink.Frustum(ship, r, f, -u * 2.6f, .17f * s, .96f * s, Alpha(h, .52f * scan), Alpha(c, .03f * scan));
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (t * 2 + i * .25f) % 1;
                        _ink.Arc(ship - u * (2.6f * a), x, y * .22f, .17f + a * .8f, .046f, 0, 360,
                            Alpha(h, scan * (1 - a)), Alpha(h, scan * (1 - a)));
                    }
                    _ink.Disc(ship + y * .13f, x * .42f, y * .32f, h, c);
                    _ink.Disc(ship, x * .83f, y * .19f, c, h, 24);
                    for (int j = 0; j < 8; j++)
                    {
                        float a = j * .7854f + t * 11;
                        var q = ship + x * (.68f * Mathf.Cos(a)) + y * (.12f * Mathf.Sin(a));
                        _ink.Disc(q, x * .056f, y * .044f, Color.white, h, 8);
                    }
                    break;
                }

                case EffectStyle.BirdFlock:
                case EffectStyle.GoneBatty:
                {
                    bool bats = item.Style == EffectStyle.GoneBatty;
                    for (int i = 0; i < (bats ? 11 : 6); i++)
                    {
                        float a = Mathf.Max(0, t - i * .017f);
                        float phase = i * 2.4f + a * (bats ? -6.5f : 7.5f);
                        float flap = Mathf.Sin(a * 42 + i);
                        var q = p + (x * Mathf.Cos(phase) + f * (s * Mathf.Sin(phase))) * (.48f + a * 1.49f)
                            + u * (.22f + a * (1.7f + i % 3 * .67f) + .09f * flap);
                        var width = x * Ease(a * 10);
                        _ink.Disc(q, width * .103f, y * .116f, bats ? c : h, c, 9);
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var tip = q + width * (side * .282f) + y * (.173f * flap);
                            _ink.Kite(q, tip, y * .113f, c, bats ? c : h);
                            if (bats)
                            {
                                _ink.Kite(q, q + width * (.084f * side) + y * .189f, width * .05f, c, c);
                                _ink.Disc(q + width * (side * .037f), width * .019f, y * .025f, h, h, 6);
                            }
                        }
                        if (!bats) { _ink.Kite(q, q - width * (.175f * Mathf.Sin(phase)), y * .05f, h, Color.yellow); }
                        Shine(q - u * .203f, .074f * s * Beat(a, .39f + i * .03f, .17f), h);
                    }
                    break;
                }

                case EffectStyle.Petrified:
                case EffectStyle.Shattered:
                {
                    bool ice = item.Style == EffectStyle.Shattered;
                    float crack = Ease((t - .3f) * 2.2f);
                    Burst(p, 12, (t - .26f) * 2, 1.16f * s, c, h);
                    for (int i = 0; i < 15; i++)
                    {
                        float a = i * 2.4f;
                        var dir = ice ? Ray(x, y, a) : Ray(r, f, a) * s;
                        var q = p + dir * ((ice ? .22f : .67f) + (1 + i % 3 * .27f) * crack)
                            + u * ((ice ? .21f : -.79f) + .47f * Mathf.Sin(crack * 4));
                        var tip = q + (ice ? Ray(x, y, a + 4 * crack) : u + dir * crack)
                            * ((ice ? .49f : .92f) + .17f * (i % 3)) * open * (1 - .71f * crack);
                        var width = (ice ? Ray(x, y, a + 1.57f + 4 * crack) : x) * (ice ? .154f : .23f);
                        _ink.Kite(q, tip, width, c, h, .28f);
                        _ink.Kite(q, tip, width * .56f, Alpha(c, .76f), h, .49f);
                        Shine(tip, Beat(t, .3f + i * .028f, .18f) * .116f * s, h);
                    }
                    break;
                }

                case EffectStyle.CrimsonBloom:
                    p += u * .44f;
                    for (int i = 0; i < 23; i++)
                    {
                        float a = i * 2.4f + t * .92f;
                        float bloom = Ease((t - .008f * i) * 4);
                        float shed = Ease((t - .36f - i * .01f) * 2.6f);
                        var q = p + Ray(x, y, a) * (shed * 1.7f) - u * (shed * shed * 1.35f);
                        var dir = Ray(x, y, a + shed * 3);
                        var width = Ray(x, y, a + shed * 3 + 1.57f) * (.24f * bloom);
                        _ink.Heart(q + dir * ((1.17f - i * .032f) * bloom), width, dir * (.36f * bloom), c, Color.Lerp(c, h, i * .023f));
                    }
                    Burst(p, 15, (t - .23f) * 1.63f, 1.31f * s, h, Color.white);
                    break;

                case EffectStyle.DraggedUnder:
                    p -= u * .57f;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.0472f + 7 * t;
                        _ink.Arc(p + u * (.035f * i), r, f, (.24f + i * .207f) * s * open, .112f * s,
                            a * 57, 267, c, h);
                        var last = p;
                        for (int j = 1; j <= 10; j++)
                        {
                            float v = j * .1f;
                            var q = p + (Ray(r, f, a + v * 2.6f) * (.85f * s) + u * (1.73f + .38f * Mathf.Cos(i * 4)))
                                * (v * Beat(t, .39f, .46f));
                            _ink.Line(last, q, x * (.155f - .014f * j), c, Color.Lerp(c, h, v * v));
                            last = q;
                        }
                        Shine(last, .11f * open * s, h);
                    }
                    break;

                case EffectStyle.Explosion:
                    p += u * .35f;
                    Burst(p, 18, t * 1.7f, 1.68f * s, c, h);
                    _ink.Arc(p, x, y, 1.7f * Ease(1.8f * t), .154f * (1 - t), 0, 360, Alpha(c, 1 - t), Alpha(h, 1 - t));
                    for (int i = 0; i < 14; i++)
                    {
                        var q = p + Ray(x, y, 2.4f * i) * (.94f * Ease(t * 2.2f)) + u * t * t;
                        float w = (.41f + .12f * Mathf.Sin(i)) * Beat(t, .39f + i * .015f, .51f);
                        _ink.Disc(q, x * w, y * w, Color.Lerp(h, Color.gray, t), Alpha(Color.Lerp(c, Color.black, t), .24f));
                    }
                    break;

                case EffectStyle.SkullMark:
                {
                    var q = p + u * (.89f + t) + Vector3.Cross(_viewUp, _viewRight) * .54f;
                    x *= open;
                    y *= open;
                    _ink.Badge(q, x, y, 12, .74f, c, Alpha(c, 0));
                    _ink.Arc(q, x, y, .69f, .042f, t * 180, 317, h, c);
                    _ink.Disc(q, x * .46f, y * .41f, Color.white, h);
                    for (int i = -1; i <= 1; i++)
                    {
                        _ink.Line(q - y * .3f + x * (i * .17f), q - y * .52f + x * (i * .17f), x * .071f, h, h);
                        if (i == 0) { continue; }
                        _ink.Disc(q + x * (.182f * i), x * .124f, y * .15f, Color.black, c);
                    }
                    _ink.Kite(q - y * .14f, q - y * .285f, x * .071f, c, c);
                    break;
                }

                case EffectStyle.Bullseye:
                    Burst(p, 8, t * 2, .78f * s, c, h);
                    p += Vector3.Cross(_viewUp, _viewRight) * .17f;
                    for (int i = 0; i < 4; i++)
                    {
                        float radius = (.14f + .094f * i) * (1.59f - .82f * Ease(t * 3) + .31f * t);
                        _ink.Arc(p, x, y, radius, .078f, t * 160, 360, i % 2 == 0 ? h : c, i % 2 == 0 ? h : c);
                        var dir = Ray(x, y, 1.571f * i + 1 - Ease(t * 3));
                        _ink.Kite(p + dir * (.91f - .3f * open), p + dir * (.71f - .32f * open),
                            Ray(x, y, 1.571f * i + 2.571f - Ease(t * 3)) * .077f, c, h);
                    }
                    Shine(p, s * .32f * Beat(t, .32f, .26f), h);
                    break;

                case EffectStyle.RaijinsClaw:
                    for (int i = -1; i <= 1; i++)
                    {
                        float a = Ease(t * 4 - (i + 1) * .25f);
                        var start = p + x * (.33f + .27f * i) + y * .86f;
                        var last = start;
                        for (int j = 1; j <= 9; j++)
                        {
                            var q = start - (y * .18f + x * .088f) * (j * a) + x * (.079f * Mathf.Sin(2.67f * j + t * 18 + i));
                            _ink.Line(last, q, x * (.12f * (1 - t)), Alpha(c, 0), c);
                            _ink.Line(last, q, x * (.048f * (1 - t)), h, Color.white);
                            last = q;
                        }
                        Shine(last, .18f * (1 - t) * s, h);
                    }
                    break;

                case EffectStyle.SparkleSteps:
                    p += u * .035f;
                    _ink.Arc(p, r, f, (.12f + .26f * t) * s, .034f * s, 0, 360, c, h, 0, 18);
                    for (int i = 0; i < 6; i++)
                    {
                        var q = p + Ray(r, f, i * 2.4f) * (.36f * s * open) + u * (t * (1.32f + i * .18f - 1.38f * t));
                        Shine(q, (.083f + .043f * Mathf.Sin(t * 21 + i)) * s, i % 2 == 0 ? h : c, t * 4);
                    }
                    break;

                case EffectStyle.CometTrail:
                case EffectStyle.RainbowTrail:
                case EffectStyle.SakuraTrail:
                    DrawMovingTrail(mark, t);
                    break;
            }
        }

        private void DrawMovingTrail(Mark mark, float t)
        {
            var item = mark.Item;
            var c = item.Primary;
            var h = item.Highlight;
            float s = item.Size;
            var back = mark.Travel * s;
            var up = mark.Normal * s;
            var side = Vector3.Cross(mark.Normal, back);
            var p = mark.Point + up * .048f;
            if (item.Style == EffectStyle.SakuraTrail)
            {
                for (int i = 0; i < 5; i++)
                {
                    float a = t * 5 + i * 2.4f;
                    var q = p + side * (.47f * Mathf.Sin(a)) + back * (t * .86f) + up * (.08f + t * (1 - t) * (1 + i * .58f));
                    for (int j = 0; j < 5; j++)
                    {
                        float angle = a + j * 1.25664f;
                        var dir = Ray(_viewRight, _viewUp, angle) * (.065f * s);
                        _ink.Heart(q + dir, Ray(_viewRight, _viewUp, angle + 1.571f) * (.047f * s), dir, c, h);
                    }
                    Shine(q, .05f * s, Color.white);
                }
                return;
            }
            if (item.Style == EffectStyle.RainbowTrail)
            {
                for (int i = 0; i < 6; i++)
                {
                    var tone = Spectrum(i, c, h);
                    var q = p + side * ((i - 2.5f) * .089f) + up * (.17f * t);
                    _ink.Line(q, q + back * 1.16f + up * (.14f + t * .37f), side * .047f, tone, Alpha(tone, 0));
                }
                Shine(p + up * (.27f + t * .67f) + back * .67f, .096f * s, h, 4 * t);
                return;
            }
            for (int i = -1; i <= 1; i++)
            {
                var q = p + side * (.28f * i * t) + back * (1.24f * t) + up * (.16f + t * (1 - t) * (1.66f + i));
                var tail = q - back * Mathf.Min(1.24f * t, .83f);
                _ink.Kite(tail, q, _viewUp * (.104f * s), Alpha(c, 0), h, .86f);
                Shine(q, (i == 0 ? .16f : .091f) * s, h, t * 4);
            }
        }
    }
}
