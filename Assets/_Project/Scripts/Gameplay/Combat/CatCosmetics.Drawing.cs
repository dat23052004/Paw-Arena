using PawArena.Gameplay.Inventory;
using UnityEngine;
using static PawArena.Gameplay.Combat.AbilityInk;

namespace PawArena.Gameplay.Combat
{
    public sealed partial class CatCosmetics
    {
        private static Vector3 Ray(Vector3 x, Vector3 y, float angle) =>
            x * Mathf.Cos(angle) + y * Mathf.Sin(angle);

        private static float Ease(float t) => Mathf.SmoothStep(0, 1, t);

        private static float Beat(float t, float center, float halfWidth) =>
            Ease(1 - Mathf.Abs(t - center) / halfWidth);

        private void Shine(Vector3 p, float size, Color tone, float angle = 0)
        {
            if (size < .002f) { return; }
            _ink.Disc(p, _viewRight * size * 1.5f, _viewUp * size * 1.5f, Alpha(tone, .57f), Alpha(tone, 0), 9);
            _ink.Star(p, Ray(_viewRight, _viewUp, angle) * size * .74f,
                Ray(_viewRight, _viewUp, angle + 1.571f) * size, tone, Color.white);
        }

        private void Paw(Vector3 p, Vector3 x, Vector3 y, Color c, Color light)
        {
            _ink.Disc(p, x * .9f, y * .71f, light, c);
            for (int j = 0; j < 4; j++)
            {
                var toe = p + Ray(x, y, .37f + j * .8f) * 1.19f;
                _ink.Disc(toe, x * .287f, y * .389f, light, c, 9);
            }
        }

        private void Burst(Vector3 p, int count, float t, float radius, Color c, Color h)
        {
            if (t <= 0 || t >= 1) { return; }
            var flash = radius * (1 - t);
            _ink.Disc(p, _viewRight * flash, _viewUp * flash, Alpha(h, .87f), Alpha(c, 0));
            for (int j = 0; j < count; j++)
            {
                float angle = j * (2 * Mathf.PI / count) + .19f;
                var dir = Ray(_viewRight, _viewUp, angle);
                float reach = radius * (1 - (1 - t) * (1 - t)) * (1 + .15f * (j % 3));
                _ink.Kite(p + dir * (reach * t), p + dir * reach,
                    Ray(_viewRight, _viewUp, angle + 1.571f) * (.097f * flash), c, h, .32f);
                if (j % 3 == 0) { Shine(p + dir * reach, .125f * flash, h, angle); }
            }
        }

