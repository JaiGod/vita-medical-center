// VITA Medical Center: the building as the game understands it. Directions and the map, the 69 rooms and their jobs, the story chapters,
// small one-shot effects, and the background music.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Vita
{
    // Mini-map, full map, and guidance: a line on the floor to the nearest exit or to a chosen place (uses the baked NavMesh).
    public class VitaNav : MonoBehaviour
    {
        public static VitaNav I; public static bool PanelOpen;
        Camera _map; RawImage _mini; RectTransform _miniRt; Text _panel, _status; LineRenderer _line; NavMeshPath _path; bool _big; float _next; int _target = -1; Vector3 _dest;
        readonly List<KeyValuePair<string, Vector3>> _places = new List<KeyValuePair<string, Vector3>>(); readonly List<int> _exits = new List<int>();
        VitaPlayer _p; Font _font; public System.Func<float, float, Vector3> Map; public bool TeleportOpen; int _page;
        RectTransform _you, _pin; Text _where; Vector3 _camPos; float _mapT; public static string MapState = "not built";

        public static VitaNav Create(VitaPlayer p, Canvas hud, Font font)
        {
            var go = new GameObject("VITA_Nav"); var n = go.AddComponent<VitaNav>(); n._p = p; n._font = font; I = n; n.Build(hud); return n;
        }

        void Build(Canvas hud)
        {
            var m0 = GameObject.Find("SPAWN_Menu"); var m1 = GameObject.Find("SPAWN_Training"); var m2 = GameObject.Find("SPAWN_Certification");
            if (m0 && m1 && m2)
            {
                Vector2 b0 = new Vector2(47.3f, 10.5f), b1 = new Vector2(34.075f, 10.6f) - b0, b2 = new Vector2(123.0f, 31.6f) - b0; Vector3 u0 = m0.transform.position, u1 = m1.transform.position - u0, u2 = m2.transform.position - u0; float det = b1.x * b2.y - b2.x * b1.y;
                System.Func<float, float, Vector3> U = (x, y) => { float dx = x - b0.x, dy = y - b0.y; float a = (dx * b2.y - b2.x * dy) / det, b = (b1.x * dy - dx * b1.y) / det; var q = u0 + u1 * a + u2 * b; q.y = 0; return q; };
                Map = U;
                void Add(string n, float x, float y, bool exit) { if (exit) _exits.Add(_places.Count); _places.Add(new KeyValuePair<string, Vector3>(n, U(x, y))); }
                Add("Main entrance (exit)", 63f, -2.5f, true); Add("Emergency walk-in entrance (exit)", 103.5f, -2.5f, true); Add("Ambulance bay (exit)", 129f, 31.5f, true); Add("West entrance (exit)", -2.5f, 31.5f, true);
                Add("Trauma 1", 119.1f, 34.4f, false); Add("Simulation and Training Center", 47.3f, 10.5f, false); Add("Emergency waiting room", 99f, 8f, false); Add("Parking and cars", 60f, -60f, false); Add("Healing garden", 11f, -32f, false);
            }
            var cg = new GameObject("MapCamera"); _map = cg.AddComponent<Camera>(); _map.orthographic = true; _map.orthographicSize = 16f; _map.nearClipPlane = 0.05f; _map.farClipPlane = 6f; _map.clearFlags = CameraClearFlags.SolidColor; _map.backgroundColor = new Color(0.05f, 0.07f, 0.1f);
            var rt = new RenderTexture(512, 512, 16); _map.targetTexture = rt; _map.depth = -5;
            var mg = new GameObject("MiniMap"); _miniRt = mg.AddComponent<RectTransform>(); _miniRt.SetParent(hud.transform, false); _mini = mg.AddComponent<RawImage>(); _mini.texture = rt; _mini.raycastTarget = false;
            // The map is drawn north-up and does not spin. A yellow arrow shows where you are and which way you face, a green pin shows the place you are being guided to.
            var pin = new GameObject("Pin"); _pin = pin.AddComponent<RectTransform>(); _pin.SetParent(_miniRt, false); _pin.sizeDelta = new Vector2(16, 16); var pi = pin.AddComponent<Image>(); pi.color = new Color(0.2f, 1f, 0.45f); pi.raycastTarget = false; pin.SetActive(false);
            var dot = new GameObject("You"); var dr = dot.AddComponent<RectTransform>(); dr.SetParent(_miniRt, false); dr.sizeDelta = new Vector2(26, 26); var di = dot.AddComponent<Image>(); di.color = new Color(1f, 0.85f, 0.1f); di.sprite = Arrow(); di.raycastTarget = false; _you = dr;
            var nt = MakeText(_miniRt, 22, TextAnchor.UpperCenter); nt.text = "<b>N</b>"; var nr = (RectTransform)nt.transform; nr.anchorMin = nr.anchorMax = new Vector2(0.5f, 1f); nr.pivot = new Vector2(0.5f, 1f); nr.anchoredPosition = new Vector2(0, -4); nr.sizeDelta = new Vector2(60, 30);
            _where = MakeText(_miniRt, 22, TextAnchor.UpperCenter); var wr = (RectTransform)_where.transform; wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 0f); wr.pivot = new Vector2(0.5f, 0f); wr.anchoredPosition = new Vector2(0, 4); wr.sizeDelta = new Vector2(420, 30);
            _panel = MakeText(hud.transform, 28, TextAnchor.UpperLeft); var pr = (RectTransform)_panel.transform; pr.anchorMin = pr.anchorMax = new Vector2(0, 1); pr.pivot = new Vector2(0, 1); pr.anchoredPosition = new Vector2(40, -170); pr.sizeDelta = new Vector2(900, 600);
            _status = MakeText(hud.transform, 28, TextAnchor.UpperCenter); var sr = (RectTransform)_status.transform; sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 1); sr.pivot = new Vector2(0.5f, 1); sr.anchoredPosition = new Vector2(0, -84); sr.sizeDelta = new Vector2(1100, 80);
            var lg = new GameObject("NavLine"); _line = lg.AddComponent<LineRenderer>(); _line.widthMultiplier = 0.2f; _line.positionCount = 0; _line.numCornerVertices = 4;
            var lm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); lm.SetColor("_BaseColor", new Color(0.15f, 1f, 0.4f)); _line.sharedMaterial = lm; _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _path = new NavMeshPath(); Layout();
        }

        static Sprite Arrow()
        {
            int n = 48; var tx = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {   // a pointed arrowhead with a notch at the back, pointing up
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n; float half = 0.42f * (1f - v); bool inside = Mathf.Abs(u) < half && v > 0.06f && !(v < 0.28f && Mathf.Abs(u) < 0.42f * (0.28f - v) / 0.28f * 0.75f);
                px[y * n + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            tx.SetPixels32(px); tx.Apply(); return Sprite.Create(tx, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        public Text MakeText(Transform parent, int size, TextAnchor a)
        {
            var g = new GameObject("NavText"); g.transform.SetParent(parent, false); var t = g.AddComponent<Text>(); t.font = _font; t.fontSize = size; t.alignment = a; t.color = Color.white; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; var o = g.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.9f); o.effectDistance = new Vector2(2, -2); return t;
        }

        void Layout()
        {
            if (_big) { _miniRt.anchorMin = _miniRt.anchorMax = new Vector2(0.5f, 0.5f); _miniRt.pivot = new Vector2(0.5f, 0.5f); _miniRt.anchoredPosition = Vector2.zero; _miniRt.sizeDelta = new Vector2(880, 880); _map.orthographicSize = 75f; _map.farClipPlane = 60f; }
            else { _miniRt.anchorMin = _miniRt.anchorMax = new Vector2(1, 1); _miniRt.pivot = new Vector2(1, 1); _miniRt.anchoredPosition = new Vector2(-30, -30); _miniRt.sizeDelta = new Vector2(280, 280); _map.orthographicSize = 16f; _map.farClipPlane = 6f; }
        }

        List<KeyValuePair<string, System.Func<Vector3>>> _tp;
        // Every teleport destination, each with the action that takes you there. The action returns the spot your feet should land on, so the self-check can verify it.
        public static List<KeyValuePair<string, System.Func<Vector3>>> Destinations()
        {
            var l = new List<KeyValuePair<string, System.Func<Vector3>>>(); var g = VitaGame.I; if (g == null) return l;
            System.Action<string, System.Func<Vector3>> add = (n, f) => l.Add(new KeyValuePair<string, System.Func<Vector3>>(n, f));
            add("Training menu", () => { g.ToMenu(); return VitaGame.Head ? new Vector3(VitaGame.Head.position.x, GameObject.Find("SPAWN_Menu").transform.position.y, VitaGame.Head.position.z) : Vector3.zero; });
            System.Action<string, float, float, float, float> map = (n, x, y, lx, ly) => add(n, () => { Vector3 p, q; if (!VitaCrowd.TryMap(x, y, out p) || !VitaCrowd.TryMap(lx, ly, out q)) throw new System.Exception("map point not found"); g.TeleportTo(p, q); return p; });
            map("Main lobby", 99f, 7.7f, 99f, 12f); map("Front entrance (outside)", 103.7f, -10f, 103.7f, 0f); map("Trauma 1", 119.1f, 34.4f, 119.1f, 37f);
            for (int k = 0; k < Mathf.Min(4, VitaFloors.Count); k++) { int fl = k; add("Level " + (k + 1) + (k == 0 ? "  (ground floor elevator)" : k == 1 ? "  (ward)" : k == 2 ? "  (surgery and ICU)" : "  (children)"), () => { var pad = VitaFloors.Pad(fl); var look = VitaFloors.LookAt(fl); var p = pad + (look - pad).normalized * 2.5f; g.TeleportTo(p, look); return p; }); }
            add("Park, fountain and portals", () => { Vector3 p, q; if (!VitaPacks.PortalView(out p, out q)) throw new System.Exception("park not found"); g.TeleportTo(p, q); return p; });
            if (VitaRooms.I != null) foreach (var r in VitaRooms.I.rooms) { var room = r; add(room.n, () => { var p = VitaRooms.SafeSpot(room); g.TeleportTo(p, p + Vector3.forward); return p; }); }
            return l;
        }
        public void TestRoute(int i) { if (i >= 0 && i < _places.Count) Go(i); }
        void Go(int i) { _target = i; _dest = _places[i].Value; _next = 0; PanelOpen = false; }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null || _p == null) return;
            var pos = VitaCar.Current ? VitaCar.Current.Centre : _p.transform.position; DrawMap(pos);
            if (VitaGame.Busy) return;
            if (kb.tabKey.wasPressedThisFrame) { _big = !_big; Layout(); }
            if (kb.nKey.wasPressedThisFrame) { PanelOpen = !PanelOpen; TeleportOpen = false; }
            if (kb.tKey.wasPressedThisFrame) { TeleportOpen = !TeleportOpen; PanelOpen = TeleportOpen; if (!TeleportOpen) PanelOpen = false; }
            if (kb.xKey.wasPressedThisFrame && _exits.Count > 0)
            {
                int best = _exits[0]; float bd = 1e9f; foreach (var e in _exits) { float d = PathLength(pos, _places[e].Value); if (d < bd) { bd = d; best = e; } }
                Go(best);
            }
            if (kb.backspaceKey.wasPressedThisFrame) { _target = -1; _line.positionCount = 0; }
            if (PanelOpen && !TeleportOpen)
            {
                var sb = new System.Text.StringBuilder("<b>NAVIGATION</b>   pick a number, [N] close\n");
                for (int i = 0; i < _places.Count && i < 9; i++) sb.AppendFormat("[{0}] {1}   {2:0} m\n", i + 1, _places[i].Key, (_places[i].Value - pos).magnitude);
                sb.Append("[X] nearest exit     [T] teleport to any room     [Tab] full map     [Backspace] clear route"); _panel.text = sb.ToString();
                Key[] ks = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
                for (int i = 0; i < _places.Count && i < 9; i++) if (kb[ks[i]].wasPressedThisFrame) Go(i);
            }
            else if (TeleportOpen)
            {
                // one list for every place you can jump to: the named places first, then every room
                if (_tp == null || _tp.Count == 0) _tp = Destinations();
                int pages = Mathf.Max(1, (_tp.Count + 8) / 9); if (kb.pageDownKey.wasPressedThisFrame || kb.rightBracketKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) _page = (_page + 1) % pages; if (kb.pageUpKey.wasPressedThisFrame || kb.leftBracketKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) _page = (_page + pages - 1) % pages;
                var sb = new System.Text.StringBuilder(string.Format("<b>TELEPORT</b>   page {0} / {1}\n<size=22>Number: go there.   Left / Right arrow: change page.   T: close.</size>\n", _page + 1, pages));
                Key[] ks = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
                for (int i = 0; i < 9 && _page * 9 + i < _tp.Count; i++)
                {
                    var it = _tp[_page * 9 + i]; sb.AppendFormat("[{0}] {1}\n", i + 1, it.Key);
                    if (kb[ks[i]].wasPressedThisFrame)
                    {
                        if (VitaCar.Current != null) { VitaUi.Toast("Get out of the car first (G), then teleport.", 3f); }
                        else { it.Value(); TeleportOpen = false; PanelOpen = false; VitaUi.Toast("<color=#9fd0ff>" + it.Key + "</color>", 2f); }
                    }
                }
                _panel.text = sb.ToString();
            }
            else _panel.text = "";
            if (_target >= 0 && Time.time >= _next)
            {
                _next = Time.time + 0.4f; var pts = Route(pos, _dest); _line.positionCount = pts.Length; for (int i = 0; i < pts.Length; i++) _line.SetPosition(i, pts[i] + Vector3.up * 0.06f);
                float len = 0; for (int i = 1; i < pts.Length; i++) len += (pts[i] - pts[i - 1]).magnitude;
                if (len < 2.5f) { _status.text = "<color=#33ff66>Arrived: " + _places[_target].Key + "</color>"; _target = -1; _line.positionCount = 0; }
                else _status.text = "<color=#33ff66>Route to " + _places[_target].Key + string.Format("   {0:0} m</color>   <size=20>[Backspace] clear</size>", len);
            }
            else if (_target < 0 && Time.time > _next + 3f) _status.text = "";
        }

        // The map camera looks straight down from just under the ceiling indoors (so you see the rooms, not the roof), and from high up for the full map.
        // It takes a new picture ten times a second instead of every frame, which saves a whole extra render of the scene; the arrow still moves every frame.
        void DrawMap(Vector3 pos)
        {
            bool hidden = VitaGame.IntroOn || VitaGame.MenuClean; _mapT -= Time.unscaledDeltaTime; bool shoot = !hidden && _mapT <= 0f;
            if (shoot)
            {
                _mapT = 0.1f; bool inside = VitaRooms.Inside(pos + Vector3.up) && !_big;
                if (!_big) { _map.orthographicSize = inside ? 16f : 42f; _map.farClipPlane = inside ? 6f : 70f; }      // outdoors the map pulls back to show buildings, paths and the park
                _camPos = new Vector3(pos.x, pos.y + (_big ? 55f : inside ? 2.7f : 45f), pos.z); _map.transform.position = _camPos; _map.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                if (_where) { string here = VitaRooms.I != null ? VitaRooms.I.Here : ""; _where.text = here != "" ? here : pos.y > 20f ? "Upper floors" : inside ? "Hospital" : "Outside"; }
                MapState = "ok, " + (inside ? "indoor" : "outdoor") + " view, " + (_big ? "full map" : "mini map") + ", " + _places.Count + " places, route " + (_target >= 0 ? "to " + _places[_target].Key : "none");
            }
            if (_map.enabled != shoot) _map.enabled = shoot;
            float size = _miniRt.sizeDelta.x, ppm = size / (2f * _map.orthographicSize); float yaw = _p.cam.transform.eulerAngles.y;
            if (_you) { _you.anchoredPosition = new Vector2(Mathf.Clamp((pos.x - _camPos.x) * ppm, -size * 0.5f, size * 0.5f), Mathf.Clamp((pos.z - _camPos.z) * ppm, -size * 0.5f, size * 0.5f)); _you.localEulerAngles = new Vector3(0, 0, -yaw); }
            if (_pin)
            {
                bool on = _target >= 0; if (_pin.gameObject.activeSelf != on) _pin.gameObject.SetActive(on);
                if (on) { float lim = size * 0.5f - 10f; var d = new Vector2((_dest.x - _camPos.x) * ppm, (_dest.z - _camPos.z) * ppm); float m = Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)); if (m > lim) d *= lim / m; _pin.anchoredPosition = d; _pin.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f)); }
            }
        }

        Vector3[] Route(Vector3 a, Vector3 b)
        {
            NavMeshHit ha, hb;
            if (NavMesh.SamplePosition(a, out ha, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(b, out hb, 8f, NavMesh.AllAreas) && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, _path) && _path.corners.Length > 1) return _path.corners;
            return new[] { new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, b.z) };
        }
        float PathLength(Vector3 a, Vector3 b) { var p = Route(a, b); float l = 0; for (int i = 1; i < p.Length; i++) l += (p[i] - p[i - 1]).magnitude; return l; }
    }

    // Every room in the building has a job. Walking in shows what the room is for in an emergency and logs it as an
    // orientation checkpoint; the debrief wall reports how much of the facility the trainee has learned.
    public class VitaRooms : MonoBehaviour
    {
        public string Here { get { return _cur != null ? _cur.n : ""; } }
        // Indoors means inside a known room, or under any roof (the atrium is tall, so the check reaches well up).
        public static bool Inside(Vector3 p)
        {
            if (I != null) foreach (var q in I.rooms) if (Mathf.Abs(p.x - q.centre.x) <= q.half.x && Mathf.Abs(p.z - q.centre.z) <= q.half.z && Mathf.Abs(p.y - q.centre.y) < 4f) return true;
            return Physics.Raycast(p + Vector3.up * 0.3f, Vector3.up, 45f, ~0, QueryTriggerInteraction.Ignore);
        }
        [System.Serializable] public class Room { public string n, p; public float x0, y0, x1, y1; [System.NonSerialized] public Vector3 centre, half; [System.NonSerialized] public bool seen, done; [System.NonSerialized] public int stage; [System.NonSerialized] public string[] talk; [System.NonSerialized] public int right; [System.NonSerialized] public Text bang; [System.NonSerialized] public string need, job; [System.NonSerialized] public string task; [System.NonSerialized] public Transform marker; [System.NonSerialized] public VitaNPC npc; [System.NonSerialized] public int ti; }
        [System.Serializable] class File { public Room[] rooms; }
        // A spot in the room where a standing person fits: the centre if it is free, otherwise the nearest free point on a grid inside the walls.
        public static bool Free(Vector3 feet)
        {
            foreach (var c in Physics.OverlapCapsule(feet + Vector3.up * 0.40f, feet + Vector3.up * 1.55f, 0.27f, ~0, QueryTriggerInteraction.Ignore))
            { if (c.GetComponentInParent<VitaPlayer>() || c.GetComponentInParent<VitaNPC>() || c.GetComponent<AutoDoor>()) continue; return false; }
            return Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore);
        }
        public static Vector3 SafeSpot(Room r) { return SafeSpot(r, r.centre); }
        public static Vector3 SafeSpot(Room r, Vector3 want)
        {
            if (Free(want)) return want; Vector3 best = want; float bd = float.MaxValue; float mx = Mathf.Max(0f, r.half.x - 0.45f), mz = Mathf.Max(0f, r.half.z - 0.45f);
            for (float dx = -mx; dx <= mx + 0.01f; dx += 0.4f) for (float dz = -mz; dz <= mz + 0.01f; dz += 0.4f)
            { var q = r.centre + new Vector3(dx, 0, dz); float d = (q - want).sqrMagnitude; if (d >= bd) continue; if (Free(q)) { bd = d; best = q; } }
            return best;
        }
        public static VitaRooms I; public readonly List<Room> rooms = new List<Room>(); Text _label; Room _cur; int _seen, _done, _tasks; float _hold, _cull; Material _mTodo, _mDone; AudioSource _src; AudioClip _ping; VitaPlayer _p;

        public static VitaRooms Create(VitaPlayer p, Canvas hud)
        {
            var ta = Resources.Load<TextAsset>("vita_rooms"); if (ta == null || VitaNav.I == null || VitaNav.I.Map == null) return null;
            var r = new GameObject("VITA_Rooms").AddComponent<VitaRooms>(); I = r; r._p = p;
            foreach (var room in JsonUtility.FromJson<File>(ta.text).rooms)
            {
                var a = VitaNav.I.Map(room.x0, room.y0); var b = VitaNav.I.Map(room.x1, room.y1); room.centre = (a + b) * 0.5f; room.half = new Vector3(Mathf.Abs(a.x - b.x) * 0.5f, 0, Mathf.Abs(a.z - b.z) * 0.5f); r.rooms.Add(room);
            }
            r.MakeTasks();
            var dg = new GameObject("Dialogue"); var drt = dg.AddComponent<RectTransform>(); drt.SetParent(hud.transform, false); drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0); drt.pivot = new Vector2(0.5f, 0); drt.anchoredPosition = new Vector2(0, 210); drt.sizeDelta = new Vector2(1150, 230);
            r._dlgBg = dg.AddComponent<Image>(); r._dlgBg.color = new Color(0.03f, 0.05f, 0.09f, 0.88f); r._dlgBg.raycastTarget = false; r._dlg = VitaNav.I.MakeText(dg.transform, 27, TextAnchor.UpperLeft); var dtr = (RectTransform)r._dlg.transform; dtr.anchorMin = Vector2.zero; dtr.anchorMax = Vector2.one; dtr.offsetMin = new Vector2(26, 16); dtr.offsetMax = new Vector2(-26, -14); r._dlg.horizontalOverflow = HorizontalWrapMode.Wrap; dg.SetActive(false); r._camT = p.cam.transform;
            r._label = VitaNav.I.MakeText(hud.transform, 24, TextAnchor.UpperLeft); var rt = (RectTransform)r._label.transform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(30, -24); rt.sizeDelta = new Vector2(570, 200); r._label.horizontalOverflow = HorizontalWrapMode.Wrap;      // stays left of the guide arrow at the top centre
            r._src = r.gameObject.AddComponent<AudioSource>(); r._src.volume = 0.35f; int sr = 44100, len = sr / 4; var d = new float[len];
            for (int i = 0; i < len; i++) d[i] = Mathf.Sin(2 * Mathf.PI * (i < len / 2 ? 660f : 990f) * i / sr) * 0.4f * (1f - i / (float)len);
            r._ping = AudioClip.Create("ping", len, 1, sr, false); r._ping.SetData(d, 0); return r;
        }

        // each person: what they say, what they add when asked, the right first aid, and two tempting wrong answers
        public static string[][] NeedList { get { return Needs; } }
        static readonly string[][] Needs = {
            new[] { "My nose just started bleeding and it won't stop.", "I tipped my head back but I can taste blood.", "Lean forward and pinch the soft part of the nose", "Tip the head back and lie down", "Pack the nose with tissue and blow hard" },
            new[] { "I spilled hot coffee on my hand. It really stings.", "The skin is red but not broken.", "Cool it under cool running water", "Put ice or butter straight on it", "Pop any blisters and cover it tightly" },
            new[] { "Everything went grey for a second. I feel like I might pass out.", "I skipped lunch and stood up too fast.", "Have them lie down on their back and tense their leg muscles", "Keep them standing and walking", "Give them a hot drink right away" },
            new[] { "I cut my finger on a box edge. It keeps oozing.", "It's small, but it won't stop.", "Press with a clean dressing, then bandage it", "Leave it open to the air", "Rinse it and keep checking by lifting the dressing" },
            new[] { "I rolled my ankle on the stairs. It's swelling up.", "I can move my toes, but it hurts to stand.", "Rest it, keep it still, apply a wrapped cold pack", "Walk it off to loosen it", "Rub it hard and apply heat" },
            new[] { "My chest feels tight and I'm wheezing. I have asthma.", "My inhaler is in my bag.", "Sit them upright and help them use their inhaler", "Lay them flat on their back", "Have them breathe into a paper bag" },
            new[] { "A bee stung my arm outside. The stinger is still in.", "It's sore and a little puffy, but I can breathe fine.", "Remove the stinger quickly, wash the skin, apply a cold pack", "Leave the stinger in and bandage over it", "Cut around the sting to let it drain" },
            new[] { "I've been outside for hours. I feel weak, sweaty and sick.", "My head is pounding.", "Move them somewhere cool, cool the skin, give sips of a cool drink", "Wrap them in a blanket", "Give them an energy drink and send them back out" },
            new[] { "I have diabetes and I feel shaky and sweaty.", "I took my insulin but haven't eaten.", "Give a sugary drink or sweets and stay with them", "Give them a diet soda", "Tell them to take more insulin" },
            new[] { "Something flew into my eye. It's watering like crazy.", "I keep wanting to rub it.", "Rinse the eye gently with clean water", "Rub the eye to work it out", "Try to pick it out with a cotton swab" },
            new[] { "I can't catch my breath. My heart is racing and my hands tingle.", "I just got some bad news. I'm scared.", "Speak calmly and slow the breathing together", "Tell them to snap out of it", "Leave them alone to calm down" },
            new[] { "Some food went down the wrong way.", "*coughing hard* I can still... cough.", "Encourage them to keep coughing and stay close", "Slap them on the back straight away", "Give them water to wash it down" },
            new[] { "I ate something with nuts by mistake. My skin is itchy and I have hives.", "I carry an auto-injector. My breathing is okay right now.", "Ask where the auto-injector is and watch their breathing", "Tell them to wait and see at home", "Give them a nap in a quiet room" },
            new[] { "I banged my head on a cabinet door.", "There's a bump, and I feel a bit dazed.", "Sit them down, apply a cold pack, watch for drowsiness", "Let them sleep it off alone", "Give them a strong painkiller and send them home" },
            new[] { "I tripped in the parking lot and scraped my knee.", "There's grit in it.", "Rinse it clean and cover it", "Blow on it and leave the grit", "Cover it without cleaning" },
            new[] { "When I stood up the room started spinning.", "It's settling, but I feel unsteady.", "Sit them down and check they can speak clearly", "Have them stand still with eyes closed", "Send them to walk it off" },
            new[] { "My chest feels heavy, like something is pressing on it.", "It started ten minutes ago and it isn't easing.", "Call for help now and keep them resting", "Have them walk around to see if it passes", "Give them a big meal and wait" },
            new[] { "I can't stop shivering and I feel clammy.", "I've felt weak since the accident.", "Lay them down and keep them warm", "Sit them by an open window", "Give them a cold drink" },
            new[] { "I got a splinter from the wooden bench.", "It's just under the skin.", "Wash it, ease it out with clean tweezers if the end shows, then cover", "Dig it out with a pin", "Squeeze hard until it pops out" },
            new[] { "These new shoes gave me a blister on my heel.", "It hasn't burst.", "Leave it intact and pad around it", "Pop it and peel the skin off", "Rub alcohol on it" },
            new[] { "I fell on my outstretched hand. My wrist really hurts.", "It's swollen and I don't want to move it.", "Support it and keep it still", "Bend it back and forth to test it", "Pull on it to straighten it" },
            new[] { "My calf has cramped up solid.", "It happened when I stretched in the chair.", "Gently stretch the muscle", "Punch the muscle hard", "Keep the leg bent and tense" },
            new[] { "I feel like I'm going to be sick.", "It came on after the car ride.", "Sit them forward and give small sips of water", "Lay them flat on their back", "Give them a heavy snack" },
            new[] { "I'm here for a check before I go home.", "I feel fine, the nurse just wants my numbers.", "Check pulse and breathing, then update the chart", "Skip the check, they look fine", "Guess the numbers from earlier" },
        };
        public static bool Talking; public int ReadyCount { get { int n = 0; foreach (var r in rooms) if (r.done) n++; return n; } } public int SeenCount { get { return _seen; } } public int HelpedCount { get { return _helped; } } int _helped, _line; float _wrongT; Text _dlg; Image _dlgBg; Transform _camT;
        static bool Has(string n, params string[] k) { foreach (var x in k) if (n.Contains(x)) return true; return false; }

        // every room is used: a person who needs first aid, then a job that belongs to that room
        void MakeTasks()
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit"); _mTodo = new Material(sh); _mTodo.SetColor("_BaseColor", new Color(1f, 0.8f, 0.1f)); _mDone = new Material(sh); _mDone.SetColor("_BaseColor", new Color(0.2f, 1f, 0.4f));
            var civ = new List<VitaNPC>(); var staff = new List<VitaNPC>();
            foreach (var n0 in FindObjectsByType<VitaNPC>(FindObjectsSortMode.None)) { if (n0.lying || n0.act != 0) continue; if (n0.name.Contains("Visitor")) civ.Add(n0); else staff.Add(n0); }
            civ.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); staff.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); if (civ.Count == 0) civ = staff; if (staff.Count == 0) staff = civ;
            int k = 0;
            foreach (var r in rooms)
            {
                string n = r.n; if (Has(n, "Trauma 1", "Simulation Bay")) continue;
                bool clinical = Has(n, "Exam", "Triage", "Procedure", "Isolation", "Trauma 2", "Results Pending", "Waiting", "X-Ray", "CT Scan", "MRI Magnet", "Consult", "Restroom", "Entrance", "Reception", "Registration", "Skills", "Vestibule");
                var pool = clinical ? civ : staff;
                if (pool.Count > 0)
                {
                    var c = Instantiate(pool[k % pool.Count].gameObject); c.name = "NPC_Room_" + k; var npc = c.GetComponent<VitaNPC>(); VitaVoices.Tag(npc, pool[k % pool.Count].name); npc.lying = false; npc.act = 0; npc.talk = false; npc.distress = 0.4f;
                    npc.standPos = r.centre + new Vector3(Mathf.Max(0f, r.half.x - 0.55f) * 0.85f, 0, Mathf.Max(0f, r.half.z - 0.55f) * 0.85f);      // stand in a corner, never in the doorway or the middle of a route
                    var stand = GameObject.Find("STAND_" + rooms.IndexOf(r).ToString("00")); if (stand) npc.standPos = new Vector3(stand.transform.position.x, r.centre.y, stand.transform.position.z);      // a clear spot chosen when the room was furnished
                    npc.standPos = SafeSpot(r, npc.standPos); npc.lookAt = (npc.standPos - r.centre).sqrMagnitude > 0.5f ? r.centre : r.centre - new Vector3(1f, 0, 0.6f); c.transform.position = npc.standPos; c.SetActive(false); r.npc = npc;
                }
                r.ti = (k * 7 + 3) % Needs.Length; r.talk = Needs[r.ti]; r.right = (k * 5 + 1) % 3; r.need = (clinical ? "Patient" : "Staff member"); k++;
                if (Has(n, "Supply", "Storage", "Linen", "EVS", "Medication", "Restock", "Utility")) r.job = "Restock: count tourniquets, gauze and auto-injectors";
                else if (Has(n, "Electrical", "IT /", "Mechanical", "Equipment")) r.job = "Confirm emergency power and equipment are ready";
                else if (Has(n, "Corridor", "Stair", "Vestibule", "Passage", "Link", "Lobby", "Staging")) r.job = "Check the route is clear for a stretcher";
                else if (Has(n, "Restroom")) r.job = "Test the emergency call cord";
                else if (Has(n, "Control", "Debrief", "Office", "Workroom", "Registration", "Reception", "Station", "Lounge", "Lockers", "Gallery")) r.job = "Brief the team: who calls for help, who gets the kit";
                else if (Has(n, "Exam", "Triage", "Procedure", "Isolation", "Trauma 2", "Consult")) r.job = "Reset the room: fresh gloves, clean stretcher, kit restocked";
                else if (Has(n, "CT", "MRI", "X-Ray", "Imaging")) r.job = "Screen for metal and confirm the patient's name before the scan";
                else r.job = "Inspect the room and report it ready";
                r.task = r.need;
                var m = new GameObject("Task_" + n); var cv = m.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; var mrt = (RectTransform)m.transform; mrt.sizeDelta = new Vector2(200, 260); mrt.localScale = Vector3.one * 0.0013f;
                r.bang = VitaNav.I.MakeText(m.transform, 220, TextAnchor.MiddleCenter); r.bang.text = "<b>!</b>"; r.bang.color = new Color(1f, 0.82f, 0.1f); var brt = (RectTransform)r.bang.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
                m.transform.position = (r.npc ? r.npc.standPos : r.centre) + Vector3.up * (r.npc ? 2.12f : 1.6f); r.marker = m.transform; _tasks += 2;
            }
        }

        public string Summary { get { return string.Format("Facility orientation: {0} of {1} rooms visited     People helped and room jobs done: {2} of {3}", _seen, rooms.Count, _done, _tasks); } }

        void Update()
        {
            if (_p == null || VitaGame.Busy) return; var pos = VitaCar.Current ? VitaCar.Current.Centre : _p.transform.position; Room now = null;
            if (pos.y < 4f) foreach (var r in rooms) if (Mathf.Abs(pos.x - r.centre.x) <= r.half.x && Mathf.Abs(pos.z - r.centre.z) <= r.half.z) { now = r; break; }
            foreach (var r in rooms) if (r.marker) { var mp = r.marker.position - _camT.position; if (mp.sqrMagnitude < 900f) { r.marker.rotation = Quaternion.LookRotation(mp); r.marker.localScale = Vector3.one * 0.0013f * (r.done ? 1f : 1f + 0.12f * Mathf.Sin(Time.time * 4f)); } }
            if (Time.time >= _cull) { _cull = Time.time + 0.5f; foreach (var r in rooms) if (r.npc) { bool on = (r.npc.standPos - pos).sqrMagnitude < 26f * 26f; if (r.npc.gameObject.activeSelf != on) r.npc.gameObject.SetActive(on); } }
            bool changed = now != _cur; _cur = now;
            if (now == null) { if (changed) _label.text = ""; Talking = false; _dlgBg.gameObject.SetActive(false); return; }
            if (changed) { _line = 0; Talking = false; _dlgBg.gameObject.SetActive(false); }
            string first = ""; if (!now.seen) { now.seen = true; _seen++; _src.PlayOneShot(_ping); first = string.Format("   <color=#33ff66>checkpoint {0} / {1}</color>", _seen, rooms.Count); if (VitaGame.I) VitaGame.I.Award(10, "New room"); if (VitaStory.I) VitaStory.I.Check(); }
            string job = "";
            if (now.task != null)
            {
                var d = now.marker.position - pos; d.y = 0; bool near = d.magnitude < 2.6f; var kb = Keyboard.current;
                if (now.done) job = "\n<color=#33ff66>Room complete: person helped and room ready</color>";
                else if (!near) { job = "\n<color=#ffcc22>" + (now.stage == 0 ? "Someone here needs you. Look for the floating ! marker." : "Room job waiting. Look for the ! marker.") + "</color>"; Talking = false; _dlgBg.gameObject.SetActive(false); }
                else if (now.stage == 0)
                {
                    // conversation: listen, ask, then choose the right first aid
                    if (now.npc && _line > 0) { now.npc.Face(pos); now.npc.talk = VitaVoices.Speaking; }
                    var t = now.talk; string who = now.need; bool h = kb != null && kb.hKey.wasPressedThisFrame; _wrongT -= Time.deltaTime;
                    if (_line == 0) { job = "\n<color=#ffcc22>[H] talk to the " + who.ToLower() + "</color>"; if (h) { _line = 1; Talking = true; _dlgBg.gameObject.SetActive(true); VitaVoices.Say(now.npc, now.ti, 0); } }
                    else if (_line == 1) { _dlg.text = "<color=#ffdd66><b>" + who + ":</b></color>  " + t[0] + "\n\n<color=#9fd0ff>[H] Ask: \"Tell me more. When did it start?\"</color>"; if (h) { _line = 2; VitaVoices.Say(now.npc, now.ti, 1); } }
                    else if (_line == 2) { _dlg.text = "<color=#ffdd66><b>" + who + ":</b></color>  " + t[0] + "\n<color=#9fd0ff><b>You:</b>  Tell me more. When did it start?</color>\n<color=#ffdd66><b>" + who + ":</b></color>  " + t[1] + "\n\n<color=#9fd0ff>[H] Decide what to do</color>"; if (h) _line = 3; }
                    else
                    {
                        string[] opt = new string[3]; opt[now.right] = t[2]; opt[(now.right + 1) % 3] = t[3]; opt[(now.right + 2) % 3] = t[4];
                        _dlg.text = "<color=#ffdd66><b>" + who + ":</b></color>  " + t[1] + "\n<b>What do you do?</b>\n[1] " + opt[0] + "\n[2] " + opt[1] + "\n[3] " + opt[2] + (_wrongT > 0 ? "\n<color=#ff5544>That could make it worse. Think again.</color>" : "");
                        int pick = kb == null ? -1 : kb.digit1Key.wasPressedThisFrame ? 0 : kb.digit2Key.wasPressedThisFrame ? 1 : kb.digit3Key.wasPressedThisFrame ? 2 : -1;
                        if (pick == now.right)
                        {
                            now.stage = 1; _line = 0; _done++; _helped++; Talking = false; _dlgBg.gameObject.SetActive(false); if (now.npc) { now.npc.distress = 0f; now.npc.talk = false; } VitaVoices.Thanks(now.npc, now.ti); _src.PlayOneShot(_ping); now.bang.color = new Color(0.2f, 0.9f, 1f);
                            VitaFx.Burst(now.marker.position, new Color(0.3f, 1f, 0.5f), 55); if (VitaGame.I) VitaGame.I.Award(_wrongT > -900f && now.task == "x" ? 30 : 60, who + " helped: \"Thank you.\""); if (VitaStory.I) VitaStory.I.Check();
                        }
                        else if (pick >= 0) { _wrongT = 2.5f; now.task = "x"; VitaFx.Burst(now.marker.position, new Color(1f, 0.15f, 0.1f), 25); }
                    }
                }
                else
                {
                    if (kb != null && kb.hKey.isPressed) _hold += Time.deltaTime; else _hold = 0;
                    job = "\n<color=#33ddff>Hold [H]  " + now.job + string.Format("   {0:0} %</color>", Mathf.Clamp01(_hold / 1.5f) * 100f);
                    if (_hold >= 1.5f)
                    {
                        _hold = 0; _done++; _src.PlayOneShot(_ping); VitaFx.Burst(now.marker.position, new Color(0.2f, 0.9f, 1f), 45);
                        now.stage = 2; now.done = true; now.bang.text = "<b>\u2713</b>"; now.bang.color = new Color(0.2f, 1f, 0.4f); if (VitaGame.I) VitaGame.I.Award(40, "Room ready"); if (VitaStory.I) VitaStory.I.Check();
                    }
                }
            }
            if (changed || now.task != null) _label.text = "<b>" + now.n.ToUpper() + "</b>" + first + "\n<size=22>" + now.p + "</size><size=22>" + job + "</size>";
        }
    }

    // Story: your first shift as a volunteer responder at VITA Medical Center. Chapters unlock as you learn, help people and certify.
    public class VitaStory : MonoBehaviour
    {
        public static VitaStory I; Text _t; int _ch, _train; bool _cert; string _say = ""; float _sayT;
        static readonly string[] Title = { "First day", "Learn the three skills", "On the floor", "Prove it", "Trusted responder", "Shift complete" };
        static readonly string[] Intro = {
            "Dr. Okafor: \"Welcome to VITA. Before you touch a patient, learn the building. Walk the Simulation Center and find five rooms.\"",
            "Dr. Okafor: \"Good. Now the three emergencies that kill fastest: bleeding, anaphylaxis, choking. Train all three with me.\"",
            "Nurse Reyes: \"The department is filling up. People with a  !  need you. Talk to them, listen, then act. Help six.\"",
            "Dr. Okafor: \"An ambulance is two minutes out. No hints this time. Pass a Certification run.\"",
            "Nurse Reyes: \"You're one of us now. Finish your rounds: help fifteen people and ready ten rooms.\"",
            "Dr. Okafor: \"That's a full shift. Check the debrief wall. Then do it faster tomorrow.\"" };
        public static VitaStory Create(Canvas hud)
        {
            var s = new GameObject("VITA_Story").AddComponent<VitaStory>(); I = s; s._ch = PlayerPrefs.GetInt("vita_ch", 0); s._train = PlayerPrefs.GetInt("vita_train", 0); s._cert = PlayerPrefs.GetInt("vita_cert", 0) == 1;
            s._t = VitaNav.I.MakeText(hud.transform, 22, TextAnchor.UpperRight); var rt = (RectTransform)s._t.transform; rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-30, -322); rt.sizeDelta = new Vector2(640, 220); s._t.horizontalOverflow = HorizontalWrapMode.Wrap;
            s._say = Intro[Mathf.Min(s._ch, Intro.Length - 1)]; s._sayT = 14f; return s;
        }
        public void OnRun(Mode m, Scn sc, bool resolved, bool pass) { if (m == Mode.Training && resolved) _train |= 1 << (int)sc; if (m == Mode.Certification && pass) _cert = true; PlayerPrefs.SetInt("vita_train", _train); PlayerPrefs.SetInt("vita_cert", _cert ? 1 : 0); Check(); }
        int Bits(int v) { int n = 0; for (int i = 0; i < 3; i++) if ((v & (1 << i)) != 0) n++; return n; }
        string Goal(out bool met)
        {
            var r = VitaRooms.I; int seen = r ? r.SeenCount : 0, helped = r ? r.HelpedCount : 0, ready = r ? r.ReadyCount : 0;
            switch (_ch)
            {
                case 0: met = seen >= 5; return string.Format("Explore: enter 5 rooms ({0}/5)", Mathf.Min(seen, 5));
                case 1: met = Bits(_train) >= 3; return string.Format("Finish Training for bleeding, anaphylaxis and choking ({0}/3)", Bits(_train));
                case 2: met = helped >= 6; return string.Format("Talk to people with a  !  and help them ({0}/6)", Mathf.Min(helped, 6));
                case 3: met = _cert; return "Pass a Certification run (menu: START CERTIFICATION)";
                case 4: met = helped >= 15 && ready >= 10; return string.Format("Rounds: help 15 people ({0}/15), ready 10 rooms ({1}/10)", Mathf.Min(helped, 15), Mathf.Min(ready, 10));
                default: met = false; return "Free play: beat your best times";
            }
        }
        public void Check()
        {
            bool met; Goal(out met); int guard = 0;
            while (met && _ch < Title.Length - 1 && guard++ < 6)
            {
                _ch++; PlayerPrefs.SetInt("vita_ch", _ch); _say = Intro[_ch]; _sayT = 14f; if (VitaGame.I) { VitaGame.I.Award(250, "Chapter complete"); VitaFx.Burst(VitaGame.Head.position + VitaGame.Head.forward * 1.2f, new Color(1f, 0.85f, 0.2f), 140); }
                Goal(out met);
            }
        }
        void Update()
        {
            bool met; string g = Goal(out met); if (!VitaGame.IntroOn) _sayT -= Time.deltaTime; var kb = Keyboard.current; if (kb != null && kb.f1Key.wasPressedThisFrame) _sayT = 12f;
            _t.text = string.Format("<color=#ffdd33><b>STORY  Chapter {0}: {1}</b></color>\n{2}", _ch + 1, Title[_ch], g) + (_sayT > 0 ? "\n<color=#cfe6ff><i>" + _say + "</i></color>" : "\n<size=18>[F1] replay the message</size>");
        }
    }

    // Small-win feedback: a burst of sparks where something went right, and a gentle rising beacon on the next thing to do (Training only).
    public class VitaFx : MonoBehaviour
    {
        static VitaFx _i; ParticleSystem _burst, _beacon;
        static VitaFx I { get { if (_i == null) { _i = new GameObject("VITA_Fx").AddComponent<VitaFx>(); _i.Build(); } return _i; } }
        static Material Mat(Color c) { var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"); var m = new Material(sh); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); return m; }
        void Build()
        {
            var b = new GameObject("Burst"); b.transform.SetParent(transform, false); _burst = b.AddComponent<ParticleSystem>(); _burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = _burst.main; m.loop = true; m.playOnAwake = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 3.0f); m.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            m.gravityModifier = 0.8f; m.maxParticles = 800; m.simulationSpace = ParticleSystemSimulationSpace.World; var e = _burst.emission; e.enabled = false; var sh = _burst.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.06f;
            b.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat(Color.white); _burst.Play();
            var g = new GameObject("Beacon"); g.transform.SetParent(transform, false); g.transform.rotation = Quaternion.Euler(-90f, 0, 0); _beacon = g.AddComponent<ParticleSystem>(); _beacon.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var bm = _beacon.main; bm.loop = true; bm.playOnAwake = false; bm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f); bm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); bm.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            bm.startColor = new Color(1f, 0.85f, 0.2f, 1f); bm.maxParticles = 120; bm.simulationSpace = ParticleSystemSimulationSpace.World; var be = _beacon.emission; be.rateOverTime = 14f;
            var bs = _beacon.shape; bs.shapeType = ParticleSystemShapeType.Cone; bs.angle = 3f; bs.radius = 0.1f; g.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat(Color.white);
        }
        public static void Burst(Vector3 p, Color c, int n = 40) { if (!VitaSettings.Effects) n = Mathf.Max(6, n / 4); VitaLights.Flash(p, c, n); var ep = new ParticleSystem.EmitParams { position = p, startColor = c, applyShapeToPosition = true }; I._burst.Emit(ep, n); }
        // one colour per step, so the colour itself tells you which step you are on
        public static readonly Color[] Step = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.3f, 0.25f), new Color(0.3f, 0.6f, 1f), new Color(0.75f, 0.4f, 1f), new Color(0.2f, 1f, 0.9f), new Color(1f, 0.55f, 0.1f) };
        public static Color StepColor(int i) { return Step[Mathf.Abs(i) % Step.Length]; }
        public static void Beacon(Vector3? p, int step = 0)
        {
            var b = I._beacon; var bm = b.main; bm.startColor = StepColor(step); if (p.HasValue) { b.transform.position = p.Value; if (!b.isPlaying) b.Play(); } else if (b.isPlaying) b.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // Sound that follows the patient, all generated in code: Stable -> Warning -> Critical -> Resolved or Failed.
    // Stable: quiet pad. Warning: a low pulse fades in. Critical: the pulse speeds up and rises. Resolved: tension stops and a calm chord plays.
    // Failed: a short low sting, then silence. On top: a heartbeat at the real heart rate, laboured breathing, and coughing for the choking patient.
    public class VitaMusic : MonoBehaviour
    {
        AudioSource _pad, _pulse, _breath, _fx; AudioClip _thump, _chord, _sting, _cough; float _u, _mode, _hr = 80f, _beat, _breathU, _coughT, _mute; bool _heart, _coughing; public string Phase = "STABLE";
        public static VitaMusic Create()
        {
            var m = new GameObject("VITA_Music").AddComponent<VitaMusic>();
            var realBg = Resources.Load<AudioClip>("Music/background"); m._padGain = realBg ? 0.55f : 1f; m._pad = m.Src(realBg ? realBg : Pad(), true); m._pulse = m.Src(Pulse(), true); m._breath = m.Src(Breath(), true); m._fx = m.Src(null, false); m._fx.volume = 1f;
            m._thump = Thump(); m._chord = Chord(); m._sting = Sting(); m._cough = Cough(); return m;
        }
        AudioSource Src(AudioClip c, bool loop) { var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = loop; a.volume = 0f; if (loop && c) a.Play(); return a; }
        static AudioClip Make(string n, float sec, System.Func<float, int, float> f) { int sr = 44100, len = (int)(sr * sec); var d = new float[len]; for (int i = 0; i < len; i++) d[i] = f(i / (float)sr, i); var c = AudioClip.Create(n, len, 1, sr, false); c.SetData(d, 0); return c; }
        static AudioClip Pad()
        {
            // Warm and hopeful, not sad: a slow C - F - G - C progression in a major key with a soft music-box line on top. Sixteen seconds, loops cleanly.
            float[][] ch = { new[] { 130.8125f, 196f, 261.625f, 329.625f }, new[] { 174.625f, 220f, 261.625f, 349.25f }, new[] { 196f, 246.9375f, 293.6875f, 392f }, new[] { 130.8125f, 196f, 329.625f, 392f } };
            float[][] mel = { new[] { 523.25f, 659.25f, 783.99f, 659.25f }, new[] { 698.46f, 880f, 698.46f, 523.25f }, new[] { 587.33f, 783.99f, 987.77f, 783.99f }, new[] { 659.25f, 783.99f, 1046.5f, 783.99f } };
            return Make("pad", 16f, (t, i) =>
            {
                int bar = (int)(t / 4f) % 4; float tb = t % 4f, env = Mathf.Pow(Mathf.Sin(Mathf.PI * tb / 4f), 0.7f), s = 0;
                for (int k = 0; k < 4; k++) s += (Mathf.Sin(2 * Mathf.PI * ch[bar][k] * t) + 0.25f * Mathf.Sin(4 * Mathf.PI * ch[bar][k] * t)) * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 0.25f * t + k)) / (k + 1.6f);
                float tn = t % 1f; float bell = Mathf.Sin(2 * Mathf.PI * mel[bar][(int)tb % 4] * tn) * Mathf.Exp(-tn * 4.2f) * Mathf.Clamp01(tn / 0.008f);
                return s * env * 0.2f + bell * 0.1f;
            });
        }
        static AudioClip Pulse()
        {
            return Make("pulse", 4f, (t, i) => { float b = t % 0.5f, o = (t + 0.25f) % 0.5f; float kick = Mathf.Sin(2 * Mathf.PI * (48f + 60f * Mathf.Exp(-b * 30f)) * b) * Mathf.Exp(-b * 9f);
                float tick = Mathf.Sin(2 * Mathf.PI * 880f * o) * Mathf.Exp(-o * 60f) * 0.25f; float bass = Mathf.Sin(2 * Mathf.PI * 55f * t) * 0.25f * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 0.25f * t)); float str = (Mathf.Sin(2 * Mathf.PI * 146.75f * t) + Mathf.Sin(2 * Mathf.PI * 155.5f * t)) * 0.07f; return (kick * 0.8f + tick + bass + str) * 0.5f; });
        }
        static AudioClip Breath()
        {
            var rnd = new System.Random(3); float lp = 0, hp = 0;
            return Make("breath", 2f, (t, i) => { float w = (float)rnd.NextDouble() * 2 - 1; lp += (w - lp) * 0.25f; hp = lp - hp * 0.6f; float env = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t)), 1.5f) * (t < 1f ? 1f : 0.6f); return (hp * 0.5f + Mathf.Sin(2 * Mathf.PI * (t < 1f ? 620f : 480f) * t) * 0.05f) * env * 0.6f; });
        }
        static AudioClip Thump() { return Make("thump", 0.28f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 62f * t) * Mathf.Exp(-t * 26f) + Mathf.Sin(2 * Mathf.PI * 48f * Mathf.Max(0, t - 0.13f)) * Mathf.Exp(-Mathf.Max(0, t - 0.13f) * 30f) * (t > 0.13f ? 0.7f : 0f)) * 0.9f); }
        static AudioClip Chord() { float[] f = { 261.63f, 329.63f, 392f, 523.25f }; return Make("chord", 2.6f, (t, i) => { float s = 0; foreach (var x in f) s += Mathf.Sin(2 * Mathf.PI * x * t); return s * 0.12f * Mathf.Min(1f, t * 8f) * Mathf.Exp(-t * 1.1f); }); }
        static AudioClip Sting() { return Make("sting", 1.6f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 73.4f * t) + Mathf.Sin(2 * Mathf.PI * 77.8f * t) + Mathf.Sin(2 * Mathf.PI * 110f * t) * 0.5f) * 0.3f * Mathf.Exp(-t * 2.2f)); }
        static AudioClip Cough() { var rnd = new System.Random(9); float lp = 0; return Make("cough", 0.32f, (t, i) => { lp += ((float)rnd.NextDouble() * 2 - 1 - lp) * 0.35f; return lp * Mathf.Exp(-t * 14f) * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 180f * t)) * 0.9f; }); }

        // calm 0..1 (menu, training, results) and urgency 0..1 (how bad the patient is right now)
        public void Set(float calm, float urgency) { _mode = calm; _u = Mathf.Clamp01(urgency); if (calm >= 0.99f && urgency <= 0f) { _heart = false; _breathU = 0; _coughing = false; Phase = "STABLE"; } }
        // called every frame while a scenario runs
        public void Patient(float hr, bool heartbeat, float breathing, bool coughing) { _hr = hr; _heart = heartbeat; _breathU = Mathf.Clamp01(breathing); _coughing = coughing; Phase = _u < 0.25f ? "STABLE" : _u < 0.6f ? "WARNING" : "CRITICAL"; }
        public void Resolve() { _fx.PlayOneShot(_chord, 0.9f); _u = 0; _heart = false; _coughing = false; _breathU = 0.15f; Phase = "RESOLVED"; }
        float _padGain = 1f; public static float Gain = 1f; public void Hush(float s) { if (_mute < s) _mute = s; }
        public void Fail() { _fx.PlayOneShot(_sting, 1f); _mute = 4f; _heart = false; _coughing = false; _breathU = 0; Phase = "FAILED"; }
        void Update()
        {
            float dt = Time.deltaTime; _mute -= dt; float k = _mute > 0 ? 0f : 1f;
            _pad.volume = Mathf.MoveTowards(_pad.volume, Gain * 0.26f * _padGain * _mode * k * (1f - 0.6f * _u), dt * 0.3f);
            _pulse.volume = Mathf.MoveTowards(_pulse.volume, Gain * k * ((1f - _mode) * (0.10f + 0.40f * _u) + _mode * 0.30f * _u) * (_u > 0.05f || _mode < 0.5f ? 1f : 0f), dt * (_u <= 0f ? 1.2f : 0.3f)); _pulse.pitch = Mathf.MoveTowards(_pulse.pitch, 1f + 0.35f * _u, dt * 0.2f);
            _breath.volume = Mathf.MoveTowards(_breath.volume, k * 0.55f * _breathU, dt * 0.5f); _breath.pitch = 0.8f + 0.9f * _breathU;
            if (_heart && _mute <= 0) { _beat -= dt; if (_beat <= 0) { _beat = 60f / Mathf.Max(40f, _hr); _fx.PlayOneShot(_thump, 0.35f + 0.5f * _u); } }
            if (_coughing && _mute <= 0) { _coughT -= dt; if (_coughT <= 0) { _coughT = Random.Range(1.2f, 2.6f); _fx.PlayOneShot(_cough, 0.8f); } }
        }
    }
}
