// VITA Medical Center: the core game. Menu, Training and Certification modes, the four hands-on emergencies (bleeding, allergy, choking, CPR + AED),
// scoring, the analytics debrief, full shift, auto play, and the desktop and headset rigs.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Vita
{
    public enum Mode { Menu, Training, Certification, Results }
    public enum Scn { Hemorrhage, Anaphylaxis, Choking, CPR }

    public class Station
    {
        public VitaBlood blood; public string tag; public Transform root; public Text timerText, dashText; public GameObject buttons;
        public List<VitaItem> items = new List<VitaItem>();
    }

    // High-speed first aid trainer: traumatic hemorrhage, anaphylaxis, obstructed airway.
    // Training Mode = guided (text + voice + error feedback). Certification Mode = random emergency, timed, no help.
    // Every run ends on a performance analytics dashboard: technical proficiency + response efficiency.
    public class VitaGame : MonoBehaviour
    {
        public static VitaGame I; public static Transform Head; public List<Transform> Hands { get { return _hands; } }
        public GameObject xrRig; public Mode mode = Mode.Menu; public Scn scn;
        Station _tb1, _sima, _simb, _st; VitaPlayer _desk; bool _vr; readonly List<Transform> _hands = new List<Transform>();
        Vector3[] _hp = new Vector3[2]; float[] _roll = new float[2]; float _hitCool;
        Text _hud, _debrief; Font _font; GameObject _menu; readonly List<KeyValuePair<RectTransform, Action>> _btns = new List<KeyValuePair<RectTransform, Action>>();
        // run state
        bool _running, _resolved, _failed, _called; float _t, _tFirst, _tResolve; int _mistakes, _hint = -1; string _feedback = ""; float _fbT;
        bool _gloves, _pressDone, _applied, _timeNoted, _flagP; float _pressT, _tight, _loss, _cmAbove; VitaItem _tqItem;     // hemorrhage
        Transform _wound, _tq, _site; Vector3 _patient, _blowPt, _thrustPt;
        bool _picked, _siteOk, _dosed, _wrongFlag, _capOff, _capFlag; float _holdT, _spo2, _wrongT; int _blows, _thrusts;                        // anaphylaxis / choking
        List<Scn> _shift; int _shiftI, _shiftSaved; float _shiftT; Mode _shiftMode;      // a shift: every emergency back to back in one game
        int _comp, _comp2, _rateN, _rateIn; bool _aedOn, _shocked; float _aedT, _aedCool, _lastCompT, _rateSum, _tShock; Vector3 _cprPt; Transform _aed; GameObject _aedRoot;      // cardiac arrest
        AudioSource _beep, _alarm, _voice; AudioClip _beepClip, _chime, _buzz; float _beepT; bool _prevL, _prevR, _prevM, _prevX;
        readonly List<Renderer> _helpBoards = new List<Renderer>();
        System.Random _rng = new System.Random();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        UnityEngine.Windows.Speech.KeywordRecognizer _kw;
#endif
        readonly Queue<string> _said = new Queue<string>();

        static readonly string[][] Hints =
        {
            new[] { "Put on gloves. Pick up the glove box on the hemorrhage cart.", "Find the bleeding and press firmly on the wound for three seconds.",
                    "Place a tourniquet five to eight centimetres above the wound, never on a joint.", "Twist the windlass until the bleeding stops.", "Write the time on the tourniquet with the time marker." },
            new[] { "This is anaphylaxis. Call for help first.", "Pick up an epinephrine auto-injector trainer from the kit.",
                    "Press the tip into the middle of the outer thigh, on the green ring, until it clicks.", "Hold it in place for three seconds.", "Note the time of the dose with the time card.", "Pull off the blue safety cap. Keep your thumb away from the orange tip." },
            new[] { "The person cannot speak, cough or breathe. Send someone to call for help.", "Give five back blows between the shoulder blades with the heel of your hand.",
                    "Give five abdominal thrusts just above the navel, inward and upward.", "Repeat five and five until the object comes out." },
            new[] { "The person has collapsed and is not breathing. Shout for help and send someone for the AED.", "Push hard and fast on the centre of the chest. Thirty compressions, two every second.",
                    "Switch on the AED and let it check the heart.", "Everyone stand clear. Press the shock button.", "Start compressions again straight away. Thirty more." }
        };

        void Awake() { I = this; }

        void Start()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); _xp = PlayerPrefs.GetInt("vita_xp", 0);
            _vr = UnityEngine.XR.XRSettings.isDeviceActive;
            var gs = UnityEngine.XR.Management.XRGeneralSettings.Instance;
            if (!_vr && gs != null && gs.Manager != null && gs.Manager.activeLoader != null) _vr = true;
            if (_vr && xrRig == null) _vr = false;
            if (VitaTour.Wanted || System.IO.File.Exists("Logs/run_autotest.flag")) _vr = false;      // the self-tests always drive the desktop player, even with a headset plugged in
            var sp = Find("SPAWN_Menu");
            if (_vr)
            {
                xrRig.SetActive(true);
                Head = Camera.main ? Camera.main.transform : xrRig.GetComponentInChildren<Camera>().transform;
                foreach (var t in xrRig.GetComponentsInChildren<Transform>(true)) { var n = t.name.ToLowerInvariant(); if (n == "left controller" || n == "right controller") _hands.Add(t); }
                if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                { var es = new GameObject("EventSystem"); es.AddComponent<UnityEngine.EventSystems.EventSystem>(); es.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>(); }
            }
            else
            {
                if (xrRig) xrRig.SetActive(false);
                _desk = VitaPlayer.Create(sp ? sp.position : Vector3.zero, 0); Head = _desk.cam.transform;
            }
            foreach (var it in FindObjectsByType<VitaItem>(FindObjectsSortMode.None))
            {
                var item = it; string n = it.name;
                it.kind = n.Contains("GlovesBox") ? "Gloves" : n.Contains("Tourniquet") ? "Tourniquet" : n.Contains("TimeMarker") ? "TimeMarker" : n.Contains("AutoInjector") ? "AutoInjector" : n.Contains("TimeCard") ? "TimeCard" : "Other";
                var g = it.GetComponent<XRGrabInteractable>(); if (g == null) continue;
                g.selectEntered.AddListener(a => { item.held = true; OnGrab(item); });
                g.selectExited.AddListener(a => { item.held = false; if (!item.used) item.ReturnHome(); });
            }
            _tb1 = MakeStation("TB1"); _sima = MakeStation("SIMA"); _simb = MakeStation("SIMB");
            foreach (var bn in new[] { "DISPLAY_SIMB_AnaphylaxisBoard", "DISPLAY_SIMB_AirwayBoard", "DISPLAY_SIMA_GuidanceBoard" })
            { var b = Find(bn); if (b) foreach (var r in b.GetComponentsInChildren<Renderer>()) if (r.transform != b) _helpBoards.Add(r); }
            foreach (var cn in new[] { "EQ_SIMB_FloorMarkers", "DISPLAY_SIMB_InjectionSite" }) { var c = Find(cn); if (c) foreach (var r in c.GetComponentsInChildren<Renderer>()) _helpBoards.Add(r); }
            var site = Find("DISPLAY_SIMB_InjectionSite"); _site = site;
            var pm = Find("EQ_SIMB_Patient_Manikin"); if (pm && pm.GetComponent<Renderer>()) _patient = pm.GetComponent<Renderer>().bounds.center; else if (_simb != null && _simb.root) _patient = _simb.root.position + Vector3.up * 0.85f;
            var cm = Find("EQ_SIMB_ChokingManikin");
            if (cm && cm.GetComponent<Renderer>()) { var b = cm.GetComponent<Renderer>().bounds; _blowPt = new Vector3(b.center.x, b.min.y + 1.30f, b.center.z); _thrustPt = new Vector3(b.center.x, b.min.y + 1.07f, b.center.z); }
            var dw = Find("DISPLAY_SIM_DebriefWall"); if (dw && sp) _debrief = Overlay(dw, sp.position, 62, TextAnchor.UpperLeft, Color.white, out _);
            BuildHud(); BuildAudio(); BuildMenu(); StartVoiceCommands(); _music = VitaMusic.Create();
            if (!_vr && _hudCanvas) { VitaNav.Create(_desk, _hudCanvas, _font); VitaRooms.Create(_desk, _hudCanvas); VitaStory.Create(_hudCanvas); }
            // keep every doorway and walking route clear
            var cb = Find("DISPLAY_SIM_ControlBoard");
            if (cb)
            {
                if (VitaNav.I != null && VitaNav.I.Map != null) { var q = VitaNav.I.Map(37.42f, 2.84f); cb.position = new Vector3(q.x, cb.position.y + 0.35f, q.z); }      // was hanging in the control-room doorway
                else cb.gameObject.SetActive(false);
            }
            foreach (var col in FindObjectsByType<Collider>(FindObjectsSortMode.None)) if (col.name.StartsWith("DISPLAY_") || col.name.StartsWith("SIGN_")) col.enabled = false;      // wall screens never stop the player
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) foreach (var m in r.sharedMaterials) if (m != null && m.name.Contains("Screen") && m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);   // no glare blobs on screens
            GoMenu();
            // the automated test only runs when the build script leaves a one-shot flag file; pressing Play never starts it
            IntroOn = false; Typing = false; bool auto = !_vr && File.Exists("Logs/run_autotest.flag");
            VitaPlus.Boot(this, !auto);
            if (auto) { File.Delete("Logs/run_autotest.flag"); _autoQuit = true; StartCoroutine(AutoTest()); }
        }

        static Transform Find(string n) { var g = GameObject.Find(n); return g ? g.transform : null; }

        Station MakeStation(string tag)
        {
            var s = new Station { tag = tag, root = Find("BAY_" + tag + "_Root") };
            if (s.root == null) { Debug.LogWarning("[VITA] station " + tag + " missing"); return s; }
            foreach (var it in FindObjectsByType<VitaItem>(FindObjectsSortMode.None)) if (it.name.Contains("_" + tag + "_")) s.items.Add(it);
            var c = s.root.position + Vector3.up * 1.5f;
            var wm = Find("MARK_" + tag + "_Wound"); var tm = Find("MARK_" + tag + "_TQ");
            if (wm && tm) { s.blood = VitaBlood.Create(wm, tm, s.root); foreach (var wn in new[] { "DISPLAY_" + tag + "_Wound_LeftThigh", "DISPLAY_" + tag + "_Wound" }) { var bw = Find(wn); if (bw) bw.gameObject.SetActive(false); } }
            s.timerText = Overlay(Find("DISPLAY_" + tag + "_Timer"), c, 150, TextAnchor.MiddleCenter, new Color(1f, 0.15f, 0.1f), out _);
            s.dashText = Overlay(Find("DISPLAY_" + tag + "_Dashboard"), c, 46, TextAnchor.UpperLeft, Color.white, out GameObject cv);
            if (cv != null)
            {
                s.buttons = new GameObject("Buttons"); var rt = s.buttons.AddComponent<RectTransform>(); rt.SetParent(cv.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(1, 0); rt.anchoredPosition = new Vector2(-330, 110); rt.sizeDelta = new Vector2(600, 150);
                Btn(rt, "RETRY", new Vector2(-150, 0), new Vector2(270, 120), new Color(0.1f, 0.45f, 0.2f), () => Begin(mode == Mode.Results ? _lastMode : mode, scn));
                Btn(rt, "MENU", new Vector2(150, 0), new Vector2(270, 120), new Color(0.15f, 0.25f, 0.5f), GoMenu);
                s.buttons.SetActive(false);
            }
            return s;
        }
        Mode _lastMode = Mode.Training;

        // live text laid over a screen modelled in Blender (the sample text baked into the model is hidden)
        Text Overlay(Transform panel, Vector3 roomCentre, int size, TextAnchor anchor, Color col, out GameObject canvas)
        {
            canvas = null; if (panel == null) return null;
            var pr = panel.GetComponent<Renderer>(); if (pr == null) return null;
            foreach (var r in panel.GetComponentsInChildren<Renderer>()) if (r != pr) r.enabled = false;
            var b = pr.bounds; bool thinX = b.size.x < b.size.z;
            var n = thinX ? Vector3.right : Vector3.forward; if (Vector3.Dot(roomCentre - b.center, n) < 0) n = -n;
            float w = thinX ? b.size.z : b.size.x, h = b.size.y, th = thinX ? b.size.x : b.size.z;
            var go = WorldCanvas(panel.name + "_Live", new Vector2(w * 1000f, h * 1000f), b.center + n * (th * 0.5f + 0.004f), -n); canvas = go;
            var bgi = go.AddComponent<Image>(); bgi.color = new Color(0.03f, 0.06f, 0.10f, 1f); bgi.raycastTarget = false;
            return Label(go.transform, size, anchor, col, new Vector2(60, 50));
        }

        public GameObject WorldCanvas(string name, Vector2 px, Vector3 pos, Vector3 forward)
        {
            var go = new GameObject(name); var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
            if (_vr) go.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)go.transform; rt.sizeDelta = px; rt.localScale = Vector3.one * 0.001f; rt.position = pos; rt.rotation = Quaternion.LookRotation(forward, Vector3.up);
            return go;
        }

        public Text Label(Transform parent, int size, TextAnchor anchor, Color col, Vector2 pad)
        {
            var tg = new GameObject("Text"); tg.transform.SetParent(parent, false);
            var t = tg.AddComponent<Text>(); t.font = _font; t.fontSize = size; t.alignment = anchor; t.color = col; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var tr = (RectTransform)tg.transform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = pad; tr.offsetMax = -pad;
            return t;
        }

        public void Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color col, Action act)
        {
            var go = new GameObject("Btn_" + label); var rt = go.AddComponent<RectTransform>(); rt.SetParent(parent, false); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = col; var b = go.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => act());
            var t = Label(go.transform, (int)(size.y * 0.36f), TextAnchor.MiddleCenter, Color.white, new Vector2(8, 8)); t.text = "<b>" + label + "</b>";
            _btns.Add(new KeyValuePair<RectTransform, Action>(rt, act));
        }

        // The main menu board. One dark panel with a header (title, rank), two rows of session cards and a quiet footer row.
        // Each card is a dark tile with a coloured stripe, a title and one line that says what the session is.
        Text _menuRank; CanvasGroup _hudGroup; public static bool MenuClean;
        Text MTxt(Transform parent, string text, Vector2 pos, Vector2 size, int fs, TextAnchor a, Color col)
        {
            var t = Label(parent, fs, a, col, Vector2.zero); var rt = (RectTransform)t.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = size; t.text = text; return t;
        }
        void MCard(Transform parent, string title, string desc, Vector2 pos, Vector2 size, Color accent, Action act)
        {
            var go = new GameObject("Btn_" + title); var rt = go.AddComponent<RectTransform>(); rt.SetParent(parent, false); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>(); img.color = new Color(0.075f, 0.115f, 0.17f, 1f); var b = go.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => act());
            var bar = new GameObject("Stripe"); var br = bar.AddComponent<RectTransform>(); br.SetParent(rt, false); br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.anchoredPosition = new Vector2(0, 0); br.sizeDelta = new Vector2(14, -36);
            var bi = bar.AddComponent<Image>(); bi.color = accent; bi.raycastTarget = false;
            bool small = desc == null;
            MTxt(rt, "<b>" + title + "</b>", small ? Vector2.zero : new Vector2(18, 38), new Vector2(size.x - 80, 90), small ? 40 : 48, small ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, Color.white).horizontalOverflow = HorizontalWrapMode.Overflow;
            if (!small) MTxt(rt, desc, new Vector2(18, -52), new Vector2(size.x - 80, 90), 31, TextAnchor.UpperLeft, new Color(0.66f, 0.74f, 0.82f));
            _btns.Add(new KeyValuePair<RectTransform, Action>(rt, act));
        }
        void BuildMenu()
        {
            var sp = Find("SPAWN_Menu"); var tr = Find("SPAWN_Training"); if (sp == null || tr == null) return;
            var d = tr.position - sp.position; d.y = 0; d.Normalize();
            _menu = WorldCanvas("VITA_Menu", new Vector2(2200, 1400), sp.position + d * 2.6f + Vector3.up * 1.55f, d);
            var bg = _menu.AddComponent<Image>(); bg.color = new Color(0.025f, 0.045f, 0.075f, 1f); bg.raycastTarget = false;
            var root = _menu.transform; Color cyan = new Color(0.25f, 0.88f, 1f), grey = new Color(0.62f, 0.7f, 0.78f), green = new Color(0.2f, 0.85f, 0.45f), red = new Color(0.95f, 0.3f, 0.25f), amber = new Color(1f, 0.72f, 0.2f), blue = new Color(0.35f, 0.6f, 1f), flat = new Color(0.35f, 0.42f, 0.5f);
            // header
            MTxt(root, "<b>VITA MEDICAL CENTER</b>", new Vector2(-400, 590), new Vector2(1240, 110), 88, TextAnchor.MiddleLeft, Color.white);
            MTxt(root, "HIGH-SPEED FIRST AID TRAINING", new Vector2(-400, 512), new Vector2(1240, 60), 38, TextAnchor.MiddleLeft, cyan);
            _menuRank = MTxt(root, "", new Vector2(640, 555), new Vector2(760, 150), 40, TextAnchor.MiddleRight, Color.white);
            var line = new GameObject("Rule"); var lr = line.AddComponent<RectTransform>(); lr.SetParent(root, false); lr.anchoredPosition = new Vector2(0, 458); lr.sizeDelta = new Vector2(2040, 4); var li = line.AddComponent<Image>(); li.color = new Color(cyan.r, cyan.g, cyan.b, 0.55f); li.raycastTarget = false;
            // row 1: guided training
            MTxt(root, "<b><color=#33d977>TRAINING</color></b>    <color=#9fb3c6>A voice coach guides every step. No time limit.</color>", new Vector2(0, 392), new Vector2(2040, 60), 36, TextAnchor.MiddleLeft, Color.white);
            var cs = new Vector2(486, 250);
            MCard(root, "BLEEDING", "Stop severe bleeding with pressure and a tourniquet.", new Vector2(-777, 222), cs, green, () => Begin(Mode.Training, Scn.Hemorrhage));
            MCard(root, "ALLERGY", "Severe allergic reaction. Use the auto-injector.", new Vector2(-259, 222), cs, green, () => Begin(Mode.Training, Scn.Anaphylaxis));
            MCard(root, "CHOKING", "Back blows and abdominal thrusts.", new Vector2(259, 222), cs, green, () => Begin(Mode.Training, Scn.Choking));
            MCard(root, "CPR + AED", "Chest compressions and a defibrillator.", new Vector2(777, 222), cs, green, () => Begin(Mode.Training, Scn.CPR));
            // row 2: tests and decision modules
            MTxt(root, "<b><color=#ff6a55>CERTIFICATION</color></b>    <color=#9fb3c6>Timed and scored. No coaching.</color>", new Vector2(-518, 42), new Vector2(1004, 60), 36, TextAnchor.MiddleLeft, Color.white);
            MTxt(root, "<b><color=#5aa0ff>DECISION MODULES</color></b>    <color=#9fb3c6>Four questions each.</color>", new Vector2(518, 42), new Vector2(1004, 60), 36, TextAnchor.MiddleLeft, Color.white);
            MCard(root, "CERTIFICATION", "One random emergency against the clock.", new Vector2(-777, -128), cs, red, () => Begin(Mode.Certification, (Scn)_rng.Next(4)));
            MCard(root, "FULL SHIFT", "All four emergencies, one after another.", new Vector2(-259, -128), cs, amber, () => StartShift(Mode.Training));
            MCard(root, "HEART ATTACK", "Spot the signs and act in the right order.", new Vector2(259, -128), cs, blue, () => { _menu.SetActive(false); VitaDrills.Run(this, 0, () => { if (mode == Mode.Menu && _menu) _menu.SetActive(true); }); });
            MCard(root, "MORE MODULES", "Stroke, seizure, burns, asthma, low blood sugar.", new Vector2(777, -128), cs, blue, () => { _menu.SetActive(false); VitaDrills.Run(this, -1, () => { if (mode == Mode.Menu && _menu) _menu.SetActive(true); }); });
            // footer
            var l2 = new GameObject("Rule2"); var l2r = l2.AddComponent<RectTransform>(); l2r.SetParent(root, false); l2r.anchoredPosition = new Vector2(0, -318); l2r.sizeDelta = new Vector2(2040, 3); var l2i = l2.AddComponent<Image>(); l2i.color = new Color(1, 1, 1, 0.14f); l2i.raycastTarget = false;
            var fs = new Vector2(384, 116); float fy = -424;
            MCard(root, "ANALYTICS", null, new Vector2(-828, fy), fs, flat, GoDebrief);
            MCard(root, "MULTIPLAYER", null, new Vector2(-414, fy), fs, flat, VitaNet.Toggle);
            MCard(root, "AUTO PLAY", null, new Vector2(0, fy), fs, flat, StartAuto);
            MCard(root, "SETTINGS", null, new Vector2(414, fy), fs, flat, VitaSettings.Toggle);
            MCard(root, "EXIT GAME", null, new Vector2(828, fy), fs, new Color(0.8f, 0.25f, 0.22f), VitaSettings.Exit);
            // people walking the corridor go round the spot where you stand to read the board, never between you and it
            var ob = new GameObject("MenuKeepClear"); ob.transform.position = _menu.transform.position - d * 1.25f - Vector3.up * 0.55f; ob.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            var no = ob.AddComponent<UnityEngine.AI.NavMeshObstacle>(); no.shape = UnityEngine.AI.NavMeshObstacleShape.Box; no.size = new Vector3(2.6f, 2f, 2.6f); no.carving = true;
            MTxt(root, _vr ? "Point at a card and pull the trigger.   B or left-stick click opens the headset menu." : "Click a card to begin.   Keys 1 to 7 start a session.   Walk away from the board to explore the hospital.", new Vector2(0, -590), new Vector2(2040, 60), 32, TextAnchor.MiddleCenter, grey);
        }

        void BuildHud()
        {
            var go = new GameObject("VITA_HUD"); var cv = go.AddComponent<Canvas>(); _hudCanvas = cv;
            if (_vr)
            {
                cv.renderMode = RenderMode.WorldSpace; go.transform.SetParent(Head, false);
                var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(900, 320); rt.localScale = Vector3.one * 0.0011f; rt.localPosition = new Vector3(0, -0.32f, 1.1f);
            }
            else { cv.renderMode = RenderMode.ScreenSpaceOverlay; var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); }
            _hud = Label(go.transform, _vr ? 34 : 30, _vr ? TextAnchor.UpperCenter : TextAnchor.LowerLeft, Color.white, new Vector2(40, 40));
            var o = _hud.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2);
            if (!_vr)
            {
                var dot = new GameObject("Crosshair"); var rt = dot.AddComponent<RectTransform>(); rt.SetParent(go.transform, false); rt.sizeDelta = new Vector2(8, 8);
                dot.AddComponent<Image>().color = new Color(1, 1, 1, 0.8f);
                var hv = new GameObject("Hover"); var hr = hv.AddComponent<RectTransform>(); hr.SetParent(go.transform, false); hr.sizeDelta = new Vector2(900, 60); hr.anchoredPosition = new Vector2(0, -50);
                var xg = new GameObject("XP"); var xr = xg.AddComponent<RectTransform>(); xr.SetParent(go.transform, false); xr.anchorMin = xr.anchorMax = new Vector2(1, 0); xr.pivot = new Vector2(1, 0); xr.anchoredPosition = new Vector2(-30, 30); xr.sizeDelta = new Vector2(520, 60);
                _xpText = Label(xg.transform, 26, TextAnchor.LowerRight, Color.white, Vector2.zero); _xpText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                var pg = new GameObject("Pop"); var pr2 = pg.AddComponent<RectTransform>(); pr2.SetParent(go.transform, false); pr2.sizeDelta = new Vector2(1000, 70); pr2.anchoredPosition = new Vector2(0, 150);
                _pop = Label(pg.transform, 34, TextAnchor.MiddleCenter, Color.white, Vector2.zero); _pop.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                _hover = Label(hv.transform, 26, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.6f), Vector2.zero); _hover.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
            }
        }

        // all sound effects are generated here (no purchased or downloaded audio). Voice clips are optional files in Resources/Voice.
        void BuildAudio()
        {
            _beepClip = Tone(880f, 0.09f, 0.5f); _chime = Tone(1320f, 0.6f, 0.4f); _buzz = Tone(180f, 0.35f, 0.5f);
            _beep = gameObject.AddComponent<AudioSource>(); _beep.volume = 0.5f;
            _voice = gameObject.AddComponent<AudioSource>(); _voice.volume = 1f;
            _alarm = gameObject.AddComponent<AudioSource>(); _alarm.clip = Alarm(); _alarm.loop = true; _alarm.volume = 0.22f;
            var hum = gameObject.AddComponent<AudioSource>(); hum.clip = Hum(); hum.loop = true; hum.volume = 0.12f; hum.Play();
        }
        static AudioClip Tone(float f, float dur, float amp)
        {
            int sr = 44100, len = (int)(sr * dur); var d = new float[len];
            for (int i = 0; i < len; i++) { float e = Mathf.Min(1f, i / 200f) * Mathf.Min(1f, (len - i) / (len * 0.5f)); d[i] = Mathf.Sin(2 * Mathf.PI * f * i / sr) * amp * e; }
            var c = AudioClip.Create("tone", len, 1, sr, false); c.SetData(d, 0); return c;
        }
        static AudioClip Alarm()
        {
            int sr = 44100, len = sr; var d = new float[len];
            for (int i = 0; i < len; i++) { float f = i < len / 2 ? 960f : 720f; float gate = (i % (len / 2)) < len * 0.35f ? 1f : 0f; d[i] = Mathf.Sin(2 * Mathf.PI * f * i / sr) * 0.4f * gate; }
            var c = AudioClip.Create("alarm", len, 1, sr, false); c.SetData(d, 0); return c;
        }
        static AudioClip Hum()
        {
            int sr = 44100, len = sr * 2; var d = new float[len]; var rnd = new System.Random(7); float lp = 0;
            for (int i = 0; i < len; i++) { lp += ((float)rnd.NextDouble() * 2 - 1 - lp) * 0.02f; d[i] = lp * 0.8f + Mathf.Sin(2 * Mathf.PI * 120f * i / sr) * 0.03f; }
            var c = AudioClip.Create("hum", len, 1, sr, false); c.SetData(d, 0); return c;
        }
        void Say(string key) { var c = Resources.Load<AudioClip>("Voice/" + key); if (c != null) { _voice.Stop(); _voice.clip = c; _voice.Play(); } }

        void StartVoiceCommands()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            try
            {
                _kw = new UnityEngine.Windows.Speech.KeywordRecognizer(new[] { "call for help", "call nine one one", "menu", "certification", "training bleeding", "training anaphylaxis", "training choking", "training c p r", "analytics" });
                _kw.OnPhraseRecognized += a => { lock (_said) _said.Enqueue(a.text); };
                _kw.Start();
            }
            catch (Exception e) { Debug.Log("[VITA] voice commands unavailable: " + e.Message); }
