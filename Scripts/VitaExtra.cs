// VITA Medical Center: the green guide arrow, the headset wrist pad, and LAN multiplayer presence.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Profiling;

namespace Vita
{
    // Green arrow at the bottom of the screen: points to the nearest person or room job that still needs you, with the distance. J hides or shows it.
    public class VitaGuide : MonoBehaviour
    {
        RectTransform _root, _arrow; Text _label; bool _on = true; float _scan; VitaRooms.Room _target;
        public static void Create(VitaGame g)
        {
            if (VitaUi.Top == null) return; var v = new GameObject("VITA_Guide").AddComponent<VitaGuide>(); Color green = new Color(0.25f, 1f, 0.5f);
            v._root = VitaUi.Box(VitaUi.Top.transform, "Guide", Vector2.zero, new Vector2(700, 70)); VitaUi.Corner(v._root, new Vector2(0.5f, 1f), new Vector2(0, -38));
            v._arrow = VitaUi.Box(v._root, "Arrow", new Vector2(-300, 35), new Vector2(60, 60)); v._arrow.anchorMin = v._arrow.anchorMax = new Vector2(0.5f, 0.5f); v._arrow.anchoredPosition = new Vector2(-300, 0);
            var a = VitaUi.Img(v._arrow, new Vector2(-9, 4), new Vector2(8, 34), green); a.rectTransform.localRotation = Quaternion.Euler(0, 0, -35f); var b = VitaUi.Img(v._arrow, new Vector2(9, 4), new Vector2(8, 34), green); b.rectTransform.localRotation = Quaternion.Euler(0, 0, 35f);
            v._label = VitaUi.Txt(v._root, new Vector2(40, 0), new Vector2(560, 60), 25, green, TextAnchor.MiddleLeft, true); VitaUi.Shadow(v._label);
        }
        void Update()
        {
            var kb = Keyboard.current; var head = VitaGame.Head; var rooms = VitaRooms.I; if (_root == null) return;
            if (kb != null && kb.jKey.wasPressedThisFrame && !VitaGame.Busy) { _on = !_on; VitaUi.Toast(_on ? "Guide arrow on." : "Guide arrow off.  J: show it again.", 2f); }
            bool show = _on && head != null && rooms != null && !VitaGame.IntroOn && VitaGame.I != null && !VitaGame.I.Running && !VitaGame.MenuClean;
            if (show) { _scan -= Time.deltaTime; if (_scan <= 0f) { _scan = 0.5f; _target = null; float best = 1e9f; foreach (var r in rooms.rooms) { if (r.task == null || r.done || r.marker == null) continue; float d = (r.marker.position - head.position).sqrMagnitude; if (d < best) { best = d; _target = r; } } } }
            show &= _target != null; if (_root.gameObject.activeSelf != show) _root.gameObject.SetActive(show); if (!show) return;
            var to = _target.marker.position - head.position; float up = to.y; to.y = 0; var f = head.forward; f.y = 0; float ang = Vector3.SignedAngle(f, to, Vector3.up);
            _arrow.localRotation = Quaternion.Euler(0, 0, -ang); _label.text = (_target.stage == 0 ? "Someone needs you:  " : "Room job:  ") + _target.n + "   " + Mathf.RoundToInt(to.magnitude) + " m" + (Mathf.Abs(up) > 2.5f ? (up > 0 ? "  (upstairs)" : "  (downstairs)") : "");
        }
    }

