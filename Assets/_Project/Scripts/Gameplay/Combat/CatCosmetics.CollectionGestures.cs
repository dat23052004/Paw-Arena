using PawArena.Gameplay.Inventory;
using UnityEngine;
using static PawArena.Gameplay.Combat.AbilityInk;

namespace PawArena.Gameplay.Combat
{
    public sealed partial class CatCosmetics
    {
        private void DrawCollectionGesture(Vector3 p, Vector3 f, Vector3 r)
        {
            var rig = _actor.Motor.PhysicalActor;
            var left = rig.PawPosition(0);
            var right = rig.PawPosition(1);
            float t = Progress;
            float s = Emote.Size * Ease(t * 8) * Ease((1 - t) * 8);
            var c = Emote.Primary;
            var h = Emote.Highlight;
            var x = _viewRight * s;
            var y = _viewUp * s;
            switch (Emote.Gesture)
            {
                case CatGesture.Loaf:
                {
                    var loaf = (left + right) * .5f + f * .1f + Up * .1f;
                    _ink.Disc(loaf, x * .399f, y * .218f, h, c);
                    for (int i = -1; i <= 1; i++)
                    {
                        var q = loaf + x * (i * .153f);
                        _ink.Kite(q - x * .052f, q + x * .041f + y * .189f, x * .043f, c, h);
                        float a = (t * 2 + i * .27f + 1) % 1;
                        var steam = _head + x * (.53f * i + .074f * Mathf.Sin(a * 7)) + y * (.47f + a * .62f);
                        _ink.Heart(steam, x * (.094f * a), y * (.103f * a), Alpha(c, 1 - a), Alpha(h, 1 - a));
                    }
                    break;
                }

                case CatGesture.SaltThrow:
                    _ink.Disc(left + Up * .097f, x * .166f, y * .081f, h, c);
                    for (int i = 0; i < 32; i++)
                    {
                        float a = (t - (i < 22 ? .45f : .756f)) * 3.2f - .026f * (i % 11);
                        if (a < 0 || a > 1) { continue; }
                        var q = right + (r * (i % 2 == 0 ? .9f : -.7f) + f * .67f) * (s * a)
                            + y * (a * (3.8f + .77f * Mathf.Sin(i) - 5.2f * a)) + x * (a * Mathf.Sin(i * 13));
                        Shine(q, .069f * s * (1 - a * a), i % 3 == 0 ? c : h, i + 6 * a);
                    }
                    break;

                case CatGesture.FishShred:
                {
                    var body = p + (f * .54f + r * .19f + Up * .16f) * s;
                    var neck = (left - body).normalized;
                    var fin = Vector3.Cross(f, neck);
                    var tip = body + neck * (s * .99f);
                    _ink.Line(body, tip, fin * (.069f * s), c, h);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        _ink.Kite(tip, tip + (neck * .22f + fin * (.17f * i)) * s, fin * (.112f * s), h, c);
                    }
                    _ink.Disc(body, neck * (.42f * s), fin * (.247f * s), h, c);
                    _ink.Disc(body - neck * (.257f * s) + fin * (.057f * s), x * .048f, y * .048f, Color.black, Color.black);
                    for (int i = -1; i <= 1; i++)
                    {
                        var offset = fin * (i * .035f * s);
                        _ink.Line(body + offset, tip + offset, fin * (.008f * s), Color.white, h);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (t - .185f - i * .196f) * 3.84f;
                        if (a <= 0 || a >= 1) { continue; }
                        Burst(right, 8, a * 2, .55f * s, h, c);
                        var q = body + x * ((i % 2 == 0 ? -1 : 1) * (.54f + a * .69f)) + y * (a * 1.77f);
                        _ink.Disc(q, x * .124f, y * .083f, h, c);
                        _ink.Line(q + x * .09f, q + x * .09f + y * .36f, x * .028f, c, h);
                        _ink.Kite(q + x * .09f + y * .36f, q + x * .27f + y * .22f, y * .076f, h, c);
                    }
                    break;
                }

                case CatGesture.BumperCart:
                {
                    var wheel = (left + right) * .5f;
                    float angle = Mathf.Sin((t - .22f) * 13) * .98f;
                    _ink.Arc(wheel, r, Up, .345f * s, .07f * s, 0, 360, c, h);
                    for (int i = 0; i < 3; i++)
                    {
                        _ink.Line(wheel, wheel + Ray(r, Up, angle + i * 2.0944f) * (.34f * s),
                            Ray(r, Up, angle + i * 2.0944f + 1.57f) * (.033f * s), h, c);
                    }
                    var car = p - Up * .42f;
                    var rubber = new Color(.092f, .055f, .16f);
                    _ink.Frustum(car, r, f, Up * (.29f * s), .84f * s, .71f * s, c, h);
                    _ink.Frustum(car, r, f, -Up * (.138f * s), .9f * s, .92f * s, rubber, rubber);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var lamp = car + (f * .72f + r * (.34f * side) + Up * .14f) * s;
                        _ink.Disc(lamp, x * .12f, y * .11f, Color.white, h);
                        Burst(car + r * (s * side), 9, (t - (side < 0 ? .33f : .55f)) * 5, .55f * s, h, c);
                    }
                    Burst(car + f * s, 14, (t - .76f) * 5, .92f * s, c, h);
                    break;
                }