#endif
        }
        void OnDestroy()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_kw != null) { if (_kw.IsRunning) _kw.Stop(); _kw.Dispose(); }
#endif
        }

        // ---------------------------------------------------------------- flow
        void Teleport(Vector3 feet, Vector3 lookAt)
        {
            var v = lookAt - feet; float yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; VitaSfx.Whoosh();
            if (_vr)
            {
                var rig = xrRig.transform; rig.rotation = Quaternion.Euler(0, yaw - Head.localEulerAngles.y, 0);
                var off = Head.position - rig.position; off.y = 0; rig.position = feet - off;
            }
            else _desk.TeleportTo(feet, yaw);
        }

        // A shift: all the emergencies in a random order, one after another, without going back to the menu.
        void StartShift(Mode m)
        {
            _shift = new List<Scn>(); foreach (Scn s in Enum.GetValues(typeof(Scn))) _shift.Insert(_rng.Next(_shift.Count + 1), s);
            _shiftI = 0; _shiftSaved = 0; _shiftMode = m; VitaUi.Toast("<color=#ffcc22><b>Your shift has started.</b></color>  " + _shift.Count + " emergencies are coming in, one after another.", 6f); Begin(m, _shift[0]);
        }
        public bool OnShift { get { return _shift != null; } }
        public void NextInShift()
        {
            if (_shift == null) return; _shiftI++;
            if (_shiftI >= _shift.Count) { int n = _shift.Count; _shift = null; VitaUi.Toast("<color=#33ff66><b>Shift complete.</b></color>  You saved " + _shiftSaved + " of " + n + " patients. See ANALYTICS for every run.", 9f); VitaSfx.Hurray(); GoMenu(); return; }
            Begin(_shiftMode, _shift[_shiftI]);
        }
        static string ScnName(Scn s) { return s == Scn.Hemorrhage ? "BLEEDING" : s == Scn.Anaphylaxis ? "ALLERGIC REACTION" : s == Scn.Choking ? "CHOKING" : "CARDIAC ARREST"; }

        // Automatic mode: the game plays itself through every emergency in both modes and ends on the analytics wall. Nothing it does is saved to your record.
        public void StartAuto()
        {
            if (_autoRunning) return; if (_vr || _desk == null) { VitaUi.Toast("Auto Play runs on the desktop screen. Take the headset off and press F9.", 5f); return; }
            _autoQuit = false; VitaUi.Toast("<color=#c9a6ff><b>AUTO PLAY</b></color>  The game is playing itself. Sit back and watch.", 6f); StartCoroutine(AutoTest());
        }

        void GoMenu()
        {
            mode = Mode.Menu; ResetRun(); _alarm.Stop(); _voice.Stop(); _hintPos = null; VitaFx.Beacon(null);
            var sp = Find("SPAWN_Menu");
            if (sp && _menu) { var to = _menu.transform.position - sp.position; to.y = 0; Teleport(sp.position + (_vr ? Vector3.zero : to.normalized * Mathf.Max(0f, to.magnitude - 1.3f)), _menu.transform.position); }      // on a monitor the board should fill most of the view
            if (_menu) _menu.SetActive(true);
            RefreshDebrief();
        }

        void GoDebrief()
        {
            RefreshDebrief(); var dw = Find("DISPLAY_SIM_DebriefWall"); var sp = Find("SPAWN_Menu"); if (dw == null || sp == null || _debrief == null) return;
            var c = _debrief.transform.parent; Teleport(c.position - c.forward * 3.2f - Vector3.up * c.position.y, c.position);
        }

        void Begin(Mode m, Scn s)
        {
            VitaTale.Begin(m, s);
            if (m != Mode.Training && m != Mode.Certification) m = Mode.Training;
            mode = m; _lastMode = m; scn = s; ResetRun();
            _st = s == Scn.Hemorrhage ? (m == Mode.Training ? _sima : _tb1) : _simb;
            var menu = Find("SPAWN_Menu"); var tr = Find("SPAWN_Training"); var ce = Find("SPAWN_Certification");
            if (_st == null || _st.root == null || menu == null || tr == null) { GoMenu(); return; }
            _wound = Find("MARK_" + _st.tag + "_Wound"); _tq = Find("MARK_" + _st.tag + "_TQ");
            Vector3 spawn = s != Scn.Hemorrhage ? Vector3.Lerp(menu.position, tr.position, 0.507f) : (m == Mode.Training || ce == null ? tr.position : ce.position);
            Teleport(spawn, _st.root.position);
            if (s == Scn.Hemorrhage && _st.blood) _st.blood.Show(true);
            _pat = s == Scn.Choking ? null : Npc("NPC_Patient_" + _st.tag); _choker = Npc("NPC_Choking_SIMB");
            if (_pat) _pat.distress = s == Scn.CPR ? 0f : 0.7f; if (_choker) _choker.distress = s == Scn.Choking ? 1f : 0f;
            if (s == Scn.CPR) { _cprPt = _pat ? _pat.Chest : _patient; ShowAed(true, spawn); }
            foreach (var r in _helpBoards) r.enabled = m == Mode.Training;       // certification: the instruction boards go blank
            if (_st.dashText) _st.dashText.text = m == Mode.Training ? "<color=#33ff66><b>TRAINING MODE</b></color>\nGuidance is on. Follow the steps." : "<color=#ff4433><b>CERTIFICATION MODE</b></color>\nTimed. No assistance.";
            if (m == Mode.Training) Say(s + "_intro"); else Say("cert_intro");
        }

        void ResetRun()
        {
            _running = _resolved = _failed = _called = _gloves = _pressDone = _applied = _timeNoted = _flagP = _picked = _siteOk = _dosed = _wrongFlag = _capOff = _capFlag = false;
            _t = _pressT = _tight = _loss = _cmAbove = _holdT = _wrongT = 0; _tFirst = _tResolve = -1; _mistakes = 0; _runScore = 0; _combo = 0; _tqItem = null; _spo2 = 97f; _blows = _thrusts = 0; _comp = _comp2 = _rateN = _rateIn = 0; _aedOn = _shocked = false; _aedT = _aedCool = _rateSum = 0; _lastCompT = _tShock = -1; ShowAed(false); _hint = -1; _feedback = "";
            if (_desk && _desk.held) _desk.Drop();
            foreach (var b in new[] { _tb1, _sima, _simb })
            {
                if (b == null) continue;
                foreach (var it in b.items) it.ResetItem();
                if (b.timerText) b.timerText.text = "00:00";
                if (b.buttons) b.buttons.SetActive(false);
                if (b.blood) b.blood.Show(false);
            }
            if (_menu) _menu.SetActive(false);
            foreach (var n in FindObjectsByType<VitaNPC>(FindObjectsSortMode.None)) n.distress = 0f;
        }

        static bool XR(UnityEngine.XR.XRNode node, UnityEngine.XR.InputFeatureUsage<bool> u)
        {
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            return d.isValid && d.TryGetFeatureValue(u, out bool v) && v;
        }

        int _xp, _runScore, _combo; Text _xpText, _pop; float _popT; Vector3? _hintPos;
        static Vector3? P(VitaItem it) { return it ? it.transform.position + Vector3.up * 0.06f : (Vector3?)null; }
        Vector3? HintPos(int h)
        {
            if (scn == Scn.Hemorrhage)
            {
                var tqi = Item("Tourniquet"); var tm = Item("TimeMarker");
                return h == 0 ? P(Item("Gloves")) : h == 1 ? _wound.position : h == 2 ? (tqi != null && tqi.held ? _tq.position : P(tqi)) : h == 3 ? P(_tqItem) : (tm != null && tm.held ? P(_tqItem) : P(tm));
            }
            if (scn == Scn.Anaphylaxis)
            {
                var tc = Item("TimeCard");
                return h == 0 ? (Vector3?)null : (h == 1 || h == 5) ? P(Item("AutoInjector")) : (h == 2 || h == 3) ? _site.position : (tc != null && tc.held ? _patient : P(tc));
            }
            if (scn == Scn.CPR) return h == 0 ? (Vector3?)null : (h == 1 || h == 4) ? _cprPt : (_aed ? _aed.position : (Vector3?)null);
            return h == 0 ? (Vector3?)null : h == 1 ? _blowPt : _thrustPt;
        }
        static string Rank(int xp) { return xp < 500 ? "Trainee" : xp < 1500 ? "First Responder" : xp < 3500 ? "Medic" : xp < 7000 ? "Trauma Nurse" : "Trauma Team Leader"; }
        public void Award(int pts, string why)
        {
            string r0 = Rank(_xp); _xp += pts; _runScore += pts; PlayerPrefs.SetInt("vita_xp", _xp); VitaWin.OnAward(pts, why, r0 != Rank(_xp) ? Rank(_xp) : null);
            if (_pop && !MenuClean) { _pop.text = string.Format("<color=#ffdd33><b>+{0}</b></color>  {1}{2}", pts, why, _combo > 1 ? "   <color=#33ff66>streak x" + _combo + "</color>" : ""); _popT = 2.2f; }
        }
        // hooks for the systems in VitaPlus.cs
        public static bool IntroOn, Typing; public static bool Busy { get { return IntroOn || Typing || VitaSettings.Open; } }
        public Canvas HudCanvas { get { return _hudCanvas; } } public Font UiFont { get { return _font; } } public bool IsVr { get { return _vr; } } public VitaPlayer Desk { get { return _desk; } }
        public Mode CurMode { get { return mode; } } public Scn CurScn { get { return scn; } } public int HintIndex { get { return _hint; } } public bool Running { get { return _running; } } public bool Resolved { get { return _resolved; } }
        public VitaMusic Music { get { return _music; } } public Text XpText { get { return _xpText; } } public AudioSource VoiceSrc { get { return _voice; } } public int Xp { get { return _xp; } }
        public Transform StationRoot { get { return _st != null ? _st.root : null; } } public static string[][] HintText { get { return Hints; } }
        public void TeleportTo(Vector3 feet, Vector3 lookAt) { Teleport(feet, lookAt); } public void ToMenu() { GoMenu(); }
        public void RepeatHint() { if (_hint >= 0) Say(scn + "_" + _hint); }
        Text _hover; VitaNPC _pat, _choker; VitaMusic _music; Canvas _hudCanvas; string _carHint = "";
        static VitaNPC Npc(string n) { var g = GameObject.Find(n); return g ? g.GetComponent<VitaNPC>() : null; }
        void Update()
        {
            var kb = Keyboard.current; if (_hover && _desk) _hover.text = _desk.Hover;
            if (_xpText) _xpText.text = VitaWin.Board(Rank(_xp), _xp); if (_pop) { _popT -= Time.deltaTime; if (_popT <= 0) _pop.text = ""; _pop.transform.localScale = Vector3.one * (1f + 0.7f * Mathf.Clamp01((_popT - 1.95f) / 0.25f)); }
            if (_desk && !Busy) { _carHint = VitaCar.Tick(_desk); if (_hover && _carHint != "") _hover.text = _carHint; }
            if (_music)
            {
                float urg = scn == Scn.Hemorrhage ? _loss / 1500f : scn == Scn.CPR ? Mathf.Clamp01(_t / 150f) : (97f - _spo2) / 30f;
                if (mode == Mode.Menu || mode == Mode.Results || !_running) _music.Set(1f, 0f);
                else
                {
                    _music.Set(mode == Mode.Training ? 0.6f : 0f, _resolved ? 0f : urg);
                    float hr = scn == Scn.Hemorrhage ? 78f + 62f * Mathf.Clamp01(_loss / 2000f) : 105f + (97f - _spo2) * 1.5f;
                    if (!_resolved) _music.Patient(hr, scn == Scn.Hemorrhage, scn == Scn.Anaphylaxis ? 0.45f + urg * 0.55f : scn == Scn.Choking ? 0.2f : urg * 0.5f, scn == Scn.Choking);
                }
            }
            bool mBtn = XR(UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.CommonUsages.menuButton) || XR(UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.CommonUsages.secondaryButton);
            bool xBtn = XR(UnityEngine.XR.XRNode.LeftHand, UnityEngine.XR.CommonUsages.primaryButton) || XR(UnityEngine.XR.XRNode.RightHand, UnityEngine.XR.CommonUsages.primaryButton);
            bool mDown = (mBtn && !_prevM) || (kb != null && kb.mKey.wasPressedThisFrame), callDown = (xBtn && !_prevX) || (kb != null && kb.cKey.wasPressedThisFrame);
            _prevM = mBtn; _prevX = xBtn;
            string said = null; lock (_said) if (_said.Count > 0) said = _said.Dequeue();
            if (VitaTour.Running) said = null;      // the self-test must not be steered by the microphone
            if (said != null)
            {
                if (said.StartsWith("call")) callDown = true; else if (said == "menu") mDown = true;
                else if (mode == Mode.Menu || mode == Mode.Results)
                {
                    if (said == "certification") { Begin(Mode.Certification, (Scn)_rng.Next(4)); return; }
                    if (said == "training bleeding") { Begin(Mode.Training, Scn.Hemorrhage); return; }
                    if (said == "training anaphylaxis") { Begin(Mode.Training, Scn.Anaphylaxis); return; }
                    if (said == "training choking") { Begin(Mode.Training, Scn.Choking); return; }
                    if (said == "training c p r") { Begin(Mode.Training, Scn.CPR); return; }
                    if (said == "analytics") { GoDebrief(); return; }
                }
            }
            // At the menu board the screen shows the board and nothing else: the map, story panel, hints and banners come back when you walk away.
            bool clean = false; if (mode == Mode.Menu && _menu && _menu.activeSelf && !_vr && Head != null) { var mv = _menu.transform.position - Head.position; mv.y = 0; clean = mv.magnitude < 3.4f && Vector3.Dot(mv.normalized, Head.forward) > 0.35f; }
            MenuClean = clean && !VitaNav.PanelOpen;
            if (_hudCanvas && !_vr) { if (_hudGroup == null) _hudGroup = _hudCanvas.gameObject.AddComponent<CanvasGroup>(); _hudGroup.alpha = IntroOn ? 0f : Mathf.MoveTowards(_hudGroup.alpha, MenuClean ? 0f : 1f, Time.deltaTime * 4f); }
            if (_menuRank) _menuRank.text = "<b>" + Rank(_xp) + "</b>\n<size=32><color=#9fb3c6>" + _xp.ToString("N0") + " XP</color></size>";
            if (IntroOn) _hud.text = ""; if (Busy) return;
            if (mode == Mode.Menu)
            {
                _hud.text = _vr ? "Point at a card and pull the trigger.  Y or the menu button: back to this board.  B: headset menu." :
                    "Click to start.  WASD move, mouse look, click to use.\n[1] Bleeding  [2] Allergy  [3] Choking  [6] CPR + AED  [4] Certification  [7] Full shift: all four in a row  [5] Analytics  [F9] auto play\n[M] training menu  [V] ask VITA  [N] directions  [T] teleport  [G] car  [P] view  [Z] sit  [B] dance  [O] settings";
                if (kb != null && !VitaNav.PanelOpen && !VitaRooms.Talking && !VitaTour.Running)
                {
                    if (kb.f9Key.wasPressedThisFrame && !_autoRunning && !_vr) { StartAuto(); return; }
                }
                // M on the keyboard, or the menu / Y button on the left controller, brings you straight back to this board from anywhere in the hospital
                if (mDown && !VitaTour.Running && !MenuClean) { VitaDrills.Shut(); GoMenu(); VitaUi.Toast("Training menu", 1.5f); return; }
                if (kb != null && !VitaNav.PanelOpen && !VitaRooms.Talking && !VitaTour.Running)
                {
                    if (kb.digit1Key.wasPressedThisFrame) Begin(Mode.Training, Scn.Hemorrhage); else if (kb.digit2Key.wasPressedThisFrame) Begin(Mode.Training, Scn.Anaphylaxis);
                    else if (kb.digit3Key.wasPressedThisFrame) Begin(Mode.Training, Scn.Choking); else if (kb.digit4Key.wasPressedThisFrame) Begin(Mode.Certification, (Scn)_rng.Next(4));
                    else if (kb.digit5Key.wasPressedThisFrame) GoDebrief(); else if (kb.digit6Key.wasPressedThisFrame) Begin(Mode.Training, Scn.CPR); else if (kb.digit7Key.wasPressedThisFrame) StartShift(Mode.Training);
                }
                return;
            }
            if (mDown) { _shift = null; GoMenu(); return; }
            if (mode == Mode.Results && _shift != null)
            {   // on a shift the next patient arrives by itself
                _shiftT -= Time.deltaTime; bool last = _shiftI + 1 >= _shift.Count; bool go = callDown || (kb != null && kb.enterKey.wasPressedThisFrame);
                _hud.text = "<color=#ffcc22><b>SHIFT  " + (_shiftI + 1) + " of " + _shift.Count + " done.</b></color>  " + (last ? "Shift report" : "<b>NEXT EMERGENCY: " + ScnName(_shift[_shiftI + 1]) + "</b>") + string.Format(" in {0:0} s.   ", Mathf.Max(0f, _shiftT)) + (_vr ? "Press X or A to go now.  Y ends the shift." : "[Enter] go now   [M] end the shift");
                if (go || _shiftT <= 0f) NextInShift();
                return;
            }
            if (mode == Mode.Results) { _hud.text = "Run finished. Read the analytics display, then choose RETRY or MENU." + (_vr ? "" : "   [M] menu"); return; }
            if (!_running)
            {
                var d = Head.position - _st.root.position; d.y = 0;
                _hud.text = (mode == Mode.Training ? "<color=#33ff66>TRAINING</color>" : "<color=#ff4433>CERTIFICATION</color>") + "  Go to the patient. The clock starts when you enter the room.";
                if (d.magnitude < 3.6f) { _running = true; for (int i = 0; i < _hands.Count && i < 2; i++) _hp[i] = _hands[i].position; if (mode == Mode.Certification) _alarm.Play(); }
                return;
            }
            if (callDown && !_called) { _called = true; First(); Good("Help is on the way."); }
            float dt = Time.deltaTime; _t += dt; _hitCool -= dt; _fbT -= dt;
            switch (scn) { case Scn.Hemorrhage: TickHemorrhage(dt); break; case Scn.Anaphylaxis: TickAnaphylaxis(dt); break; case Scn.CPR: TickCpr(dt); break; default: TickChoking(dt); break; }
            for (int i = 0; i < _hands.Count && i < 2; i++) _hp[i] = _hands[i].position;
        }

        bool HandNear(Vector3 p, float r)
        {
            if (_vr) { foreach (var h in _hands) if ((h.position - p).magnitude < r) return true; return false; }
            if (_testHand.HasValue && (_testHand.Value - p).magnitude < r) return true;
            return _desk.PressHeld && _desk.AimNear(p, 9f * Ez, 2.4f);
        }
        // Training is forgiving (wide aim, snaps to the right spot); Certification is stricter
        float Ez { get { return mode == Mode.Training ? 2.8f : 1.5f; } }
        void First() { if (_tFirst < 0) _tFirst = _t; }
        void Mistake(string why) { VitaFx.Burst(_hintPos ?? (Head.position + Head.forward * 0.9f), new Color(1f, 0.15f, 0.1f), 30); _combo = 0; _mistakes++; _beep.PlayOneShot(_buzz); if (mode == Mode.Training) { _feedback = "<color=#ffcc22>Not yet: " + why + "</color>"; _fbT = 5f; } }
        void Good(string msg) { VitaFx.Burst(_hintPos ?? (Head.position + Head.forward * 0.9f), VitaFx.StepColor(Mathf.Max(_hint, 0)), 55); Award(100 + 25 * Mathf.Min(_combo++, 4), msg); _beep.PlayOneShot(_chime, 0.5f); if (mode == Mode.Training) { _feedback = "<color=#33ff66>" + msg + "</color>"; _fbT = 3f; } }
        VitaItem Item(string kind) { return _st.items.Find(i => i.kind == kind && !i.used) ?? _st.items.Find(i => i.kind == kind); }
        void Consume(VitaItem it, Vector3 pos)
        {
            it.used = true; it.held = false; var g = it.GetComponent<XRGrabInteractable>(); if (g) g.enabled = false;
            if (_desk && _desk.held == it) _desk.ReleaseHeld();
            it.transform.SetParent(_st.root, true); it.transform.position = pos;
        }

        public void OnGrab(VitaItem it)
        {
            if (!_running || _st == null || !_st.items.Contains(it)) return;
            First();
            if (it.kind == "Gloves" && !_gloves) { _gloves = true; Good("Gloves on."); }
            if (it.kind == "AutoInjector") { if (!_called && !_picked) Mistake("call for help before you treat."); _picked = true; }
        }

        // desktop: one click with the centre dot. Buttons first, then scenario actions. Returns true when the click was used.
        public bool DesktopClick(Ray ray, VitaItem held)
        {
            foreach (var kv in _btns)
            {
                var rt = kv.Key; if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var pl = new Plane(rt.forward, rt.position);
                if (pl.Raycast(ray, out float e) && e < 8f && rt.rect.Contains(rt.InverseTransformPoint(ray.GetPoint(e)))) { kv.Value(); return true; }
            }
            if (!_running || _st == null) return false;
            if (scn == Scn.CPR && held == null)
            {
                float dc = Vector3.Cross(ray.direction, _cprPt - ray.origin).magnitude, da = _aed ? Vector3.Cross(ray.direction, _aed.position - ray.origin).magnitude : 99f;
                if (_aed && da < 0.22f && da <= dc && (_aed.position - ray.origin).magnitude < 3.2f) { AedPress(); return true; }
                if (dc < 0.16f * Ez && (_cprPt - ray.origin).magnitude < 2.8f) { Compress(); return true; }
                return false;
            }
            if (scn == Scn.Choking && held == null)
            {
                float db = Vector3.Cross(ray.direction, _blowPt - ray.origin).magnitude, dth = Vector3.Cross(ray.direction, _thrustPt - ray.origin).magnitude;
                if ((_blowPt - ray.origin).magnitude < 2.8f && Mathf.Min(db, dth) < 0.14f * Ez) { if (db < dth) Blow(); else Thrust(); return true; }
                return false;
            }
            if (held == null) return false;
            if (scn == Scn.Hemorrhage && held.kind == "Tourniquet" && !_applied && _wound && _tq)
            {
                var w = _wound.position; var a = Axis; float best = 99f, bs = 0;
                for (float s = -0.08f; s <= 0.2f; s += 0.005f) { float d = Vector3.Cross(ray.direction, w + a * s - ray.origin).magnitude; if (d < best) { best = d; bs = s; } }
                if (best < 0.07f * Ez && (w - ray.origin).magnitude < 2.6f) { if (mode == Mode.Training) bs = Mathf.Clamp(bs, 0.055f, 0.075f); Apply(held, bs); return true; }
            }
            if (scn == Scn.Hemorrhage && held.kind == "TimeMarker" && _resolved && !_timeNoted && _tqItem != null && _desk.AimNear(_tqItem.transform.position, 12f * Ez, 2.6f)) { _timeNoted = true; Consume(held, _tqItem.transform.position + Vector3.up * 0.03f); Finish(); return true; }
            if (scn == Scn.Anaphylaxis && held.kind == "TimeCard" && _dosed && _desk.AimNear(_patient, 45f, 3f)) { _timeNoted = true; Consume(held, _patient + Vector3.up * 0.2f); Finish(); return true; }
            return false;
        }

        // ---------------------------------------------------------------- traumatic hemorrhage
        Vector3 Axis { get { return (_tq.position - _wound.position).normalized; } }

        void Apply(VitaItem it, float s)
        {
            _applied = true; _cmAbove = s * 100f; _tqItem = it; First();
            if (!_gloves || !_pressDone) Mistake("gloves and direct pressure come before the tourniquet.");
            Consume(it, _wound.position + Axis * s + Vector3.up * 0.012f);
            it.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Axis, Vector3.up), Vector3.up);
            if (_cmAbove < 5f || _cmAbove > 8f) Mistake(string.Format("that is {0:0} cm from the wound. Aim for 5 to 8 cm above it.", _cmAbove)); else Good("Good placement.");
        }

        void TickHemorrhage(float dt)
        {
            if (_wound == null || _tq == null) { Finish(); return; }
            var gl = Item("Gloves");
            if (!_gloves && gl != null && (gl.held || (_vr && HandNear(gl.transform.position, 0.12f)))) { _gloves = true; First(); }
            bool pressing = !_resolved && HandNear(_wound.position, _vr ? 0.14f : 0.2f);
            if (pressing)
            {
                if (!_gloves && !_flagP) { _flagP = true; Mistake("put gloves on before you touch blood."); }
                First(); _pressT += dt; if (_pressT >= 3f && !_pressDone) { _pressDone = true; Good("Pressure held."); }
            }
            if (_vr && !_applied)
                foreach (var it in _st.items)
                {
                    if (it.kind != "Tourniquet" || !it.held) continue;
                    var w = _wound.position; float s = Mathf.Clamp(Vector3.Dot(it.transform.position - w, Axis), -0.08f, 0.2f);
                    if ((it.transform.position - (w + Axis * s)).magnitude < 0.1f) { Apply(it, s); break; }
                }
            if (_applied && !_resolved)
            {
                float tw = 0;
                if (_vr)
                    for (int i = 0; i < _hands.Count && i < 2; i++)
                    {
                        float z = _hands[i].eulerAngles.z; float dz = Mathf.Min(30f, Mathf.Abs(Mathf.DeltaAngle(_roll[i], z))); _roll[i] = z;
                        var node = i == 0 ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
                        bool grip = XR(node, UnityEngine.XR.CommonUsages.gripButton) || XR(node, UnityEngine.XR.CommonUsages.triggerButton);
                        if (grip && (_hands[i].position - _tqItem.transform.position).magnitude < 0.25f) tw += dz / 720f;
                    }
                else if (_testTwist || (_desk.TwistHeld && _desk.AimNear(_tqItem.transform.position, 14f * Ez, 2.6f))) tw = dt * 0.4f;
                _tight = Mathf.Clamp01(_tight + tw);
                if (_tight >= 0.85f) { _resolved = true; _tResolve = _t; if (_music) _music.Resolve(); Good("Bleeding controlled."); }
            }
            if (_vr && _resolved && !_timeNoted)
            {
                var tm = Item("TimeMarker");
                if (tm != null && tm.held && (tm.transform.position - _tqItem.transform.position).magnitude < 0.15f) { _timeNoted = true; Consume(tm, _tqItem.transform.position + Vector3.up * 0.03f); Finish(); return; }
            }
            float rate = 5f * (_resolved ? 0f : (_applied ? 1f - _tight * 0.9f : 1f)) * (pressing ? 0.35f : 1f);   // mL per second, simulated
            _loss += rate * dt;
            if (_st.blood) _st.blood.Set(_loss, rate / 5f, 78f + 62f * Mathf.Clamp01(_loss / 2000f));
            if (_pat) _pat.distress = _resolved ? 0.12f : Mathf.Clamp01(0.55f + _loss / 1500f) * (_loss > 1500f ? 0.5f : 1f);
            if (_loss >= 2000f) { _failed = true; Finish(); return; }
            if (mode == Mode.Certification && _t > 150f) { Finish(); return; }
            float hr = 78f + 62f * Mathf.Clamp01(_loss / 2000f), sbp = _loss < 1500f ? 122f - _loss * 0.004f : 116f - (_loss - 1500f) * 0.07f;
            Vitals(dt, hr, string.Format("HR {0:0}   BP {1:0}/{2:0}   Blood loss {3:0} mL", hr, sbp, sbp * 0.62f, _loss), _loss > 750f && !_resolved);
            int h = !_gloves ? 0 : !_pressDone ? 1 : !_applied ? 2 : !_resolved ? 3 : 4;
            Guide(h, new[] { _gloves, _pressDone, _applied, _resolved, _timeNoted }, new[] { "Gloves on", "Direct pressure on the wound", "Tourniquet 5-8 cm above the wound", string.Format("Windlass tight  ({0:0} %)", _tight * 100f), "Time written" },
                _vr ? null : new[] { "Aim at the glove box and click.", "Look at the thigh wound and hold [F].", "Pick up a tourniquet, aim just above the wound, click.", "Look at the tourniquet and hold [R].", "Pick up the time marker, look at the tourniquet, click." });
        }

        // ---------------------------------------------------------------- anaphylaxis
        void TickAnaphylaxis(float dt)
        {
            if (_site == null) { Finish(); return; }
            VitaItem inj = _st.items.Find(i => i.kind == "AutoInjector" && i.held);
            if (inj != null && !_dosed)
            {
                _picked = true; float ds = (inj.transform.position - _site.position).magnitude; bool atSite, wrong;
                if (!_capOff)
                {
                    bool pull = !_vr && Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
                    if (_vr) for (int i = 0; i < _hands.Count && i < 2; i++)
                    {
                        var node = i == 0 ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand; float hd = (_hands[i].position - inj.transform.position).magnitude;
                        if (hd > 0.04f && hd < 0.16f && (XR(node, UnityEngine.XR.CommonUsages.gripButton) || XR(node, UnityEngine.XR.CommonUsages.triggerButton))) pull = true;      // the other hand pulls the cap
                    }
                    if (pull) { _capOff = true; Good("Safety cap off."); }
                }
                if (_vr) { atSite = ds < 0.09f; wrong = !atSite && (inj.transform.position - _patient).magnitude < 0.45f && inj.transform.position.y < _patient.y + 0.12f; }
                else { atSite = _testHand.HasValue || (_desk.PressHeld && _desk.AimNear(_site.position, 6f * Ez, 2.4f)); wrong = mode == Mode.Certification && !atSite && _desk.PressHeld && _desk.AimNear(_patient, 14f, 1.8f); }
                if (atSite && !_capOff) { if (!_capFlag) { _capFlag = true; Mistake("remove the blue safety cap first."); } atSite = false; }
                if (atSite) { _siteOk = true; First(); _holdT += dt; if (_holdT >= 3f) { _dosed = _resolved = true; _tResolve = _t; if (_music) _music.Resolve(); Consume(inj, _site.position); Good("Dose delivered. Note the time."); } }
                else { if (_holdT > 0.3f && _holdT < 3f) Mistake("hold for a full three seconds."); _holdT = 0; }
                if (wrong) { _wrongT += dt; if (_wrongT > 1.2f && !_wrongFlag) { _wrongFlag = true; Mistake("inject the middle of the outer thigh, on the green ring."); } } else _wrongT = 0;
            }
            if (_vr && _dosed && !_timeNoted)
            {
                var tc = Item("TimeCard");
                if (tc != null && tc.held && (tc.transform.position - _patient).magnitude < 0.6f) { _timeNoted = true; Consume(tc, _patient + Vector3.up * 0.2f); Finish(); return; }
            }
            _spo2 = Mathf.Clamp(_spo2 + (_dosed ? 0.5f : -0.2f) * dt, 0f, 98f);
            if (_pat) _pat.distress = _dosed ? 0.1f : Mathf.Clamp01(0.7f + (97f - _spo2) / 40f);
            if (_spo2 < 70f) { _failed = true; Finish(); return; }
            if (mode == Mode.Certification && _t > 120f) { Finish(); return; }
            float hr = 105f + (97f - _spo2) * 1.5f;
            Vitals(dt, hr, string.Format("HR {0:0}   SpO2 {1:0} %   {2}", hr, _spo2, _dosed ? "breathing easier" : "wheezing, face swelling"), !_dosed && _spo2 < 90f);
            int h = !_called ? 0 : !_picked ? 1 : !_capOff ? 5 : !_siteOk ? 2 : !_dosed ? 3 : 4;
            Guide(h, new[] { _called, _picked && _capOff, _siteOk, _dosed, _timeNoted }, new[] { "Called for help", "Auto-injector in hand, safety cap off", "Tip on the outer thigh", string.Format("Held 3 seconds  ({0:0.0} s)", Mathf.Min(3f, _dosed ? 3f : _holdT)), "Dose time noted" },
                _vr ? new[] { "Press X or A, or say \"call for help\".", null, null, null, null, "Grip the cap end with your other hand." } : new[] { "Press [C], or say \"call for help\".", "Aim at an auto-injector on the kit and click.", "Look at the green ring on the thigh and hold [F].", "Keep holding [F].", "Pick up the time card, look at the patient, click.", "Press [Q] to pull the cap." });
        }

        // ---------------------------------------------------------------- obstructed airway
        void Blow() { if (_hitCool > 0 || _resolved) return; _hitCool = 0.35f; First(); if (!_called && _blows == 0) Mistake("send someone to call for help first."); if (_blows >= 5) { Mistake("five back blows are done. Switch to abdominal thrusts."); return; } _blows++; _beep.PlayOneShot(_beepClip); if (_choker) _choker.Hit(); }
        void Thrust()
        {
            if (_hitCool > 0 || _resolved) return; _hitCool = 0.35f; First();
            if (_blows < 5) { Mistake("start with five back blows."); return; }
            _thrusts++; _beep.PlayOneShot(_beepClip); if (_choker) _choker.Hit();
            if (_thrusts >= 5) { _resolved = true; _tResolve = _t; if (_music) _music.Resolve(); if (_choker) _choker.distress = 0f; Good("The object is out. The person is breathing."); }
        }

        void TickChoking(float dt)
        {
            if (_choker) { _blowPt = _choker.Chest; _thrustPt = _choker.Belly; _choker.distress = _resolved ? 0f : 1f; }
            if (_vr && _hitCool <= 0)
                for (int i = 0; i < _hands.Count && i < 2; i++)
                {
                    var p = _hands[i].position; float sp = (p - _hp[i]).magnitude / Mathf.Max(dt, 0.001f); if (sp < 1.1f || sp > 12f) continue;
                    if ((p - _blowPt).magnitude < 0.2f) { Blow(); break; }
                    if ((p - _thrustPt).magnitude < 0.2f) { Thrust(); break; }
                }
            if (_resolved) { Finish(); return; }
            _spo2 = Mathf.Max(0f, _spo2 - 0.3f * dt);
            if (_spo2 < 62f) { _failed = true; Finish(); return; }
            float hr = 110f + (97f - _spo2);
            Vitals(dt, hr, string.Format("SpO2 {0:0} %   cannot speak or cough", _spo2), _spo2 < 88f);
            int h = !_called ? 0 : _blows < 5 ? 1 : 2;
            Guide(h, new[] { _called, _blows >= 5, _thrusts >= 5 }, new[] { "Called for help", string.Format("Back blows  {0} / 5", _blows), string.Format("Abdominal thrusts  {0} / 5", _thrusts) },
                _vr ? new[] { "Press X or A, or say \"call for help\".", "Swing your hand into the upper back of the manikin.", "Pull your hands into the abdomen, just above the navel." } :
                      new[] { "Press [C], or say \"call for help\".", "Aim at the upper back (blue zone) and click five times.", "Aim at the abdomen (yellow zone) and click five times." });
        }

        // ---------------------------------------------------------------- cardiac arrest: call, 30 compressions, AED shock, 30 more
        void ShowAed(bool on, Vector3 from = default(Vector3))
        {
            if (!on) { if (_aedRoot) _aedRoot.SetActive(false); return; }
            if (_aedRoot == null)
            {
                _aedRoot = new GameObject("VITA_AED"); var sh = Shader.Find("Universal Render Pipeline/Lit");
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.transform.SetParent(_aedRoot.transform, false); post.transform.localScale = new Vector3(0.3f, 0.85f, 0.3f); post.transform.localPosition = new Vector3(0, 0.425f, 0);
                var pm = new Material(sh); pm.SetColor("_BaseColor", new Color(0.75f, 0.78f, 0.8f)); post.GetComponent<Renderer>().sharedMaterial = pm;
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.transform.SetParent(_aedRoot.transform, false); box.transform.localScale = new Vector3(0.36f, 0.14f, 0.3f); box.transform.localPosition = new Vector3(0, 0.92f, 0);
                var bm = new Material(sh); bm.SetColor("_BaseColor", new Color(0.1f, 0.72f, 0.25f)); bm.EnableKeyword("_EMISSION"); bm.SetColor("_EmissionColor", new Color(0.02f, 0.25f, 0.06f)); box.GetComponent<Renderer>().sharedMaterial = bm; _aed = box.transform;
                var lg = new GameObject("Label"); lg.transform.SetParent(_aedRoot.transform, false); lg.transform.localPosition = new Vector3(0, 1.2f, 0); var tm = lg.AddComponent<TextMesh>(); var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                tm.font = f; lg.GetComponent<MeshRenderer>().sharedMaterial = f.material; tm.text = "AED"; tm.fontSize = 90; tm.characterSize = 0.022f; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = new Color(0.3f, 1f, 0.45f);
            }
            // beside the bed, on the side the player walks in from, in the first spot that is not inside furniture
            var c = new Vector3(_patient.x, 0, _patient.z); var a = from - c; a.y = 0; a = a.sqrMagnitude > 0.01f ? a.normalized : Vector3.forward; var side = Vector3.Cross(Vector3.up, a); Vector3 pos = c + a * 1.1f + side * 0.8f;
            _aedRoot.SetActive(false);
            foreach (var o in new[] { new Vector2(1.1f, 0.8f), new Vector2(1.1f, -0.8f), new Vector2(1.4f, 0.5f), new Vector2(1.4f, -0.5f), new Vector2(0.4f, 1.1f), new Vector2(0.4f, -1.1f), new Vector2(1.7f, 0f) })
            { var q = c + a * o.x + side * o.y; if (!Physics.CheckBox(q + Vector3.up * 0.6f, new Vector3(0.2f, 0.45f, 0.2f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) { pos = q; break; } }
            _aedRoot.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-a)); _aedRoot.SetActive(true);
        }
        void Compress()
        {
            if (_hitCool > 0 || _resolved) return; _hitCool = 0.22f; First();
            if (!_called && _comp == 0) Mistake("shout for help and send someone for the AED first.");
            if (_aedOn && !_shocked) { Mistake("stand clear while the AED checks the heart."); return; }
            if (_lastCompT >= 0) { float iv = _t - _lastCompT; if (iv < 1.5f) { _rateSum += iv; _rateN++; if (iv >= 0.48f && iv <= 0.62f) _rateIn++; } }
            _lastCompT = _t; if (_shocked) _comp2++; else _comp++; _beep.PlayOneShot(_beepClip, 0.5f); if (_pat) _pat.Hit();
            if (!_shocked && _comp == 30) Good("Thirty compressions. Now switch on the AED.");
            if (_shocked && _comp2 >= 30) { _resolved = true; _tResolve = _t; if (_music) _music.Resolve(); Good("A pulse is back. The patient is breathing."); }
        }
        void AedPress()
        {
            if (_resolved || _aedCool > 0) return; _aedCool = 0.8f; First();
            if (!_aedOn) { _aedOn = true; _aedT = 3f; Good("AED on. It is checking the heart. Stand clear."); }
            else if (_aedT > 0) { if (mode == Mode.Training) { _feedback = "<color=#ffcc22>Wait: the AED is still checking the heart.</color>"; _fbT = 2f; } }
            else if (!_shocked) { _shocked = true; _tShock = _t; _lastCompT = -1; if (_pat) _pat.Hit(); VitaFx.Burst(_cprPt, new Color(0.7f, 0.9f, 1f), 70); Good("Shock delivered. Start compressions again."); }
        }
        void TickCpr(float dt)
        {
            if (_pat) _cprPt = _pat.Chest; _aedCool -= dt; if (_aedOn && _aedT > 0) _aedT -= dt;
            if (_aedRoot) { var lb = _aedRoot.transform.Find("Label"); var hd = Head; if (lb && hd) { var look = lb.position - hd.position; look.y = 0; if (look.sqrMagnitude > 0.01f) lb.rotation = Quaternion.LookRotation(look); } }      // the AED sign always faces the player
            if (_vr)
                for (int i = 0; i < _hands.Count && i < 2; i++)
                {
                    var p = _hands[i].position; var v = (p - _hp[i]) / Mathf.Max(dt, 0.001f); if (v.magnitude > 12f) continue;
                    if ((p - _cprPt).magnitude < 0.26f && v.y < -0.55f) { Compress(); break; }
                    if (_aed && (p - _aed.position).magnitude < 0.2f) { AedPress(); break; }
                }
            if (_resolved) { Finish(); return; }
            if (_t > 300f) { _failed = true; Finish(); return; }
            int h = !_called ? 0 : (!_aedOn && _comp < 30) ? 1 : !_aedOn ? 2 : !_shocked ? 3 : 4; bool pushing = h == 1 || h == 4;
            float rate = _rateN > 0 ? 60f / (_rateSum / _rateN) : 0f;
            // in training the monitor beeps at 110 a minute while you push, so the beep is the rhythm to follow
            Vitals(dt, mode == Mode.Training && pushing ? 110f : _shocked ? 70f : 150f, _shocked ? "Heart rhythm restored   keep pushing" : "No pulse   not breathing", !_shocked);
            Guide(h, new[] { _called, _comp >= 30, _aedOn, _shocked, _comp2 >= 30 },
                new[] { "Called for help", string.Format("Compressions  {0} / 30     rate {1:0} per minute", Mathf.Min(_comp, 30), rate), "AED switched on", "Shock delivered", string.Format("Compressions after the shock  {0} / 30", Mathf.Min(_comp2, 30)) },
                _vr ? new[] { "Press X or A, or say \"call for help\".", "Push down on the centre of the chest with your hands, in time with the beep.", "Touch the green AED box.", _aedT > 0 ? "Stand clear. The AED is checking the heart." : "Touch the AED again to give the shock.", "Push on the chest again, in time with the beep." } :
                      new[] { "Press [C], or say \"call for help\".", "Aim at the centre of the chest and click in time with the beep.", "Aim at the green AED box and click.", _aedT > 0 ? "Stand clear. The AED is checking the heart." : "Click the AED again to give the shock.", "Click the chest again, in time with the beep." });
        }

        // ---------------------------------------------------------------- shared output
        void Vitals(float dt, float hr, string line, bool alarm)
        {
            _beepT -= dt; if (_beepT <= 0) { _beepT = 60f / hr; _beep.PlayOneShot(_beepClip, 0.6f); }
            if (mode == Mode.Training) { if (alarm && !_alarm.isPlaying) _alarm.Play(); else if (!alarm && _alarm.isPlaying) _alarm.Stop(); }
            if (_st.timerText) _st.timerText.text = Clock(_t);
            string ph = _music ? _music.Phase : ""; _vitals = Clock(_t) + "   " + line + (ph == "" ? "" : "   <color=#" + (ph == "CRITICAL" ? "ff4433" : ph == "WARNING" ? "ffcc22" : "33ff66") + ">" + ph + "</color>");
        }
        string _vitals = "";

        void Guide(int hint, bool[] done, string[] labels, string[] how)
        {
            if (mode == Mode.Certification) { _hintPos = null; VitaFx.Beacon(null); _hud.text = "<color=#ff4433>CERTIFICATION</color>  " + _vitals; return; }
            _hintPos = HintPos(hint); VitaFx.Beacon(_hintPos, hint);
            if (hint != _hint) { _hint = hint; Say(scn + "_" + hint); }
            string step = Hints[(int)scn][Mathf.Min(hint, Hints[(int)scn].Length - 1)];
            _hud.text = "<color=#33ff66>TRAINING</color>  " + _vitals + "\n<b><color=#" + ColorUtility.ToHtmlStringRGB(VitaFx.StepColor(hint)) + ">" + step + "</color></b>" + (how != null && hint < how.Length && how[hint] != null ? "\n<size=24>" + how[hint] + "</size>" : "") + (_fbT > 0 ? "\n" + _feedback : "");
            if (_st.dashText)
            {
                var sb = new System.Text.StringBuilder("<color=#33ff66><b>TRAINING MODE  ·  " + scn.ToString().ToUpper() + "</b></color>\n");
                for (int i = 0; i < labels.Length; i++) sb.Append(done[i] ? "<color=#33ff66>[x]</color> " : "[  ] ").Append(labels[i]).Append('\n');
                sb.Append("Mistakes: ").Append(_mistakes); if (_fbT > 0) sb.Append('\n').Append(_feedback);
                _st.dashText.text = sb.ToString();
            }
        }

        static string Clock(float s) { return s < 0 ? "--:--" : string.Format("{0:00}:{1:00}", (int)(s / 60), (int)(s % 60)); }

        void Finish()
        {
            _alarm.Stop(); _running = false; int acc; string tech; float limit; _hintPos = null; VitaFx.Beacon(null); if (_failed && _music) _music.Fail();
            if (scn == Scn.Hemorrhage)
            {
                bool place = _applied && _cmAbove >= 5f && _cmAbove <= 8f; limit = 120f;
                acc = (_gloves ? 15 : 0) + (_pressDone ? 20 : 0) + (place ? 25 : (_applied ? 10 : 0)) + (_resolved ? 25 : 0) + (_timeNoted ? 15 : 0);
                string cls = _loss < 750f ? "I" : _loss < 1500f ? "II" : _loss < 2000f ? "III" : "IV";
                tech = "Tourniquet placement  " + (_applied ? string.Format("{0:0.0} cm above wound  {1}", _cmAbove, place ? "PASS" : "FAIL") : "not applied") +
                       string.Format("\nTightness  {0:0} %     Time written  {1}\nEstimated blood loss  {2:0} mL     Hemorrhage class  {3}", _tight * 100f, _timeNoted ? "YES" : "NO", _loss, cls);
            }
            else if (scn == Scn.Anaphylaxis)
            {
                limit = 90f; acc = (_called ? 20 : 0) + (_picked ? 5 : 0) + (_capOff ? 5 : 0) + (_siteOk ? 30 : 0) + (_dosed ? 25 : 0) + (_timeNoted ? 15 : 0);
                tech = "Called for help  " + YN(_called) + "     Injection site  " + (_siteOk ? "OUTER THIGH" : "--") + "\nHeld 3 seconds  " + YN(_dosed) + "     Dose time noted  " + YN(_timeNoted) + string.Format("\nLowest SpO2 reached  {0:0} %", _spo2);
            }
            else if (scn == Scn.CPR)
            {
                limit = 150f; float rate = _rateN > 0 ? 60f / (_rateSum / _rateN) : 0f, onBeat = _rateN > 0 ? _rateIn / (float)_rateN : 0f;
                acc = (_called ? 15 : 0) + Mathf.RoundToInt(20f * Mathf.Min(_comp, 30) / 30f) + (_aedOn ? 10 : 0) + (_shocked ? 20 : 0) + Mathf.RoundToInt(20f * Mathf.Min(_comp2, 30) / 30f) + Mathf.RoundToInt(15f * onBeat);
                tech = "Called for help  " + YN(_called) + "     AED switched on  " + YN(_aedOn) + "     Shock delivered  " + (_shocked ? "at " + Clock(_tShock) : "NO") +
                       string.Format("\nChest compressions  {0}     Average rate  {1:0} per minute  (target 100 to 120)\nCompressions on the beat  {2:0} %", _comp + _comp2, rate, onBeat * 100f);
            }
            else
            {
                limit = 60f; acc = (_called ? 20 : 0) + _blows * 8 + _thrusts * 8;
                tech = "Called for help  " + YN(_called) + string.Format("\nBack blows  {0} / 5     Abdominal thrusts  {1} / 5\nSpO2 at the end  {2:0} %", _blows, _thrusts, _spo2);
            }
            acc = Mathf.Clamp(acc - 5 * _mistakes, 0, 100);
            bool pass = !_failed && _resolved && acc >= 80 && _t <= limit;
            int stars = !_resolved || _failed ? 0 : (acc >= 90 && _t <= limit ? 3 : acc >= 75 ? 2 : 1); if (stars > 0) { Award(stars * 150, stars + " star finish"); VitaFx.Burst(Head.position + Head.forward * 1.2f, new Color(1f, 0.85f, 0.2f), 60 * stars); }
            float eff = _resolved ? Mathf.Clamp01(limit / Mathf.Max(_tResolve, 1f) * 0.5f) * 100f : 0f;
            string res = _failed ? "<color=#ff4433>PATIENT LOST</color>" : mode == Mode.Training ? (_resolved ? "<color=#33ff66>PRACTICE COMPLETE</color>" : "<color=#ffcc22>TRY AGAIN</color>") : (pass ? "<color=#33ff66>CERTIFIED</color>" : "<color=#ff4433>NOT YET CERTIFIED</color>");
            if (_st.dashText)
                _st.dashText.text = "<b>PERFORMANCE ANALYTICS</b>   " + scn.ToString().ToUpper() + "  ·  " + (mode == Mode.Training ? "TRAINING" : "CERTIFICATION") + "\n" +
                    "<color=#22ddff>TECHNICAL PROFICIENCY</color>\n" + string.Format("Accuracy score  {0} %     Mistakes made  {1}\n", acc, _mistakes) + tech + "\n" +
                    "<color=#22ddff>RESPONSE EFFICIENCY</color>\n" + "Time to first action  " + Clock(_tFirst) + "     Time to control  " + Clock(_tResolve) + "\n" +
                    string.Format("Completion time  {0}  (target {1})     Efficiency  {2:0} %\n", Clock(_t), Clock(limit), eff) + "<size=76><b>" + res + "</b></size>   <size=60><color=#ffdd33>" + new string('\u2605', stars) + "</color><color=#555555>" + new string('\u2605', 3 - stars) + "</color></size>\n" + string.Format("Score {0:n0}     Rank: {1}  ({2:n0} XP)", _runScore, Rank(_xp), _xp);
            if (_st.buttons) _st.buttons.SetActive(true);
            try { File.AppendAllText(HistoryPath, string.Format("{0},{1},{2},{3},{4},{5:0.0},{6:0.0},{7}\n", DateTime.Now.ToString("s"), mode, scn, acc, _mistakes, _tResolve, _t, pass ? 1 : 0)); } catch { }
            _beep.PlayOneShot(pass || (mode == Mode.Training && _resolved) ? _chime : _buzz); Say(_failed ? "result_fail" : (pass || (mode == Mode.Training && _resolved) ? "result_pass" : "result_retry"));
            if (VitaStory.I) VitaStory.I.OnRun(_lastMode, scn, _resolved && !_failed, pass);
            VitaWin.RunEnded(_resolved && !_failed, pass); if (_shift != null) { _shiftT = 12f; if (_resolved && !_failed) _shiftSaved++; }
            mode = Mode.Results; RefreshDebrief();
        }
        static string YN(bool b) { return b ? "YES" : "NO"; }
        static string HistoryPath { get { return Path.Combine(Application.persistentDataPath, "vita_results.csv"); } }

        // debrief room wall: skill breakdown across every saved run
        void RefreshDebrief()
        {
            if (_debrief == null) return;
            var sb = new System.Text.StringBuilder("<size=84><b>PERFORMANCE ANALYTICS  ·  DEBRIEF</b></size>\n<color=#22ddff>SKILL BREAKDOWN</color>      runs    best accuracy    fastest control    certified\n");
            string[] lines = File.Exists(HistoryPath) ? File.ReadAllLines(HistoryPath) : new string[0];
            foreach (Scn s in Enum.GetValues(typeof(Scn)))
            {
                int n = 0, best = 0, cert = 0, certN = 0; float fast = -1;
                foreach (var l in lines)
                {
                    var c = l.Split(','); if (c.Length < 8 || c[2] != s.ToString()) continue; n++;
                    int a; if (int.TryParse(c[3], out a)) best = Mathf.Max(best, a);
                    float tr; if (float.TryParse(c[5], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tr) && tr > 0 && (fast < 0 || tr < fast)) fast = tr;
                    if (c[1] == "Certification") { certN++; if (c[7].Trim() == "1") cert++; }
                }
                sb.AppendFormat("{0,-14}      {1,3}        {2,3} %              {3}              {4} / {5}\n", s, n, best, Clock(fast), cert, certN);
            }
            sb.Append("<color=#22ddff>LAST RUNS</color>\n");
            for (int i = Mathf.Max(0, lines.Length - 6); i < lines.Length; i++)
            {
                var c = lines[i].Split(','); if (c.Length < 8) continue;
                sb.AppendFormat("{0}   {1}  {2}   accuracy {3} %   mistakes {4}   time {5}   {6}\n", c[0].Replace('T', ' '), c[1], c[2], c[3], c[4], c[6], c[7].Trim() == "1" ? "<color=#33ff66>PASS</color>" : "--");
            }
            if (lines.Length == 0) sb.Append("No runs yet. Finish a scenario and the results appear here.\n");
            if (VitaRooms.I != null) sb.Append("<color=#22ddff>").Append(VitaRooms.I.Summary).Append("</color>\n");
            _debrief.text = sb.ToString();
        }

        // ---------------------------------------------------------------- automated play-test (editor launched with -vitaTest): runs all three scenarios and saves screenshots
        Vector3? _testHand; bool _testTwist, _autoQuit, _autoRunning;
        System.Collections.IEnumerator Shot(string name, Vector3 feet, Vector3 look)
        {
            _desk.TeleportTo(feet, 0); yield return null; _desk.Look(look); yield return new WaitForSeconds(0.4f);
            yield return new WaitForEndOfFrame(); Grab(name); yield return new WaitForSeconds(0.2f);
        }
        void Grab(string name)
        {
            Directory.CreateDirectory("Logs/shots"); var cam = _desk.cam; var rt = new RenderTexture(1600, 900, 24); var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            cam.targetTexture = prev; RenderTexture.active = null; File.WriteAllBytes("Logs/shots/" + name + ".png", tex.EncodeToPNG()); Destroy(rt); Destroy(tex);
        }
        Vector3 Toward(Vector3 from, Vector3 to, float dist) { var d = to - from; d.y = 0; return new Vector3(from.x, 0, from.z) + d.normalized * dist; }
        System.Collections.IEnumerator DashShot(string name)
        {
            var c = _st.dashText.transform.parent; var feet = c.position - c.forward * 1.9f; feet.y = 0;
            yield return Shot(name, feet, c.position);
        }
        System.Collections.IEnumerator AutoTest()
        {
            _autoRunning = true; var log = new System.Text.StringBuilder(); var sp = Find("SPAWN_Menu").position; int xp0 = PlayerPrefs.GetInt("vita_xp", 0); string keep = File.Exists(HistoryPath) ? File.ReadAllText(HistoryPath) : null;
            yield return new WaitForSeconds(2f);
            yield return Shot("01_menu", sp, _menu.transform.position);
            foreach (var nn in new[] { "NPC_Nurse_Station_A", "NPC_Sim_Instructor", "NPC_Paramedic", "NPC_Visitor_A" })
            {
                var g = GameObject.Find(nn); if (g == null) continue; var npc = g.GetComponent<VitaNPC>(); var dir = (npc.lookAt - npc.standPos).normalized;
                yield return Shot("00_" + nn, npc.standPos + dir * 1.9f + Vector3.Cross(Vector3.up, dir) * 0.5f, npc.standPos + Vector3.up * 1.35f);
            }
            foreach (var m in new[] { Mode.Training, Mode.Certification })
            {
                // hemorrhage
                Begin(m, Scn.Hemorrhage); yield return new WaitForSeconds(0.5f);
                var root = _st.root.position; var stand = Toward(_wound.position, sp, 1.3f); if ((stand - root).magnitude > 3f) stand = root + Vector3.right * 1.2f;
                yield return Shot("02_hemo_" + m + "_arrive", Toward(root, Head.position, 3.0f), root + Vector3.up);
                yield return Shot("03_hemo_" + m + "_patient", stand, _wound.position);
                _running = true; OnGrab(Item("Gloves")); _testHand = _wound.position; yield return new WaitForSeconds(3.3f); _testHand = null; _loss += 500f; yield return new WaitForSeconds(0.5f);
                yield return Shot("03b_hemo_" + m + "_wound", Toward(_wound.position, sp, 0.8f), _wound.position); _loss -= 500f;
                Apply(Item("Tourniquet"), 0.065f); _testTwist = true; yield return new WaitForSeconds(3.2f); _testTwist = false;
                yield return Shot("04_hemo_" + m + "_tourniquet", stand, _wound.position);
                _timeNoted = true; Consume(Item("TimeMarker"), _tqItem.transform.position + Vector3.up * 0.03f); Finish();
                yield return DashShot("05_hemo_" + m + "_dashboard"); log.AppendLine(_st.dashText.text).AppendLine();
                // anaphylaxis
                Begin(m, Scn.Anaphylaxis); yield return new WaitForSeconds(0.5f);
                yield return Shot("06_ana_" + m + "_room", Toward(_st.root.position, Head.position, 3.2f), _patient);
                _running = true; _called = true; var inj = Item("AutoInjector"); inj.held = true; OnGrab(inj); _capOff = true; _testHand = _site.position; yield return new WaitForSeconds(3.3f); _testHand = null; inj.held = false;
                yield return Shot("07_ana_" + m + "_dose", Toward(_site.position, Head.position, 1.2f), _site.position);
                _timeNoted = true; Finish();
                yield return DashShot("08_ana_" + m + "_dashboard"); log.AppendLine(_st.dashText.text).AppendLine();
                // choking
                Begin(m, Scn.Choking); yield return new WaitForSeconds(0.5f);
                _desk.TeleportTo(Toward(_blowPt, Head.position, 1.4f), 0); yield return new WaitForSeconds(0.3f);
                _running = true; _called = true; for (int i = 0; i < 5; i++) { Blow(); yield return new WaitForSeconds(0.45f); }
                yield return Shot("09_choke_" + m + "_manikin", Toward(_blowPt, Head.position, 1.5f), _thrustPt);
                for (int i = 0; i < 5; i++) { Thrust(); yield return new WaitForSeconds(0.45f); }
                yield return new WaitForSeconds(0.3f);
                yield return DashShot("10_choke_" + m + "_dashboard"); log.AppendLine(_st.dashText.text).AppendLine();
                // cardiac arrest
                Begin(m, Scn.CPR); yield return new WaitForSeconds(0.5f);
                _desk.TeleportTo(Toward(_cprPt, Head.position, 1.5f), 0); yield return new WaitForSeconds(0.3f); _desk.Look(_cprPt);
                _running = true; _called = true; for (int i = 0; i < 30; i++) { Compress(); yield return new WaitForSeconds(0.55f); }
                yield return Shot("12_cpr_" + m + "_compressions", Toward(_cprPt, Head.position, 1.6f), _aed ? _aed.position : _cprPt);
                AedPress(); yield return new WaitForSeconds(3.3f); AedPress(); yield return new WaitForSeconds(0.9f);
                for (int i = 0; i < 30; i++) { Compress(); yield return new WaitForSeconds(0.55f); }
                yield return new WaitForSeconds(0.3f);
                yield return DashShot("13_cpr_" + m + "_dashboard"); log.AppendLine(_st.dashText.text).AppendLine();
            }
            GoDebrief(); yield return new WaitForSeconds(0.6f); _desk.Look(_debrief.transform.parent.position); yield return null; Grab("11_debrief"); yield return new WaitForSeconds(0.6f);
            log.AppendLine(_debrief.text);
            File.WriteAllText("Logs/vita_playtest.txt", log.ToString());
            if (keep != null) File.WriteAllText(HistoryPath, keep); else if (File.Exists(HistoryPath)) File.Delete(HistoryPath);
            PlayerPrefs.SetInt("vita_xp", xp0); PlayerPrefs.Save();
            _autoRunning = false;
#if UNITY_EDITOR
            if (_autoQuit) UnityEditor.EditorApplication.Exit(0);
#endif
            GoMenu();
        }
    }
}
