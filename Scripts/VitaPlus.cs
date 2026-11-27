// VITA Medical Center: presentation layer added on top of the core game.
// Opening titles, generated sound effects, win feedback and scoreboard, settings and exit, reactive lights.
// Everything here is built in code at run time. No purchased or downloaded assets.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace Vita
{
    public static class VitaPlus
    {
        public static void Boot(VitaGame g, bool intro)
        {
            Try("sfx", () => VitaSfx.Init());
            Try("toast", () => VitaUi.BuildTop(g));
            Try("settings", () => VitaSettings.Create(g));
            Try("win", () => VitaWin.Create(g));
            Try("lights", () => VitaLights.Create(g));
            Try("weather", () => VitaWeather.Create(g));
            Try("lightning", VitaStrike.Create); Try("quick", () => VitaQuick.Create(g)); Try("radio", () => VitaRadio.Create(g)); Try("chatter", VitaChatter.Create); Try("sky", VitaSky.Create); Try("outdoor", VitaOutdoor.Create); Try("traffic", VitaTraffic.Create); Try("season", () => VitaSeason.Create(g)); Try("floors", () => VitaFloors.Create(g)); Try("rec", () => VitaRec.Create()); Try("quality", () => VitaQuality.Create(g)); Try("packs", () => VitaPacks.Create(g));
            Try("voices", () => VitaVoices.Create(g));
            Try("boards", () => VitaBoards.Create(g));
            if (!g.IsVr)
            {
                Try("assist", () => VitaAssist.Create(g));
                Try("view", () => VitaView.Create(g));
                Try("pickups", () => VitaPickups.Create(g));
            }
            Try("crowd", () => VitaCrowd.Create(g));
            Try("clouds", () => VitaClouds.Create(g));
            Try("guide", () => VitaGuide.Create(g)); Try("tale", () => VitaTale.Create(g)); Try("net", () => VitaNet.Create(g)); Try("vrpad", () => VitaVrPad.Create(g));
            Try("doors", () => RepairDoors());
            Try("round", () => VitaUi.RoundAll());
            Try("glass", () => { var root = GameObject.Find("VITA_L1"); if (root) foreach (var r in root.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) if (m != null && m.name.Contains("Glass") && m.HasProperty("_Smoothness") && m.GetFloat("_Smoothness") > 0.6f) m.SetFloat("_Smoothness", 0.55f); });      // glass was so mirror-like that rooms behind it looked milky
            if (!g.IsVr && VitaTour.Wanted) Try("tour", () => VitaTour.Create(g));
            if (intro) g.StartCoroutine(VitaIntro.Run(g));
        }
        // Safety net: every DOOR_ object must have a working door script, even if the saved scene lost it.
        public static int DoorsRepaired;
        static void RepairDoors()
        {
            DoorsRepaired = 0; var root = GameObject.Find("VITA_L1"); if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var go = mf.gameObject; if (!go.name.StartsWith("DOOR_") || mf.sharedMesh == null || go.GetComponent<AutoDoor>() != null) continue;
                if (go.GetComponent<Collider>() == null) go.AddComponent<BoxCollider>();
                var d = go.AddComponent<AutoDoor>(); var b = mf.sharedMesh.bounds; int up = 0; float bestUp = 0f;
                for (int i = 0; i < 3; i++) { var ax = Vector3.zero; ax[i] = 1; float a = Mathf.Abs(Vector3.Dot(go.transform.TransformDirection(ax), Vector3.up)); if (a > bestUp) { bestUp = a; up = i; } }
                int w = -1; for (int i = 0; i < 3; i++) if (i != up && (w < 0 || b.size[i] > b.size[w])) w = i;
                var axis = Vector3.zero; axis[w] = 1; d.axisLocal = axis; d.width = b.size[w] * go.transform.lossyScale[w]; d.sign = b.center[w] >= 0 ? -1f : 1f; DoorsRepaired++;
            }
            if (DoorsRepaired > 0) Debug.Log("[VITA] doors repaired at start: " + DoorsRepaired);
        }
        // one system failing must never stop the game from starting
        static void Try(string n, Action a) { try { a(); } catch (Exception e) { Debug.LogWarning("VITA plus: " + n + " did not start: " + e); } }
    }

    public static class VitaUi
    {
        static Sprite _round;
        // Kid-friendly shapes: every plain rectangle in the interface gets rounded corners, and every button gets hover and press animation.
        public static Sprite Round()
        {
            if (_round) return _round; int n = 64; float r = 24f; var tx = new Texture2D(n, n, TextureFormat.RGBA32, false); tx.wrapMode = TextureWrapMode.Clamp; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r); float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f));
            }
            tx.SetPixels32(px); tx.Apply(); _round = Sprite.Create(tx, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r)); return _round;
        }
        public static void RoundAll()
        {
            foreach (var im in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (im.sprite != null) continue; var sz = im.rectTransform.rect.size; float mn = Mathf.Min(sz.x, sz.y); if (mn < 14f || Mathf.Max(sz.x, sz.y) > 4000f) continue;
                im.sprite = Round(); im.type = Image.Type.Sliced; im.pixelsPerUnitMultiplier = 24f / Mathf.Clamp(mn * 0.24f, 10f, 70f);
            }
            foreach (var b in UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (b.GetComponent<VitaButtonFx>() == null) b.gameObject.AddComponent<VitaButtonFx>();
        }
        static Sprite _soft; static Text _toast; static Image _toastBg; static float _toastT; public static Canvas Top;
        public static Font Font { get { return VitaGame.I && VitaGame.I.UiFont ? VitaGame.I.UiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } }

        public static RectTransform Box(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var g = new GameObject(name); var rt = g.AddComponent<RectTransform>(); rt.SetParent(parent, false); rt.anchoredPosition = pos; rt.sizeDelta = size; return rt;
        }
        // Draw a world-space board on top of everything (walls included), so a board opened near a wall is never hidden behind it.
        static Material _onTop;
        public static void OnTop(GameObject canvas)
        {
            if (canvas == null) return; if (_onTop == null) { var sh = Shader.Find("UI/Default"); if (sh == null) return; _onTop = new Material(sh); _onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); }
            var cv = canvas.GetComponent<Canvas>(); if (cv) { cv.overrideSorting = true; cv.sortingOrder = 500; }
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(true)) g.material = _onTop;
        }
        public static Text Txt(Transform parent, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor a = TextAnchor.MiddleCenter, bool bold = false)
        {
            var rt = Box(parent, "T", pos, size); var t = rt.gameObject.AddComponent<Text>(); t.font = Font; t.fontSize = fs; t.alignment = a; t.color = col; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; if (bold) t.fontStyle = FontStyle.Bold; return t;
        }
        public static Image Img(Transform parent, Vector2 pos, Vector2 size, Color c, Sprite sp = null)
        {
            var rt = Box(parent, "I", pos, size); var i = rt.gameObject.AddComponent<Image>(); i.color = c; i.sprite = sp; i.raycastTarget = false; return i;
        }
        public static void Shadow(Text t) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2); }
        public static void Corner(RectTransform rt, Vector2 anchor, Vector2 pos) { rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor; rt.anchoredPosition = pos; }
        public static float Ease(float x) { x = Mathf.Clamp01(x); float i = 1f - x; return 1f - i * i * i; }
        public static string Sp(string s) { var sb = new System.Text.StringBuilder(); foreach (char c in s) sb.Append(c == ' ' ? "    " : c + " "); return sb.ToString().TrimEnd(); }

        // soft round dot used for glows, motes and rain
        public static Sprite Soft()
        {
            if (_soft) return _soft; int n = 64; var tx = new Texture2D(n, n, TextureFormat.RGBA32, false); tx.wrapMode = TextureWrapMode.Clamp; var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = (x + 0.5f - n * 0.5f) / (n * 0.5f), dy = (y + 0.5f - n * 0.5f) / (n * 0.5f); float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f)); }
            tx.SetPixels32(px); tx.Apply(); _soft = Sprite.Create(tx, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f)); return _soft;
        }
        // heartbeat trace drawn into a texture; revealed left to right under the title
        public static Sprite Ecg()
        {
            int w = 1024, h = 128; var tx = new Texture2D(w, h, TextureFormat.RGBA32, false); tx.wrapMode = TextureWrapMode.Clamp; var px = new Color32[w * h]; var ys = new float[w + 1];
            for (int x = 0; x <= w; x++) { float u = x / (float)w - 0.5f; ys[x] = h * 0.30f + h * 0.60f * (0.10f * G(u + 0.05f, 0.012f) - 0.12f * G(u + 0.012f, 0.004f) + G(u, 0.005f) - 0.22f * G(u - 0.012f, 0.005f) + 0.22f * G(u - 0.07f, 0.018f)); }
            for (int x = 0; x < w; x++)
            {
                float lo = Mathf.Min(ys[x], ys[x + 1]), hi = Mathf.Max(ys[x], ys[x + 1]);
                for (int y = 0; y < h; y++) { float d = y < lo ? lo - y : y > hi ? y - hi : 0f; float a = Mathf.Clamp01(1f - d / 2.2f) + 0.28f * Mathf.Clamp01(1f - d / 10f); px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f)); }
            }
            tx.SetPixels32(px); tx.Apply(); return Sprite.Create(tx, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
        static float G(float d, float s) { return Mathf.Exp(-d * d / (2f * s * s)); }

        public static Canvas Overlay(string name, int order)
        {
            var go = new GameObject(name); var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = order;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f; return cv;
        }

        // shared top layer (desktop): subtitles, win effects, panels
        public static void BuildTop(VitaGame g)
        {
            Top = null; _toast = null; if (g.IsVr) return; Top = Overlay("VITA_Top", 20);
            _toastBg = Img(Top.transform, Vector2.zero, new Vector2(1250, 96), new Color(0.02f, 0.04f, 0.07f, 0.84f)); Corner(_toastBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 232));
            _toast = Txt(_toastBg.transform, Vector2.zero, new Vector2(1200, 90), 27, Color.white); _toastBg.gameObject.SetActive(false);
        }
        // one line of speech or a hint at the bottom of the screen
        public static void Toast(string text, float sec = 4f) { if (_toast == null) return; _toast.text = text; _toastT = sec; _toastBg.gameObject.SetActive(true); }
        public static void TickToast() { if (_toast == null || _toastT <= 0) return; _toastT -= Time.deltaTime; if (_toastT <= 0) _toastBg.gameObject.SetActive(false); }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Sound effects, all synthesised in code.
    public class VitaSfx : MonoBehaviour
    {
        static VitaSfx _i; AudioSource _2d; readonly List<AudioSource> _pool = new List<AudioSource>(); int _next; float _lastWhoosh = -9f;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        const int SR = 44100;
        static readonly float[] FanF = { 523.25f, 523.25f, 659.25f, 783.99f }, FanT = { 0f, 0.14f, 0.28f, 0.42f }, BeatBass = { 55f, 55f, 65.4f, 49f }, BeatLead = { 440f, 523.25f, 659.25f, 523.25f, 587.33f, 523.25f, 440f, 392f }, TitleF = { 130.81f, 164.81f, 196f, 261.63f, 329.63f, 392f, 523.25f };

        public static void Init()
        {
            if (_i) return; var go = new GameObject("VITA_Sfx"); _i = go.AddComponent<VitaSfx>(); _i._2d = go.AddComponent<AudioSource>(); _i._2d.spatialBlend = 0f;
            for (int k = 0; k < 6; k++) { var c = new GameObject("Sfx3D"); c.transform.SetParent(go.transform, false); var a = c.AddComponent<AudioSource>(); a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 1.5f; a.maxDistance = 16f; a.playOnAwake = false; _i._pool.Add(a); }
        }
        public static AudioClip Make(string n, float sec, Func<float, float> f)
        {
            int len = (int)(SR * sec); var d = new float[len]; for (int k = 0; k < len; k++) d[k] = Mathf.Clamp(f(k / (float)SR), -1f, 1f); var c = AudioClip.Create(n, len, 1, SR, false); c.SetData(d, 0); return c;
        }
        // makes the end of a clip blend into its start so it can loop without a click
        static AudioClip Loop(string n, float sec, float fade, Func<float, float> f)
        {
            int len = (int)(SR * sec), fl = (int)(SR * fade); var raw = new float[len + fl]; for (int k = 0; k < raw.Length; k++) raw[k] = f(k / (float)SR);
            var d = new float[len]; for (int k = 0; k < len; k++) { if (k < fl) { float a = k / (float)fl; d[k] = raw[k] * a + raw[len + k] * (1f - a); } else d[k] = raw[k]; d[k] = Mathf.Clamp(d[k], -1f, 1f); }
            var c = AudioClip.Create(n, len, 1, SR, false); c.SetData(d, 0); return c;
        }
        public static AudioClip Get(string key)
        {
            if (!_i) Init(); AudioClip c; if (_i._clips.TryGetValue(key, out c)) return c;
            c = Build(key); _i._clips[key] = c; return c;
        }
        public static float Bell(float t, float f) { return t < 0 ? 0f : (Mathf.Sin(6.2832f * f * t) + 0.3f * Mathf.Sin(6.2832f * f * 2f * t) + 0.15f * Mathf.Sin(6.2832f * f * 2.76f * t)) * Mathf.Exp(-t * 3.2f) * Mathf.Min(1f, t * 200f); }
        static float Brass(float t, float f) { float s = 0; for (int k = 1; k <= 5; k++) s += Mathf.Sin(6.2832f * f * k * t) / k; return s; }

        static AudioClip Build(string key)
        {
            var rnd = new System.Random(key.GetHashCode()); Func<float> wn = () => (float)rnd.NextDouble() * 2f - 1f; float lp = 0, lp2 = 0, band = 0, low = 0, ph = 0;
            switch (key)
            {
                case "tick": return Make(key, 0.06f, t => Mathf.Sin(6.2832f * 1760f * t) * Mathf.Exp(-t * 70f) * 0.35f);
                case "win": return Make(key, 0.75f, t => (Bell(t, 659.25f) + Bell(t - 0.08f, 783.99f) + Bell(t - 0.16f, 1046.5f)) * 0.22f);
                case "sparkle": return Make(key, 1.3f, t => (Bell(t, 1046.5f) + Bell(t - 0.07f, 1318.5f) + Bell(t - 0.14f, 1568f) + Bell(t - 0.21f, 2093f) + Bell(t - 0.32f, 2637f) * 0.6f) * 0.16f);
                case "fanfare": return Make(key, 1.7f, t =>
                {
                    float s = 0; float[] f = FanF, at = FanT;
                    for (int k = 0; k < 4; k++) { float u = t - at[k], dur = k == 3 ? 1.2f : 0.12f; if (u >= 0 && u < dur) s += Brass(u, f[k]) * Mathf.Min(1f, u * 80f) * Mathf.Min(1f, (dur - u) * (k == 3 ? 2.2f : 40f)); }
                    if (t > 0.42f) s += Brass(t - 0.42f, 1046.5f) * 0.5f * Mathf.Min(1f, (t - 0.42f) * 60f) * Mathf.Min(1f, (1.62f - t) * 2.2f);
                    return s * 0.11f;
                });
                case "cheer": return Make(key, 2.4f, t =>
                {   // crowd-like swell: band-passed noise whose centre rises, then falls away
                    float fc = 900f + 1500f * Mathf.Clamp01(t / 0.5f) - 500f * Mathf.Clamp01((t - 0.9f) / 1.5f), f = 2f * Mathf.Sin(3.1416f * fc / SR);
                    low += f * band; float high = wn() - low - 0.55f * band; band += f * high;
                    float env = Mathf.Clamp01(t / 0.22f) * Mathf.Exp(-Mathf.Max(0f, t - 0.7f) * 1.9f) * (0.75f + 0.25f * Mathf.Sin(6.2832f * 5.3f * t));
                    return band * env * 0.22f;
                });
                case "whoosh": return Make(key, 0.7f, t =>
                {
                    float u = t / 0.7f, fc = 350f + 3600f * Mathf.Sin(3.1416f * Mathf.Clamp01(u * 1.15f)), f = 2f * Mathf.Sin(3.1416f * Mathf.Min(fc, 9000f) / SR);
                    low += f * band; float high = wn() - low - 0.35f * band; band += f * high; ph += 6.2832f * Mathf.Lerp(1400f, 260f, Mathf.Clamp01((t - 0.38f) / 0.3f)) / SR;
                    return band * Mathf.Pow(Mathf.Sin(3.1416f * u), 1.4f) * 0.34f + (t > 0.38f ? Mathf.Sin(ph) * Mathf.Exp(-(t - 0.38f) * 9f) * 0.2f : 0f);
                });
                case "creak": return Make(key, 0.8f, t =>
                {   // dry hinge: a narrow tone that sticks and slips
                    float fr = 610f + 250f * Mathf.Sin(6.2832f * 1.3f * t) + 80f * Mathf.Sin(6.2832f * 7f * t); ph += 6.2832f * fr / SR;
                    float slip = Mathf.Pow(Mathf.Abs(Mathf.Sin(3.1416f * (22f + 16f * t) * t)), 0.45f);
                    return (Mathf.Sin(ph) + 0.4f * Mathf.Sin(2f * ph) + 0.22f * Mathf.Sin(3f * ph)) * slip * Mathf.Pow(Mathf.Sin(3.1416f * t / 0.8f), 0.6f) * 0.10f;
                });
                case "latch": return Make(key, 0.16f, t => (wn() * Mathf.Exp(-t * 90f) * 0.35f + Mathf.Sin(6.2832f * 420f * t) * Mathf.Exp(-t * 45f) * 0.25f) + (t > 0.07f ? wn() * Mathf.Exp(-(t - 0.07f) * 120f) * 0.3f : 0f));
                case "hiss": return Make(key, 0.75f, t =>
                {   // powered sliding door: air and a small motor
                    float n = wn(); lp += (n - lp) * 0.18f; float env = Mathf.Min(1f, t * 14f) * Mathf.Clamp01((0.75f - t) * 3.2f);
                    return ((n - lp) * 0.16f + Mathf.Sin(6.2832f * 92f * t) * 0.07f + Mathf.Sin(6.2832f * 184f * t) * 0.03f) * env;
                });
                case "shut": return Make(key, 0.3f, t => Mathf.Sin(6.2832f * 68f * t) * Mathf.Exp(-t * 17f) * 0.6f + wn() * Mathf.Exp(-t * 85f) * 0.25f);
                case "thunder": return Make(key, 6f, t =>
                {
                    float n = wn(); lp += (n - lp) * 0.22f; lp2 += (n - lp2) * 0.012f;
                    float crack = lp * Mathf.Exp(-t * 7f) * 0.9f + (t > 0.18f ? lp * Mathf.Exp(-(t - 0.18f) * 9f) * 0.5f : 0f);
                    float roll = lp2 * 7f * Mathf.Clamp01(t / 0.12f) * Mathf.Exp(-t * 0.62f) * (0.6f + 0.4f * Mathf.Sin(6.2832f * 0.9f * t + 1f)) * (0.8f + 0.2f * Mathf.Sin(6.2832f * 3.1f * t));
                    return (crack + roll) * 0.8f * Mathf.Clamp01((6f - t) * 1.5f);
                });
                case "crack": return Make(key, 2.2f, t =>
                {   // a close strike: a sharp snap, a tearing sound, then the boom
                    float n = wn(); lp += (n - lp) * 0.55f; lp2 += (n - lp2) * 0.03f;
                    float snap = (n * 0.6f + lp * 0.6f) * Mathf.Exp(-t * 20f); float tear = lp * Mathf.Exp(-t * 4.5f) * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(6.2832f * 21f * t))) * 0.75f;
                    float boom = lp2 * 10f * Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t / 0.03f); return (snap + tear + boom) * 0.9f * Mathf.Clamp01((2.2f - t) * 3f);
                });
                case "lobby": return Loop(key, 8f, 0.02f, t =>
                {   // stand-in radio tune until real tracks are added: soft electric-piano chords with a walking bass, four bars
                    float[][] ch = { new[] { 261.63f, 329.63f, 392f, 493.88f }, new[] { 220f, 261.63f, 329.63f, 392f }, new[] { 293.66f, 349.23f, 440f, 523.25f }, new[] { 196f, 246.94f, 293.66f, 349.23f } };
                    float[] bass = { 130.81f, 110f, 146.83f, 98f }; int bar = (int)(t / 2f) % 4; float tb = t % 2f, th = t % 1f, tq = t % 0.5f; float o = 0f;
                    foreach (var f in ch[bar]) o += (Mathf.Sin(6.2832f * f * t) + 0.3f * Mathf.Sin(6.2832f * f * 2f * t)) * Mathf.Exp(-th * 2.6f) * Mathf.Clamp01(th / 0.01f) * 0.085f;
                    o += Mathf.Sin(6.2832f * bass[bar] * (1f + ((int)(tb / 0.5f) == 3 ? 0.122f : 0f)) * t) * Mathf.Exp(-tq * 5f) * Mathf.Clamp01(tq / 0.01f) * 0.22f;
                    o += wn() * Mathf.Exp(-((t + 0.25f) % 0.5f) * 60f) * 0.03f; return o;
                });
                case "heli": return Loop(key, 1f, 0.05f, t => { float n = wn(); lp += (n - lp) * 0.12f; float bl = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(6.2832f * 13f * t), 3f); return lp * bl * 3.4f + Mathf.Sin(6.2832f * 52f * t) * 0.14f * bl + Mathf.Sin(6.2832f * 190f * t) * 0.03f; });
                case "jet": return Loop(key, 3f, 0.4f, t => { float n = wn(); lp += (n - lp) * 0.05f; lp2 += (lp - lp2) * 0.3f; return lp2 * 7f * (0.85f + 0.15f * Mathf.Sin(6.2832f * t / 3f)) + (n - lp) * 0.015f; });
                case "chirp": return Make(key, 0.5f, t => { float u = t % 0.17f; return Mathf.Sin(6.2832f * (2600f + 1500f * Mathf.Sin(u * 40f)) * u) * Mathf.Exp(-u * 26f) * 0.35f * (t < 0.46f ? 1f : 0f); });
                case "siren": return Loop(key, 2f, 0.01f, t => { float f = 660f + 260f * Mathf.Sin(6.2832f * 0.5f * t); float ph = 6.2832f * (660f * t - 260f / (6.2832f * 0.5f) * Mathf.Cos(6.2832f * 0.5f * t)); return (Mathf.Sin(ph) + 0.4f * Mathf.Sin(2f * ph)) * 0.32f; });
                case "engine": return Loop(key, 1f, 0.05f, t => { float n = wn(); lp += (n - lp) * 0.08f; return lp * 2.2f + Mathf.Sin(6.2832f * 48f * t) * 0.16f + Mathf.Sin(6.2832f * 96f * t) * 0.07f; });
                case "rain": return Loop(key, 4f, 0.5f, t => { float n = wn(); lp += (n - lp) * 0.3f; lp2 += (n - lp2) * 0.04f; return (n - lp) * 0.20f + lp2 * 0.5f; });
                case "wind": return Loop(key, 6f, 0.8f, t => { lp += (wn() - lp) * 0.012f; lp2 += (lp - lp2) * 0.05f; return lp2 * 14f * (0.55f + 0.45f * Mathf.Sin(6.2832f * t / 6f) * Mathf.Sin(6.2832f * t / 2f + 1f)); });
                case "beat": return Loop(key, 2f, 0.01f, t =>
                {   // 120 beats a minute: kick on the beat, soft hat between, a little bass
                    float tb = t % 0.5f, th = (t + 0.25f) % 0.5f; float kick = Mathf.Sin(6.2832f * (48f * tb + 5.5f * (1f - Mathf.Exp(-tb * 28f)))) * Mathf.Exp(-tb * 8f) * 0.7f;
                    float hat = wn() * Mathf.Exp(-th * 70f) * 0.12f; float bf = BeatBass[(int)(t / 0.5f) % 4];
                    float bass = (Mathf.Sin(6.2832f * bf * 2f * t) + 0.5f * Mathf.Sin(6.2832f * bf * 4f * t)) * Mathf.Clamp01(th * 20f) * Mathf.Exp(-th * 5f) * 0.22f;
                    float lead = Bell(t % 0.25f, BeatLead[(int)(t / 0.25f) % 8]) * 0.10f;
                    return kick + hat + bass + lead;
                });
                case "bed": return Loop(key, 8f, 0.02f, t =>
                {   // dark, slow pad in A for the opening titles
                    float s = Mathf.Sin(6.2832f * 55f * t) * 0.5f + Mathf.Sin(6.2832f * 82.5f * t) * 0.32f * (0.6f + 0.4f * Mathf.Sin(6.2832f * 0.125f * t)) + Mathf.Sin(6.2832f * 110f * t) * 0.28f * (0.6f + 0.4f * Mathf.Sin(6.2832f * 0.25f * t + 1f))
                            + Mathf.Sin(6.2832f * 165f * t) * 0.16f * (0.5f + 0.5f * Mathf.Sin(6.2832f * 0.375f * t + 2f)) + Mathf.Sin(6.2832f * 220f * t) * 0.10f * (0.5f + 0.5f * Mathf.Sin(6.2832f * 0.5f * t));
                    return s * 0.30f;
                });
                case "title": return Make(key, 4.2f, t =>
                {
                    float s = 0; float[] f = TitleF; for (int k = 0; k < f.Length; k++) s += Mathf.Sin(6.2832f * f[k] * t + k) / (1f + k * 0.35f);
                    float sub = Mathf.Sin(6.2832f * (38f * t + 3f * (1f - Mathf.Exp(-t * 6f)))) * Mathf.Exp(-t * 1.6f) * 0.5f;
                    return (s * 0.085f * Mathf.Clamp01(t / 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 0.6f) * 0.75f) + sub) * Mathf.Clamp01((4.2f - t) * 2f);
                });
                case "thump": return Make(key, 0.34f, t => (Mathf.Sin(6.2832f * 62f * t) * Mathf.Exp(-t * 24f) + (t > 0.14f ? Mathf.Sin(6.2832f * 50f * (t - 0.14f)) * Mathf.Exp(-(t - 0.14f) * 28f) * 0.7f : 0f)) * 0.9f);
                default:
                    if (key.StartsWith("bell")) { float f = float.Parse(key.Substring(4), System.Globalization.CultureInfo.InvariantCulture); return Make(key, 1.6f, t => Bell(t, f) * 0.3f); }
                    return Make(key, 0.05f, t => 0f);
            }
        }

        public static void Play2D(string key, float vol = 1f, float pitch = 1f) { if (!_i) Init(); _i._2d.pitch = pitch; _i._2d.PlayOneShot(Get(key), vol); }
        public static void Play2D(AudioClip c, float vol = 1f) { if (!_i) Init(); if (c) { _i._2d.pitch = 1f; _i._2d.PlayOneShot(c, vol); } }
        public static void At(Vector3 p, string key, float vol = 1f, float pitch = 1f)
        {
            if (!_i) Init(); var a = _i._pool[_i._next]; _i._next = (_i._next + 1) % _i._pool.Count; a.transform.position = p; a.pitch = pitch; a.clip = Get(key); a.volume = vol; a.Play();
        }
        public static void Whoosh() { if (!_i) Init(); if (VitaGame.IntroOn || Time.timeSinceLevelLoad < 2f || Time.unscaledTime - _i._lastWhoosh < 0.25f) return; _i._lastWhoosh = Time.unscaledTime; Play2D("whoosh", 0.8f); }
        public static void Door(Vector3 p, bool slide, bool opening)
        {
            if (slide) At(p, "hiss", 0.55f, opening ? 1f : 0.9f);
            else { At(p, "latch", 0.5f); At(p, "creak", 0.5f, opening ? 1f + UnityEngine.Random.Range(-0.08f, 0.08f) : 0.86f); }
        }
        public static void DoorShut(Vector3 p, bool slide) { At(p, "shut", slide ? 0.3f : 0.6f, slide ? 1.3f : 1f); }
        public static void Win() { Play2D("win", 0.7f); }
        public static void Hurray()
        {
            Play2D("fanfare", 0.8f); Play2D("cheer", 0.7f); Play2D("sparkle", 0.5f);
            var v = Resources.Load<AudioClip>("Voice/hooray"); if (v) Play2D(v, 0.9f);
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Opening titles. On a monitor they fill the screen; in a headset they float in front of you. Any key, click or trigger skips them.
    public static class VitaIntro
    {
        class Ctx { public bool skip; public float t; public Action tick; }

        static IEnumerator Card(Ctx c, float dur, CanvasGroup grp, Action<float> draw)
        {
            for (float e = 0; e < dur && !c.skip; e += Mathf.Min(Time.deltaTime, 0.05f))
            {
                float a = Mathf.Clamp01(e / 0.4f) * Mathf.Clamp01((dur - e) / 0.35f); grp.alpha = a * a * (3f - 2f * a); if (draw != null) draw(e); c.tick(); yield return null;
            }
            grp.alpha = 0f;
        }
        static CanvasGroup Group(Transform parent, string name)
        {
            var rt = VitaUi.Box(parent, name, Vector2.zero, new Vector2(1920, 1080)); var cg = rt.gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false; return cg;
        }

        public static IEnumerator Run(VitaGame g)
        {
            VitaGame.IntroOn = true; bool vr = g.IsVr; var c = new Ctx();
            var go = new GameObject("VITA_Intro"); var cv = go.AddComponent<Canvas>();
            if (vr)
            {
                cv.renderMode = RenderMode.WorldSpace; go.transform.SetParent(VitaGame.Head, false); var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(1920, 1080); rt.localScale = Vector3.one * 0.0011f; rt.localPosition = new Vector3(0, 0, 1.6f); cv.sortingOrder = 60;
            }
            else
            {
                cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 200; var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            }
            var root = go.transform; Color cyan = new Color(0.25f, 0.88f, 1f), soft = new Color(0.72f, 0.80f, 0.88f), gold = new Color(1f, 0.86f, 0.25f);
            var bg = VitaUi.Img(root, Vector2.zero, new Vector2(12000, 12000), Color.black);
            var glow = VitaUi.Img(root, new Vector2(0, 20), new Vector2(1900, 900), new Color(cyan.r, cyan.g, cyan.b, 0f), VitaUi.Soft());

            // drifting motes of light behind the text
            int nm = 44; var mote = new Image[nm]; var mp = new Vector2[nm]; var mv = new Vector2[nm]; var ma = new float[nm]; var mph = new float[nm]; var motes = VitaUi.Box(root, "Motes", Vector2.zero, new Vector2(1920, 1080));
            for (int i = 0; i < nm; i++)
            {
                mp[i] = new Vector2(UnityEngine.Random.Range(-960f, 960f), UnityEngine.Random.Range(-540f, 540f)); mv[i] = new Vector2(UnityEngine.Random.Range(-6f, 6f), UnityEngine.Random.Range(8f, 30f));
                ma[i] = UnityEngine.Random.Range(0.08f, 0.34f); mph[i] = UnityEngine.Random.Range(0f, 6.28f); float sz = UnityEngine.Random.Range(6f, 24f);
                mote[i] = VitaUi.Img(motes, mp[i], new Vector2(sz, sz), Color.clear, VitaUi.Soft());
            }
            float moteFade = 0f, moteBoost = 1f; Color moteCol = cyan;

            var realIntro = Resources.Load<AudioClip>("Music/intro"); bool real = realIntro != null;      // a real recorded track when one is installed; the built-in tones only as a fallback
            var bed = go.AddComponent<AudioSource>(); bed.clip = real ? realIntro : VitaSfx.Get("bed"); bed.loop = true; bed.volume = 0f; bed.spatialBlend = 0f; float bedTarget = real ? 0.8f : 0.55f;
            yield return null; yield return null;
            // The studio logo: a rendered film (Blender, Cycles) with its own sound, played full screen before anything else. Any key or the trigger skips it.
            bool logoShown = false; string logoPath = System.IO.Path.Combine(Application.streamingAssetsPath, "JaKingStudios_Logo.mp4");
            if (Application.platform == RuntimePlatform.WebGLPlayer || System.IO.File.Exists(logoPath))
            {
                var vgo = new GameObject("LogoFilm"); vgo.transform.SetParent(root, false); var raw = vgo.AddComponent<RawImage>(); raw.raycastTarget = false; var rrt = raw.rectTransform; rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f); rrt.sizeDelta = new Vector2(1920, 1080); raw.color = Color.black;
                var rtex = new RenderTexture(1920, 1080, 0); var film = go.AddComponent<UnityEngine.Video.VideoPlayer>(); film.playOnAwake = false; film.source = UnityEngine.Video.VideoSource.Url; film.url = logoPath; film.renderMode = UnityEngine.Video.VideoRenderMode.RenderTexture; film.targetTexture = rtex;
                film.audioOutputMode = UnityEngine.Video.VideoAudioOutputMode.Direct; film.isLooping = false; film.skipOnDrop = true; film.Prepare(); float waited = 0f; while (!film.isPrepared && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
                if (film.isPrepared)
                {
                    raw.texture = rtex; raw.color = Color.white; film.Play(); logoShown = true; float filmT = 0f; float len = film.length > 0.5 ? (float)film.length : 6.5f; bool skipFilm = false;
                    while (filmT < len + 0.15f && !skipFilm)
                    {
                        filmT += Time.unscaledDeltaTime; var kb0 = Keyboard.current; var ms0 = Mouse.current;
                        if (filmT > 0.6f && !VitaTour.Running && ((kb0 != null && kb0.anyKey.wasPressedThisFrame) || (ms0 != null && ms0.leftButton.wasPressedThisFrame) || XrTrigger(UnityEngine.XR.XRNode.RightHand) || XrTrigger(UnityEngine.XR.XRNode.LeftHand))) skipFilm = true;
                        yield return null;
                    }
                    for (float fo = 0f; fo < 0.45f; fo += Time.unscaledDeltaTime) { raw.color = new Color(1, 1, 1, 1f - fo / 0.45f); film.SetDirectAudioVolume(0, 1f - fo / 0.45f); yield return null; }
                    film.Stop();
                }
                UnityEngine.Object.Destroy(film); UnityEngine.Object.Destroy(vgo); rtex.Release();
            }
            bed.Play();

            c.tick = () =>
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f); c.t += dt; moteFade = Mathf.MoveTowards(moteFade, c.skip ? 0f : 1f, dt * 0.8f);
                for (int i = 0; i < nm; i++)
                {
                    mp[i] += new Vector2(mv[i].x + Mathf.Sin(c.t * 0.7f + mph[i]) * 8f, mv[i].y * moteBoost) * dt; if (mp[i].y > 560f) { mp[i].y = -560f; mp[i].x = UnityEngine.Random.Range(-960f, 960f); }
                    mote[i].rectTransform.anchoredPosition = mp[i]; mote[i].color = new Color(moteCol.r, moteCol.g, moteCol.b, ma[i] * (0.6f + 0.4f * Mathf.Sin(c.t * 1.7f + mph[i])) * moteFade);
                }
                bed.volume = Mathf.MoveTowards(bed.volume, bedTarget, dt * 0.45f); if (g.Music) g.Music.Hush(0.5f);
                if (c.t > 0.6f)
                {
                    var kb = Keyboard.current; var ms = Mouse.current;
                    if (!VitaTour.Running && ((kb != null && kb.anyKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame) || XrTrigger(UnityEngine.XR.XRNode.RightHand) || XrTrigger(UnityEngine.XR.XRNode.LeftHand))) c.skip = true;
                }
            };

            // 1. studio
            var g1 = Group(root, "Studio"); var l1 = VitaUi.Img(g1.transform, new Vector2(0, 108), new Vector2(0, 3), new Color(1, 1, 1, 0.75f)); var l2 = VitaUi.Img(g1.transform, new Vector2(0, -84), new Vector2(0, 3), new Color(1, 1, 1, 0.75f));
            var s1 = VitaUi.Txt(g1.transform, new Vector2(0, 12), new Vector2(1800, 200), 124, Color.white, TextAnchor.MiddleCenter, true); s1.text = "<color=#40e0ff>VR</color> JaKing Studios";
            var s1b = VitaUi.Txt(g1.transform, new Vector2(0, -136), new Vector2(1800, 60), 28, cyan); s1b.text = VitaUi.Sp("VIRTUAL REALITY");
            if (!real && !logoShown) VitaSfx.Play2D("bell220", 0.5f);
            if (!logoShown) yield return Card(c, 2.0f, g1, e => { float w = 820f * VitaUi.Ease(e / 0.8f); l1.rectTransform.sizeDelta = l2.rectTransform.sizeDelta = new Vector2(w, 3); s1.transform.localScale = Vector3.one * (0.95f + 0.05f * e / 2f); });

            // 2. author
            var g2 = Group(root, "Author"); var a0 = VitaUi.Txt(g2.transform, new Vector2(0, 86), new Vector2(1800, 60), 28, soft); a0.text = VitaUi.Sp("A GAME BY");
            var a1 = VitaUi.Txt(g2.transform, new Vector2(0, -14), new Vector2(1800, 200), 114, Color.white, TextAnchor.MiddleCenter, true); a1.text = "Jaineil Rana";
            if (!c.skip && !real) VitaSfx.Play2D("bell261.63", 0.5f);
            yield return Card(c, 1.9f, g2, e => { a1.transform.localScale = Vector3.one * (0.95f + 0.05f * e / 1.9f); });

            // 3. presents
            var g3 = Group(root, "Presents"); var p0 = VitaUi.Txt(g3.transform, Vector2.zero, new Vector2(1800, 90), 46, new Color(0.88f, 0.92f, 0.96f)); p0.text = VitaUi.Sp("PROUDLY PRESENTS");
            // (card removed: the opening is kept short, the way a studio title sequence is. Logo, author, title, a comfort notice, then the game.)

            // 4. title, with a heartbeat trace drawn under it
            var g4 = Group(root, "Title"); var t1 = VitaUi.Txt(g4.transform, new Vector2(0, 100), new Vector2(1900, 200), 120, Color.white, TextAnchor.MiddleCenter, true); t1.text = "VITA MEDICAL CENTER";
            var ecg = VitaUi.Img(g4.transform, new Vector2(0, -22), new Vector2(1240, 150), cyan, VitaUi.Ecg()); ecg.type = Image.Type.Filled; ecg.fillMethod = Image.FillMethod.Horizontal; ecg.fillOrigin = 0; ecg.fillAmount = 0f;
            var t2 = VitaUi.Txt(g4.transform, new Vector2(0, -140), new Vector2(1800, 90), 54, cyan, TextAnchor.MiddleCenter, true); t2.text = "High-Speed First Aid";
            var t3 = VitaUi.Txt(g4.transform, new Vector2(0, -212), new Vector2(1800, 50), 24, soft); t3.text = "";
            bool beat = false; if (!c.skip && !real) VitaSfx.Play2D("title", 0.9f);
            yield return Card(c, 3.3f, g4, e =>
            {
                t1.transform.localScale = Vector3.one * (1.10f - 0.10f * VitaUi.Ease(e / 0.9f)); ecg.fillAmount = Mathf.Clamp01((e - 0.2f) / 0.9f);
                if (!beat && e > 0.62f) { beat = true; VitaSfx.Play2D("thump", 0.9f); }
                t2.color = new Color(cyan.r, cyan.g, cyan.b, Mathf.Clamp01((e - 0.9f) / 0.4f)); t3.color = new Color(soft.r, soft.g, soft.b, Mathf.Clamp01((e - 1.25f) / 0.4f));
                glow.color = new Color(cyan.r, cyan.g, cyan.b, 0.20f * g4.alpha * (0.8f + 0.2f * Mathf.Sin(e * 3f)));
            });
            glow.color = new Color(cyan.r, cyan.g, cyan.b, 0f);

            // 5. what is inside
            var g5 = Group(root, "Featuring"); var f0 = VitaUi.Txt(g5.transform, new Vector2(0, 170), new Vector2(1800, 60), 28, cyan); f0.text = VitaUi.Sp("FEATURING");
            string[] feats = { "Voiced Characters", "Interactive Patient Care", "Dynamic Weather", "A Full Hospital to Explore" }; var ft = new Text[feats.Length]; int fShown = 0;
            for (int i = 0; i < feats.Length; i++) { ft[i] = VitaUi.Txt(g5.transform, new Vector2(0, 86 - i * 76), new Vector2(1800, 80), 54, Color.clear, TextAnchor.MiddleCenter, true); ft[i].text = feats[i]; }
            g5.gameObject.SetActive(false); if (fShown < 0) fShown = 0;      // the "featuring" list is no longer shown

            // 6. systems check: the numbers are real counts from the loaded scene
            var g6 = Group(root, "Systems"); int people = UnityEngine.Object.FindObjectsByType<VitaNPC>(FindObjectsSortMode.None).Length, lines = Resources.LoadAll<AudioClip>("Voice").Length, rooms = VitaRooms.I ? VitaRooms.I.rooms.Count : 0;
            string[] lab = { "HOSPITAL SYSTEMS ONLINE", "ENVIRONMENT LOADED", "CHARACTERS ACTIVE", "SIMULATION READY" };
            string[] val = { "3 emergencies", rooms > 0 ? rooms + " rooms" : "ready", people + " people", lines + " voice lines" };
            var rl = new Text[4]; var rv = new Text[4]; int sShown = 0; Color ok = new Color(0.3f, 1f, 0.55f);
            for (int i = 0; i < 4; i++)
            {
                rl[i] = VitaUi.Txt(g6.transform, new Vector2(-150, 105 - i * 64), new Vector2(640, 56), 31, Color.clear, TextAnchor.MiddleLeft); rl[i].text = lab[i];
                rv[i] = VitaUi.Txt(g6.transform, new Vector2(280, 105 - i * 64), new Vector2(380, 56), 31, Color.clear, TextAnchor.MiddleRight); rv[i].text = val[i];
            }
            VitaUi.Img(g6.transform, new Vector2(0, -170), new Vector2(940, 4), new Color(1, 1, 1, 0.14f));
            var bar = VitaUi.Img(g6.transform, new Vector2(-470, -170), new Vector2(0, 4), cyan); bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            g6.gameObject.SetActive(false); if (sShown < 0 || bar == null) sShown = 0; var okUnused = ok;      // the "systems check" list is no longer shown

            // 7. welcome
            var g7 = Group(root, "Enjoy"); var w0 = VitaUi.Txt(g7.transform, new Vector2(0, 120), new Vector2(1800, 70), 40, Color.white); w0.text = "Make sure the space around you is clear.\n<size=30>Take a break if you feel dizzy or unwell.</size>";
            var w1 = VitaUi.Txt(g7.transform, new Vector2(0, -10), new Vector2(1800, 220), 150, gold, TextAnchor.MiddleCenter, true); w1.text = "";
            
            yield return Card(c, 2.6f, g7, e => { float k = Mathf.Clamp01(e / 0.45f); float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f); w1.transform.localScale = Vector3.one * (0.6f + 0.4f * back); glow.color = new Color(gold.r, gold.g, gold.b, 0f); });

            // fade to the hospital
            if (g.CurMode == Mode.Menu) g.ToMenu();      // fade in looking straight at the menu board, never at a wall or door
            bedTarget = 0f; float fd = c.skip ? 0.4f : 0.9f; bool was = c.skip; c.skip = true;
            for (float e = 0; e < fd; e += Mathf.Min(Time.deltaTime, 0.05f)) { bg.color = new Color(0, 0, 0, 1f - e / fd); glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, glow.color.a * 0.9f); bed.volume = Mathf.MoveTowards(bed.volume, 0f, Time.deltaTime * 1.4f); c.tick(); yield return null; }
            UnityEngine.Object.Destroy(go); VitaGame.IntroOn = false;
            
        }
        static bool XrTrigger(UnityEngine.XR.XRNode node)
        {
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node); bool v; return d.isValid && d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out v) && v;
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Small wins: a chime, a floating "+points", a scoreboard that counts up and pulses, a green glow, confetti and a cheer for the big ones.
    public class VitaWin : MonoBehaviour
    {
        static VitaWin _i; VitaGame _g; float _shown = -1f, _pulse, _gainT, _roundT = 0.3f; int _gain; RectTransform _xpBox; Image _barBg, _bar, _edge; Text _banner; float _bannerT;
        class Fly { public Text t; public float e; public Vector2 from; }
        class Bit { public Image i; public Vector2 p, v; public float rot, spin, life; }
        readonly List<Fly> _fly = new List<Fly>(); readonly List<Bit> _bits = new List<Bit>();
        static readonly int[] Steps = { 0, 500, 1500, 3500, 7000 };

        public static void Create(VitaGame g)
        {
            _i = new GameObject("VITA_Win").AddComponent<VitaWin>(); _i._g = g; _i._shown = g.Xp; if (g.IsVr || VitaUi.Top == null) return;
            if (g.XpText) { _i._xpBox = (RectTransform)g.XpText.transform.parent; _i._xpBox.anchoredPosition = new Vector2(-30, 98); }
            var top = VitaUi.Top.transform;
            _i._barBg = VitaUi.Img(top, Vector2.zero, new Vector2(360, 8), new Color(1, 1, 1, 0.16f)); VitaUi.Corner(_i._barBg.rectTransform, new Vector2(1, 0), new Vector2(-30, 86));
            _i._bar = VitaUi.Img(_i._barBg.transform, Vector2.zero, new Vector2(0, 8), new Color(0.3f, 1f, 0.55f)); _i._bar.rectTransform.anchorMin = _i._bar.rectTransform.anchorMax = new Vector2(0, 0.5f); _i._bar.rectTransform.pivot = new Vector2(0, 0.5f);
            _i._edge = VitaUi.Img(top, Vector2.zero, new Vector2(2600, 1500), new Color(0.2f, 1f, 0.5f, 0f), VitaUi.Soft()); _i._edge.transform.SetAsFirstSibling();
            _i._banner = VitaUi.Txt(top, new Vector2(0, 250), new Vector2(1600, 120), 64, Color.clear, TextAnchor.MiddleCenter, true); VitaUi.Shadow(_i._banner);
        }

        // text for the scoreboard in the corner; called every frame by the game
        public static string Board(string rank, int xp)
        {
            if (_i == null) return string.Format("<b>{0}</b>   {1:n0} XP", rank, xp);
            if (_i._shown < 0) _i._shown = xp; float diff = Mathf.Abs(xp - _i._shown); _i._shown = Mathf.MoveTowards(_i._shown, xp, Mathf.Max(40f, diff * 3f) * Time.deltaTime);
            return string.Format("<b>{0}</b>   {1:n0} XP{2}", rank, Mathf.RoundToInt(_i._shown), _i._gainT > 0 ? "   <color=#33ff66><b>+" + _i._gain + "</b></color>" : "");
        }

        public static void OnAward(int pts, string why, string newRank)
        {
            if (_i == null) return; _i._pulse = 1f; _i._gain = _i._gainT > 0 ? _i._gain + pts : pts; _i._gainT = 2.2f; VitaSfx.Win();
            if (VitaUi.Top != null && !VitaGame.MenuClean && !VitaGame.IntroOn)
            {
                var t = VitaUi.Txt(VitaUi.Top.transform, new Vector2(UnityEngine.Random.Range(-60f, 60f), 40), new Vector2(400, 80), 54, new Color(0.3f, 1f, 0.5f), TextAnchor.MiddleCenter, true); t.text = "+" + pts; VitaUi.Shadow(t);
                _i._fly.Add(new Fly { t = t, from = t.rectTransform.anchoredPosition });
                _i._edge.color = new Color(0.2f, 1f, 0.5f, 0.16f);
            }
            if (newRank != null) { Banner("RANK UP:  " + newRank.ToUpper(), new Color(1f, 0.86f, 0.25f)); Celebrate(); }
            else if (pts >= 250) Celebrate();
        }
        public static void RunEnded(bool resolved, bool pass)
        {
            VitaTale.End(resolved || pass); if (_i == null) return; if (pass) { Banner("CERTIFIED", new Color(0.3f, 1f, 0.55f)); Celebrate(); } else if (resolved) { Banner("PATIENT STABLE", new Color(0.3f, 1f, 0.55f)); Celebrate(); }
        }
        public static void Banner(string s, Color c) { if (_i == null || _i._banner == null) return; _i._banner.text = s; _i._banner.color = c; _i._bannerT = 3f; }
        public static void Celebrate()
        {
            if (_i == null) return; VitaSfx.Hurray();
            if (VitaGame.Head) { var p = VitaGame.Head.position + VitaGame.Head.forward * 1.6f; VitaFx.Burst(p + Vector3.up * 0.4f, new Color(1f, 0.86f, 0.25f), 90); VitaFx.Burst(p - VitaGame.Head.right * 0.6f, new Color(0.3f, 1f, 0.5f), 70); VitaFx.Burst(p + VitaGame.Head.right * 0.6f, new Color(0.3f, 0.7f, 1f), 70); }
            if (VitaUi.Top == null || !VitaSettings.Effects) return;
            Color[] cols = { new Color(1f, 0.86f, 0.25f), new Color(0.3f, 1f, 0.5f), new Color(0.3f, 0.7f, 1f), new Color(1f, 0.4f, 0.5f), Color.white };
            for (int k = 0; k < 70; k++)
            {
                var im = VitaUi.Img(VitaUi.Top.transform, Vector2.zero, new Vector2(UnityEngine.Random.Range(8f, 16f), UnityEngine.Random.Range(14f, 26f)), cols[k % cols.Length]);
                _i._bits.Add(new Bit { i = im, p = new Vector2(UnityEngine.Random.Range(-900f, 900f), 600f + UnityEngine.Random.Range(0f, 300f)), v = new Vector2(UnityEngine.Random.Range(-80f, 80f), UnityEngine.Random.Range(-520f, -260f)), spin = UnityEngine.Random.Range(-360f, 360f), life = 3.2f });
            }
        }

        void Update()
        {
            float dt = Time.deltaTime; VitaUi.TickToast(); _gainT -= dt; _roundT -= Time.unscaledDeltaTime; if (_roundT <= 0f) { _roundT = 1f; VitaUi.RoundAll(); } _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 2.4f);
            if (_xpBox) _xpBox.localScale = Vector3.one * (1f + 0.35f * _pulse * _pulse);
            if (_bar)
            {
                int xp = Mathf.RoundToInt(_shown), k = 0; while (k < Steps.Length - 1 && xp >= Steps[k + 1]) k++;
                float f = k >= Steps.Length - 1 ? 1f : (xp - Steps[k]) / (float)(Steps[k + 1] - Steps[k]); _bar.rectTransform.sizeDelta = new Vector2(360f * Mathf.Clamp01(f), 8f); _bar.color = Color.Lerp(new Color(0.3f, 1f, 0.55f), Color.white, _pulse);
                bool show = !VitaGame.IntroOn && !VitaGame.MenuClean; if (_xpBox && _xpBox.gameObject.activeSelf != show) _xpBox.gameObject.SetActive(show); if (_barBg.gameObject.activeSelf != show) _barBg.gameObject.SetActive(show);
            }
            if (_edge) { var c = _edge.color; c.a = Mathf.MoveTowards(c.a, 0f, dt * 0.35f); _edge.color = c; }
            if (_banner && _bannerT > 0) { _bannerT -= dt; var c = _banner.color; c.a = Mathf.Clamp01(_bannerT / 0.6f); _banner.color = c; _banner.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Clamp01((_bannerT - 2.7f) / 0.3f)); }
            for (int k = _fly.Count - 1; k >= 0; k--)
            {   // the points fly to the scoreboard in the corner
                var f = _fly[k]; f.e += dt; float u = Mathf.Clamp01((f.e - 0.35f) / 0.6f); u = u * u; var to = new Vector2(760f, -440f);
                f.t.rectTransform.anchoredPosition = Vector2.Lerp(f.from + Vector2.up * 60f * Mathf.Clamp01(f.e / 0.35f), to, u); f.t.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 0.45f, u);
                if (f.e > 0.95f) { Destroy(f.t.gameObject); _fly.RemoveAt(k); }
            }
            for (int k = _bits.Count - 1; k >= 0; k--)
            {
                var b = _bits[k]; b.life -= dt; b.v.y -= 120f * dt; b.p += b.v * dt; b.rot += b.spin * dt; b.i.rectTransform.anchoredPosition = b.p; b.i.rectTransform.localRotation = Quaternion.Euler(0, 0, b.rot);
                var c = b.i.color; c.a = Mathf.Clamp01(b.life); b.i.color = c; if (b.life <= 0 || b.p.y < -620f) { Destroy(b.i.gameObject); _bits.RemoveAt(k); }
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Settings (bottom left) and Exit (bottom right). Keys: O settings, F10 exit. In a headset the same two buttons are on the menu board.
    public class VitaSettings : MonoBehaviour
    {
        public static bool Open, Effects = true; static VitaSettings _i; VitaGame _g; RectTransform _bSet, _bExit, _panel; Text _body, _exitT; int _sel; float _exitArm; GameObject _vrPanel; Text _vrText;
        static float _master = 0.9f, _music = 1f, _look = 1f;
        static readonly string[] Rows = { "Master volume", "Music", "Look speed", "Weather", "Graphics", "Sky", "Camera", "LAN multiplayer", "Hallway lights", "Light colour", "Close" };

        public static void Create(VitaGame g)
        {
            Open = false; _i = new GameObject("VITA_Settings").AddComponent<VitaSettings>(); _i._g = g;
            _master = PlayerPrefs.GetFloat("vita_vol", 0.9f); _music = PlayerPrefs.GetFloat("vita_mus", 1f); _look = PlayerPrefs.GetFloat("vita_look", 1f); Effects = PlayerPrefs.GetInt("vita_fx", 1) == 1; Apply();
            if (g.IsVr || g.HudCanvas == null) return; var hud = g.HudCanvas.transform;
            var ht = hud.Find("Text") as RectTransform; if (ht) { ht.offsetMin = new Vector2(40, 100); var htx = ht.GetComponent<Text>(); if (htx) htx.fontSize = 24; }     // make room for the corner buttons
            _i._bSet = Button(hud, "SETTINGS  [O]", new Vector2(0, 0), new Vector2(30, 26), new Color(0.10f, 0.14f, 0.20f, 0.92f), out _);
            _i._bExit = Button(hud, "EXIT  [F10]", new Vector2(1, 0), new Vector2(-30, 26), new Color(0.36f, 0.07f, 0.07f, 0.92f), out _i._exitT);
            var p = VitaUi.Img(VitaUi.Top ? VitaUi.Top.transform : hud, Vector2.zero, new Vector2(760, 690), new Color(0.02f, 0.05f, 0.09f, 0.95f)); _i._panel = p.rectTransform; p.raycastTarget = false;
            VitaUi.Txt(p.transform, new Vector2(0, 298), new Vector2(700, 60), 40, Color.white, TextAnchor.MiddleCenter, true).text = "SETTINGS";
            _i._body = VitaUi.Txt(p.transform, new Vector2(0, -30), new Vector2(660, 570), 30, Color.white, TextAnchor.UpperLeft);
            VitaUi.Txt(p.transform, new Vector2(0, -318), new Vector2(700, 40), 20, new Color(0.62f, 0.7f, 0.78f)).text = "Arrows or W A S D: choose and change.   Click a row: left lowers, right raises.   O or Esc: close.";
            _i._panel.gameObject.SetActive(false);
        }
        static RectTransform Button(Transform hud, string label, Vector2 anchor, Vector2 pos, Color col, out Text text)
        {
            var im = VitaUi.Img(hud, Vector2.zero, new Vector2(250, 52), col); VitaUi.Corner(im.rectTransform, anchor, pos); text = VitaUi.Txt(im.transform, Vector2.zero, new Vector2(250, 52), 24, Color.white, TextAnchor.MiddleCenter, true); text.text = label; im.gameObject.AddComponent<VitaButtonFx>(); return im.rectTransform;
        }
        static void Apply() { AudioListener.volume = _master; VitaMusic.Gain = _music; VitaPlayer.LookSpeed = _look; }
        static void Save() { PlayerPrefs.SetFloat("vita_vol", _master); PlayerPrefs.SetFloat("vita_mus", _music); PlayerPrefs.SetFloat("vita_look", _look); PlayerPrefs.SetInt("vita_fx", Effects ? 1 : 0); }

        public static void Toggle()
        {
            if (_i == null) return;
            if (_i._g.IsVr) { _i.VrPanel(); return; }
            if (_i._panel == null) return; Open = !Open; _i._panel.gameObject.SetActive(Open); if (Open) { Cursor.lockState = CursorLockMode.None; _i._sel = 0; } else Save(); VitaSfx.Play2D("tick", 0.6f);
        }
        public static void Exit()
        {
            if (_i == null) return;
            if (Time.unscaledTime > _i._exitArm) { _i._exitArm = Time.unscaledTime + 3f; VitaUi.Toast("Press Exit again within 3 seconds to leave the game.", 3f); VitaSfx.Play2D("tick", 0.6f); return; }
            Save(); PlayerPrefs.Save();
            if (Application.platform == RuntimePlatform.WebGLPlayer) { VitaUi.Toast("Close the browser tab to leave the game.", 3f); return; }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        static void Change(int row, int dir)
        {
            switch (row)
            {
                case 0: _master = Mathf.Clamp01(_master + 0.1f * dir); break;
                case 1: _music = Mathf.Clamp(_music + 0.1f * dir, 0f, 1.5f); break;
                case 2: _look = Mathf.Clamp(_look + 0.1f * dir, 0.3f, 2.5f); break;
                case 3: VitaWeather.Step(dir); break;
                case 4: VitaQuality.Cycle(dir); break;
                case 5: VitaPacks.CycleSky(dir); break;
                case 6: VitaView.TogglePov(); break;
                case 7: VitaNet.Toggle(); break;
                case 8: VitaLights.Step(dir); break;
                case 9: VitaLights.StepTone(dir); break;
                case 10: Toggle(); return;
            }
            Apply(); VitaSfx.Play2D("tick", 0.5f);
        }
        static string Bar(float v, float max) { int n = Mathf.RoundToInt(10f * v / max); return "<color=#40e0ff>" + new string('|', n) + "</color><color=#445566>" + new string('|', 10 - n) + "</color>  " + Mathf.RoundToInt(v * 100f) + " %"; }
        static string Value(int r) { return r == 0 ? Bar(_master, 1f) : r == 1 ? Bar(_music, 1.5f) : r == 2 ? Bar(_look, 2.5f) : r == 3 ? VitaWeather.ModeName : r == 4 ? VitaQuality.Name : r == 5 ? VitaPacks.SkyName : r == 6 ? (VitaView.Third ? "Third person" : "First person") : r == 7 ? (VitaNet.On ? "On  (" + VitaNet.Peers + " others)" : "Off") : r == 8 ? VitaLights.LevelName : r == 9 ? VitaLights.ToneName : ""; }

        // headset version: one big, simple board that opens in front of your face (B button) and is drawn on top of walls, so it can never be hidden
        bool _bPrev;
        void PlaceVr() { var h = VitaGame.Head; if (h == null || _vrPanel == null) return; var f = h.forward; f.y = 0; if (f.sqrMagnitude < 0.01f) f = Vector3.forward; f.Normalize(); _vrPanel.transform.position = h.position + f * 1.05f - Vector3.up * 0.12f; _vrPanel.transform.rotation = Quaternion.LookRotation(f, Vector3.up); }
        public static void Adjust(int row, int dir) { Change(row, dir); } public static int MasterPct { get { return Mathf.RoundToInt(_master * 100f); } } public static int MusicPct { get { return Mathf.RoundToInt(_music * 100f); } }
        void VrPanel()
        {
            VitaVrMenu.Toggle(_g); return;      // the full headset menu (VitaVrMenu.cs) replaces the old single board
#pragma warning disable 0162
            if (_vrPanel) { _vrPanel.SetActive(!_vrPanel.activeSelf); if (_vrPanel.activeSelf) PlaceVr(); else Save(); return; }
            _vrPanel = _g.WorldCanvas("VITA_SettingsVR", new Vector2(1000, 1180), Vector3.zero, Vector3.forward); _vrPanel.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.96f);
            _vrText = _g.Label(_vrPanel.transform, 46, TextAnchor.UpperCenter, Color.white, new Vector2(30, 30)); Color c = new Color(0.14f, 0.24f, 0.4f), gr = new Color(0.08f, 0.42f, 0.2f);
            _g.Btn(_vrPanel.transform, "QUIETER", new Vector2(-240, 250), new Vector2(450, 150), c, () => Change(0, -1)); _g.Btn(_vrPanel.transform, "LOUDER", new Vector2(240, 250), new Vector2(450, 150), c, () => Change(0, 1));
            _g.Btn(_vrPanel.transform, "LESS MUSIC", new Vector2(-240, 80), new Vector2(450, 150), c, () => Change(1, -1)); _g.Btn(_vrPanel.transform, "MORE MUSIC", new Vector2(240, 80), new Vector2(450, 150), c, () => Change(1, 1));
            _g.Btn(_vrPanel.transform, "CHANGE WEATHER", new Vector2(-240, -90), new Vector2(450, 150), c, () => Change(3, 1)); _g.Btn(_vrPanel.transform, "GRAPHICS QUALITY", new Vector2(240, -90), new Vector2(450, 150), c, () => Change(4, 1));
            _g.Btn(_vrPanel.transform, "TRAINING MENU", new Vector2(-240, -260), new Vector2(450, 150), gr, () => { Save(); _vrPanel.SetActive(false); _g.ToMenu(); }); _g.Btn(_vrPanel.transform, "CLOSE", new Vector2(240, -260), new Vector2(450, 150), new Color(0.3f, 0.3f, 0.34f), () => { Save(); _vrPanel.SetActive(false); });
            _g.Btn(_vrPanel.transform, "CHANGE SKY", new Vector2(-240, -430), new Vector2(450, 150), c, () => Change(5, 1));
            VitaUi.OnTop(_vrPanel); PlaceVr();
        }

        void Update()
        {
            if (_g != null && _g.IsVr && !VitaGame.IntroOn)
            {   // every controller button has one job: B opens and closes this board
                var rd = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand); bool b = false; if (rd.isValid) rd.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out b);
                if (b && !_bPrev) VrPanel(); _bPrev = b;
                if (_vrPanel && _vrPanel.activeSelf && VitaGame.Head != null)
                {   // if you walk or turn away, the board comes back in front of you
                    var h = VitaGame.Head; var to = _vrPanel.transform.position - h.position; var hf = h.forward; hf.y = 0; var tf = to; tf.y = 0;
                    if (to.magnitude > 1.8f || Vector3.Angle(hf, tf) > 75f) PlaceVr();
                }
            }
            if (_vrText && _vrPanel.activeSelf) _vrText.text = string.Format("<b>SETTINGS</b>\n<size=36>Sound {0:0} %     Music {1:0} %\nWeather: {2}     Graphics: {3}</size>\n\n\n\n\n\n\n\n\n\n\n\n\n\n<size=30><color=#9fd0ff><b>YOUR BUTTONS</b>\nTrigger: press a button or grab          B: this settings board\nX or A: call for help          Y: back to the training menu\nPush the left stick in: VITA pad (teleport, what do I do next)</color></size>", _master * 100f, _music * 100f, VitaWeather.ModeName, VitaQuality.Name);
            var kb = Keyboard.current; var ms = Mouse.current; if (kb == null || _g == null || _g.IsVr || VitaGame.IntroOn || VitaGame.Typing) return;
            if (_exitT) _exitT.text = Time.unscaledTime < _exitArm ? "EXIT: PRESS AGAIN" : "EXIT  [F10]";
            if (kb.oKey.wasPressedThisFrame) Toggle(); if (kb.f10Key.wasPressedThisFrame) Exit();
            if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Vector2 m = ms.position.ReadValue();
                if (_bSet && RectTransformUtility.RectangleContainsScreenPoint(_bSet, m, null)) { VitaButtonFx.Pulse(_bSet.gameObject); Toggle(); return; }
                if (_bExit && RectTransformUtility.RectangleContainsScreenPoint(_bExit, m, null)) { VitaButtonFx.Pulse(_bExit.gameObject); Exit(); return; }
                if (Open && _body)
                {   // click a row: left half lowers, right half raises
                    Vector2 lp; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_body.rectTransform, m, null, out lp)) { int row = Mathf.FloorToInt((285f - lp.y) / 52f); if (row >= 0 && row < Rows.Length && Mathf.Abs(lp.x) < 330f) { _sel = row; Change(row, lp.x < 0 ? -1 : 1); } }
                }
            }
            if (!Open) return;
            if (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame && _sel == Rows.Length - 1) { Toggle(); return; }
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) _sel = (_sel + 1) % Rows.Length; if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) _sel = (_sel + Rows.Length - 1) % Rows.Length;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Change(_sel, -1); if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Change(_sel, 1);
            if (!Open || _body == null) return; var sb = new System.Text.StringBuilder();
            for (int r = 0; r < Rows.Length; r++) sb.Append(r == _sel ? "<color=#ffdd33><b>> " : "<color=#ffffff>   ").Append(Rows[r]).Append(r == _sel ? "</b></color>" : "</color>").Append(r < Rows.Length - 1 ? "     " + Value(r) : "").Append("\n");
            _body.lineSpacing = 1.6f; _body.text = sb.ToString();
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Light that reacts: a quick flash with every particle burst, and a status lamp over the patient that follows their condition.
    // The building's lighting control. It owns every ceiling light in the corridors and rooms (the panel lights made by the builder and the
    // upper-floor lights) together with the glowing ceiling panels, and fades them as one system:
    //   brightness  Off, Night, Dim, Normal, Bright      (, and . keys, Settings, headset menu)
    //   colour      Warm, Neutral, Cool
    // Switching on from Off flickers for a moment the way fluorescent tubes do. With the lights off the emergency strips keep a faint glow so nobody walks blind.
    // The hallway also dims by itself while you stand at the menu board. It still runs the flash and status lamps used during an emergency.
    public class VitaLights : MonoBehaviour
    {
        static VitaLights _i; VitaGame _g; readonly List<Light> _flash = new List<Light>(); int _next; Light _status;
        class L { public Light l; public float i0; public Color c0; }
        class M { public Material m; public Color e0; }
        readonly List<L> _lights = new List<L>(); readonly List<M> _mats = new List<M>(); float _cur = 1f, _applied = -1f, _flick, _amb = 1f, _inT; bool _inside; int _appliedTone = -1;
        public static int Level = 3, Tone = 1; public static float Amb = 1f;
        static readonly float[] Mul = { 0f, 0.22f, 0.5f, 1f, 1.45f }; static readonly string[] Names = { "Off", "Night", "Dim", "Normal", "Bright" }, Tones = { "Warm", "Neutral", "Cool" };
        static readonly Color[] Tint = { new Color(1f, 0.86f, 0.68f), Color.white, new Color(0.82f, 0.92f, 1f) };
        public static string LevelName { get { return Names[Mathf.Clamp(Level, 0, 4)]; } }
        public static string ToneName { get { return Tones[Mathf.Clamp(Tone, 0, 2)]; } }
        public static int Count { get { return _i == null ? 0 : _i._lights.Count; } }
        public static int PanelCount { get { return _i == null ? 0 : _i._mats.Count; } }
        public static float Current { get { return _i == null ? 1f : _i._cur; } }

        public static void Create(VitaGame g)
        {
            _i = new GameObject("VITA_Lights").AddComponent<VitaLights>(); _i._g = g; Level = PlayerPrefs.GetInt("vita_lights", 3); Tone = PlayerPrefs.GetInt("vita_tone", 1); Amb = 1f; _i._cur = Mul[Mathf.Clamp(Level, 0, 4)];
            for (int k = 0; k < 4; k++) _i._flash.Add(Make("Flash" + k, 4.5f)); _i._status = Make("StatusLamp", 5.5f);
            _i.StartCoroutine(_i.Collect());
        }
        // Finds the ceiling lights and the glowing panel materials once the building has finished setting itself up.
        IEnumerator Collect()
        {
            yield return new WaitForSeconds(1.5f);
            var root = GameObject.Find("PanelLights"); if (root) foreach (var l in root.GetComponentsInChildren<Light>(true)) Add(l);
            var seen = new HashSet<Material>(); int n = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (++n % 500 == 0) yield return null;
                foreach (var m in r.sharedMaterials) if (m != null && !seen.Contains(m) && (m.name.Contains("Light_Panel") || m.name.Contains("Lit_Ceiling")) && m.HasProperty("_EmissionColor")) { seen.Add(m); AddMat(m); }
            }
            _applied = -1f;
        }
        public static void Add(Light l) { if (_i == null || l == null) return; foreach (var x in _i._lights) if (x.l == l) return; _i._lights.Add(new L { l = l, i0 = l.intensity, c0 = l.color }); _i._applied = -1f; }
        public static void AddMat(Material m) { if (_i == null || m == null || !m.HasProperty("_EmissionColor")) return; foreach (var x in _i._mats) if (x.m == m) return; _i._mats.Add(new M { m = m, e0 = m.GetColor("_EmissionColor") }); _i._applied = -1f; }
        public static void Set(int level, bool quiet = false)
        {
            level = Mathf.Clamp(level, 0, 4); if (_i != null && Level == 0 && level > 0) _i._flick = 0.7f; Level = level; PlayerPrefs.SetInt("vita_lights", Level);
            if (!quiet) { VitaUi.Toast("<color=#ffe9a8><b>Hallway lights: " + LevelName + "</b></color>   , dimmer   . brighter", 2.5f); VitaSfx.Play2D("tick", 0.6f); }
        }
        public static void Step(int dir) { Set(Mathf.Clamp(Level + (dir < 0 ? -1 : 1), 0, 4)); }
        public static void StepTone(int dir) { Tone = (Tone + (dir < 0 ? 2 : 1)) % 3; PlayerPrefs.SetInt("vita_tone", Tone); VitaUi.Toast("<color=#ffe9a8><b>Light colour: " + ToneName + "</b></color>", 2.5f); }
        void OnDestroy() { foreach (var x in _mats) if (x.m) x.m.SetColor("_EmissionColor", x.e0); }      // shared materials are put back the way the project had them

        static Light Make(string n, float range)
        {
            var go = new GameObject(n); go.transform.SetParent(_i.transform, false); var l = go.AddComponent<Light>(); l.type = LightType.Point; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None; l.enabled = false; return l;
        }
        public static void Flash(Vector3 p, Color c, int n)
        {
            if (_i == null || n < 12 || !VitaSettings.Effects) return; var l = _i._flash[_i._next]; _i._next = (_i._next + 1) % _i._flash.Count; l.transform.position = p; l.color = c; l.intensity = Mathf.Clamp(n / 14f, 1.5f, 7f); l.enabled = true;
        }
        void Building(float dt)
        {
            var kb = Keyboard.current;
            if (kb != null && !VitaGame.Busy && !VitaTour.Running && !_g.IsVr) { if (kb.commaKey.wasPressedThisFrame) Step(-1); if (kb.periodKey.wasPressedThisFrame) Step(1); }
            float want = Mul[Mathf.Clamp(Level, 0, 4)]; if (VitaGame.MenuClean) want = Mathf.Min(want, 0.3f);      // the hallway dims behind the menu board
            _cur = Mathf.MoveTowards(_cur, want, dt * 1.6f); float show = _cur;
            if (_flick > 0f) { _flick -= dt; show = _cur * (Mathf.PerlinNoise(Time.time * 38f, 0.3f) > 0.45f ? 1f : 0.15f); }
            if (Mathf.Abs(show - _applied) > 0.004f || Tone != _appliedTone)
            {
                _applied = show; _appliedTone = Tone; var tint = Tint[Mathf.Clamp(Tone, 0, 2)]; float glow = Mathf.Lerp(0.04f, 1f, Mathf.Clamp01(show)) * Mathf.Max(1f, show);
                foreach (var x in _lights) if (x.l) { x.l.intensity = x.i0 * show; x.l.color = x.c0 * tint; bool on = show > 0.01f; if (x.l.enabled != on) x.l.enabled = on; }
                foreach (var x in _mats) if (x.m) x.m.SetColor("_EmissionColor", x.e0 * tint * glow);
            }
            // the room's fill light follows the ceiling lights, but only indoors: daylight outside is not on the dimmer
            _inT -= dt; if (_inT <= 0f && VitaGame.Head != null) { _inT = 0.3f; _inside = VitaRooms.Inside(VitaGame.Head.position); }
            _amb = Mathf.MoveTowards(_amb, _inside ? Mathf.Lerp(0.14f, 1f, Mathf.Clamp01(_cur)) * Mathf.Max(1f, 0.8f + 0.2f * _cur) : 1f, dt * 1.2f); Amb = _amb;
        }
        void Update()
        {
            float dt = Time.deltaTime; Building(dt);
            foreach (var l in _flash) if (l.enabled) { l.intensity = Mathf.MoveTowards(l.intensity, 0f, dt * 14f); if (l.intensity <= 0f) l.enabled = false; }
            var root = _g ? _g.StationRoot : null; bool on = root != null && _g.Running && (_g.CurMode == Mode.Training || _g.CurMode == Mode.Certification);
            if (!on) { _status.intensity = Mathf.MoveTowards(_status.intensity, 0f, dt * 4f); if (_status.intensity <= 0f) _status.enabled = false; return; }
            string ph = _g.Music ? _g.Music.Phase : "STABLE"; Color c; float amp, rate;
            if (_g.Resolved || ph.Contains("RESOLVED")) { c = new Color(0.3f, 1f, 0.5f); amp = 3.2f; rate = 0f; }
            else if (ph.Contains("CRIT")) { c = new Color(1f, 0.15f, 0.1f); amp = 4.2f; rate = 2.4f; }
            else if (ph.Contains("WARN")) { c = new Color(1f, 0.65f, 0.15f); amp = 3.0f; rate = 1.2f; }
            else if (ph.Contains("FAIL")) { c = new Color(0.6f, 0.1f, 0.1f); amp = 1.2f; rate = 0f; }
            else { c = new Color(0.6f, 0.85f, 1f); amp = 1.0f; rate = 0f; }
            _status.enabled = true; _status.transform.position = root.position + Vector3.up * 2.3f; _status.color = Color.Lerp(_status.color, c, dt * 4f);
            float want = amp * (rate > 0 ? 0.55f + 0.45f * Mathf.Sin(Time.time * 6.2832f * rate) : 1f); _status.intensity = Mathf.MoveTowards(_status.intensity, want, dt * 12f);
        }
    }

    // Hover and press feedback for anything that acts as a button: it grows a little and brightens under the mouse pointer, the centre dot or a VR ray, and pops when pressed.
    public class VitaButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        RectTransform _rt; Image _glow; Canvas _cv; bool _ptr, _was; float _h, _press, _seed; Vector3 _base;
        void Awake()
        {
            _rt = (RectTransform)transform; _base = _rt.localScale; _seed = UnityEngine.Random.value * 6f; _cv = GetComponentInParent<Canvas>();
            _glow = VitaUi.Img(transform, Vector2.zero, Vector2.zero, new Color(1, 1, 1, 0)); var g = _glow.rectTransform; g.anchorMin = Vector2.zero; g.anchorMax = Vector2.one; g.offsetMin = g.offsetMax = Vector2.zero; g.SetAsFirstSibling();
            _glow.sprite = VitaUi.Round(); _glow.type = Image.Type.Sliced; _glow.pixelsPerUnitMultiplier = 24f / Mathf.Clamp(Mathf.Min(_rt.rect.width, _rt.rect.height) * 0.24f, 10f, 70f);
            var b = GetComponent<Button>(); if (b) b.onClick.AddListener(() => { _press = 1f; VitaSfx.Play2D("tick", 0.5f, 1.25f); });
        }
        public static void Pulse(GameObject go) { var f = go ? go.GetComponent<VitaButtonFx>() : null; if (f) f._press = 1f; }
        public void OnPointerEnter(PointerEventData e) { _ptr = true; }
        public void OnPointerExit(PointerEventData e) { _ptr = false; }
        public void OnPointerDown(PointerEventData e) { _press = 1f; }
        void OnDisable() { _ptr = false; _h = 0f; if (_rt) _rt.localScale = _base; }
        bool DesktopHover()
        {
            var head = VitaGame.Head; var ms = Mouse.current; if (head == null || _cv == null || VitaGame.I == null || VitaGame.I.IsVr || VitaGame.IntroOn) return false; bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (_cv.renderMode == RenderMode.ScreenSpaceOverlay) return ms != null && !locked && RectTransformUtility.RectangleContainsScreenPoint(_rt, ms.position.ReadValue(), null);
            var cam = Camera.main; Ray ray = locked || ms == null || cam == null ? new Ray(head.position, head.forward) : cam.ScreenPointToRay(ms.position.ReadValue());
            var pl = new Plane(_rt.forward, _rt.position); float d; return pl.Raycast(ray, out d) && d < 8f && _rt.rect.Contains(_rt.InverseTransformPoint(ray.GetPoint(d)));
        }
        void Update()
        {
            bool hov = _ptr || DesktopHover(); if (hov && !_was) VitaSfx.Play2D("tick", 0.16f, 1.6f); _was = hov; float dt = Time.unscaledDeltaTime;
            _h = Mathf.MoveTowards(_h, hov ? 1f : 0f, dt * 9f); _press = Mathf.MoveTowards(_press, 0f, dt * 4.5f);
            float s = 1f + 0.08f * _h + 0.010f * Mathf.Sin(Time.unscaledTime * 2.2f + _seed) + 0.10f * Mathf.Sin(_press * Mathf.PI) - 0.06f * _press;
            _rt.localScale = _base * s; _glow.color = new Color(1f, 1f, 1f, 0.17f * _h + 0.28f * _press);
        }
    }
}