                case CatGesture.BoxPeek:
                case CatGesture.BoxSurprise:
                    DrawBox(p, f, r, s, t, c, h);
                    break;

                case CatGesture.SuperCat:
                case CatGesture.FlyingLeap:
                {
                    bool hero = Emote.Gesture == CatGesture.SuperCat;
                    var neck = p + Up * .57f - f * .24f;
                    var last = neck;
                    for (int i = 1; i <= 14; i++)
                    {
                        float a = i / 14f;
                        var q = neck + (r * (a * (.64f + .26f * Mathf.Sin(t * 9))) - f * (a * 1.37f)
                            + Up * (a * (.21f * Mathf.Sin(a * 8 - t * 19) - (hero ? .38f : .11f)))) * s;
                        _ink.Line(last, q, r * ((.32f + .35f * a) * s), c, Color.Lerp(c, h, a * a * .62f));
                        last = q;
                    }
                    if (hero)
                    {
                        Burst(right, 13, (t - .29f) * 3, .879f * s, c, h);
                        Shine(right + y * .16f, .229f * s * Beat(t, .56f, .33f), h, t * 6);
                        var crest = neck + f * .63f - Up * .15f;
                        _ink.Badge(crest, x * .21f, y * .24f, 5, .57f, c, h);
                        Paw(crest, x * .082f, y * .078f, h, h);
                    }
                    else
                    {
                        for (int i = 0; i < 12; i++)
                        {
                            float a = (t - .29f) * 2.27f - i * .035f;
                            if (a <= 0 || a > 1) { continue; }
                            var q = p + (Ray(r, Up, i * 2.4f) * .84f + f * (1.54f - a * 3)) * s;
                            _ink.Kite(q, q - f * (1.36f * s), y * .06f, Alpha(c, 0), h);
                        }
                        Burst(p - Up * .67f, 12, (t - .785f) * 5, 1.14f * s, c, h);
                    }
                    break;
                }

                case CatGesture.WaveRider:
                {
                    var center = p - Up * .59f;
                    float lean = .125f * Mathf.Sin(t * 12);
                    var board = (r + Up * lean).normalized;
                    _ink.Disc(center, board * (1.27f * s), f * (.51f * s), h, c, 24);
                    _ink.Arc(center, board, f * .41f, 1.14f * s, .036f * s, 0, 360, h, h);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = (2 * t + i * .115f) % 1;
                        float sign = i % 2 == 0 ? 1 : -1;
                        var q = center + board * (sign * (.65f + .73f * a) * s) + f * (.26f * Mathf.Sin(i) * s);
                        _ink.Arc(q, x * sign, y, .48f * a, .121f * (1 - a), -87, 212 * a, c, h, 0, 14);
                        _ink.Disc(q + y * (2.66f * a * (1 - a)), x * (.077f * a), y * (.091f * a), h, c);
                    }
                    break;
                }
            }
        }

        private void DrawBox(Vector3 p, Vector3 f, Vector3 r, float s, float t, Color c, Color h)
        {
            bool gift = Emote.Gesture == CatGesture.BoxSurprise;
            float hide = gift ? Beat(t, .29f, .15f) : Beat(t, .21f, .11f) + Beat(t, .51f, .11f);
            float pop = gift ? Ease((t - .34f) * 8) : 0;
            var basePoint = p - Up * .73f;
            // Leave room inside for the paws as the shoulders swing forward.
            basePoint += f * (.16f * s);
            float height = (.96f + hide * .82f - pop * .42f) * s;
            for (int i = 0; i < 4; i++)
            {
                var normal = Ray(f, r, i * 1.5708f);
                var half = Vector3.Cross(Up, normal) * (.81f * s);
                var bottom = basePoint + normal * (.81f * s);
                var top = bottom + Up * height;
                var lid = top + (normal * (.41f + pop * .18f) + Up * (.18f - .28f * pop + .06f * Mathf.Sin(t * 13 + i))) * s;
                _ink.Line(bottom, top, half, Color.Lerp(c, Color.black, .25f), c);
                _ink.Line(bottom, top, half * (gift ? .17f : .081f), h, h);
                _ink.Line(top, lid, half, c, h);
                _ink.Line(top, top - Up * (.034f * s), half, h, h);
            }
            if (gift)
            {
                Burst(_head, 18, (t - .376f) * 2.57f, 1.42f * s, c, h);
                for (int i = 0; i < 12; i++)
                {
                    var q = _head + Ray(_viewRight, _viewUp, i * .52f + t) * s;
                    Shine(q, s * .135f * Beat(t, .48f + i * .031f, .19f), h, t * 6);
                }
            }
            else
            {
                float look = Beat(t, .34f, .12f) - Beat(t, .66f, .13f);
                Shine(_head - _viewRight * (.62f * look) + Up * .32f, Mathf.Abs(look) * s * .216f, h);
            }
        }
    }
}
