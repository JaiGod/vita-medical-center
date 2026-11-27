// VITA Medical Center: free Unity Asset Store packs wired into the hospital. Every pack used here is credited in the portfolio.
// Stone portals in the park (walk through one to come out of the next), potted flowers in the lobby, the Lightning Bolt pack for storm strikes,
// extra skies you can switch between, and fireworks. Each part is skipped quietly if its pack is not in the project.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Vita
{
    public class VitaPacks : MonoBehaviour
    {
        static VitaPacks _i; VitaGame _g; static Material[] _skies; public static int Sky; public static string Report = "not built";
        struct Gate { public Vector3 pos, outDir; public string place; }
        readonly List<Gate> _gates = new List<Gate>(); readonly List<Vector3> _pots = new List<Vector3>(); float _cool; Vector3 _ringC, _lobbyMid; Transform _chan, _chanTag; Animator _chanAnim; float _greetT = -99f, _restOff = -1f; bool _hasRest;

        public static GameObject Load(string n) { return Resources.Load<GameObject>("Packs/" + n); }
        public static void Create(VitaGame g) { _skies = null; Sky = 0; Report = "building"; _i = new GameObject("VITA_Packs").AddComponent<VitaPacks>(); _i._g = g; _i.StartCoroutine(_i.Build()); }

        // ---------------------------------------------------------------- lightning (Lightning Bolt Effect for Unity, Digital Ruby)
        static void Set(Component c, string field, object v) { var f = c.GetType().GetField(field); if (f != null) f.SetValue(c, v); }
        public static LineRenderer Bolt(Transform parent, Vector3 a, Vector3 b, float width, float chaos, int gens)
        {
            var pf = Load("Bolt"); if (pf == null) return null;
            var go = Instantiate(pf, parent); go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var s = go.GetComponent("LightningBoltScript"); var lr = go.GetComponent<LineRenderer>(); if (s == null || lr == null) { Destroy(go); return null; }
            Set(s, "StartObject", null); Set(s, "EndObject", null); Set(s, "StartPosition", a); Set(s, "EndPosition", b); Set(s, "Generations", gens); Set(s, "Duration", 0.07f); Set(s, "ChaosFactor", chaos); Set(s, "ManualMode", false);
            lr.useWorldSpace = true; lr.widthCurve = AnimationCurve.Constant(0f, 1f, 1f); lr.widthMultiplier = width; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false; return lr;
        }

        // ---------------------------------------------------------------- fireworks (Cartoon FX Remaster Free, Jean Moreno)
        public static void Firework(Vector3 pos)
        {
            var pf = Load("FX_Firework1"); if (pf == null) return; var go = Instantiate(pf, pos, Quaternion.identity); go.transform.localScale = Vector3.one * 7f;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null && mb.GetType().Name.StartsWith("CFXR_Effect")) Destroy(mb);      // no camera shake: this is VR
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false; foreach (var au in go.GetComponentsInChildren<AudioSource>(true)) au.enabled = false;
            Destroy(go, 7f);
        }

        // ---------------------------------------------------------------- skies (Free HDR Sky, ProAssets; AllSky Free, rpgwhitelock)
        static void Skies() { if (_skies != null) return; _skies = Resources.LoadAll<Material>("Packs/Sky"); Array.Sort(_skies, (x, y) => string.CompareOrdinal(x.name, y.name)); }
        public static int SkyCount { get { Skies(); return _skies.Length; } }
        public static string SkyName { get { Skies(); return Sky <= 0 || Sky > _skies.Length ? "Weather sky" : _skies[Sky - 1].name.Replace("Skybox_", "").Replace("AllSky_", "").Replace(" Equirect", "").Replace("_", " "); } }
        public static void CycleSky(int dir) { Skies(); int n = _skies.Length + 1; Sky = ((Sky + dir) % n + n) % n; VitaWeather.UseSky(Sky == 0 ? null : _skies[Sky - 1]); }

        // ---------------------------------------------------------------- build
        IEnumerator Build()
        {
            Vector3 p; float t0 = Time.time; while (!VitaCrowd.TryMap(0f, 0f, out p) && Time.time - t0 < 25f) yield return null;
            yield return new WaitForSeconds(2f);
            var log = new StringBuilder();
            try { Portals(log); } catch (Exception e) { log.AppendLine("portals failed: " + e.Message); }
            try { Flowers(log); } catch (Exception e) { log.AppendLine("flowers failed: " + e.Message); }
            try { Greeter(log); } catch (Exception e) { log.AppendLine("greeter failed: " + e.Message); }
            float tf = Time.time; while (VitaFloors.Count < 4 && Time.time - tf < 25f) yield return null; yield return new WaitForSeconds(1f);
            try { FloorPlants(log); } catch (Exception e) { log.AppendLine("floor plants failed: " + e.Message); }
            Skies(); foreach (var m in _skies) log.AppendLine("sky " + m.name + " (" + m.shader.name + ")");
            Report = _gates.Count + " stone portals, " + _pots.Count + " flower pots, " + _skies.Length + " extra skies, lightning pack " + (Load("Bolt") != null ? "yes" : "no") + ", firework pack " + (Load("FX_Firework1") != null ? "yes" : "no") + ", greeter " + (_chan ? "yes" : "no");
            log.AppendLine(Report);
            try { Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/packs.txt", log.ToString()); } catch { }
        }

        static bool FindBounds(string name, out Bounds b)
        {
            b = new Bounds(); var go = GameObject.Find(name); if (go == null) return false; var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return false;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return true;
        }
        // the ground under a point: the highest surface near the expected height that is not a tree or a car
        static float GroundY(Vector3 at, float expect)
        {
            float best = float.MinValue; foreach (var h in Physics.RaycastAll(new Vector3(at.x, expect + 60f, at.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
            { string n = h.collider.name; if (n.StartsWith("XW_Tree") || n.StartsWith("XW_CAR") || n.StartsWith("PACK_")) continue; if (Mathf.Abs(h.point.y - expect) < 2.5f && h.point.y > best) best = h.point.y; }
            return best == float.MinValue ? expect : best;
        }
        static Bounds MeshBounds(GameObject go, Vector3 fallback)
        {
            var b = new Bounds(fallback, Vector3.zero); bool any = false;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { if (!r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }

        // ---------------------------------------------------------------- stone portals (Stone portal, Ordoss)
        void Portals(StringBuilder log)
        {
            string[] cols = { "Blue", "Green", "Purple", "Yellow", "Red" };
            Bounds fb; if (!FindBounds("CTX_Fountain_Park", out fb)) { log.AppendLine("portals: park fountain not found"); return; }
            _ringC = fb.center; float R = Mathf.Max(fb.extents.x, fb.extents.z) + 8f; if (R > 30f) R = 14f; float baseY = fb.min.y;
            for (int k = 0; k < 4; k++)
            {
                Vector3 pos = _ringC, dir = Vector3.forward; bool ok = false;
                for (int tries = 0; tries < 5 && !ok; tries++)
                {   // a clear spot on the ring: not inside a tree, bench or lamp
                    float a = (45f + 90f * k + 18f * tries) * Mathf.Deg2Rad; dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); pos = _ringC + dir * R; pos.y = GroundY(pos, baseY);
                    ok = !Physics.CheckSphere(pos + Vector3.up * 1.9f, 1.4f, ~0, QueryTriggerInteraction.Ignore);
                }
                Place(cols[k], pos, dir, "park fountain", log);
            }
            Bounds gb; if (FindBounds("CTX_Healing_Garden", out gb))
            { var pos = gb.center; pos.y = GroundY(pos, gb.min.y); var dir = _ringC - pos; dir.y = 0f; Place(cols[4], pos, dir.sqrMagnitude > 1f ? dir.normalized : Vector3.forward, "healing garden", log); }
            log.AppendLine("portals " + _gates.Count + ", ring radius " + R.ToString("0.0") + " m around " + _ringC.ToString("0.0"));
        }
        void Place(string col, Vector3 pos, Vector3 outDir, string place, StringBuilder log)
        {
            var pf = Load("Portal_" + col); if (pf == null) { log.AppendLine("portal prefab missing: " + col); return; }
            var go = Instantiate(pf); go.name = "PACK_Portal_" + col; go.transform.position = pos; go.transform.rotation = Quaternion.LookRotation(outDir, Vector3.up);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { string n = r.name.ToLowerInvariant(); if (n.Contains("floor") || n.Contains("plane") || n.Contains("ground")) r.enabled = false; }
            var b = MeshBounds(go, pos); float h = b.size.y, s = h > 0.05f ? 3.6f / h : 1f; go.transform.localScale = go.transform.localScale * s;
            b = MeshBounds(go, pos); go.transform.position += Vector3.up * (pos.y - b.min.y);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) { l.shadows = LightShadows.None; l.range *= s; }
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var m = ps.main; m.scalingMode = ParticleSystemScalingMode.Hierarchy; }
            // the pack's ribbon trails cost about 10 frames a second per portal (measured), so they are switched off; the glow, sparks and runes stay
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) if (ps.name.StartsWith("Trail")) ps.gameObject.SetActive(false);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            _gates.Add(new Gate { pos = pos, outDir = outDir, place = place });
            log.AppendLine("portal " + col + " at " + pos.ToString("0.0") + "  model height " + h.ToString("0.00") + " m, scaled x" + s.ToString("0.00"));
        }
        void Update()
        {
            GreeterTick();
            if (_gates.Count < 2 || Time.time < _cool || VitaTour.Running || VitaGame.Busy) return; var head = VitaGame.Head; if (head == null) return;
            for (int k = 0; k < _gates.Count; k++)
            { var d = head.position - _gates[k].pos; float dy = d.y; d.y = 0f; if (d.sqrMagnitude < 0.8f * 0.8f && dy > -1f && dy < 4f) { Travel(k); break; } }
        }
        void Travel(int k)
        {
            var g = _gates[(k + 1) % _gates.Count]; var feet = g.pos + g.outDir * 2.4f; feet.y = GroundY(feet, g.pos.y);
            _g.TeleportTo(feet, feet + g.outDir * 6f + Vector3.up * 1.5f); _cool = Time.time + 2.5f; VitaUi.Toast("Stone portal: you stepped through to the " + g.place + ".", 3.5f);
        }
        public static string TestTravel()
        {
            if (_i == null || _i._gates.Count < 2) return "no portals to test"; var h = VitaGame.Head; if (h == null) return "no player";
            var before = h.position; _i.Travel(0); return "stepping into portal 1 sends you to portal 2 (" + _i._gates[1].place + "), " + (_i._gates[1].pos - before).magnitude.ToString("0") + " m away";
        }
        public static bool PortalView(out Vector3 stand, out Vector3 look)
        {
            stand = look = Vector3.zero; if (_i == null || _i._gates.Count == 0) return false; var g = _i._gates[0];
            stand = g.pos + g.outDir * 9f + Vector3.Cross(Vector3.up, g.outDir) * 4f; stand.y = GroundY(stand, g.pos.y); look = Vector3.Lerp(g.pos, _i._ringC, 0.35f) + Vector3.up * 2f; return true;
        }

        // ---------------------------------------------------------------- potted flowers (Ornamental Flower Set, Game Asset Studio)
        void Flowers(StringBuilder log)
        {
            var pfs = Resources.LoadAll<GameObject>("Furniture01/FurniturePrefab"); { var plants = new List<GameObject>(); foreach (var g0 in pfs) if (g0.name.ToLowerInvariant().Contains("plant")) plants.Add(g0); if (plants.Count > 0) pfs = plants.ToArray(); }      // the bare metal stands look empty, so only the planted pots are used
            if (pfs.Length == 0) { log.AppendLine("flowers: prefabs not found"); return; }
            var doors = FindObjectsByType<AutoDoor>(FindObjectsSortMode.None); var cand = new List<Vector2>();
            float x0 = 90.15f, x1 = 108f, y0 = 3.45f, y1 = 12f, ins = 0.75f;                    // the main lobby (ED Waiting), in building coordinates
            for (float x = x0 + ins; x <= x1 - ins + 0.01f; x += 2.4f) { cand.Add(new Vector2(x, y0 + ins)); cand.Add(new Vector2(x, y1 - ins)); }
            for (float y = y0 + ins + 2.4f; y < y1 - ins - 1f; y += 2.4f) { cand.Add(new Vector2(x0 + ins, y)); cand.Add(new Vector2(x1 - ins, y)); }
            cand.Add(new Vector2(102.0f, -6.6f)); cand.Add(new Vector2(105.4f, -6.6f));              // either side of the entrance
            VitaCrowd.TryMap((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, out _lobbyMid); var rng = new System.Random(7); int n = 0;
            foreach (var c in cand)
            {
                if (n >= 14) break; Vector3 p; if (!VitaCrowd.TryMap(c.x, c.y, out p)) continue;
                RaycastHit h; if (Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out h, 4f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
                if (Physics.CheckSphere(p + Vector3.up * 0.8f, 0.42f, ~0, QueryTriggerInteraction.Ignore)) continue;        // a seat, a desk or a wall is already there
                bool nearDoor = false; foreach (var d in doors) { if (!d) continue; var dc = d.Closed.size.sqrMagnitude > 0.01f ? d.Closed.center : d.transform.position; dc.y = p.y; if ((dc - p).sqrMagnitude < 2.2f * 2.2f) { nearDoor = true; break; } }
                if (nearDoor) continue;
                var go = Instantiate(pfs[n % pfs.Length]); go.name = "PACK_Flowers_" + n; go.transform.position = p; go.transform.rotation = Quaternion.Euler(0f, rng.Next(360), 0f);
                var b = MeshBounds(go, p); float hh = b.size.y; if (hh > 0.01f && (hh < 0.35f || hh > 2.3f)) { go.transform.localScale *= 1.2f / hh; b = MeshBounds(go, p); }
                go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                _pots.Add(p); n++;
            }
            log.AppendLine("flower pots " + n + " of " + cand.Count + " candidate spots, from " + pfs.Length + " prefabs");
        }
        // a planted pot beside each upper-floor elevator landing
        void FloorPlants(StringBuilder log)
        {
            var all = Resources.LoadAll<GameObject>("Furniture01/FurniturePrefab"); var pfs = new List<GameObject>(); foreach (var g0 in all) if (g0.name.ToLowerInvariant().Contains("plant")) pfs.Add(g0); if (pfs.Count == 0) return; int n = 0;
            for (int k = 1; k < VitaFloors.Count; k++)
            {
                Vector3 pad = VitaFloors.Pad(k), fwd = VitaFloors.LookAt(k) - pad; fwd.y = 0f; if (fwd.sqrMagnitude < 0.01f) continue; fwd.Normalize(); var sideways = Vector3.Cross(Vector3.up, fwd);
                for (int s2 = -1; s2 <= 1; s2 += 2)
                {
                    var p = pad - fwd * 1.0f + sideways * (2.05f * s2); var go = Instantiate(pfs[(k + n) % pfs.Count]); go.name = "PACK_FloorPlant_" + n; go.transform.position = p;
                    var b = MeshBounds(go, p); float hh = b.size.y; if (hh > 0.01f && (hh < 0.35f || hh > 2.3f)) { go.transform.localScale *= 1.2f / hh; b = MeshBounds(go, p); }
                    go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z); foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false; n++;
                }
            }
            log.AppendLine("upper-floor plants " + n);
        }
        public static bool FlowerView(out Vector3 stand, out Vector3 look)
        {
            stand = look = Vector3.zero; if (_i == null || _i._pots.Count == 0) return false; var p = _i._pots[0]; var to = _i._lobbyMid - p; to.y = 0f;
            stand = p + (to.sqrMagnitude > 0.1f ? to.normalized : Vector3.forward) * 2.6f; look = p + Vector3.up * 0.7f; return true;
        }

        // ---------------------------------------------------------------- the lobby greeter (Unity-chan! Model, Unity Technologies Japan, used under the Unity-Chan License)
        void Greeter(StringBuilder log)
        {
            var pf = Load("UnityChan"); if (pf == null) { log.AppendLine("greeter: prefab not set up"); return; }
            float[,] spots = { { 105.7f, 5.1f }, { 101.7f, 5.1f }, { 106.6f, 6.6f }, { 100.6f, 6.6f }, { 104.9f, 8.2f } }; Vector3 p = Vector3.zero; bool ok = false;
            for (int k = 0; k < spots.GetLength(0) && !ok; k++)
            {
                if (!VitaCrowd.TryMap(spots[k, 0], spots[k, 1], out p)) continue; RaycastHit h; if (Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out h, 4f, ~0, QueryTriggerInteraction.Ignore)) p.y = h.point.y;
                ok = !Physics.CheckSphere(p + Vector3.up * 0.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore);
            }
            if (!ok) { log.AppendLine("greeter: no free spot in the lobby"); return; }
            var go = Instantiate(pf, p, Quaternion.identity); go.name = "PACK_Greeter"; _chan = go.transform; _chanAnim = go.GetComponentInChildren<Animator>();
            Bounds b = new Bounds(p, Vector3.zero); bool any = false; foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            float hh = any ? b.size.y : 1.6f; if (hh > 0.05f && (hh < 1.2f || hh > 2.0f)) { go.transform.localScale *= 1.6f / hh; hh = 1.6f; }
            if (_chanAnim) { _chanAnim.applyRootMotion = false; foreach (var prm in _chanAnim.parameters) if (prm.name == "Rest") _hasRest = true; }
            var tg = new GameObject("GreeterTag"); _chanTag = tg.transform; _chanTag.SetParent(_chan, false); _chanTag.localPosition = Vector3.up * (hh / Mathf.Max(0.01f, _chan.localScale.y) + 0.22f / Mathf.Max(0.01f, _chan.localScale.y));
            var tm = tg.AddComponent<TextMesh>(); tm.text = "Unity-chan, volunteer greeter\n<size=34>\u00A9 Unity Technologies Japan/UCL</size>"; tm.richText = true; tm.anchor = TextAnchor.LowerCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 56; tm.characterSize = 0.014f / Mathf.Max(0.01f, _chan.localScale.y); tm.color = Color.white;
            log.AppendLine("greeter at " + p.ToString("0.0") + ", height " + hh.ToString("0.00") + " m, animator " + (_chanAnim != null) + ", rest move " + _hasRest);
        }
        void GreeterTick()
        {
            if (_chan == null) return; var head = VitaGame.Head; if (head == null) return; var to = head.position - _chan.position; to.y = 0f; float d = to.magnitude;
            if (d < 9f && d > 0.3f) _chan.rotation = Quaternion.Slerp(_chan.rotation, Quaternion.LookRotation(to / d, Vector3.up), Time.deltaTime * 3f);       // she turns to face you
            if (_chanTag) { var f = _chanTag.position - head.position; if (f.sqrMagnitude > 0.01f) _chanTag.rotation = Quaternion.LookRotation(f, Vector3.up); }
            if (_restOff > 0f && Time.time > _restOff) { _restOff = -1f; if (_chanAnim && _hasRest) _chanAnim.SetBool("Rest", false); }
            if (d < 3.2f && Time.time - _greetT > 40f && !VitaTour.Running && !VitaGame.Busy)
            { _greetT = Time.time; if (_chanAnim && _hasRest) { _chanAnim.SetBool("Rest", true); _restOff = Time.time + 0.6f; } VitaUi.Toast("Unity-chan: Welcome to VITA Medical Center! Reception is straight ahead.", 4f); }
        }
        public static bool GreeterView(out Vector3 stand, out Vector3 look)
        {
            stand = look = Vector3.zero; if (_i == null || _i._chan == null) return false; var p = _i._chan.position; var to = _i._lobbyMid - p; to.y = 0f;
            stand = p + (to.sqrMagnitude > 0.1f ? to.normalized : Vector3.forward) * 2.3f; look = p + Vector3.up * 1.15f; return true;
        }
    }
}
