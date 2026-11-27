// VITA Medical Center: people who sit and people who walk, clouds that drift, and the automated tour used to check a build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;

namespace Vita
{
    // A cloned character whose bones this code poses directly (the same idea as VitaNPC, but for sitting and walking).
    public class VitaBody
    {
        public GameObject go; public Transform hips, spine, la, ra, lfa, rfa, lul, rul, ll, rl, lf, rf; Transform[] _bones; Quaternion[] _rest; Vector3 _localFwd = Vector3.forward;
        static Transform B(GameObject g, string n) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) if (t.name == n || t.name.EndsWith(":" + n)) return t; return null; }
        public static void Rot(Transform b, Vector3 axis, float deg) { if (b) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation; }
        public static VitaBody Make(VitaNPC src, string name)
        {
            if (src == null) return null; var b = new VitaBody(); b.go = UnityEngine.Object.Instantiate(src.gameObject); b.go.name = name; var comp = b.go.GetComponent<VitaNPC>(); if (comp) UnityEngine.Object.DestroyImmediate(comp);
            foreach (var c in b.go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c); var an = b.go.GetComponent<Animator>(); if (an) an.enabled = false; b.go.SetActive(true);
            b.hips = B(b.go, "Hips"); b.spine = B(b.go, "Spine1"); b.la = B(b.go, "LeftArm"); b.ra = B(b.go, "RightArm"); b.lfa = B(b.go, "LeftForeArm"); b.rfa = B(b.go, "RightForeArm");
            b.lul = B(b.go, "LeftUpLeg"); b.rul = B(b.go, "RightUpLeg"); b.ll = B(b.go, "LeftLeg"); b.rl = B(b.go, "RightLeg"); b.lf = B(b.go, "LeftFoot"); b.rf = B(b.go, "RightFoot");
            if (b.hips == null || b.lul == null || b.lf == null || b.rf == null) { UnityEngine.Object.Destroy(b.go); return null; }
            b._bones = new[] { b.spine, b.la, b.ra, b.lfa, b.rfa, b.lul, b.rul, b.ll, b.rl }; b._rest = new Quaternion[b._bones.Length]; for (int k = 0; k < b._bones.Length; k++) b._rest[k] = b._bones[k] ? b._bones[k].localRotation : Quaternion.identity;
            var toe = B(b.go, "LeftToeBase"); var f = toe ? toe.position - b.lf.position : b.go.transform.forward; f.y = 0; if (f.sqrMagnitude < 1e-5f) f = b.go.transform.forward; b._localFwd = Quaternion.Inverse(b.go.transform.rotation) * f.normalized;
            return b;
        }
        public void Reset() { for (int k = 0; k < _bones.Length; k++) if (_bones[k]) _bones[k].localRotation = _rest[k]; }
        public void Face(Vector3 fwd) { var cur = go.transform.rotation * _localFwd; cur.y = 0; fwd.y = 0; if (cur.sqrMagnitude < 1e-5f || fwd.sqrMagnitude < 1e-5f) return; go.transform.Rotate(Vector3.up, Vector3.SignedAngle(cur, fwd, Vector3.up), Space.World); }
        public void Ground(Vector3 feet, float lift = 0f)
        {
            var d = feet - hips.position; go.transform.position += new Vector3(d.x, 0, d.z); float low = Mathf.Min(lf.position.y, rf.position.y); go.transform.position += Vector3.up * (feet.y + 0.07f + lift - low);
        }
        public void Sit(Vector3 F, float sway)
        {
            var R = Vector3.Cross(Vector3.up, F); Reset(); Rot(lul, R, -86f); Rot(rul, R, -86f); Rot(ll, R, 86f); Rot(rl, R, 86f); Rot(spine, R, -5f + sway); Rot(lfa, R, -48f); Rot(rfa, R, -48f);
        }
        // Silly dances for the radio crowd. 0: monkey (arms swinging overhead, deep knee bounce), 1: twist (hips and shoulders turn opposite ways), 2: chicken (elbows flap, head bobs).
        public void Dance(Vector3 F, float t, int style)
        {
            var R = Vector3.Cross(Vector3.up, F); float s = Mathf.Sin(t * 6.2832f), s2 = Mathf.Sin(t * 12.566f), bounce = Mathf.Abs(Mathf.Sin(t * 6.2832f)); Reset();
            Rot(lul, R, -22f * bounce); Rot(rul, R, -22f * bounce); Rot(ll, R, 44f * bounce); Rot(rl, R, 44f * bounce);      // knees
            if (style == 0) { Rot(la, F, 115f + 45f * s); Rot(ra, F, -115f + 45f * s); Rot(lfa, F, 35f * s2); Rot(rfa, F, 35f * s2); Rot(spine, F, 16f * s); }
            else if (style == 1) { Rot(spine, Vector3.up, 34f * s); Rot(hips, Vector3.up, -22f * s); Rot(la, R, -55f + 25f * s); Rot(ra, R, -55f - 25f * s); Rot(lfa, R, -70f); Rot(rfa, R, -70f); }
            else { Rot(la, F, 62f + 26f * s2); Rot(ra, F, -62f - 26f * s2); Rot(lfa, F, -110f); Rot(rfa, F, 110f); Rot(spine, R, 10f + 8f * s2); }
        }
        public void Walk(Vector3 F, float phase, float amp)
        {
            var R = Vector3.Cross(Vector3.up, F); float s = Mathf.Sin(phase); Reset();
            Rot(lul, R, -30f * s * amp); Rot(rul, R, 30f * s * amp); Rot(ll, R, 34f * Mathf.Max(0f, Mathf.Sin(phase + 1.3f)) * amp); Rot(rl, R, 34f * Mathf.Max(0f, -Mathf.Sin(phase + 1.3f)) * amp); Rot(la, R, 24f * s * amp); Rot(ra, R, -24f * s * amp);
        }
    }

    public class VitaCrowd : MonoBehaviour
    {
        public static readonly List<Transform> Movers = new List<Transform>();      // doors open for these as well as for the player
        public static int Outside; readonly List<Vector3> _outs = new List<Vector3>(); public static int Seated, Walking; static VitaCrowd _i; public static readonly List<Vector3> SeatHeads = new List<Vector3>();
        class Sitter { public VitaBody b; public Vector3 p, F; public float seed; }
        class Walker { public VitaBody b; public NavMeshAgent ag; public float wait, ph; public List<Vector3> pts; }
        readonly List<Sitter> _sit = new List<Sitter>(); readonly List<Walker> _walk = new List<Walker>(); readonly List<Vector3> _stands = new List<Vector3>(); float _cull;
        Vector2 _b0, _b1, _b2; Vector3 _u0, _u1, _u2; float _det; bool _map;

        public static void Create(VitaGame g) { Movers.Clear(); Seated = Walking = 0; SeatHeads.Clear(); _i = new GameObject("VITA_Crowd").AddComponent<VitaCrowd>(); _i.StartCoroutine(_i.Build()); }

        // same Blender-to-Unity mapping the builder uses, from the three spawn markers
        Vector3 Map(float x, float y) { float dx = x - _b0.x, dy = y - _b0.y; float a = (dx * _b2.y - _b2.x * dy) / _det, b = (_b1.x * dy - dx * _b1.y) / _det; var p = _u0 + _u1 * a + _u2 * b; p.y = 0; return p; }

        public static bool TryMap(float x, float y, out Vector3 p) { p = Vector3.zero; if (_i == null || !_i._map) return false; p = _i.Map(x, y); return true; }

        IEnumerator Build()
        {
            yield return new WaitForSeconds(1.8f);
            var m0 = GameObject.Find("SPAWN_Menu"); var m1 = GameObject.Find("SPAWN_Training"); var m2 = GameObject.Find("SPAWN_Certification"); var root = GameObject.Find("VITA_L1");
            if (m0 == null || m1 == null || m2 == null || root == null) yield break;
            _b0 = new Vector2(47.3f, 10.5f); _b1 = new Vector2(34.075f, 10.6f) - _b0; _b2 = new Vector2(123.0f, 31.6f) - _b0; _u0 = m0.transform.position; _u1 = m1.transform.position - _u0; _u2 = m2.transform.position - _u0; _det = _b1.x * _b2.y - _b2.x * _b1.y; _map = Mathf.Abs(_det) > 1e-4f;
            var civ = new List<VitaNPC>(); var staff = new List<VitaNPC>();
            foreach (var n in FindObjectsByType<VitaNPC>(FindObjectsSortMode.None)) { if (n.lying || n.act != 0 || n.name.StartsWith("NPC_Room")) continue; if (n.name.Contains("Visitor")) civ.Add(n); else staff.Add(n); }
            civ.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); staff.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); if (civ.Count == 0) civ = staff; if (civ.Count == 0) yield break;
            var seats = new List<Transform>(); foreach (var t in root.GetComponentsInChildren<Transform>(true)) { if (t.name.StartsWith("SEAT_")) seats.Add(t); else if (t.name.StartsWith("STAND_")) _stands.Add(t.position); }
            seats.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); Vector2[] dirs = { new Vector2(0, 1), new Vector2(-1, 0), new Vector2(0, -1), new Vector2(1, 0) };
            int step = Mathf.Max(1, Mathf.CeilToInt(seats.Count / 14f));
            for (int k = 0; k < seats.Count && _sit.Count < 14 && _map; k += step)
            {
                var t = seats[k]; int q = t.name[t.name.Length - 1] - '0'; if (q < 0 || q > 3) continue; var src = (k / step) % 3 == 2 && staff.Count > 0 ? staff[(k / step) % staff.Count] : civ[(k / step) % civ.Count];
                var b = VitaBody.Make(src, "Seated_" + _sit.Count); if (b == null) continue; var F = (Map(60f + dirs[q].x, 20f + dirs[q].y) - Map(60f, 20f)).normalized;
                var s = new Sitter { b = b, p = new Vector3(t.position.x, t.position.y, t.position.z), F = F, seed = k * 1.7f }; b.Face(F); b.Sit(F, 0f); b.Ground(s.p); _sit.Add(s); SeatHeads.Add(s.p + Vector3.up * 1.1f); yield return null;
            }
            Seated = _sit.Count;
            // a few staff who walk between rooms
            if (staff.Count > 0 && _stands.Count > 3)
            {
                for (int c = 0, k = 0; c < _stands.Count && k < 6; c++)
                {
                    // start only where the floor connects to other rooms (a sample can land on an island of floor boxed in by furniture)
                    NavMeshHit hit; var start = _stands[(c * 11 + 5) % _stands.Count]; if (!NavMesh.SamplePosition(start, out hit, 2.5f, NavMesh.AllAreas)) continue;
                    int reach = 0; var tp = new NavMeshPath();
                    for (int j2 = 1; j2 <= 12 && reach < 4; j2++) { NavMeshHit h2; var o = _stands[(c * 11 + 5 + j2 * 7) % _stands.Count]; if (NavMesh.SamplePosition(o, out h2, 2f, NavMesh.AllAreas) && NavMesh.CalculatePath(hit.position, h2.position, NavMesh.AllAreas, tp) && tp.status == NavMeshPathStatus.PathComplete) reach++; }
                    if (reach < 4) continue; k++;
                    var b = VitaBody.Make(staff[k % staff.Count], "Walker_" + k); if (b == null) continue;
                    var rg = new GameObject("WalkerAgent_" + k); rg.transform.position = hit.position; var ag = rg.AddComponent<NavMeshAgent>(); ag.radius = 0.28f; ag.height = 1.75f; ag.speed = UnityEngine.Random.Range(1.05f, 1.35f); ag.angularSpeed = 260f; ag.acceleration = 4f; ag.stoppingDistance = 0.35f;
                    ag.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance; ag.autoBraking = true;
                    _walk.Add(new Walker { b = b, ag = ag, wait = UnityEngine.Random.Range(0.5f, 4f) }); Movers.Add(rg.transform); b.Face(rg.transform.forward); b.Ground(rg.transform.position); yield return null;
                }
            }
            Walking = _walk.Count;
            // people outside: visitors walking between spots on the paths and plazas around the hospital, wherever the walkable ground reaches
            Vector3 gate; Outside = 0;
            if (civ.Count > 0 && TryMap(103.7f, -6f, out gate))
            {
                NavMeshHit g0; if (NavMesh.SamplePosition(gate, out g0, 6f, NavMesh.AllAreas))
                {
                    var tp = new NavMeshPath(); var rnd = new System.Random(7);
                    for (int k = 0; k < 220 && _outs.Count < 26; k++)
                    {
                        float a2 = (float)rnd.NextDouble() * 6.2832f, d2 = 12f + (float)rnd.NextDouble() * 150f; var q = gate + new Vector3(Mathf.Cos(a2) * d2, 0, Mathf.Sin(a2) * d2); NavMeshHit h;
                        if (!NavMesh.SamplePosition(q, out h, 5f, NavMesh.AllAreas) || Mathf.Abs(h.position.y - g0.position.y) > 1.5f) continue;
                        if (VitaRooms.I != null) { bool inRoom = false; foreach (var r in VitaRooms.I.rooms) if (Mathf.Abs(h.position.x - r.centre.x) <= r.half.x + 1f && Mathf.Abs(h.position.z - r.centre.z) <= r.half.z + 1f) { inRoom = true; break; } if (inRoom) continue; }
                        if (Physics.Raycast(h.position + Vector3.up * 0.5f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore)) continue;      // under a roof: not outside
                        if (NavMesh.CalculatePath(g0.position, h.position, NavMesh.AllAreas, tp) && tp.status == NavMeshPathStatus.PathComplete) _outs.Add(h.position);
                        if (k % 20 == 19) yield return null;
                    }
                    for (int k = 0; k < 10 && _outs.Count >= 4; k++)
                    {
                        var src = k % 4 == 3 && staff.Count > 0 ? staff[k % staff.Count] : civ[k % civ.Count]; var b = VitaBody.Make(src, "Outside_" + k); if (b == null) continue;
                        var rg = new GameObject("OutsideAgent_" + k); rg.transform.position = _outs[(k * 5 + 1) % _outs.Count]; var ag = rg.AddComponent<NavMeshAgent>(); ag.radius = 0.28f; ag.height = 1.75f; ag.speed = UnityEngine.Random.Range(1.1f, 1.5f); ag.angularSpeed = 260f; ag.acceleration = 4f; ag.stoppingDistance = 0.35f; ag.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                        _walk.Add(new Walker { b = b, ag = ag, wait = UnityEngine.Random.Range(0.5f, 5f), pts = _outs }); Movers.Add(rg.transform); b.Face(rg.transform.forward); b.Ground(rg.transform.position); Outside++; yield return null;
                    }
                }
            }
        }

        void Update()
        {
            foreach (var w in _walk)
            {
                if (w.ag == null || !w.ag.isOnNavMesh) continue;
                { var hd = VitaGame.Head; if (hd != null) { var to = hd.position - w.ag.transform.position; to.y = 0; if (to.sqrMagnitude < 2.3f * 2.3f) VitaChatter.Greet(w.ag.transform.position + Vector3.up * 1.5f, w.ag.GetInstanceID()); } }      // people say hello when you pass close
                if (w.ag.pathPending) continue;
                if (!w.ag.hasPath || w.ag.remainingDistance < 0.45f)
                {
                    w.wait -= Time.deltaTime; if (w.wait > 0f) continue;
                    for (int tries = 0; tries < 5; tries++)
                    {
                        var pool = w.pts ?? _stands; var dst = pool[UnityEngine.Random.Range(0, pool.Count)]; NavMeshHit hit; if (!NavMesh.SamplePosition(dst, out hit, 2f, NavMesh.AllAreas)) continue;
                        var path = new NavMeshPath(); if (w.ag.CalculatePath(hit.position, path) && path.status == NavMeshPathStatus.PathComplete && (hit.position - w.ag.transform.position).sqrMagnitude > 9f) { w.ag.SetPath(path); break; }
                    }
                    w.wait = UnityEngine.Random.Range(3f, 9f);
                }
            }
        }

        void LateUpdate()
        {
            var head = VitaGame.Head; float dt = Time.deltaTime; bool cull = false; _cull -= dt; if (_cull <= 0f) { _cull = 0.5f; cull = true; }
            foreach (var s in _sit)
            {
                if (cull && head) { bool on = (s.p - head.position).sqrMagnitude < 34f * 34f; if (s.b.go.activeSelf != on) s.b.go.SetActive(on); }
                if (!s.b.go.activeSelf) continue; s.b.Sit(s.F, Mathf.Sin(Time.time * 0.9f + s.seed) * 1.5f); s.b.Ground(s.p);
            }
            foreach (var w in _walk)
            {
                if (w.ag == null) continue; var p = w.ag.transform.position;
                if (cull && head) { bool on = (p - head.position).sqrMagnitude < 45f * 45f; if (w.b.go.activeSelf != on) w.b.go.SetActive(on); }
                if (!w.b.go.activeSelf) continue; float sp = w.ag.velocity.magnitude; w.ph += dt * (4.5f + 4.5f * sp); var F = w.ag.transform.forward;
                w.b.Face(F); w.b.Walk(F, w.ph, Mathf.Clamp01(sp / 1.1f)); w.b.Ground(p);
            }
        }
    }

    // Slow clouds high above the campus. More and darker as the weather closes in.
    public class VitaClouds : MonoBehaviour
    {
        class Puff { public Transform t; public Renderer r; public Vector3 off; public float size; public int cloud; }
        readonly List<Puff> _puffs = new List<Puff>(); Vector3[] _centre; MaterialPropertyBlock _mpb; const int N = 30; const float Span = 1100f;
        public static void Create(VitaGame g) { new GameObject("VITA_Clouds").AddComponent<VitaClouds>().Build(); }
        void Build()
        {
            var sh = Shader.Find("Sprites/Default"); if (sh == null) return; var mat = new Material(sh); mat.mainTexture = VitaUi.Soft().texture; mat.renderQueue = 2990; _mpb = new MaterialPropertyBlock();
            var mesh = new Mesh(); mesh.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) }; mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            var rnd = new System.Random(11); Func<float, float, float> R = (a, b) => a + (float)rnd.NextDouble() * (b - a); _centre = new Vector3[N];
            for (int c = 0; c < N; c++)
            {
                _centre[c] = new Vector3(R(-Span, Span), R(300f, 460f), R(-Span, Span)); int n = 4 + rnd.Next(4);
                for (int k = 0; k < n; k++)
                {
                    var go = new GameObject("Puff"); go.transform.SetParent(transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    _puffs.Add(new Puff { t = go.transform, r = r, off = new Vector3(R(-150f, 150f), R(-18f, 24f), R(-80f, 80f)), size = R(180f, 340f), cloud = c });
                }
            }
        }
        void LateUpdate()
        {
            var head = VitaGame.Head; if (head == null || _centre == null) return; float sun = VitaWeather.Sun, wind = 4f + VitaWeather.Wind * 22f, cover = Mathf.Clamp01(1.15f - sun);
            for (int c = 0; c < N; c++) { _centre[c].x += wind * Time.deltaTime; if (_centre[c].x > Span) _centre[c].x -= 2f * Span; }
            float grey = Mathf.Lerp(0.42f, 1f, Mathf.Clamp01(sun * 1.1f)); int show = Mathf.RoundToInt(Mathf.Lerp(7f, N, cover));
            foreach (var p in _puffs)
            {
                bool on = p.cloud < show; if (p.r.enabled != on) p.r.enabled = on; if (!on) continue;
                var pos = _centre[p.cloud] + p.off; p.t.position = pos; p.t.rotation = Quaternion.LookRotation(pos - head.position); p.t.localScale = Vector3.one * p.size * Mathf.Lerp(1f, 1.5f, cover);
                _mpb.SetColor("_Color", new Color(grey, grey, grey * 1.02f, Mathf.Lerp(0.55f, 0.9f, cover))); p.r.SetPropertyBlock(_mpb);
            }
        }
    }

    // Automated tour: runs only when the build script leaves Logs/run_tour.flag. It visits rooms, opens the new panels, changes the weather,
    // saves screenshots to Logs/shots and writes Logs/tour.txt with counts and any errors Unity logged.
    public class VitaTour : MonoBehaviour
    {
        readonly List<string> _errs = new List<string>(); int _nerr;
        public static bool Wanted { get { return File.Exists("Logs/run_tour.flag"); } } public static bool Running;
        public static void Create(VitaGame g) { string mode = File.ReadAllText("Logs/run_tour.flag"); File.Delete("Logs/run_tour.flag"); Running = true; var t = new GameObject("VITA_Tour").AddComponent<VitaTour>(); t.StartCoroutine(t.Run(g, mode.Contains("quit"))); }
        void OnLog(string c, string st, LogType type) { if (type != LogType.Exception && type != LogType.Error) return; _nerr++; if (_errs.Count < 30) _errs.Add(type + ": " + c + " @ " + (st ?? "").Split('\n')[0]); }

        static string Nearest(AutoDoor[] doors, Vector3 pos)
        {
            var l = new List<AutoDoor>(doors); l.Sort((x, y) => (x.Centre - pos).sqrMagnitude.CompareTo((y.Centre - pos).sqrMagnitude)); var sb = new System.Text.StringBuilder();
            for (int k = 0; k < 2 && k < l.Count; k++) sb.Append(l[k].name).Append(l[k].slide ? " slide" : " swing").Append(" width ").Append(l[k].width.ToString("0.00")).Append(" dist ").Append(Vector3.Distance(l[k].Centre, pos).ToString("0.0")).Append(" open ").Append(l[k].Open.ToString("0.00")).Append(" moved ").Append(l[k].Moved.ToString("0.00")).Append(" m;  ");
            return sb.ToString();
        }
        static string RoomAt(VitaRooms rooms, Vector3 pos) { if (rooms != null) foreach (var r in rooms.rooms) if (Mathf.Abs(pos.x - r.centre.x) <= r.half.x && Mathf.Abs(pos.z - r.centre.z) <= r.half.z) return r.n; return "(none)"; }
        static string Blocker(Vector3 feet)
        {
            foreach (var c in Physics.OverlapCapsule(feet + Vector3.up * 0.40f, feet + Vector3.up * 1.55f, 0.27f, ~0, QueryTriggerInteraction.Ignore))
            { if (c.GetComponentInParent<VitaPlayer>() || c.GetComponentInParent<VitaNPC>() || c.GetComponent<AutoDoor>()) continue; return c.name; }
            return null;
        }
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame(); Texture2D tex = null;
            try { tex = ScreenCapture.CaptureScreenshotAsTexture(); } catch (Exception) { }
            if (tex != null)
            {
                int w = Mathf.Min(960, tex.width), h = Mathf.RoundToInt(tex.height * (w / (float)tex.width)); var rt = RenderTexture.GetTemporary(w, h, 0); Graphics.Blit(tex, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                var small = new Texture2D(w, h, TextureFormat.RGB24, false); small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                Directory.CreateDirectory("Logs/shots"); File.WriteAllBytes("Logs/shots/" + name + ".jpg", small.EncodeToJPG(70)); Destroy(tex); Destroy(small);
            }
        }

        IEnumerator Run(VitaGame g, bool quit)
        {
            Application.logMessageReceived += OnLog; var log = new System.Text.StringBuilder(); var p = g.Desk; int xp0 = PlayerPrefs.GetInt("vita_xp", 0);
            yield return new WaitForSeconds(6.6f); yield return Shot("t00_intro_title");
            float t0 = Time.time; while (VitaGame.IntroOn && Time.time - t0 < 30f) yield return null; log.AppendLine("intro ended after " + (Time.time - t0 + 6.6f).ToString("0.0") + " s");
            yield return new WaitForSeconds(2.5f); yield return Shot("t01_menu");
            var w0 = new List<Vector3>(); foreach (var mv in VitaCrowd.Movers) w0.Add(mv ? mv.position : Vector3.zero);
            var rooms = VitaRooms.I; string[] names = { "Staff Lounge", "Exam 1" }; int k = 10;
            if (rooms != null && p != null)
                foreach (var nm in names)
                {
                    VitaRooms.Room r = null; foreach (var x in rooms.rooms) if (x.n.Contains(nm)) { r = x; break; } if (r == null) { log.AppendLine("room not found: " + nm); continue; }
                    var c = r.centre - new Vector3(Mathf.Max(0f, r.half.x - 0.7f), 0, Mathf.Max(0f, r.half.z - 0.7f)); p.TeleportTo(new Vector3(c.x, r.centre.y, c.z), 0f); yield return null; p.Look(r.centre + Vector3.up * 0.9f);
                    yield return new WaitForSeconds(0.9f); yield return Shot("t" + (k++) + "_" + nm.Replace(" ", "").Replace("/", ""));
                }
            // doors: stand where a player would and record whether the nearest doors actually moved
            var doors = FindObjectsByType<AutoDoor>(FindObjectsSortMode.None); int nslide = 0; foreach (var d in doors) if (d.slide) nslide++; log.AppendLine("doors " + doors.Length + "  sliding " + nslide + "  repaired at start " + VitaPlus.DoorsRepaired + "  cars " + FindObjectsByType<VitaCar>(FindObjectsSortMode.None).Length);
            if (p != null)
            {
                Vector3 da, db; var stt = GameObject.Find("SPAWN_Training");
                if (stt && VitaCrowd.TryMap(34.075f, 7.5f, out db)) { p.TeleportTo(stt.transform.position, 0f); yield return null; p.Look(db + Vector3.up * 1.3f); yield return new WaitForSeconds(2.5f); yield return Shot("t60_door_bayA"); log.AppendLine("bayA door: " + Nearest(doors, p.transform.position)); }
                if (VitaCrowd.TryMap(103.5f, 1.9f, out da) && VitaCrowd.TryMap(103.5f, 7f, out db)) { p.TeleportTo(da, 0f); yield return null; p.Look(db + Vector3.up * 1.3f); yield return new WaitForSeconds(2.5f); yield return Shot("t61_door_vestibule"); log.AppendLine("vestibule door: " + Nearest(doors, p.transform.position)); }
                if (VitaCrowd.TryMap(103.7f, -3.0f, out da) && VitaCrowd.TryMap(103.7f, 2f, out db)) { p.TeleportTo(da + Vector3.up * 0.4f, 0f); yield return null; p.Look(db + Vector3.up * 1.3f); yield return new WaitForSeconds(2.5f); yield return Shot("t62_door_entrance"); log.AppendLine("entrance door: " + Nearest(doors, p.transform.position)); }
                // every door: stand in front of it, wait, then sweep a body-sized capsule through the opening to prove a player fits
                int opened = 0, clear = 0; var shut = new List<string>(); var blocked = new List<string>();
                int lockedN = 0; var lockedNames = new List<string>();
                foreach (var d in doors)
                {
                    if (d.locked) { lockedN++; lockedNames.Add(d.name + " (behind it: " + d.lockedBy + ", rooms " + RoomAt(rooms, d.Closed.center - (d.Closed.size.x < d.Closed.size.z ? Vector3.right : Vector3.forward)) + " | " + RoomAt(rooms, d.Closed.center + (d.Closed.size.x < d.Closed.size.z ? Vector3.right : Vector3.forward)) + ")"); continue; }
                    var b = d.Closed; var n = b.size.x < b.size.z ? Vector3.right : Vector3.forward; var c = new Vector3(b.center.x, b.min.y, b.center.z);
                    p.TeleportTo(c - n * 0.9f + Vector3.up * 0.05f, 0f); yield return new WaitForSeconds(1.05f);
                    var col = d.GetComponent<Collider>(); bool isOpen = d.Open > 0.9f && (col == null || !col.enabled) && (!d.slide || d.Moved > 0.5f);
                    if (!isOpen) { if (shut.Count < 20) shut.Add(d.name + " open " + d.Open.ToString("0.00") + " moved " + d.Moved.ToString("0.00")); continue; }
                    opened++; string hit = null; var a = c - n * 1.0f;
                    foreach (var h in Physics.CapsuleCastAll(a + Vector3.up * 0.45f, a + Vector3.up * 1.5f, 0.22f, n, 2.0f, ~0, QueryTriggerInteraction.Ignore))
                    { if (h.distance <= 0f || h.normal.y > 0.6f || h.collider.GetComponentInParent<VitaPlayer>()) continue; hit = h.collider.name + " at " + h.distance.ToString("0.0") + " m, its centre " + h.collider.bounds.center.ToString("0.0") + " size " + h.collider.bounds.size.ToString("0.0"); break; }
                    if (hit == null) clear++; else if (blocked.Count < 20) blocked.Add(d.name + " at " + c.ToString("0.0") + " normal " + n.ToString("0") + " width " + d.width.ToString("0.00") + " rooms " + RoomAt(rooms, c - n * 1.0f) + " | " + RoomAt(rooms, c + n * 1.0f) + " <- " + hit);
                }
                log.AppendLine("all doors: opened " + opened + " of " + (doors.Length - lockedN) + ", clear walk-through " + clear + " of " + opened + ", kept shut because equipment stands behind them " + lockedN + " " + string.Join(", ", lockedNames.ToArray()));
                foreach (var x in shut) log.AppendLine("  did not open: " + x); foreach (var x in blocked) log.AppendLine("  blocked: " + x);
                // every room: land where the teleport menu would put you, and check the floor, the room sign, the person and the "!" marker
                if (rooms != null)
                {
                    int fell = 0, unseen = 0, moved = 0, noSpot = 0, noNpc = 0, tasks = 0, npcStuck = 0, farMark = 0, badTalk = 0; var notes = new List<string>();
                    foreach (var r in rooms.rooms)
                    {
                        var spot = VitaRooms.SafeSpot(r); string cb = Blocker(r.centre);
                        if (cb != null) { moved++; if (!VitaRooms.Free(spot)) { noSpot++; if (notes.Count < 40) notes.Add(r.n + ": no free standing spot (centre is inside " + cb + ")"); } }
                        p.TeleportTo(spot, 0f); yield return new WaitForSeconds(0.3f);
                        if (p.transform.position.y < r.centre.y - 0.6f) { fell++; if (notes.Count < 40) notes.Add(r.n + ": player fell through the floor"); }
                        if (!r.seen) { unseen++; if (notes.Count < 40) notes.Add(r.n + ": room not recognised when standing in it"); }
                        if (r.task == null) continue; tasks++;
                        if (r.talk == null || r.talk.Length < 5 || r.right < 0 || r.right > 2) { badTalk++; if (notes.Count < 40) notes.Add(r.n + ": dialogue data incomplete"); }
                        if (r.npc == null) { noNpc++; if (notes.Count < 40) notes.Add(r.n + ": no person assigned"); }
                        else { string nb = Blocker(r.npc.standPos); if (nb != null) { npcStuck++; if (notes.Count < 40) notes.Add(r.n + ": person stands inside " + nb); } }
                        if (r.marker == null) { if (notes.Count < 40) notes.Add(r.n + ": no ! marker"); }
                        else
                        {
                            var m = r.marker.position; bool inside = Mathf.Abs(m.x - r.centre.x) <= r.half.x + 0.3f && Mathf.Abs(m.z - r.centre.z) <= r.half.z + 0.3f;
                            // the task starts within 2.6 m of the marker: is there a free standing spot that close?
                            bool reach = false; for (float dx = -2.4f; dx <= 2.4f && !reach; dx += 0.4f) for (float dz = -2.4f; dz <= 2.4f && !reach; dz += 0.4f) { if (dx * dx + dz * dz > 2.4f * 2.4f) continue; var q = new Vector3(m.x + dx, r.centre.y, m.z + dz); if (Mathf.Abs(q.x - r.centre.x) <= r.half.x && Mathf.Abs(q.z - r.centre.z) <= r.half.z && VitaRooms.Free(q)) reach = true; }
                            if (!inside || !reach) { farMark++; if (notes.Count < 40) notes.Add(r.n + ": ! marker " + (!inside ? "outside the room" : "cannot be reached")); }
                        }
                    }
                    log.AppendLine("all rooms " + rooms.rooms.Count + ": fell " + fell + ", not recognised " + unseen + ", centre blocked so landing moved " + moved + ", no free spot " + noSpot + "; tasks " + tasks + ": no person " + noNpc + ", person inside furniture " + npcStuck + ", marker unreachable " + farMark + ", bad dialogue " + badTalk);
                    foreach (var x in notes) log.AppendLine("  " + x);
                }
                // elevator: ride from level 1 to every floor and back, and look down each corridor
                if (VitaFloors.Count > 1)
                {
                    p.TeleportTo(VitaFloors.Pad(0), 0f); yield return new WaitForSeconds(0.4f); string er = "";
                    for (int fl = 1; fl < VitaFloors.Count; fl++)
                    {
                        VitaFloors.Ride(fl); float wt = 0f; yield return new WaitForSeconds(0.5f); while (VitaFloors.Riding && wt < 20f) { wt += Time.deltaTime; yield return null; } yield return new WaitForSeconds(0.4f);
                        er += " L" + (fl + 1) + " height " + p.transform.position.y.ToString("0.0") + (Mathf.Abs(p.transform.position.y - VitaFloors.Pad(fl).y) < 0.6f ? " ok" : " WRONG") + ";"; p.Look(VitaFloors.LookAt(fl) + Vector3.up * 1.4f); yield return new WaitForSeconds(0.3f); yield return Shot("t7" + fl + "_floor" + (fl + 1));
                    }
                    VitaFloors.Ride(0); { float wt = 0f; yield return new WaitForSeconds(0.5f); while (VitaFloors.Riding && wt < 25f) { wt += Time.deltaTime; yield return null; } } yield return new WaitForSeconds(0.4f);
                    er += " back on L1 height " + p.transform.position.y.ToString("0.0") + (Mathf.Abs(p.transform.position.y - VitaFloors.Pad(0).y) < 0.6f ? " ok" : " WRONG"); log.AppendLine("elevator ride:" + er);
                }
                // cars: get in, look, get out
                if (VitaCar.All.Count > 0)
                {
                    var car = VitaCar.All[0]; string cerr = ""; bool inCar = false;
                    p.TeleportTo(car.Centre + Vector3.right * 2.6f - Vector3.up * 0.6f, 0f); yield return new WaitForSeconds(0.3f);
                    try { car.Enter(p); inCar = VitaCar.Current == car && p.Driving; } catch (Exception e) { cerr = e.GetType().Name + " " + e.Message; }
                    yield return new WaitForSeconds(0.6f); yield return Shot("t63_car");
                    try { if (VitaCar.Current == car) car.Exit(p); } catch (Exception e) { cerr += " exit " + e.GetType().Name + " " + e.Message; }
                    yield return new WaitForSeconds(0.3f);
                    log.AppendLine("cars " + VitaCar.All.Count + ": get in " + inCar + ", get out " + (VitaCar.Current == null && !p.Driving) + ", player ends " + (p.transform.position - car.Centre).magnitude.ToString("0.0") + " m from car " + cerr);
                }
                else log.AppendLine("cars 0");
            }
            if (p != null)
            {
                VitaView.TogglePov(); yield return new WaitForSeconds(1.0f); yield return Shot("t30_third_person"); p.Seated = true; yield return new WaitForSeconds(0.8f); yield return Shot("t31_sit"); p.Seated = false; VitaView.TogglePov(); yield return new WaitForSeconds(0.4f);
                VitaSettings.Toggle(); yield return new WaitForSeconds(0.4f); yield return Shot("t40_settings"); VitaSettings.Toggle();
                VitaAssist.Demo("my nose is bleeding"); yield return new WaitForSeconds(0.4f); yield return Shot("t41_assist"); VitaAssist.Close();
                Vector3 bp, bf; if (VitaBoards.First(out bp, out bf)) { p.TeleportTo(new Vector3(bp.x, bp.y - 1.6f, bp.z) - bf * 1.9f, 0f); yield return null; p.Look(bp); yield return new WaitForSeconds(1.2f); yield return Shot("t42_smartboard"); }
                g.Award(300, "Tour test"); yield return new WaitForSeconds(0.7f); yield return Shot("t43_win");
                VitaTale.Begin(Mode.Training, Scn.Hemorrhage); yield return new WaitForSeconds(1.6f); yield return Shot("t44_story");
                Vector3 op, ol; if (VitaCrowd.TryMap(103.7f, -10f, out op) && VitaCrowd.TryMap(103.7f, 2f, out ol)) { p.TeleportTo(op + Vector3.up * 0.4f, 0f); yield return new WaitForSeconds(0.6f); p.Look(ol + Vector3.up * 3.5f); }
                VitaWeather.Force(4); yield return new WaitForSeconds(9f); yield return Shot("t50_storm"); VitaStrike.Fire(false, true); yield return null; yield return Shot("t52_lightning"); yield return new WaitForSeconds(1.5f); if (VitaCrowd.TryMap(103.7f, 2f, out ol)) p.Look(ol + Vector3.up * 9f); VitaWeather.Force(1); yield return new WaitForSeconds(8f); VitaSky.Demo(); yield return Shot("t51_clouds"); yield return new WaitForSeconds(11f); if (VitaCrowd.TryMap(103.7f, 2f, out ol)) p.Look(ol + Vector3.up * 40f); yield return Shot("t53_sky");
                VitaWeather.Force(-1);
            }
            log.AppendLine("rooms " + (rooms ? rooms.rooms.Count : 0) + "  boards " + VitaBoards.Count + "  pickups " + VitaPickups.Count + "  seated " + VitaCrowd.Seated + "  walkers " + VitaCrowd.Walking + "  movers " + VitaCrowd.Movers.Count);
            { int stuck = 0; for (int wi = 0; wi < w0.Count && wi < VitaCrowd.Movers.Count; wi++) if (VitaCrowd.Movers[wi] && (VitaCrowd.Movers[wi].position - w0[wi]).magnitude < 1.5f) stuck++; log.AppendLine("walkers that did not move during the test: " + stuck + " of " + w0.Count); }
            log.AppendLine("radio stations " + VitaRadio.Stations + " at " + VitaRadio.Position.ToString("0.0") + " in " + RoomAt(rooms, VitaRadio.Position) + "   visitor conversations " + VitaChatter.Exchanges + "   seats with people " + VitaCrowd.SeatHeads.Count);
            log.AppendLine("sky: birds " + VitaSky.Birds + ", plane flying " + VitaSky.PlaneUp + ", helicopter flying " + VitaSky.HeliUp);
            log.AppendLine("people walking outside " + VitaCrowd.Outside);
            log.AppendLine(VitaTraffic.Report);
            log.AppendLine("elevator stops " + VitaFloors.Count);
            log.AppendLine("season " + VitaSeason.Now + "   radio dancers " + VitaRadio.Dancers);
            log.AppendLine("outdoor motion: " + VitaOutdoor.Counts);
            {   // walk every upper-floor route with a body the size of the player and report anything that stops it
                int blocked = 0; var what = new Dictionary<string, int>(); var where = new List<string>();
                for (int w = 0; w < VitaFloors.Walks.Count; w++)
                {
                    Vector3 a0 = VitaFloors.Walks[w].Key, b0 = VitaFloors.Walks[w].Value, dir = b0 - a0; float dist = dir.magnitude; if (dist < 0.1f) continue; dir /= dist; bool stop = false; string nm = "";
                    foreach (var c0 in Physics.OverlapCapsule(a0 + Vector3.up * 0.6f, a0 + Vector3.up * 1.5f, 0.27f, ~0, QueryTriggerInteraction.Ignore)) { if (c0.GetComponent<CharacterController>()) continue; stop = true; nm = c0.name + " (at the start)"; break; }
                    if (!stop) foreach (var h0 in Physics.CapsuleCastAll(a0 + Vector3.up * 0.6f, a0 + Vector3.up * 1.5f, 0.27f, dir, dist, ~0, QueryTriggerInteraction.Ignore)) { if (h0.collider.GetComponent<CharacterController>()) continue; stop = true; nm = h0.collider.name + " after " + h0.distance.ToString("0.0") + " m"; break; }
                    if (stop) { blocked++; int c1; what.TryGetValue(nm.Split(' ')[0], out c1); what[nm.Split(' ')[0]] = c1 + 1; if (where.Count < 8) where.Add(VitaFloors.WalkNames[w] + ": " + nm); }
                }
                var sbw = new System.Text.StringBuilder(); foreach (var kv in what) sbw.Append(kv.Key + " x" + kv.Value + "  ");
                log.AppendLine("upper-floor walks: " + VitaFloors.Walks.Count + " routes, blocked " + blocked + (blocked > 0 ? "  by: " + sbw + " | " + string.Join("; ", where.ToArray()) : ""));
            }
            if (VitaFloors.TaskCount > 0) { var tp = VitaFloors.TaskPos(0); p.TeleportTo(tp - Vector3.right * 0.0f + new Vector3(0f, 0.1f, 0f), 0f); yield return new WaitForSeconds(0.6f); p.Look(tp + new Vector3(0f, 1.5f, 1.4f)); yield return new WaitForSeconds(2f); yield return Shot("t87_floor_task"); for (int tk = 0; tk < VitaFloors.TaskCount; tk++) { p.TeleportTo(VitaFloors.TaskPos(tk) + new Vector3(0f, 0.1f, 0f), 0f); yield return new WaitForSeconds(0.5f); }
                log.AppendLine("floor stations " + VitaFloors.TaskCount + ", checked off by standing on each pad: " + VitaFloors.TasksDone); }
            log.AppendLine("decision drills: " + VitaDrills.SelfTest(VitaGame.I));
            {   // LAN multiplayer: switch it on and see whether another player on the network shows up (the test starts a second, scripted player beside this one)
                VitaNet.Toggle(); yield return new WaitForSeconds(7f); log.AppendLine("multiplayer: on " + VitaNet.On + ", other players seen " + VitaNet.Peers);
                var hp = VitaGame.Head ? VitaGame.Head.position : p.transform.position; p.Look(new Vector3(hp.x + 2.5f, hp.y - 0.5f, hp.z)); yield return new WaitForSeconds(2f); yield return Shot("t88_multiplayer"); if (VitaNet.On) VitaNet.Toggle();
            }
            {   // the asset packs: portals in the park, flowers in the lobby, a pack sky, a pack lightning bolt
                    log.AppendLine("packs: " + VitaPacks.Report); Vector3 kp, kl;
                    if (VitaPacks.PortalView(out kp, out kl)) { p.TeleportTo(kp + Vector3.up * 0.3f, 0f); yield return new WaitForSeconds(0.5f); p.Look(kl); yield return new WaitForSeconds(2.5f); yield return Shot("t81_portals"); log.AppendLine("portal travel: " + VitaPacks.TestTravel()); yield return new WaitForSeconds(1.2f); yield return Shot("t82_portal_arrival"); }
                    if (VitaPacks.SkyCount > 0) { VitaPacks.CycleSky(1); yield return new WaitForSeconds(1.5f); yield return Shot("t83_sky_" + VitaPacks.SkyName.Replace(" ", "_")); VitaStrike.Fire(false, true); yield return new WaitForSeconds(0.04f); yield return Shot("t84_pack_bolt"); yield return new WaitForSeconds(1.2f); VitaPacks.CycleSky(-1); }
                    if (VitaPacks.FlowerView(out kp, out kl)) { p.TeleportTo(kp, 0f); yield return new WaitForSeconds(0.5f); p.Look(kl); yield return new WaitForSeconds(2f); yield return Shot("t85_flowers"); }
                    if (VitaPacks.GreeterView(out kp, out kl)) { p.TeleportTo(kp, 0f); yield return new WaitForSeconds(0.5f); p.Look(kl); yield return new WaitForSeconds(2.5f); yield return Shot("t86_greeter"); }
            }
            {   // frame rate at each graphics preset, standing outside by the emergency entrance
                Vector3 qp, ql; if (VitaCrowd.TryMap(103.7f, -10f, out qp) && VitaCrowd.TryMap(60f, -34f, out ql)) { p.TeleportTo(qp + Vector3.up * 0.4f, 0f); yield return new WaitForSeconds(0.5f); p.Look(ql + Vector3.up * 3f); }
                int keep = VitaQuality.Level;
                for (int lv = 0; lv < 4; lv++) { VitaQuality.Set(lv, false); yield return new WaitForSeconds(3f); int f0 = Time.frameCount; float t1 = Time.realtimeSinceStartup; yield return new WaitForSeconds(3f); float fpsq = (Time.frameCount - f0) / Mathf.Max(0.01f, Time.realtimeSinceStartup - t1); log.AppendLine("graphics " + VitaQuality.Names[lv] + ": " + fpsq.ToString("0") + " fps outdoors   (" + VitaQuality.Snapshot() + ")"); if (lv == 2) yield return Shot("t80_outdoor_high"); }
                VitaQuality.Set(keep, false); log.AppendLine("errors logged by the game " + VitaQuality.Errors);
                {   // where the frame time goes: switch one thing off at a time, measure, switch it back on
                    float baseFps = 0f;
                    string[] sysNames = { "(everything on)", "VITA_Outdoor", "VITA_Traffic", "VITA_Sky", "VITA_Season", "VITA_Crowd", "VITA_Clouds", "VITA_Packs", "VITA_Floors", "VITA_Weather" };
                    foreach (var sn in sysNames)
                    {
                        var so = sn[0] == '(' ? null : GameObject.Find(sn); if (sn[0] != '(' && so == null) continue; if (so) so.SetActive(false);
                        yield return new WaitForSeconds(1f); int fa = Time.frameCount; float ta = Time.realtimeSinceStartup; yield return new WaitForSeconds(2.5f); float fpsx = (Time.frameCount - fa) / Mathf.Max(0.01f, Time.realtimeSinceStartup - ta);
                        if (so) so.SetActive(true); if (sn[0] == '(') baseFps = fpsx; log.AppendLine("cost test, " + sn + " off: " + fpsx.ToString("0") + " fps" + (sn[0] == '(' ? "" : "  (gain " + (fpsx - baseFps).ToString("+0;-0") + ")"));
                    }
                    {   // all particles hidden
                        var prs = FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None); foreach (var r0 in prs) r0.enabled = false; yield return new WaitForSeconds(1f); int fa = Time.frameCount; float ta = Time.realtimeSinceStartup; yield return new WaitForSeconds(2.5f);
                        log.AppendLine("cost test, all " + prs.Length + " particle renderers off: " + ((Time.frameCount - fa) / Mathf.Max(0.01f, Time.realtimeSinceStartup - ta)).ToString("0") + " fps"); foreach (var r0 in prs) if (r0) r0.enabled = true;
                    }
                    {   // which particle effects cost the most: hide one group at a time
                        var groups = new Dictionary<string, List<ParticleSystemRenderer>>();
                        foreach (var r0 in FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None))
                        { if (!r0.enabled) continue; string key = r0.transform.root.name + " / " + System.Text.RegularExpressions.Regex.Replace(r0.name, "[0-9_ ]+$", ""); List<ParticleSystemRenderer> l0; if (!groups.TryGetValue(key, out l0)) { l0 = new List<ParticleSystemRenderer>(); groups[key] = l0; } l0.Add(r0); }
                        var rows = new List<KeyValuePair<float, string>>();
                        foreach (var kv in groups)
                        {
                            int alive = 0; float size = 0f; foreach (var r0 in kv.Value) { var ps0 = r0.GetComponent<ParticleSystem>(); if (ps0) { alive += ps0.particleCount; size = Mathf.Max(size, ps0.main.startSize.constantMax); } r0.enabled = false; }
                            yield return new WaitForSeconds(0.5f); int fa = Time.frameCount; float ta = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f); float fx = (Time.frameCount - fa) / Mathf.Max(0.01f, Time.realtimeSinceStartup - ta);
                            foreach (var r0 in kv.Value) if (r0) r0.enabled = true; rows.Add(new KeyValuePair<float, string>(fx - baseFps, kv.Key + ": " + kv.Value.Count + " systems, " + alive + " particles alive, largest size " + size.ToString("0.00") + " m -> " + fx.ToString("0") + " fps"));
                        }
                        rows.Sort((x, y) => y.Key.CompareTo(x.Key)); for (int q = 0; q < rows.Count && q < 14; q++) log.AppendLine("particle cost, off " + rows[q].Value + "  (gain " + rows[q].Key.ToString("+0;-0") + ")");
                        log.AppendLine("particle groups " + groups.Count);
                    }
                    {   // trees hidden, then every renderer outside the building hidden
                        foreach (var r0 in VitaOutdoor.TreeRends) if (r0) r0.enabled = false; yield return new WaitForSeconds(1f); int fa = Time.frameCount; float ta = Time.realtimeSinceStartup; yield return new WaitForSeconds(2.5f);
                        log.AppendLine("cost test, " + VitaOutdoor.TreeRends.Count + " tree renderers off: " + ((Time.frameCount - fa) / Mathf.Max(0.01f, Time.realtimeSinceStartup - ta)).ToString("0") + " fps"); foreach (var r0 in VitaOutdoor.TreeRends) if (r0) r0.enabled = true;
                        var all = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None); var off = new List<MeshRenderer>(); foreach (var r0 in all) if (r0.enabled && (r0.name.StartsWith("CTX_") || r0.name.StartsWith("XW_") || r0.name.StartsWith("ENV_") || r0.name.StartsWith("CAMPUS_"))) { r0.enabled = false; off.Add(r0); }
                        yield return new WaitForSeconds(1f); fa = Time.frameCount; ta = Time.realtimeSinceStartup; yield return new WaitForSeconds(2.5f);
                        log.AppendLine("cost test, " + off.Count + " city, campus and vehicle meshes off (of " + all.Length + " meshes): " + ((Time.frameCount - fa) / Mathf.Max(0.01f, Time.realtimeSinceStartup - ta)).ToString("0") + " fps"); foreach (var r0 in off) if (r0) r0.enabled = true;
                    }
                    log.AppendLine("lights " + FindObjectsByType<Light>(FindObjectsSortMode.None).Length + "  cameras " + FindObjectsByType<Camera>(FindObjectsSortMode.None).Length + "  audio sources " + FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length + "  scripts " + FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Length);
                }
            }
            log.AppendLine("fps " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0")); log.AppendLine("errors " + _nerr); foreach (var e in _errs) log.AppendLine("  " + e);
            File.WriteAllText("Logs/tour.txt", log.ToString()); Application.logMessageReceived -= OnLog; PlayerPrefs.SetInt("vita_xp", xp0); PlayerPrefs.Save(); Running = false;
#if UNITY_EDITOR
            if (quit) UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
