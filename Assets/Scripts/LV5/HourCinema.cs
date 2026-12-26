using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public static class HourCinema
{
    private struct ClockRig
    {
        public RectTransform root;
        public Image[] pieces;
        public Vector2[] p0, vel;
        public float[] r0, spin;
        public Image hHand, mHand;
    }

    public static IEnumerator Play(Transform parent, int shot, Sprite boss, Sprite hero)
    {
        if (shot < 0 || shot > 3) yield break;
        Color obsidian = new Color(0.03f, 0.035f, 0.075f, 1f), gold = new Color(0.89f, 0.73f, 0.36f, 1f);
        Color ice = new Color(0.62f, 0.91f, 1f, 1f), crimson = new Color(0.85f, 0.13f, 0.19f, 1f), ivory = new Color(0.96f, 0.93f, 0.85f, 1f);
        float dur = shot == 3 ? 1.4f : (shot == 1 ? 3.9f : 3.8f);
        GameObject root = new GameObject("HourCinema_" + shot, typeof(RectTransform));
        if (parent != null) root.transform.SetParent(parent, false);
        RectTransform rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one; rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        Canvas canvas = root.AddComponent<Canvas>();
        bool nested = parent != null && parent.GetComponentInParent<Canvas>() != null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = true; canvas.sortingOrder = 600;
        if (!nested)
        {
            CanvasScaler cs = root.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; cs.referenceResolution = new Vector2(1920f, 1080f); cs.matchWidthOrHeight = 0.5f;
        }
        CanvasGroup cg = root.AddComponent<CanvasGroup>();
        try
        {
            Image bg = Fill(root.transform, shot == 3 ? A(obsidian, 0.88f) : obsidian); bg.raycastTarget = true;
            RectTransform stage = new GameObject("Stage", typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(root.transform, false); stage.sizeDelta = new Vector2(1920f, 1080f);
            CanvasGroup stageCg = shot == 0 ? stage.gameObject.AddComponent<CanvasGroup>() : null;
            Font font = shot == 3 ? null : Resources.GetBuiltinResource<Font>("Arial.ttf");
            Image[] rays = null, shards = null, shockBars = null, tears = null;
            RectTransform shock = null;
            Image aura = null, rule = null, revSlash = null, charge = null, slashOut = null, slashCore = null, crack = null, barT = null, barB = null;
            Text title = null, sub = null, lvl = null, revTxt = null;
            if (shot == 0) aura = Img(stage, new Vector2(110f, 75f), new Vector2(360f, 360f), Color.clear, 45f);
            if (shot == 1)
            {
                rays = new Image[3];
                for (int i = 0; i < 3; i++) rays[i] = Img(stage, new Vector2(-360f + i * 360f, 120f), new Vector2(140f, 1400f), Color.clear, -18f + i * 4f);
            }
            Image bossImg = Spr(stage, boss, shot == 0 ? new Vector2(110f, 620f) : new Vector2(shot == 2 ? 130f : 0f, 40f), shot == 1 || shot == 3 ? new Vector2(540f, 540f) : new Vector2(460f, 460f), Color.white);
            ClockRig clk = BuildClock(stage, new Vector2(shot == 0 || shot == 2 ? 110f : 0f, shot == 0 ? 40f : 15f), shot == 0 || shot == 2 ? 290f : 272f, gold, ivory);
            if (shot == 0) bossImg.transform.SetAsLastSibling();
            Image heroImg = Spr(stage, hero, shot == 0 ? new Vector2(-480f, -210f) : (shot == 1 ? new Vector2(-290f, -175f) : (shot == 2 ? new Vector2(-560f, -130f) : new Vector2(0f, -255f))), shot == 3 ? new Vector2(175f, 175f) : new Vector2(210f, 210f), ivory);
            if (shot == 0)
            {
                shock = new GameObject("Shock", typeof(RectTransform)).GetComponent<RectTransform>();
                shock.SetParent(stage, false); shock.anchoredPosition = new Vector2(110f, 75f); shock.localEulerAngles = new Vector3(0f, 0f, 45f);
                shockBars = new[] { Img(shock, new Vector2(0f, 110f), new Vector2(224f, 5f), Color.clear), Img(shock, new Vector2(0f, -110f), new Vector2(224f, 5f), Color.clear), Img(shock, new Vector2(-110f, 0f), new Vector2(5f, 224f), Color.clear), Img(shock, new Vector2(110f, 0f), new Vector2(5f, 224f), Color.clear) };
                shards = new Image[10];
                for (int i = 0; i < 10; i++) shards[i] = Img(stage, new Vector2(-280f + i * 95f, -160f + (i % 3) * 145f), new Vector2(10f + (i % 3) * 5f, 26f + (i % 2) * 18f), Color.clear, 32f + i * 19f);
                title = Txt(stage, font, "CHRONOVAR", 60, ivory, new Vector2(0f, -258f), FontStyle.Bold);
                rule = Img(stage, new Vector2(0f, -304f), new Vector2(0f, 2.5f), gold);
                sub = Txt(stage, font, "SOVEREIGN OF THE FROZEN HOUR", 21, ice, new Vector2(0f, -338f));
            }
            else if (shot == 1)
            {
                tears = new Image[5];
                for (int i = 0; i < 5; i++) tears[i] = Img(stage, new Vector2(0f, -220f + i * 110f), new Vector2(1960f, 6f + (i % 3) * 5f), Color.clear);
                lvl = Txt(stage, font, "CHRONOVAR", 25, gold, new Vector2(0f, 86f), FontStyle.Bold);
                title = Txt(stage, font, "VANQUISHED", 68, ivory, new Vector2(0f, 16f), FontStyle.Bold);
                rule = Img(stage, new Vector2(0f, -40f), new Vector2(0f, 3f), gold);
                revSlash = Img(stage, new Vector2(0f, 16f), Vector2.zero, Color.clear, -11f);
                revTxt = Txt(stage, font, "THE HOUR REWINDS", 46, crimson, new Vector2(0f, -255f), FontStyle.Bold);
            }
            else if (shot == 2)
            {
                charge = Img(stage, new Vector2(-560f, -130f), new Vector2(150f, 150f), Color.clear, 45f);
                heroImg.transform.SetAsLastSibling();
                slashOut = Img(stage, new Vector2(40f, 10f), Vector2.zero, Color.clear, 22f);
                slashCore = Img(stage, new Vector2(40f, 10f), Vector2.zero, Color.clear, 22f);
                title = Txt(stage, font, "THE HOUR IS BROKEN", 56, ivory, new Vector2(0f, -278f), FontStyle.Bold);
                rule = Img(stage, new Vector2(0f, -326f), new Vector2(0f, 2.5f), gold);
            }
            else
            {
                crack = Img(stage, new Vector2(0f, 15f), new Vector2(760f, 5f), A(crimson, 0.9f), -26f);
                Color vc = new Color(0.05f, 0f, 0.01f, 0.84f);
                Fill(root.transform, vc, 0f, 0.86f, 1f, 1f); Fill(root.transform, vc, 0f, 0f, 1f, 0.14f);
                Fill(root.transform, A(vc, 0.72f), 0f, 0.14f, 0.08f, 0.86f); Fill(root.transform, A(vc, 0.72f), 0.92f, 0.14f, 1f, 0.86f);
            }
            if (shot != 3)
            {
                barT = Fill(root.transform, Color.black, 0f, 1f, 1f, 1f); barB = Fill(root.transform, Color.black, 0f, 0f, 1f, 0f);
                Txt(stage, font, "[ESC] SKIP", 21, ivory, new Vector2(750f, -399f));
            }
            Image flash = Fill(root.transform, Color.clear);
            for (float t = 0f; t < dur; )
            {
                if (root == null) yield break;
                Vector2 rsz = rootRt.rect.size;
                float sc = Mathf.Min(rsz.x / 1920f, rsz.y / 1080f);
                if (sc > 0.01f) stage.localScale = Vector3.one * sc;
                stage.anchoredPosition = Vector2.zero;
                if (shot != 3)
                {
                    float b = Mathf.Lerp(0f, shot == 2 ? 0.115f : 0.095f, EaseOut(t / 0.42f));
                    barT.rectTransform.anchorMin = new Vector2(0f, 1f - b); barB.rectTransform.anchorMax = new Vector2(1f, b);
                }
                if (shot == 0)
                {
                    cg.alpha = 1f;
                    // Keep the backdrop opaque while opening art fades so live player, HUD and boss never show through it.
                    float reveal = 1f - Smooth(3.50f, dur, t);
                    bg.color = A(obsidian, reveal);
                    barT.color = A(Color.black, reveal);
                    barB.color = A(Color.black, reveal);
                    stageCg.alpha = Smooth(0f, 0.28f, t) * (1f - Smooth(3.15f, 3.50f, t));
                    float ft = Mathf.Min(t, 1.65f), d = EaseOut(ft / 1.65f), frz = Smooth(1.65f, 1.92f, t);
                    float shd = t >= 1.65f && t < 1.77f ? Mathf.Sin(t * 160f) * 9f * (1f - (t - 1.65f) / 0.12f) : 0f;
                    bossImg.rectTransform.anchoredPosition = new Vector2(110f + (t < 1.65f ? Mathf.Sin(t * 2.5f) * 16f : shd), Mathf.Lerp(620f, 75f, d));
                    bossImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.74f, 1.07f, d);
                    bossImg.color = Color.Lerp(Color.white, new Color(0.75f, 0.94f, 1f, 1f), frz);
                    aura.color = A(Color.Lerp(gold, ice, frz), Mathf.Lerp(0.14f, 0.24f, d) * (1f - 0.35f * frz));
                    aura.rectTransform.localEulerAngles = new Vector3(0f, 0f, 45f + ft * 18f);
                    clk.hHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, -40f - ft * 22f);
                    clk.mHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, 35f - ft * 120f);
                    for (int i = 0; i < clk.pieces.Length; i++) clk.pieces[i].color = A(Color.Lerp(gold, ice, frz * 0.65f), 0.72f);
                    for (int i = 0; i < shards.Length; i++) { shards[i].rectTransform.anchoredPosition = new Vector2(-280f + i * 95f, -160f + (i % 3) * 145f + ft * (28f + (i % 3) * 14f)); shards[i].color = A(ice, Mathf.Lerp(0.22f, 0.8f, frz)); }
                    float sp = t >= 1.65f ? EaseOut((t - 1.65f) / 0.72f) : 0f;
                    shock.localScale = Vector3.one * Mathf.Lerp(0.3f, 4.8f, sp);
                    for (int i = 0; i < 4; i++) shockBars[i].color = A(ice, t >= 1.65f ? (1f - sp) * 0.92f : 0f);
                    flash.color = A(ice, t >= 1.65f ? (1f - Smooth(1.65f, 2.08f, t)) * 0.62f : 0f);
                    float ta = Smooth(1.88f, 2.38f, t);
                    title.color = A(ivory, ta); sub.color = A(ice, ta * 0.9f); rule.rectTransform.sizeDelta = new Vector2(480f * EaseOut((t - 1.88f) / 0.55f), 2.5f);
                }
                else if (shot == 1)
                {
                    cg.alpha = Smooth(0f, 0.25f, t) * (1f - Smooth(3.52f, dur, t));
                    bool gl = t >= 1.65f && t < 2.05f, rev = t >= 2.05f;
                    float rt = rev ? t - 2.05f : 0f, fi = Smooth(0.2f, 0.9f, t);
                    bg.color = rev ? new Color(0.08f, 0.015f, 0.025f, 1f) : new Color(0.11f, 0.105f, 0.145f, 1f);
                    for (int i = 0; i < 3; i++) rays[i].color = A(ivory, rev ? 0f : 0.065f * fi);
                    clk.hHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, !rev ? (-40f - t * 14f + (gl ? Mathf.Sin(t * 90f) * 14f : 0f)) : (-68f + rt * rt * 320f));
                    clk.mHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, !rev ? (35f - t * 75f + (gl ? Mathf.Sin(t * 110f) * 28f : 0f)) : (-118f + rt * rt * 1180f));
                    Color cc = rev ? crimson : (gl ? Color.Lerp(gold, crimson, 0.5f) : gold);
                    for (int i = 0; i < clk.pieces.Length; i++) clk.pieces[i].color = A(cc, rev ? 0.85f : 0.42f);
                    clk.hHand.color = clk.mHand.color = rev ? crimson : ivory;
                    float jx = gl ? Mathf.Sin(t * 130f) * 18f : (rev ? rt * 950f : 0f), fa = rev ? (1f - Smooth(2.05f, 2.32f, t)) : fi;
                    title.rectTransform.anchoredPosition = new Vector2(jx, 16f); lvl.rectTransform.anchoredPosition = new Vector2(-jx * 0.6f, 86f);
                    title.color = A(gl && Mathf.Sin(t * 80f) > 0f ? crimson : ivory, fa); lvl.color = A(gold, fa);
                    rule.rectTransform.sizeDelta = new Vector2(520f * EaseOut((t - 0.25f) / 0.7f), 3f); rule.color = A(rev ? crimson : gold, fa);
                    for (int i = 0; i < tears.Length; i++) { bool on = (gl || (rev && rt < 0.75f)) && Mathf.Sin(t * (42f + i * 19f)) > 0.28f; tears[i].color = on ? A(i % 2 == 0 ? crimson : Color.black, 0.72f) : Color.clear; tears[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 70f + i) * 45f, -220f + i * 110f); }
                    revSlash.rectTransform.sizeDelta = new Vector2(rev ? 2100f * EaseOut(rt / 0.14f) : 0f, Mathf.Lerp(20f, 2f, rt / 0.45f));
                    revSlash.color = A(crimson, rev ? (1f - Smooth(2.12f, 2.55f, t)) * 0.95f : 0f);
                    if (rev) stage.anchoredPosition = new Vector2(Mathf.Sin(t * 110f), Mathf.Cos(t * 95f)) * ((1f - Smooth(2.05f, 2.85f, t)) * 26f);
                    bossImg.color = A(Color.Lerp(crimson, Color.white, 0.45f), rev ? Smooth(2.05f, 2.55f, t) * 0.92f : 0f);
                    bossImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.24f, EaseOut(rt / 0.85f));
                    heroImg.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-290f, -455f, EaseOut(rt / 0.55f)), -175f);
                    revTxt.color = A(crimson, rev ? Smooth(2.22f, 2.52f, t) : 0f);
                    flash.color = A(crimson, rev ? (1f - Smooth(2.05f, 2.48f, t)) * 0.75f : 0f);
                }
                else if (shot == 2)
                {
                    cg.alpha = Smooth(0f, 0.22f, t) * (1f - Smooth(3.32f, dur, t));
                    float dash = EaseOut((t - 1.05f) / 0.19f), st = Mathf.Max(0f, t - 1.24f);
                    Vector2 hPos = t < 1.05f ? new Vector2(Mathf.Lerp(-560f, -615f, t / 1.05f), -130f) : Vector2.Lerp(new Vector2(-615f, -130f), new Vector2(540f, 145f), dash);
                    heroImg.rectTransform.anchoredPosition = hPos;
                    charge.rectTransform.anchoredPosition = hPos; charge.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 0.22f, t / 1.05f);
                    charge.color = A(ice, t < 1.05f ? Smooth(0.15f, 0.95f, t) * 0.75f : 0f);
                    float sw = t >= 1.08f ? EaseOut((t - 1.08f) / 0.16f) : 0f, sf = t >= 1.08f ? (1f - Smooth(1.24f, 1.98f, t)) : 0f;
                    slashOut.rectTransform.sizeDelta = new Vector2(2500f * sw, Mathf.Lerp(44f, 2f, Smooth(1.24f, 1.98f, t))); slashOut.color = A(ice, sf * 0.85f);
                    slashCore.rectTransform.sizeDelta = new Vector2(2500f * sw, Mathf.Lerp(14f, 0f, Smooth(1.24f, 1.82f, t))); slashCore.color = A(Color.white, sf);
                    if (t < 1.24f) { clk.hHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, -40f - t * 18f); clk.mHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, 35f - t * 95f); }
                    else
                    {
                        Shatter(clk, st, 1.15f, 260f, 0.9f, 2.2f, Color.Lerp(Color.white, gold, Smooth(0f, 0.35f, st)), -62.3f, -82.8f);
                        stage.anchoredPosition = new Vector2(Mathf.Sin(t * 130f), Mathf.Cos(t * 115f)) * ((1f - Smooth(0f, 0.45f, st)) * 24f);
                    }
                    bossImg.rectTransform.anchoredPosition = new Vector2(130f + EaseOut(st / 0.7f) * 95f, 40f);
                    bossImg.rectTransform.localScale = Vector3.one * (1f + Smooth(0f, 1.1f, st) * 0.16f);
                    bossImg.color = A(Color.Lerp(Color.white, ivory, Smooth(0f, 0.2f, st)), 1f - Smooth(0.15f, 1.15f, st));
                    flash.color = A(ivory, t >= 1.22f ? (1f - Smooth(1.22f, 1.72f, t)) * 0.9f : 0f);
                    float ta = Smooth(1.88f, 2.42f, t);
                    title.color = A(ivory, ta); rule.rectTransform.sizeDelta = new Vector2(540f * EaseOut((t - 1.88f) / 0.55f), 2.5f); rule.color = A(gold, ta);
                }
                else
                {
                    cg.alpha = Smooth(0f, 0.08f, t) * (1f - Smooth(1.16f, dur, t));
                    float st = Mathf.Max(0f, t - 0.04f);
                    stage.anchoredPosition = new Vector2(Mathf.Sin(t * 140f), Mathf.Cos(t * 120f)) * ((1f - Smooth(0f, 0.22f, t)) * 18f);
                    crack.color = A(crimson, (1f - Smooth(0.04f, 0.26f, t)) * 0.95f);
                    Shatter(clk, st, 0.52f, 130f, 0.55f, 1.25f, Color.Lerp(gold, crimson, Smooth(0f, 0.5f, st)), -40f, 35f);
                    bossImg.color = A(crimson, Mathf.Lerp(0.24f, 0.14f, t / dur)); bossImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.96f, 1.12f, t / dur);
                    heroImg.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-255f, -345f, EaseOut(t / 0.85f)));
                    heroImg.color = A(ivory, (1f - Smooth(0.15f, 0.78f, t)) * 0.45f);
                    flash.color = A(crimson, (1f - Smooth(0f, 0.24f, t)) * 0.6f);
                }
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (t > 0.06f && Input.GetKeyDown(KeyCode.Escape))
                {
                    // The caller resumes in this same frame. Let the press expire first,
                    // or it also skips the results or interlude that follows.
                    yield return null;
                    break;
                }
                yield return null;
  
          }
        }
        finally { if (root != null) Object.Destroy(root); }
    }

    private static ClockRig BuildClock(Transform p, Vector2 pos, float r, Color rim, Color hand)
    {
        RectTransform cr = new GameObject("Clock", typeof(RectTransform)).GetComponent<RectTransform>();
        cr.SetParent(p, false); cr.anchoredPosition = pos;
        ClockRig c = new ClockRig { root = cr, pieces = new Image[29], p0 = new Vector2[29], vel = new Vector2[29], r0 = new float[29], spin = new float[29] };
        for (int i = 0; i < 29; i++)
        {
            bool ring = i < 16, tick = i >= 16 && i < 28, card = tick && (i - 16) % 3 == 0;
            float deg = ring ? i * 22.5f : (tick ? (i - 16) * 30f : 0f), rad = deg * Mathf.Deg2Rad;
            Vector2 bp = ring ? new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * r : (tick ? new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (r * (card ? 0.84f : 0.87f)) : Vector2.zero);
            Vector2 sz = ring ? new Vector2(r * 0.405f, 5.5f) : (tick ? new Vector2(card ? 6f : 3.5f, card ? 34f : 18f) : new Vector2(18f, 18f));
            float rot = ring ? deg + 90f : (tick ? deg - 90f : 45f);
            c.pieces[i] = Img(cr, bp, sz, card || (!ring && !tick) ? hand : rim, rot);
            c.p0[i] = bp; c.r0[i] = rot;
            float h1 = Frac(Mathf.Sin(i * 12.9898f + 1.3f) * 43758.5453f), h2 = Frac(Mathf.Sin(i * 78.233f + 0.7f) * 43758.5453f);
            c.vel[i] = (bp.sqrMagnitude > 1f ? bp.normalized : Vector2.up) * Mathf.Lerp(260f, 620f, h1) + new Vector2((h2 - 0.5f) * 180f, Mathf.Lerp(40f, 220f, h2));
            c.spin[i] = Mathf.Lerp(-360f, 360f, h2);
        }
        c.hHand = Img(cr, Vector2.zero, new Vector2(9f, r * 0.5f), hand, -40f); c.hHand.rectTransform.pivot = new Vector2(0.5f, 0.12f);
        c.mHand = Img(cr, Vector2.zero, new Vector2(5.5f, r * 0.76f), hand, 35f); c.mHand.rectTransform.pivot = new Vector2(0.5f, 0.12f);
        return c;
    }

    private static void Shatter(ClockRig c, float st, float spd, float grav, float f0, float f1, Color col, float hr, float mr)
    {
        float a = 1f - Smooth(f0, f1, st);
        Vector2 g = new Vector2(0f, -grav * st * st);
        for (int i = 0; i < c.pieces.Length; i++)
        {
            RectTransform rt = c.pieces[i].rectTransform;
            rt.anchoredPosition = c.p0[i] + c.vel[i] * (st * spd) + g;
            rt.localEulerAngles = new Vector3(0f, 0f, c.r0[i] + c.spin[i] * st);
            c.pieces[i].color = A(col, a);
        }
        c.hHand.rectTransform.anchoredPosition = new Vector2(-150f, 95f) * (st * spd) + g; c.hHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, hr + 230f * st);
        c.mHand.rectTransform.anchoredPosition = new Vector2(185f, -65f) * (st * spd) + g; c.mHand.rectTransform.localEulerAngles = new Vector3(0f, 0f, mr - 295f * st);
        c.hHand.color = c.mHand.color = A(col, a);
    }

    private static Image Img(Transform p, Vector2 pos, Vector2 sz, Color c, float rot = 0f)
    {
        Image img = new GameObject("I", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(p, false); img.color = c; img.raycastTarget = false;
        RectTransform rt = img.rectTransform; rt.anchoredPosition = pos; rt.sizeDelta = sz; rt.localEulerAngles = new Vector3(0f, 0f, rot);
        return img;
    }

    private static Image Fill(Transform p, Color c, float x0 = 0f, float y0 = 0f, float x1 = 1f, float y1 = 1f)
    {
        Image img = Img(p, Vector2.zero, Vector2.zero, c);
        RectTransform rt = img.rectTransform; rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1); rt.offsetMin = rt.offsetMax = Vector2.zero;
        return img;
    }

    private static Image Spr(Transform p, Sprite s, Vector2 pos, Vector2 sz, Color c)
    {
        Image img = Img(p, pos, s != null ? sz : sz * 0.45f, c, s != null ? 0f : 45f);
        if (s != null) { img.sprite = s; img.preserveAspect = true; }
        return img;
    }

    private static Text Txt(Transform p, Font f, string s, int sz, Color c, Vector2 pos, FontStyle st = FontStyle.Normal)
    {
        Text t = new GameObject("T", typeof(RectTransform), typeof(Text), typeof(Shadow)).GetComponent<Text>();
        t.transform.SetParent(p, false); t.font = f; t.text = s; t.fontSize = sz; t.fontStyle = st; t.color = c;
        t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
        t.rectTransform.anchoredPosition = pos; t.rectTransform.sizeDelta = new Vector2(1100f, 100f);
        Shadow sh = t.GetComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.78f); sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }

    private static Color A(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
    private static float EaseOut(float x) { x = Mathf.Clamp01(x); float inv = 1f - x; return 1f - inv * inv * inv; }
    private static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
    private static float Frac(float x) => x - Mathf.Floor(x);
}