        private void DrawMark(Mark mark)
        {
            var item = mark.Item;
            float t = Mathf.Clamp01(mark.Age / Mathf.Max(.1f, item.Duration));
            float s = item.Size;
            var p = mark.Point;
            var f = Vector3.ProjectOnPlane(mark.Forward, mark.Normal).normalized;
            var r = Vector3.Cross(mark.Normal, f);
            // Twin ground effects can occupy the same step. Keep their layers
            // parallel to the actual contact plane instead of clipping on ramps.
            var c = item.Primary;
            var h = item.Highlight;
            _ink.Style(Mathf.SmoothStep(1, 0, (t - .56f) / .44f));
            switch (item.Style)
            {
                default:
                    DrawCollectionEffect(mark, t, r, f);
                    break;
                case EffectStyle.PawPrints:
                    p += mark.Normal * .022f;
                    s *= .93f + .29f * Beat(t, .09f, .09f);
                    var color = mark.Side == 0 ? c : h;
                    _ink.Disc(p, r * (.25f * s), f * (.25f * s), Alpha(color, .38f), Alpha(color, 0));
                    Paw(p, r * (.123f * s), f * (.122f * s), color, Color.Lerp(color, Color.white, .74f));
                    if (t < .32f)
                    {
                        _ink.Arc(p, r, f, (.11f + .81f * t) * s, .039f * s, mark.Side * 180, 315,
                            Alpha(color, 1 - t / .32f), Alpha(Color.white, 1 - t / .32f), 0, 18);
                        Shine(p + (r * (mark.Side == 0 ? -.18f : .18f) + Up * (.04f + t)) * s,
                            Beat(t, .13f, .13f) * .097f * s, color);
                    }
                    break;
                case EffectStyle.FishBones:
                    p += mark.Normal * .025f;
                    float leap = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 3.2f));
                    _ink.Disc(p, r * .23f * s, f * .32f * s, Alpha(c, .55f), Alpha(c, 0));
                    if (t < .42f)
                    {
                        _ink.Arc(p, r, f, (.09f + .66f * t) * s, .038f * s, t * 300, 308,
                            Alpha(c, 1 - t / .42f), Alpha(h, 1 - t / .42f), 0, 20);
                        for (int j = 0; j < 3; j++)
                        {
                            var q = p + Ray(r, f, j * 2.094f) * (.07f + .77f * t) * s + Up * (.2f * leap);
                            _ink.Disc(q, _viewRight * (.032f * leap * s), _viewUp * (.047f * leap * s), Color.white, h, 7);
                        }
                    }
                    p += Up * (leap * .12f * s);
                    f = Quaternion.AngleAxis((mark.Side * 2 - 1) * leap * 32, mark.Normal) * f;
                    r = Vector3.Cross(mark.Normal, f);
                    _ink.Line(p - f * .19f * s, p + f * .14f * s, r * .017f * s, h, Color.white);
                    _ink.Kite(p + f * .04f * s, p + f * .24f * s, r * .107f * s, c, h, .19f);
                    _ink.Disc(p + (f * .114f + r * .016f) * s, r * .023f * s, f * .023f * s, Color.black, c);
                    for (int side = -1; side <= 1; side += 2)
                    for (int j = 0; j < 4; j++)
                    {
                        var q = p - f * ((j * .062f - .023f) * s);
                        _ink.Kite(q, q + (r * (side * .092f) - f * .069f) * s,
                            f * ((j == 3 ? .062f : .027f) * s), h, j == 3 ? c : Color.white);
                    }
                    break;
                case EffectStyle.DustPuffs:
                    var back = mark.Travel;
                    var across = Vector3.Cross(mark.Normal, back);
                    for (int j = 0; j < 7; j++)
                    {
                        float u = Mathf.Clamp01((t - .035f * j) * 1.28f);
                        var dir = Ray(back, across, (j - 3) * .56f);
                        var q = p + dir * ((.08f + .39f * u) * s) + Up * (.06f + (.14f + j % 3 * .054f) * u);
                        float a = (.065f + .123f * Mathf.Sin(u * Mathf.PI)) * s;
                        _ink.Disc(q, _viewRight * a, _viewUp * (a * .76f), Alpha(h, .78f), Alpha(c, .1f));
                        _ink.Arc(q, _viewRight, _viewUp, a * .68f, .041f * s, 15 + u * 125, 119,
                            Alpha(h, .53f), Alpha(Color.white, .63f), 0, 16);
                        var chip = q + dir * .16f * s + Up * (.14f * Mathf.Sin(u * Mathf.PI));
                        _ink.Kite(chip, chip + dir * .097f * s, Up * .03f * s, c, h);
                    }
                    break;
                case EffectStyle.DizzyStars:
                    p = _head + Up * (.55f + .08f * Mathf.Sin(14 * t));
                    var axis = f + Up * .26f;
                    float spin = 16 * t - 4 * t * t;
                    for (int j = 0; j < 5; j++)
                    {
                        float angle = spin + j * 1.257f;
                        var q = p + Ray(r, axis, angle) * (.54f * s);
                        _ink.Arc(p, r, axis, .54f * s, .052f * s, angle * Mathf.Rad2Deg - 64, 61, c, h);
                        float a = (.104f + .043f * Mathf.Sin(angle + t * 17)) * s;
                        _ink.Badge(q, Ray(_viewRight, _viewUp, angle) * a,
                            Ray(_viewRight, _viewUp, angle + 1.571f) * a, 5, .5f, h, c);
                        Shine(q + Up * a * 1.31f, .52f * a, h);
                    }
                    break;
                case EffectStyle.Sparks:
                    Burst(p, 14, t, .78f * s, c, h);
                    _ink.Arc(p, _viewRight, _viewUp, (.15f + t * .62f) * s, .103f * (1 - t) * s,
                        245 * t, 307, c, h);
                    _ink.Badge(p, _viewRight * .46f * s * (1 - t), _viewUp * .55f * s * (1 - t),
                        9, .48f, Color.white, h);
                    break;
                case EffectStyle.Poof:
                    p += Up * (1.4f + t * .52f);
                    Burst(p, 15, t * 1.43f, .96f * s, c, h);
                    for (int j = 0; j < 10; j++)
                    {
                        float u = Mathf.Clamp01(t * 1.12f - .045f * (j % 3));
                        var q = p + Ray(_viewRight, _viewUp, j * .628f + u * .5f) * ((.24f + .72f * Ease(u * 1.44f)) * s);
                        float rad = (.25f + .12f * Mathf.Sin(5 * u) - .13f * u) * s;
                        _ink.Disc(q, _viewRight * rad, _viewUp * rad, h, Alpha(c, .37f));
                        _ink.Arc(q, _viewRight, _viewUp, rad * .76f, .038f * s, 18 + j * 36, 135, h, Color.white, 0, 16);
                    }
                    float pop = (.15f + .11f * Beat(t, .32f, .31f)) * s;
                    Paw(p, _viewRight * pop, _viewUp * pop, h, Color.white);
                    break;
                case EffectStyle.Confetti:
                    for (int j = 0; j < 64; j++)
                    {
                        float u = (t - (j % 4) * .044f) * 1.2f;
                        if (u <= 0 || u >= 1) { continue; }
                        float height = .26f + u * (6.36f + .41f * (j % 4)) - 7.24f * u * u;
                        var tone = (j % 5) switch { 0 => c, 1 => h, 2 => Color.cyan, 3 => Color.white, _ => new Color(.48f,.18f,1) };
                        var dir = Ray(r, f, j * 2.4f);
                        var q = p + (dir * (.37f + u * 1.65f) + Up * height + r * (.18f * Mathf.Sin(9 * u + j))) * s;
                        float angle = j + 9 * u;
                        if (j % 6 == 0)
                        {
                            for (int k = 0; k < 7; k++)
                            {
                                var tail = q + (dir * .031f + Up * (.045f * Mathf.Cos(k + angle)) + f * (.032f * Mathf.Sin(k + angle))) * s;
                                _ink.Line(q, tail, _viewRight * (.022f * s), tone, Color.Lerp(tone, Color.white, .55f));
                                q = tail;
                            }
                        }
                        else if (j % 6 == 1) { Shine(q, (.062f + .041f * Mathf.Sin(angle)) * s, tone, angle); }
                        else
                        {
                            var piece = Ray(_viewRight, _viewUp, angle) * (.084f * s);
                            _ink.Line(q - piece, q + piece, Ray(_viewRight, _viewUp, angle + 1.57f) *
                                (.049f * s * Mathf.Cos(angle * 2)), tone, Color.Lerp(tone, Color.white, .39f));
                        }
                    }
                    break;
                case EffectStyle.Fireworks:
                    for (int k = 0; k < 3; k++)
                    {
                        float u = (t - k * .187f) / .62f;
                        if (u <= 0 || u >= 1) { continue; }
                        var start = p + _viewRight * ((k - 1) * .59f * s);
                        var q = p + (_viewRight * ((k - 1) * 1.36f) + Up * (k == 1 ? 2.23f : 1.59f)) * s;
                        var tone = k == 0 ? c : k == 1 ? h : Color.cyan;
                        if (u < .25f)
                        {
                            var rocket = Vector3.Lerp(start, q, 1 - Mathf.Pow(1 - u * 4, 2));
                            _ink.Kite(Vector3.Lerp(start, rocket, .48f), rocket, _viewRight * (.037f * s), Alpha(tone, 0), Color.white);
                            Shine(rocket, .15f * s, tone);
                            continue;
                        }
                        u = (u - .25f) / .75f;
                        _ink.Style(1 - Ease((u - .59f) / .41f));
                        Burst(q, 9, u * 3.7f, .55f * s, tone, Color.white);
                        for (int j = 0; j < 22; j++)
                        {
                            var dir = Ray(_viewRight, _viewUp, j * .2856f + k) * (1.12f - .32f * (j % 2));
                            var normal = Ray(_viewRight, _viewUp, j * .2856f + k + 1.57f);
                            var tip = q;
                            for (int n = 0; n <= 4; n++)
                            {
                                float a = Mathf.Max(0, u - (4 - n) * .067f);
                                var dot = q + (dir * (a * (2 - a)) - Up * (.82f * a * a)) * s;
                                if (n > 0) { _ink.Line(tip, dot, normal * (.0048f * s * n), Alpha(tone, n * .18f), tone); }
                                tip = dot;
                            }
                            Shine(tip, (.069f + .025f * Mathf.Sin(j + 23 * u)) * s, tone);
                        }
                    }
                    break;
            }
        }

        // Build the ribbon from measured paw positions. No synthetic arcs when a
        // paw is stopped by a prop, and no trail between two different gestures.
        private void DrawPawTrail(int side, float strength)
        {
            if (_samples < 3 || strength <= .001f) { return; }
            var end = _paws[side, _cursor];
            var view = Vector3.Cross(_viewRight, _viewUp);
            for (int i = 1; i < _samples; i++)
            {
                var start = _paws[side, (_cursor - i + History) % History];
                var direction = end - start;
                float fade = 1 - (float)i / _samples;
                var width = Vector3.Cross(view, direction);
                float speed = Mathf.Clamp01(width.magnitude * 37);
                if (speed > .065f)
                {
                    var spread = width.normalized * (.062f * fade * speed * Emote.Size);
                    var color = Alpha(Emote.Primary, strength * fade * .58f);
                    var light = Alpha(Emote.Highlight, strength * fade * .87f);
                    _ink.Line(start, end, spread, color, color);
                    _ink.Line(start, end, spread * .31f, light, light);
                }
                end = start;
            }
        }

        private void DrawGesture()
        {
            var rig = _actor.Motor.PhysicalActor;
            var p = rig.Pelvis.position;
            var f = _actor.Motor.Aim;
            var r = Vector3.Cross(Up, f);
            float t = Progress;
            float s = Emote.Size;
            var c = Emote.Primary;
            var h = Emote.Highlight;
            _ink.Style(Weight);
            if (Emote.PawTrail > 0)
            {
                DrawPawTrail(0, Emote.PawTrail);
                DrawPawTrail(1, Emote.PawTrail);
            }
            switch (Emote.Gesture)
            {
                default:
                    DrawCollectionGesture(p, f, r);
                    break;
                case CatGesture.Wave:
                    var paw = rig.PawPosition(1);
                    float salute = Ease((t - .15f) * 8) * Ease((.85f - t) * 7);
                    _ink.Style(Weight * salute);
                    for (int j = 0; j < 3; j++)
                    {
                        float beat = t - (.25f + .19f * j);
                        if (beat <= 0 || beat >= .24f) { continue; }
                        float u = beat / .24f;
                        var q = paw + r * ((.22f + .47f * u) * s) + Up * (.08f + .2f * u);
                        _ink.Style(Weight * salute * Mathf.Sin(u * Mathf.PI));
                        _ink.Arc(q, r, Up, .28f * s, .083f * s, -50 + u * 28, 124, c, h);
                        _ink.Arc(q, r, Up, .4f * s, .048f * s, -28 + u * 28, 93, h, Color.white);
                        Shine(q + Up * .32f * s, .15f * s, h, .46f * u);
                        Paw(q, _viewRight * .091f * s, _viewUp * .091f * s, c, h);
                    }
                    break;
                case CatGesture.Stretch:
                    for (int side = 0; side < 2; side++)
                    {
                        float u = (t - (side == 0 ? .287f : .553f)) * 3.8f;
                        if (u <= 0 || u >= 1) { continue; }
                        var tip = rig.PawPosition(side);
                        _ink.Style(Mathf.Sin(u * Mathf.PI) * Weight);
                        _ink.Arc(tip, r, Up, .32f * s, .084f * s, 16, 148, c, h);
                        for (int j = 0; j < 7; j++)
                        {
                            var ray = Ray(r, Up, j * .52f);
                            var end = tip + ray * (.54f + .14f * (j % 2) + .1f * u) * s;
                            _ink.Kite(tip + ray * .36f * s, end, Vector3.Cross(f, ray) * .055f * s, c, h);
                            if (j % 2 == 1) { Shine(end, .085f * s, h); }
                        }
                    }
                    break;
                case CatGesture.LickPaw:
                    for (int j = 0; j < 3; j++)
                    {
                        float u = (t - .249f - j * .216f) * 3.45f;
                        if (u <= 0 || u >= 1) { continue; }
                        var q = _head + (Up * (.68f * u) - r * (.37f + u * .42f)) * s;
                        float scale = s * (.09f + .086f * Beat(u, .33f, .27f));
                        _ink.Style(Weight * Mathf.Sin(u * Mathf.PI));
                        _ink.Heart(q, _viewRight * scale, _viewUp * scale, c, h);
                        Shine(q + _viewRight * .19f * s, scale * .48f, h);
                        Shine(q - (_viewRight + _viewUp) * .155f * s, scale * .67f, h);
                        _ink.Arc(rig.PawPosition(0), r, Up, .218f * s, .045f * s, 130 + u * 234, 101, c, h);
                    }
                    break;
                case CatGesture.NapAttack:
                    float asleep = Ease((t - .19f) * 9) * (1 - Ease((t - .72f) * 20));
                    _ink.Style(Weight * asleep);
                    var moon = _head - _viewRight * .71f + _viewUp * .26f;
                    for (int j = 0; j < 14; j++)
                    {
                        float a = j * .256f + 1.41f;
                        _ink.Line(moon + Ray(_viewRight, _viewUp, a) * .187f * s,
                            moon + Ray(_viewRight, _viewUp, a + .26f) * .187f * s,
                            Ray(_viewRight, _viewUp, a + .13f) * (.073f * s * Mathf.Sin((j + .5f) * .224f)), c, h);
                    }
                    for (int j = 0; j < 3; j++)
                    {
                        float u = Mathf.Repeat(t * 1.6f + j / 3f, 1);
                        var q = _head + _viewUp * (.12f + u * .91f) + _viewRight * (.35f + .24f * u);
                        float a = (.054f + .09f * u) * s;
                        _ink.Style(Weight * asleep * Mathf.Sin(u * Mathf.PI));
                        Shine(moon + Ray(_viewRight, _viewUp, j * 2.1f + t) * .34f * s, .09f * s, h);
                        for (int i = -1; i <= 1; i += 2)
                        {
                            _ink.Line(q + (_viewUp * i - _viewRight) * a, q + (_viewUp * i + _viewRight) * a,
                                _viewUp * (.19f * a), h, c);
                        }
                        _ink.Line(q + (_viewRight + _viewUp) * a, q - (_viewUp + _viewRight) * a,
                            (_viewUp - _viewRight) * (.16f * a), c, h);
                    }
                    _ink.Style(Weight);
                    Burst(_head, 11, (t - .762f) * 5.7f, .92f * s, h, Color.white);
                    break;
                case CatGesture.TeaCeremony:
                    float appear = Ease((t - .17f) * 10) * Ease((.92f - t) * 12);
                    if (appear <= .01f) { break; }
                    _ink.Style(Weight * appear);
                    s *= appear;
                    var cup = (rig.PawPosition(0) + rig.PawPosition(1)) * .5f + Up * .069f + f * .122f;
                    float sip = Ease((t - .44f) * 6) * Ease((.735f - t) * 9);
                    var rim = (f + Up * (.39f * sip)).normalized;
                    var stem = Vector3.Cross(rim, r);
                    _ink.Disc(cup, r * .225f * s, rim * .225f * s, h, c, 20);
                    _ink.Frustum(cup, r, rim, stem * (.103f * s), .082f * s, .162f * s, Color.Lerp(c, Color.black, .42f), c);
                    _ink.Frustum(cup + stem * (.103f * s), r, rim, stem * (.083f * s), .162f * s, .178f * s, c, h);
                    _ink.Arc(cup + stem * (.095f * s), r, rim, .161f * s, .018f * s, 0, 360, h, h);
                    _ink.Arc(cup + (r * .171f + stem * .11f) * s, r, stem, .068f * s, .039f * s, -120, 235, c, h);
                    cup += stem * (.186f * s);
                    _ink.Arc(cup, r, rim, .18f * s, .04f * s, 0, 360, h, Color.white);
                    _ink.Disc(cup, r * .152f * s, rim * .152f * s, new Color(.64f,.25f,.04f), new Color(.2f,.06f,.01f));
                    for (int j = 0; j < 2; j++)
                    {
                        var origin = cup + r * ((j * 2 - 1) * .074f * s);
                        var prev = origin;
                        for (int k = 1; k <= 12; k++)
                        {
                            float u = k / 12f;
                            var next = origin + (Up * (.62f * u) +
                                _viewRight * (.051f * Mathf.Sin(8 * u - t * 20 + j * 2) + u * .47f)) * s;
                            _ink.Line(prev, next, _viewRight * (.019f * s), Alpha(h, 1 - u), Alpha(Color.white, 1 - u));
                            prev = next;
                        }
                    }
                    for (int j = 0; j < 2; j++)
                    {
                        float u = Mathf.Repeat(t * 2.25f + j * .5f, 1);
                        var q = _head + (_viewRight * (.47f + u * .33f) + Up * (.61f * u - .17f)) * s;
                        float leaf = Mathf.Sin(u * Mathf.PI) * s;
                        var tip = Ray(_viewRight, _viewUp, .44f + u) * (.134f * leaf);
                        var width = Ray(_viewRight, _viewUp, 2.01f + u) * (.078f * leaf);
                        _ink.Kite(q - tip, q + tip, width, c, h);
                        _ink.Line(q - tip, q + tip * .68f, width * .08f, c, Color.white);
                        Shine(q + width * 1.37f, .057f * leaf, h);
                    }
                    Shine(cup + _viewRight * .17f * s, Beat(t, .33f, .12f) * .115f * s, h);
                    float joy = Beat(t, .785f, .117f) * s;
                    _ink.Heart(_head + _viewRight * .57f + Up * .29f, _viewRight * .15f * joy, _viewUp * .15f * joy, c, h);
                    break;
                case CatGesture.BeamMeUp:
                    var basePoint = p - Up * .63f;
                    if (rig.TryGetFootContact(out var floor)) { basePoint.y = floor.y + .04f; }
                    float lift = Ease((t - .27f) * 7) * Ease((.91f - t) * 9);
                    var ship = basePoint + Up * (2.76f + .07f * Mathf.Sin(17 * t)) +
                        r * (.95f * (1 - Ease(t * 4)) - Ease((t - .81f) * 5));
                    _ink.Disc(ship + Up * .029f, _viewRight * .29f * s, _viewUp * .21f * s, Color.white, c);
                    _ink.Disc(ship, r * .62f * s, f * .62f * s, h, c, 24);
                    _ink.Arc(ship, r, f, .62f * s, .071f * s, 0, 360, c, Color.white);
                    for (int j = 0; j < 12; j++)
                    {
                        var dir = Ray(r, f, j * .524f + 6 * t);
                        Shine(ship + dir * .54f * s, .063f * s, h);
                        _ink.Kite(basePoint + dir * .87f * s, ship + dir * .26f * s,
                            Vector3.Cross(Up, dir) * (.134f * s * lift), Alpha(c, 0), Alpha(h, .45f * lift), .81f);
                        float u = Mathf.Repeat(2.4f * t + .382f * j, 1);
                        Shine(Vector3.Lerp(basePoint + dir * .91f * s, ship, u),
                            Mathf.Sin(u * Mathf.PI) * .077f * lift * s, h);
                    }
                    _ink.Style(Weight * lift);
                    for (int j = 0; j < 3; j++)
                    {
                        float u = Mathf.Repeat(t * 2.6f + j / 3f, 1);
                        _ink.Arc(Vector3.Lerp(basePoint, ship, u), r, f, (.88f - u * .6f) * s, .071f * s, t * 520, 301, c, h);
                    }
                    _ink.Arc(basePoint, r, f, .88f * s, .1f, 0, 360, c, h);
                    break;
                case CatGesture.NineLives:
                    for (int j = 0; j < 9; j++)
                    {
                        int side = j % 2;
                        var hand = rig.PawPosition(side);
                        float release = (t - (.16f + j * .051f)) * 4.6f;
                        if (release <= 0) { continue; }
                        float orbit = j * .698f + t * 8;
                        var around = p + Ray(r, f, orbit) * s + Up * (.36f + .44f * Mathf.Sin(orbit + 4 * t));
                        float angle = .27f + j * .324f;
                        var crown = _head + (_viewRight * (1.31f * Mathf.Cos(angle)) +
                            _viewUp * (1.16f * Mathf.Sin(angle) - .2f)) * s;
                        var q = Vector3.Lerp(hand, around, Ease(release));
                        q = Vector3.Lerp(q, crown, Ease((t - .57f) * 5.4f));
                        float size = s * Ease(release * 2) * Ease((1 - t) * 7);
                        _ink.Kite(q, q - Up * (.32f * size) + r * (.092f * size * Mathf.Sin(orbit * 2)),
                            _viewRight * (.094f * size), h, Alpha(c, 0));
                        _ink.Disc(q, _viewRight * .207f * size, _viewUp * .204f * size, h, Alpha(c, 0));
                        _ink.Disc(q, _viewRight * .127f * size, _viewUp * .114f * size, h, c);
                        for (int ear = -1; ear <= 1; ear += 2)
                        {
                            _ink.Kite(q + _viewRight * (ear * .047f * size),
                                q + (_viewRight * (ear * .105f) + _viewUp * .168f) * size,
                                _viewRight * .061f * size, c, h, .43f);
                            _ink.Disc(q + _viewRight * (ear * .051f * size), _viewRight * .015f * size,
                                _viewUp * .033f * size, Color.white, Color.white, 6);
                        }
                        Shine(q + _viewUp * .235f * size, Beat(t, .77f + .011f * j, .093f) * .108f * size, h);
                    }
                    break;
            }
        }
    }
}