    // Headset only: click the LEFT thumbstick to open a pad in front of you. It replaces the keyboard shortcuts: next step, teleport to any room, weather, settings, menu.
    public class VitaVrPad : MonoBehaviour
    {
        [Serializable] class RoomRec { public string n; public float x0, y0, x1, y1; }
        [Serializable] class RoomFile { public RoomRec[] rooms; }
        VitaGame _g; GameObject _pad; Text _room; RoomRec[] _rooms; int _idx; bool _prev;
        public static void Create(VitaGame g) { if (!g.IsVr) return; var v = new GameObject("VITA_VrPad").AddComponent<VitaVrPad>(); v._g = g; var ta = Resources.Load<TextAsset>("vita_rooms"); if (ta) v._rooms = JsonUtility.FromJson<RoomFile>(ta.text).rooms; }
        void Build()
        {
            var h = VitaGame.Head; _pad = _g.WorldCanvas("VITA_VrPad_Canvas", new Vector2(900, 1000), h.position, h.forward); _pad.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.94f);
            _room = _g.Label(_pad.transform, 40, TextAnchor.UpperCenter, Color.white, new Vector2(30, 30)); Color c = new Color(0.12f, 0.24f, 0.42f), gr = new Color(0.08f, 0.42f, 0.2f);
            _g.Btn(_pad.transform, "WHAT DO I DO NEXT?", new Vector2(0, 250), new Vector2(820, 130), gr, () => { if (_g.Running && _g.CurMode == Mode.Training) _g.RepeatHint(); else VitaVoices.Assistant(_g.Running ? "assist_cert" : "assist_hello"); });
            _g.Btn(_pad.transform, "< ROOM", new Vector2(-280, 90), new Vector2(260, 120), c, () => Step(-1)); _g.Btn(_pad.transform, "ROOM >", new Vector2(280, 90), new Vector2(260, 120), c, () => Step(1));
            _g.Btn(_pad.transform, "GO", new Vector2(0, 90), new Vector2(260, 120), gr, Go);
            _g.Btn(_pad.transform, "WEATHER", new Vector2(-215, -60), new Vector2(400, 120), c, () => VitaWeather.Step(1)); _g.Btn(_pad.transform, "SETTINGS", new Vector2(215, -60), new Vector2(400, 120), c, VitaSettings.Toggle);
            _g.Btn(_pad.transform, "TRAINING MENU", new Vector2(-215, -210), new Vector2(400, 120), c, () => { _g.ToMenu(); _pad.SetActive(false); }); _g.Btn(_pad.transform, "CLOSE", new Vector2(215, -210), new Vector2(400, 120), new Color(0.3f, 0.3f, 0.34f), () => _pad.SetActive(false));
        }
        void Step(int d) { if (_rooms == null || _rooms.Length == 0) return; _idx = (_idx + d + _rooms.Length) % _rooms.Length; }
        void Go()
        {
            if (_rooms == null || _rooms.Length == 0) return; var r = _rooms[_idx]; Vector3 p; if (!VitaCrowd.TryMap((r.x0 + r.x1) * 0.5f, (r.y0 + r.y1) * 0.5f, out p)) return;
            var st = GameObject.Find("STAND_" + _idx.ToString("00")); var look = st ? st.transform.position : p + Vector3.forward; if (VitaRooms.I != null && _idx < VitaRooms.I.rooms.Count) p = VitaRooms.SafeSpot(VitaRooms.I.rooms[_idx]); _g.TeleportTo(p, look); _pad.SetActive(false);
        }
        void Update()
        {
            var d = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand); bool click = false; if (d.isValid) d.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out click);
            if (click && !_prev && VitaGame.Head != null && !VitaGame.IntroOn)
            {
                VitaVrMenu.Toggle(_g); _prev = click; return;      // clicking the left stick opens the same full headset menu as B
#pragma warning disable 0162
                if (_pad == null) { Build(); VitaUi.OnTop(_pad); } else _pad.SetActive(!_pad.activeSelf);
                if (_pad.activeSelf) { var h = VitaGame.Head; var f = h.forward; f.y = 0; f.Normalize(); _pad.transform.position = h.position + f * 0.95f - Vector3.up * 0.2f; _pad.transform.rotation = Quaternion.LookRotation(f, Vector3.up); }
            }
            _prev = click;
            if (_pad && _pad.activeSelf && _room) _room.text = "<b>VITA PAD</b>\n\n\n\n\n\n\n\n\n\n\n\n\n<size=32>" + (_rooms != null && _rooms.Length > 0 ? "Teleport to:  <color=#ffdd33>" + _rooms[_idx].n + "</color>" : "") + "\nWeather:  " + VitaWeather.ModeName + "</size>";
        }
    }

    // LAN multiplayer presence: everyone on the same network who turns it on sees the others as walking responders with a name tag.
    // It shares position only (ten times a second). It does not sync patients, scores or voice. Off by default; turn it on in Settings or with F6.
    public class VitaNet : MonoBehaviour
    {
        public static bool On; public static int Peers { get { return _i ? _i._peers.Count : 0; } }
        static VitaNet _i; VitaGame _g; UdpClient _udp; string _id, _name; float _send; const int Port = 47777; readonly List<VitaNPC> _src = new List<VitaNPC>();
        class Peer { public VitaBody b; public Vector3 pos, target; public float yaw, seen, ph; public Transform tag; public Text text; }
        readonly Dictionary<string, Peer> _peers = new Dictionary<string, Peer>();

        public static void Create(VitaGame g) { On = false; _i = new GameObject("VITA_Net").AddComponent<VitaNet>(); _i._g = g; _i._id = Guid.NewGuid().ToString("N").Substring(0, 8); _i._name = "Responder " + _i._id.Substring(0, 3).ToUpper(); }
        public static void Toggle()
        {
            if (_i == null) return;
            if (Application.platform == RuntimePlatform.WebGLPlayer) { VitaUi.Toast("Multiplayer needs the downloadable PC version. Browsers cannot open network connections to other players on your network.", 5f); return; }
            if (On) { On = false; try { _i._udp.Close(); } catch (Exception) { } _i._udp = null; foreach (var p in _i._peers.Values) _i.Drop(p); _i._peers.Clear(); VitaUi.Toast("LAN multiplayer off.", 2.5f); return; }
            try
            {
                var u = new UdpClient(); u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); u.EnableBroadcast = true; u.Client.Bind(new IPEndPoint(IPAddress.Any, Port)); u.Client.Blocking = false; _i._udp = u; On = true;
                VitaUi.Toast("LAN multiplayer on.  You are " + _i._name + ".  Others on this network who turn it on will appear.", 5f);
            }
            catch (Exception e) { On = false; VitaUi.Toast("LAN multiplayer could not start: " + e.Message, 5f); }
        }
        void Drop(Peer p) { if (p.b != null && p.b.go) Destroy(p.b.go); if (p.tag) Destroy(p.tag.gameObject); }
        void OnDestroy() { if (_udp != null) try { _udp.Close(); } catch (Exception) { } On = false; }

        Peer Spawn(string name)
        {
            if (_src.Count == 0) foreach (var n in FindObjectsByType<VitaNPC>(FindObjectsSortMode.None)) if (!n.lying && n.act == 0 && !n.name.StartsWith("NPC_Room") && !n.name.Contains("Visitor")) _src.Add(n);
            if (_src.Count == 0) return null; var b = VitaBody.Make(_src[_peers.Count % _src.Count], "Peer_" + name); if (b == null) return null; var p = new Peer { b = b };
            var cg = new GameObject("PeerTag"); var cv = cg.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; var rt = (RectTransform)cg.transform; rt.sizeDelta = new Vector2(600, 100); rt.localScale = Vector3.one * 0.0022f;
            p.text = VitaUi.Txt(cg.transform, Vector2.zero, new Vector2(600, 100), 60, new Color(0.3f, 1f, 0.55f), TextAnchor.MiddleCenter, true); p.text.text = name; p.tag = cg.transform; return p;
        }

        void Update()
        {
            var kb = Keyboard.current; if (kb != null && kb.f6Key.wasPressedThisFrame && !VitaGame.Busy) Toggle();
            if (!On || _udp == null) return; var head = VitaGame.Head; if (head == null) return; var ci = System.Globalization.CultureInfo.InvariantCulture;
            _send -= Time.unscaledDeltaTime;
            if (_send <= 0f)
            {
                _send = 0.1f; var feet = _g.Desk ? _g.Desk.transform.position : new Vector3(head.position.x, head.position.y - 1.6f, head.position.z);
                var data = System.Text.Encoding.UTF8.GetBytes(string.Format(ci, "VITA1|{0}|{1}|{2:0.00}|{3:0.00}|{4:0.00}|{5:0}", _id, _name, feet.x, feet.y, feet.z, head.eulerAngles.y));
                try { _udp.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, Port)); } catch (Exception) { }
            }
            for (int guard = 0; guard < 64; guard++)
            {
                byte[] d; try { if (_udp.Available <= 0) break; IPEndPoint ep = null; d = _udp.Receive(ref ep); } catch (Exception) { break; }
                var s = System.Text.Encoding.UTF8.GetString(d).Split('|'); if (s.Length < 7 || s[0] != "VITA1" || s[1] == _id) continue;
                float x, y, z, yaw; if (!float.TryParse(s[3], System.Globalization.NumberStyles.Float, ci, out x) || !float.TryParse(s[4], System.Globalization.NumberStyles.Float, ci, out y) || !float.TryParse(s[5], System.Globalization.NumberStyles.Float, ci, out z) || !float.TryParse(s[6], System.Globalization.NumberStyles.Float, ci, out yaw)) continue;
                Peer p; if (!_peers.TryGetValue(s[1], out p)) { if (_peers.Count >= 8) continue; p = Spawn(s[2].Length > 24 ? s[2].Substring(0, 24) : s[2]); if (p == null) continue; p.pos = new Vector3(x, y, z); _peers[s[1]] = p; VitaUi.Toast(p.text.text + " joined.", 3f); }
                p.target = new Vector3(x, y, z); p.yaw = yaw; p.seen = Time.unscaledTime;
            }
            List<string> gone = null; foreach (var kv in _peers) if (Time.unscaledTime - kv.Value.seen > 5f) { if (gone == null) gone = new List<string>(); gone.Add(kv.Key); }
            if (gone != null) foreach (var k in gone) { Drop(_peers[k]); _peers.Remove(k); }
        }
        void LateUpdate()
        {
            var head = VitaGame.Head; if (!On || head == null) return; float dt = Time.deltaTime;
            foreach (var p in _peers.Values)
            {
                var before = p.pos; p.pos = Vector3.Lerp(p.pos, p.target, Mathf.Clamp01(dt * 8f)); float sp = (p.pos - before).magnitude / Mathf.Max(dt, 1e-4f); p.ph += dt * (4.5f + 4.5f * sp);
                var F = Quaternion.Euler(0, p.yaw, 0) * Vector3.forward; p.b.Face(F); p.b.Walk(F, p.ph, Mathf.Clamp01(sp / 1.1f)); p.b.Ground(p.pos);
                p.tag.position = p.pos + Vector3.up * 2.05f; var v = p.tag.position - head.position; if (v.sqrMagnitude > 0.01f) p.tag.rotation = Quaternion.LookRotation(v);
            }
        }
    }

    // Every emergency is a short story: who the person is, what happened, and how it ends depending on what you do.
    public class VitaTale : MonoBehaviour
    {
        static VitaTale _i; CanvasGroup _cg; Text _title, _body; float _t, _hold; int _last = -1;
        public static readonly string[] Titles = { "The Skate Park", "The Birthday Cake", "Movie Night", "The Soccer Game" };
        static readonly string[] Intro = {
            "Leo was showing his little sister a new trick at the skate park when he landed on a broken bottle. His friend Sam waved down the ambulance. Leo is on the stretcher now, and his leg is bleeding fast. You are the first one in the room.",
            "Maya had one slice of cake at her cousin's birthday. Nobody knew there were peanuts in the frosting. Her lips are swelling and every breath whistles. Her dad pressed her auto-injector into your hands at the door.",
            "It was movie night in the waiting room. Jordan laughed in the middle of a mouthful of popcorn, then stood up, hands at the throat, and made no sound at all. Everyone is looking at you.",
            "Coach Sam was cheering the winning goal when he grabbed his chest and fell. He is not moving and he is not breathing. A player is running in with the green AED box from the gym wall. Until the heart is beating again, your hands have to do its job." };
        static readonly string[] Good = {
            "The bleeding has stopped. Leo squeezes your hand and asks if his board is okay. Sam is in the hallway holding it, and both of his thumbs are up.",
            "Maya's breathing is quiet and easy again. She wants to know if there is any cake left. Her dad laughs for the first time today: there is, and this one has no peanuts.",
            "The popcorn flies out. Jordan coughs, breathes, and starts laughing all over again. Next movie night, Jordan says, it is going to be soup.",
            "The AED says the heart is beating again. Coach Sam opens his eyes and asks who won. The whole team answers at once: you did, Coach." };
        static readonly string[] Bad = {
            "The trauma team steps in and takes over. Leo will need surgery, but he is in good hands. Remember the order next time: press hard first, then the tourniquet, high and tight.",
            "The team gives Maya her medicine and her breathing settles. With allergies every second counts: call for help, then the injector into the outer thigh and hold.",
            "The team clears Jordan's airway. Next time go straight to it: five firm back blows, five thrusts, and keep going until it is out.",
            "The team takes over the compressions. Remember for next time: call for help, push hard and fast in the centre of the chest, and use the AED as soon as it arrives." };

        public static void Create(VitaGame g)
        {
            _i = null; if (VitaUi.Top == null) return; _i = new GameObject("VITA_Tale").AddComponent<VitaTale>();
            var bg = VitaUi.Img(VitaUi.Top.transform, Vector2.zero, new Vector2(1180, 210), new Color(0.05f, 0.08f, 0.16f, 0.94f)); VitaUi.Corner(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -112)); _i._cg = bg.gameObject.AddComponent<CanvasGroup>(); _i._cg.alpha = 0f; _i._cg.blocksRaycasts = false;
            VitaUi.Img(bg.transform, new Vector2(-566, 0), new Vector2(14, 170), new Color(1f, 0.82f, 0.25f));
            _i._title = VitaUi.Txt(bg.transform, new Vector2(10, 74), new Vector2(1090, 44), 30, new Color(1f, 0.86f, 0.3f), TextAnchor.MiddleLeft, true); _i._body = VitaUi.Txt(bg.transform, new Vector2(10, -22), new Vector2(1090, 140), 25, Color.white, TextAnchor.UpperLeft);
        }
        void Show(string title, string body, float sec) { _title.text = title; _body.text = body; _hold = sec; _t = 0f; }
        public static void Begin(Mode m, Scn s) { if (_i == null) return; int k = (int)s; _i._last = k; _i.Show("STORY:  " + Titles[k] + (m == Mode.Certification ? "     <color=#ff7766>Certification. No hints.</color>" : ""), Intro[k], m == Mode.Certification ? 9f : 14f); }
        public static void End(bool good) { if (_i == null || _i._last < 0) return; int k = _i._last; _i.Show("STORY:  " + Titles[k] + (good ? "     <color=#55ff88>a good ending</color>" : "     <color=#ffbb55>to be continued</color>"), good ? Good[k] : Bad[k], 12f); }
        void Update()
        {
            if (_cg == null) return; if (_hold > 0f) { _t += Time.deltaTime; if (_t > _hold) _hold = 0f; var kb = Keyboard.current; if (kb != null && kb.f2Key.wasPressedThisFrame) _hold = 0f; }
            else { var kb = Keyboard.current; if (kb != null && kb.f2Key.wasPressedThisFrame && _last >= 0 && !VitaGame.Busy) { _hold = 10f; _t = 0f; } }
            _cg.alpha = Mathf.MoveTowards(_cg.alpha, _hold > 0f && !VitaGame.IntroOn ? 1f : 0f, Time.deltaTime * 3f); _cg.transform.localScale = Vector3.one * (0.96f + 0.04f * _cg.alpha);
        }
    }

    // Graphics quality and performance. Four presets (Low, Medium, High, Ultra) trade looks for frame rate: particle density, shadow distance,
    // anti-aliasing, render scale, bloom and how far away trees are animated. A headset starts on Medium, the desktop on High. If the frame rate
    // stays too low the game steps down a preset by itself. F3 shows a live performance panel (frame rate, frame time, draw calls, triangles,
    // particles, memory, errors) and every error the game logs is written to Logs/vita_errors.txt. F4 or Settings > Graphics changes the preset.
    public class VitaQuality : MonoBehaviour
    {
        public static int Level = 2; public static float Fx = 1f, TreeDist = 170f; public static readonly string[] Names = { "Low", "Medium", "High", "Ultra" };
        static readonly float[] FxMul = { 0.2f, 0.5f, 1f, 1.3f }, Shadow = { 0f, 25f, 45f, 70f }, Scale = { 0.8f, 1f, 1f, 1.15f }, EyeScale = { 0.8f, 0.95f, 1.05f, 1.2f }, Trees = { 60f, 110f, 170f, 220f }; static readonly int[] Msaa = { 1, 2, 4, 4 };
        static VitaQuality _i; VitaGame _g; static readonly List<KeyValuePair<ParticleSystem, float>> _fixed = new List<KeyValuePair<ParticleSystem, float>>();
        Text _panel; bool _show; float _acc, _accT, _fps = 60f, _worst, _lowT, _scanT; int _frames, _errors, _particles, _systems; string _lastError = ""; float _shadow0 = -1f, _scale0; int _msaa0; UniversalRenderPipelineAsset _urp; Bloom _bloom; Vignette _vig; float _bloom0 = 0.3f;
        ProfilerRecorder _draws, _batches, _tris, _mem, _gfx; readonly FrameTiming[] _ft = new FrameTiming[1];
        public static string Name { get { return Names[Mathf.Clamp(Level, 0, 3)]; } } public static float Fps { get { return _i ? _i._fps : 0f; } } public static int Particles { get { return _i ? _i._particles : 0; } } public static int Errors { get { return _i ? _i._errors : 0; } }
        public static void Register(ParticleSystem ps, float rate) { if (ps == null || rate <= 0f) return; _fixed.Add(new KeyValuePair<ParticleSystem, float>(ps, rate)); var em = ps.emission; em.rateOverTime = rate * Fx; }
        public static void Create(VitaGame g)
        {
            _fixed.Clear(); _cap0.Clear(); _hidden.Clear(); _i = new GameObject("VITA_Quality").AddComponent<VitaQuality>(); _i._g = g; Level = Mathf.Clamp(PlayerPrefs.GetInt("vita_quality", g.IsVr ? 0 : Application.platform == RuntimePlatform.WebGLPlayer ? 1 : 2), 0, 3);
            _i._urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (_i._urp) { _i._shadow0 = _i._urp.shadowDistance; _i._scale0 = _i._urp.renderScale; _i._msaa0 = _i._urp.msaaSampleCount; }
            var vol = FindFirstObjectByType<Volume>(); if (vol && vol.sharedProfile) { var prof = vol.profile; prof.TryGet(out _i._bloom); prof.TryGet(out _i._vig); if (_i._bloom) _i._bloom0 = _i._bloom.intensity.value; }      // a private copy of the profile, so nothing is saved back into the project
            _i._draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); _i._batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"); _i._tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _i._mem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory"); _i._gfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            Application.logMessageReceived += _i.OnLog; try { System.IO.File.WriteAllText("Logs/vita_errors.txt", "VITA error log, started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n"); } catch (Exception) { }
            var go = new GameObject("PerfPanel"); go.transform.SetParent((VitaUi.Top ? VitaUi.Top.transform : g.HudCanvas.transform), false); var bg = go.AddComponent<Image>(); bg.color = new Color(0f, 0.03f, 0.06f, 0.82f); bg.raycastTarget = false; var rt = bg.rectTransform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-16, -150); rt.sizeDelta = new Vector2(430, 300);
            var tg = new GameObject("Text"); tg.transform.SetParent(go.transform, false); _i._panel = tg.AddComponent<Text>(); _i._panel.font = g.UiFont; _i._panel.fontSize = 20; _i._panel.color = Color.white; _i._panel.supportRichText = true; _i._panel.raycastTarget = false; var tr = _i._panel.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(14, 10); tr.offsetMax = new Vector2(-10, -10); go.SetActive(false);
            Apply();
        }
        void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return; _errors++; _lastError = msg.Length > 60 ? msg.Substring(0, 60) : msg;
            if (_errors <= 200) try { System.IO.File.AppendAllText("Logs/vita_errors.txt", DateTime.Now.ToString("HH:mm:ss") + "  " + type + ": " + msg + "\n" + (stack != null && stack.Length > 400 ? stack.Substring(0, 400) : stack) + "\n"); } catch (Exception) { }
        }
        void OnDestroy()
        {
            Application.logMessageReceived -= OnLog; _draws.Dispose(); _batches.Dispose(); _tris.Dispose(); _mem.Dispose(); _gfx.Dispose();
            if (_urp && _shadow0 >= 0f) { _urp.shadowDistance = _shadow0; _urp.renderScale = _scale0; _urp.msaaSampleCount = _msaa0; }      // put the project's own render settings back
        }
        public static void Set(int level, bool save = true) { Level = Mathf.Clamp(level, 0, 3); if (save) { PlayerPrefs.SetInt("vita_quality", Level); PlayerPrefs.Save(); } Apply(); }
        public static void Cycle(int dir) { Set((Level + (dir < 0 ? 3 : 1)) % 4); VitaUi.Toast("<color=#9fd0ff><b>Graphics: " + Name + "</b></color>", 3f); }
        // Particles are the biggest frame-rate cost outdoors (measured: 42 fps with them, 78 without), so the lower presets cap how many each effect may show.
        // First-aid effects (blood, bursts) are left alone. New effects are picked up every few seconds.
        static readonly float[] CapMul = { 0.12f, 0.35f, 1f, 1f }; static readonly Dictionary<ParticleSystem, int> _cap0 = new Dictionary<ParticleSystem, int>(); float _capT; static readonly HashSet<ParticleSystemRenderer> _hidden = new HashSet<ParticleSystemRenderer>();
        static void Cap()
        {
            float c = CapMul[Mathf.Clamp(Level, 0, 3)];
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (ps == null) continue; int m0; var main = ps.main; if (!_cap0.TryGetValue(ps, out m0)) { string n = ps.transform.root.name; if (n.Contains("Blood") || n.Contains("VITA_Fx") || n.StartsWith("Strike")) continue; m0 = main.maxParticles; _cap0[ps] = m0; }
                int want = Mathf.Max(8, Mathf.RoundToInt(m0 * c)); if (main.maxParticles != want) main.maxParticles = want;
                // Low hides decorative particles altogether (measured: about 52 fps with them, 84 without). That is the headset default.
                var pr = ps.GetComponent<ParticleSystemRenderer>(); if (pr != null && !ps.name.StartsWith("Fountain")) { if (Level == 0) { if (pr.enabled) { pr.enabled = false; _hidden.Add(pr); } } else if (_hidden.Remove(pr)) pr.enabled = true; }
            }
        }
        static void Apply()
        {
            Fx = FxMul[Level]; TreeDist = Trees[Level]; VitaSettings.Effects = Level >= 1; if (_i == null) return;
            if (_i._urp) { _i._urp.shadowDistance = Shadow[Level]; _i._urp.msaaSampleCount = Msaa[Level]; _i._urp.renderScale = _i._g != null && _i._g.IsVr ? 1f : Scale[Level]; }
            if (_i._g != null && _i._g.IsVr) UnityEngine.XR.XRSettings.eyeTextureResolutionScale = EyeScale[Level];
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) l.shadows = Level == 0 ? LightShadows.None : LightShadows.Soft;
            if (_i._bloom) { _i._bloom.active = Level >= 1; _i._bloom.intensity.Override(Level == 3 ? _i._bloom0 * 1.4f : _i._bloom0); } if (_i._vig) _i._vig.active = Level >= 1;
            QualitySettings.lodBias = Level == 0 ? 0.6f : Level == 1 ? 1f : Level == 2 ? 1.5f : 2f;
            Cap();
            for (int k = _fixed.Count - 1; k >= 0; k--) { var ps = _fixed[k].Key; if (ps == null) { _fixed.RemoveAt(k); continue; } var em = ps.emission; em.rateOverTime = _fixed[k].Value * Fx; }
        }
        void Update()
        {
            _capT -= Time.unscaledDeltaTime; if (_capT <= 0f) { _capT = 4f; Cap(); }
            float dt = Time.unscaledDeltaTime; _acc += dt; _frames++; _worst = Mathf.Max(_worst, dt); _accT += dt;
            var kb = Keyboard.current; if (kb != null && !VitaGame.Typing && !VitaTour.Running) { if (kb.f3Key.wasPressedThisFrame) { _show = !_show; _panel.transform.parent.gameObject.SetActive(_show); } if (kb.f4Key.wasPressedThisFrame) Cycle(1); }
            if (_accT < 0.5f) return; _fps = _frames / _acc; float worst = _worst; _acc = 0f; _frames = 0; _accT = 0f; _worst = 0f;
            // step down a preset when the frame rate stays low (below 60 in a headset, below 35 on the desktop) for several seconds
            float floor = _g != null && _g.IsVr ? 60f : 35f; if (_fps < floor && Level > 0 && !VitaTour.Running && !VitaGame.IntroOn && Time.timeSinceLevelLoad > 30f) { _lowT += 0.5f; if (_lowT > 6f) { _lowT = 0f; Set(Level - 1); VitaUi.Toast("<color=#ffcc22><b>Graphics lowered to " + Name + "</b></color> to keep the game smooth.", 5f); } } else _lowT = Mathf.Max(0f, _lowT - 0.25f);
            _scanT -= 0.5f; if (_scanT <= 0f && (_show || VitaTour.Running)) { _scanT = 2f; _particles = 0; _systems = 0; foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) { _particles += ps.particleCount; if (ps.isEmitting) _systems++; } }
            if (!_show) return; FrameTimingManager.CaptureFrameTimings(); double cpu = 0, gpu = 0; if (FrameTimingManager.GetLatestTimings(1, _ft) > 0) { cpu = _ft[0].cpuFrameTime; gpu = _ft[0].gpuFrameTime; }
            string col = _fps >= 72f ? "#33ff66" : _fps >= 45f ? "#ffcc22" : "#ff5544";
            _panel.text = string.Format("<b>PERFORMANCE</b>   graphics: {0}\n<color={1}><size=30><b>{2:0} FPS</b></size></color>   frame {3:0.0} ms   worst {4:0.0} ms\nCPU {5}   GPU {6}\nDraw calls {7:n0}   batches {8:n0}\nTriangles {9:n0}\nParticles {10:n0} in {11} systems\nMemory {12:0} MB   graphics memory {13:0} MB\nErrors {14}{15}\n<size=16><color=#9fd0ff>F3 hide   F4 change graphics</color></size>",
                Name, col, _fps, 1000f / Mathf.Max(1f, _fps), worst * 1000f, cpu > 0 ? cpu.ToString("0.0") + " ms" : "n/a", gpu > 0 ? gpu.ToString("0.0") + " ms" : "n/a", _draws.Valid ? _draws.LastValue : 0, _batches.Valid ? _batches.LastValue : 0, _tris.Valid ? _tris.LastValue : 0, _particles, _systems,
                _mem.Valid ? _mem.LastValue / 1048576f : 0f, _gfx.Valid ? _gfx.LastValue / 1048576f : 0f, _errors, _errors > 0 ? "  <color=#ff7766>" + _lastError + "</color>" : "");
        }
        public static string Snapshot() { if (_i == null) return "n/a"; return string.Format("{0:0} fps, draw calls {1}, triangles {2:n0}, particles {3:n0}, memory {4:0} MB", _i._fps, _i._draws.Valid ? _i._draws.LastValue : 0, _i._tris.Valid ? _i._tris.LastValue : 0, _i._particles, _i._mem.Valid ? _i._mem.LastValue / 1048576f : 0f); }
    }
}
