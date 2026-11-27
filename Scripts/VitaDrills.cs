// VITA Medical Center: decision drills. Short timed modules for emergencies that are about recognising the problem and choosing the right action
// (heart attack, low blood sugar). Training shows why each answer is right; Certification is timed with no coaching.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vita
{
    public class VitaDrills : MonoBehaviour
    {
        class Q { public string ask, why; public string[] opt; public int right; }
        static readonly string[] Names = { "HEART ATTACK", "LOW BLOOD SUGAR (DIABETES)", "STROKE", "SEIZURE", "BURNS", "ASTHMA ATTACK" };
        static readonly Q[][] Sets = {
            new[] {
                new Q { ask = "A man at the front desk grips his chest. He is sweating and says the pain is spreading into his arm.\nWhat is this most likely?", opt = new[] { "An asthma attack", "A heart attack", "Low blood sugar" }, right = 1, why = "Chest pain or pressure that spreads to the arm or jaw, with sweating or shortness of breath, points to a heart attack." },
                new Q { ask = "What do you do first?", opt = new[] { "Call 911 (in the hospital: call the emergency team)", "Give him water and wait a while", "Walk him to a quieter room" }, right = 0, why = "Call for help first. Every minute matters, and help has to be on its way before anything else." },
                new Q { ask = "Help is on the way. What do you do while you wait?", opt = new[] { "Have him walk to shake it off", "Leave him to find a doctor yourself", "Help him rest in a comfortable position and loosen tight clothing" }, right = 2, why = "Rest takes work off the heart. Stay with him, keep him calm and watch his breathing." },
                new Q { ask = "He collapses. He does not respond and he is not breathing.", opt = new[] { "Start CPR and send someone for an AED", "Wait for the team to arrive", "Give him something sweet" }, right = 0, why = "Not responding and not breathing means CPR now, with an AED as soon as one arrives." } },
            new[] {
                new Q { ask = "A woman wearing a diabetes bracelet is shaky, sweaty and confused.\nWhat is this most likely?", opt = new[] { "Low blood sugar", "Choking", "A heart attack" }, right = 0, why = "Shaking, sweating and confusion in a person with diabetes usually mean the blood sugar is too low." },
                new Q { ask = "She is awake and can swallow. What do you give her?", opt = new[] { "Her insulin", "Diet soda", "Sugar: fruit juice, regular soda or glucose tablets" }, right = 2, why = "She needs sugar quickly. Diet drinks have none, and insulin would push her sugar even lower. Never give insulin." },
                new Q { ask = "A few minutes later she is no better.", opt = new[] { "Keep waiting", "Call 911", "Help her take a walk" }, right = 1, why = "If sugar does not help within minutes, she needs emergency care." },
                new Q { ask = "She stops responding to you.", opt = new[] { "Pour juice into her mouth", "Let her sleep it off", "Call 911, give nothing by mouth and check her breathing" }, right = 2, why = "Never put food or drink in the mouth of someone who cannot respond: they can choke. Call 911 and check breathing." } },
            new[] {
                new Q { ask = "A visitor's face droops on one side. Her speech is slurred and one arm is weak.\nWhat is this most likely?", opt = new[] { "A stroke", "Fainting", "Low blood sugar" }, right = 0, why = "Face drooping, arm weakness and speech trouble are the F.A.S.T. signs of a stroke. The T is for time: act now." },
                new Q { ask = "What do you do first?", opt = new[] { "Give her water and let her rest", "Call 911 right away", "Wait ten minutes to see if it passes" }, right = 1, why = "A stroke needs emergency treatment, and the sooner it starts the better. Do not wait to see if it passes." },
                new Q { ask = "What one fact will the emergency team most want from you?", opt = new[] { "What she ate today", "Her home address", "The time the signs started, or when she was last seen well" }, right = 2, why = "Stroke treatment depends on how long ago it began, so note the time the signs started." },
                new Q { ask = "While you wait for help:", opt = new[] { "Stay with her and watch her breathing. If she is not fully awake, lay her on her side.", "Give her something to eat", "Help her walk around" }, right = 0, why = "Stay, reassure her and watch her. Trouble swallowing is common in a stroke, so give nothing by mouth." } },
            new[] {
                new Q { ask = "A patient in the waiting room falls and her whole body starts shaking.\nWhat do you do?", opt = new[] { "Hold her down so she stops", "Clear the area around her and start timing the seizure", "Put something between her teeth" }, right = 1, why = "Keep her safe from hard or sharp things and time it. Never hold a person down during a seizure." },
                new Q { ask = "Someone says to put a spoon in her mouth so she does not bite her tongue.", opt = new[] { "Do it quickly", "Use your fingers instead", "No. Never put anything in the mouth" }, right = 2, why = "Objects in the mouth can break teeth or block the airway. Nothing goes in the mouth." },
                new Q { ask = "When does a seizure need a 911 call?", opt = new[] { "It lasts more than 5 minutes, it is a first seizure, it repeats, or the person is hurt", "Only if it lasts an hour", "Never. Seizures always pass" }, right = 0, why = "Long, first-time or repeated seizures, a seizure in water, or an injury all need emergency care." },
                new Q { ask = "The shaking stops. She is breathing but not fully awake.", opt = new[] { "Sit her up and give her a drink", "Turn her onto her side and stay until she is awake and alert", "Leave her to rest alone" }, right = 1, why = "On her side her airway stays clear. Stay with her until she is fully awake." } },
            new[] {
                new Q { ask = "A cook from the cafeteria has burned his forearm on a hot pan.\nWhat do you do first?", opt = new[] { "Put ice on it", "Rub butter on it", "Hold it under cool running water" }, right = 2, why = "Cool running water takes the heat out and eases the pain. No ice, butter or ointment." },
                new Q { ask = "How long do you keep the burn under the water?", opt = new[] { "About 30 seconds", "10 to 20 minutes", "An hour or more" }, right = 1, why = "Ten to twenty minutes of cooling is the target. Much longer risks chilling the person." },
                new Q { ask = "His watch and sleeve are right next to the burn.", opt = new[] { "Take them off, unless something is stuck to the skin", "Leave everything where it is", "Pull off anything stuck to the burn" }, right = 0, why = "Clothing and jewellery hold heat, so remove them, but never pull away anything stuck to the burn." },
                new Q { ask = "The burn has been cooled. What next?", opt = new[] { "Pop any blisters", "Wrap it tightly in a towel", "Cover it loosely with a clean, dry dressing. Call 911 for a deep or large burn." }, right = 2, why = "A loose, clean covering protects the burn. Deep or large burns need emergency care." } },
            new[] {
                new Q { ask = "A teenager is wheezing and coughing and can only say a few words at a time.\nWhat is this most likely?", opt = new[] { "An asthma attack", "A nosebleed", "A stroke" }, right = 0, why = "Wheezing, coughing, a tight chest and trouble speaking in full sentences are signs of an asthma attack." },
                new Q { ask = "He has his own inhaler in his bag. What do you do?", opt = new[] { "Make him lie flat", "Help him sit upright and use his inhaler", "Have him breathe into a paper bag" }, right = 1, why = "Sitting upright makes breathing easier, and his own inhaler is the right medicine." },
                new Q { ask = "How is the inhaler used?", opt = new[] { "Spray it into the air near his face", "Two quick puffs without breathing in", "Shake it, breathe out, press it while breathing in slowly, then hold the breath 5 to 10 seconds" }, right = 2, why = "Shake, breathe out, press while breathing in slowly, and hold so the medicine reaches the lungs." },
                new Q { ask = "A few minutes after the inhaler he is no better and can hardly talk.", opt = new[] { "Call 911", "Wait another half hour", "Give him water and send him home" }, right = 0, why = "No improvement after medication, or being unable to talk, means emergency help is needed now." } } };

        static VitaDrills _i; VitaGame _g; GameObject _cv; int _set, _q, _good; bool _cert; float _t0, _limit; Action _done; Text _clock;

        public static bool Active { get { return _i != null && _i._cv != null; } }
        public static int Count { get { return Sets.Length; } }
        public static void Shut() { if (_i != null && _i._cv) _i.Close(); }
        public static void Run(VitaGame g, int set, Action done)
        {
            if (_i == null) _i = new GameObject("VITA_Drills").AddComponent<VitaDrills>(); if (_i._cv) Destroy(_i._cv);
            _i._g = g; _i._done = done; _i.Open(); if (set < 0) _i.Choose(); else { _i._set = Mathf.Clamp(set, 0, Sets.Length - 1); _i.Pick(); }
        }
        void Open()
        {
            var head = VitaGame.Head; Vector3 p = head ? head.position : Vector3.up * 1.6f, f = head ? head.forward : Vector3.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
            _cv = _g.WorldCanvas("VITA_Drill", new Vector2(1900, 1150), p + f * 2.3f + Vector3.up * 0.05f, f); var bg = _cv.AddComponent<Image>(); bg.color = new Color(0.02f, 0.05f, 0.09f, 0.96f); bg.raycastTarget = false; VitaUi.OnTop(_cv);
        }
        void Choose()
        {
            Clear(); Head("<size=70><b>MORE TRAINING MODULES</b></size>\n<color=#9fd0ff>Recognise the emergency and choose what to do. Based on American Red Cross first aid steps.</color>");
            for (int k = 0; k < Names.Length; k++) { int pick = k; _g.Btn(_cv.transform, Names[k], new Vector2(k % 2 == 0 ? -450 : 450, 150 - (k / 2) * 190), new Vector2(840, 160), new Color(0.08f, 0.42f, 0.2f), () => { _set = pick; Pick(); }); }
            _g.Btn(_cv.transform, "BACK TO MENU", new Vector2(0, -470), new Vector2(520, 110), new Color(0.2f, 0.24f, 0.3f), Close);
        }
        void Clear() { for (int k = _cv.transform.childCount - 1; k >= 0; k--) Destroy(_cv.transform.GetChild(k).gameObject); _clock = null; }
        Text Head(string s) { var t = _g.Label(_cv.transform, 46, TextAnchor.UpperCenter, Color.white, new Vector2(70, 50)); t.text = s; return t; }
        void Pick()
        {
            Clear(); Head("<size=70><b>" + Names[_set] + "</b></size>\n\n<color=#9fd0ff>Four decisions. Choose what you would do.</color>\n\n<color=#33ff66>TRAINING</color>: after each choice you are told why.\n<color=#ff5544>CERTIFICATION</color>: 60 seconds, no coaching, 3 of 4 to pass.");
            _g.Btn(_cv.transform, "TRAINING", new Vector2(-430, -330), new Vector2(760, 200), new Color(0.08f, 0.42f, 0.2f), () => Begin(false));
            _g.Btn(_cv.transform, "CERTIFICATION", new Vector2(430, -330), new Vector2(760, 200), new Color(0.55f, 0.1f, 0.08f), () => Begin(true));
            _g.Btn(_cv.transform, "BACK", new Vector2(0, -500), new Vector2(360, 100), new Color(0.2f, 0.24f, 0.3f), Close);
        }
        void Begin(bool cert) { _cert = cert; _q = 0; _good = 0; _t0 = Time.time; _limit = 60f; Ask(); }
        void Ask()
        {
            Clear(); var q = Sets[_set][_q]; Head("<color=#9fd0ff>" + Names[_set] + "   " + (_q + 1) + " of " + Sets[_set].Length + (_cert ? "   <color=#ff5544>CERTIFICATION</color>" : "   <color=#33ff66>TRAINING</color>") + "</color>\n\n<size=54>" + q.ask + "</size>");
            if (_cert) { _clock = _g.Label(_cv.transform, 50, TextAnchor.UpperRight, new Color(1f, 0.6f, 0.5f), new Vector2(70, 50)); }
            for (int k = 0; k < q.opt.Length; k++) { int pick = k; _g.Btn(_cv.transform, q.opt[k], new Vector2(0, -60 - k * 170), new Vector2(1700, 150), new Color(0.1f, 0.3f, 0.5f), () => Answer(pick)); }
        }
        void Answer(int pick)
        {
            var q = Sets[_set][_q]; bool ok = pick == q.right; if (ok) _good++; VitaSfx.Play2D("tick", 0.7f);
            if (_cert) { Next(); return; }
            Clear(); Head((ok ? "<size=64><color=#33ff66><b>Right.</b></color></size>" : "<size=64><color=#ff8866><b>Not that one.</b></color></size>\n<color=#9fd0ff>The best choice:</color> " + q.opt[q.right]) + "\n\n<size=50>" + q.why + "</size>");
            _g.Btn(_cv.transform, _q + 1 < Sets[_set].Length ? "NEXT" : "SEE RESULT", new Vector2(0, -430), new Vector2(620, 160), new Color(0.08f, 0.42f, 0.2f), Next);
        }
        void Next() { _q++; if (_q < Sets[_set].Length) Ask(); else Result(false); }
        void Result(bool timeout)
        {
            int n = Sets[_set].Length; float secs = Time.time - _t0; bool pass = !timeout && _good * 4 >= n * 3; Clear();
            Head("<size=70><b>" + Names[_set] + "</b></size>\n\n<size=60>" + (timeout ? "<color=#ff8866>Out of time.</color>" : pass ? "<color=#33ff66>PASS</color>" : "<color=#ff8866>Not yet. Try the training run.</color>") + "</size>\n\n" +
                 "Correct decisions: " + _good + " of " + n + "\nTime: " + secs.ToString("0") + " seconds" + (_cert ? "   (limit " + _limit.ToString("0") + ")" : ""));
            if (pass) { VitaSfx.Win(); if (!VitaTour.Running) _g.Award(_cert ? 120 : 60, Names[_set] + (_cert ? " certified" : " training")); }
            _g.Btn(_cv.transform, "TRY AGAIN", new Vector2(-380, -400), new Vector2(620, 160), new Color(0.1f, 0.3f, 0.5f), Pick);
            _g.Btn(_cv.transform, "BACK TO MENU", new Vector2(380, -400), new Vector2(620, 160), new Color(0.2f, 0.24f, 0.3f), Close);
        }
        void Close() { if (_cv) Destroy(_cv); _cv = null; var d = _done; _done = null; if (d != null) d(); }
        void Update()
        {
            if (_cv == null || !_cert || _clock == null) return; float left = _limit - (Time.time - _t0); _clock.text = Mathf.Max(0f, left).ToString("0") + " s"; if (left <= 0f) Result(true);
        }
        // used by the automated test: answers every question correctly in certification mode and reports the outcome
        public static string SelfTest(VitaGame g)
        {
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < Sets.Length; s++) { Run(g, s, null); _i.Begin(true); int guard = 0; while (_i._q < Sets[s].Length && guard++ < 10) _i.Answer(Sets[s][_i._q].right); sb.Append(Names[s] + " " + _i._good + "/" + Sets[s].Length + "; "); _i.Close(); }
            return sb.ToString();
        }
    }

    // Records what the Game view shows as numbered pictures (20 a second) so the opening and the menu can be turned into a video and reviewed.
    // Starts only when the file Logs/run_record.flag exists; the number inside it is how many seconds to record.
    public class VitaRec : MonoBehaviour
    {
        public static bool Running;
        public static void Create()
        {
            if (!System.IO.File.Exists("Logs/run_record.flag")) return; float secs = 40f; float.TryParse(System.IO.File.ReadAllText("Logs/run_record.flag").Trim(), out secs); if (secs < 5f) secs = 40f; System.IO.File.Delete("Logs/run_record.flag");
            var r = new GameObject("VITA_Rec").AddComponent<VitaRec>(); DontDestroyOnLoad(r.gameObject); r.StartCoroutine(r.Run(secs));
        }
        System.Collections.IEnumerator Run(float secs)
        {
            Running = true; string dir = "Logs/rec"; if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true); System.IO.Directory.CreateDirectory(dir);
            Time.captureFramerate = 20; int n = 0, total = Mathf.RoundToInt(secs * 20f); var eof = new WaitForEndOfFrame();
            while (n < total)
            {
                yield return eof; var tex = ScreenCapture.CaptureScreenshotAsTexture(); if (tex != null) { System.IO.File.WriteAllBytes(dir + "/r_" + (n + 1).ToString("0000") + ".jpg", tex.EncodeToJPG(85)); Destroy(tex); n++; }
            }
            Time.captureFramerate = 0; Running = false; System.IO.File.WriteAllText("Logs/rec_done.txt", n + " frames\n");
        }
    }

    // A two-minute self-check of the startup page, lighting control, map and fountain. It only runs when the launch script leaves Logs/run_quick.flag,
    // never during normal play. It writes what it measured to Logs/quick.txt and saves pictures as Logs/shots/q*.jpg.
    public class VitaQuick : MonoBehaviour
    {
        VitaGame _g; readonly System.Text.StringBuilder _log = new System.Text.StringBuilder(); int _errs;
        public static void Create(VitaGame g)
        {
            if (g.IsVr || !System.IO.File.Exists("Logs/run_quick.flag")) return; System.IO.File.Delete("Logs/run_quick.flag");
            var q = new GameObject("VITA_Quick").AddComponent<VitaQuick>(); q._g = g; Application.logMessageReceived += q.OnLog; q.StartCoroutine(q.Run());
        }
        void OnLog(string c, string st, LogType t) { if (t == LogType.Exception || t == LogType.Error) { _errs++; if (_errs <= 12) _log.AppendLine("ERROR " + c); } }
        void OnDestroy() { Application.logMessageReceived -= OnLog; }
        System.Collections.IEnumerator Shot(string name)
        {
            System.IO.Directory.CreateDirectory("Logs/shots"); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot("Logs/shots/" + name + ".png"); yield return null; yield return null;
        }
        System.Collections.IEnumerator Run()
        {
            VitaTour.Running = true; var p = FindFirstObjectByType<VitaPlayer>(); float t0 = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(1f); float w = 0f; while (VitaGame.IntroOn && w < 40f) { w += Time.deltaTime; yield return null; }
            _log.AppendLine("intro ended after " + w.ToString("0.0") + " s"); yield return null; yield return Shot("q01_first_frame_after_intro");
            yield return new WaitForSeconds(2.5f); _log.AppendLine("menu screen clean: " + VitaGame.MenuClean + ", hallway light level at menu " + VitaLights.Current.ToString("0.00")); yield return Shot("q02_menu");
            // walk away from the board: the map, hints and panels should come back
            var menu = GameObject.Find("VITA_Menu"); var sp = GameObject.Find("SPAWN_Menu");
            if (p && menu && sp)
            {
                var back = sp.transform.position - menu.transform.position; back.y = 0; back.Normalize(); yield return null; p.Look(p.transform.position + back * 12f + Vector3.up * 1.5f);      // turn round at the board and look back down the corridor
                yield return new WaitForSeconds(2.5f); _log.AppendLine("away from menu, clean: " + VitaGame.MenuClean + ", map: " + VitaNav.MapState); _log.AppendLine("lights found: " + VitaLights.Count + " ceiling lights, " + VitaLights.PanelCount + " glowing panel materials"); yield return Shot("q03_corridor_normal");
                string[] nm = { "off", "night", "dim", "normal", "bright" };
                foreach (int lv in new[] { 4, 2, 1, 0 }) { VitaLights.Set(lv, true); yield return new WaitForSeconds(2.2f); _log.AppendLine("lights " + nm[lv] + ": level reached " + VitaLights.Current.ToString("0.00") + ", room fill " + VitaLights.Amb.ToString("0.00")); yield return Shot("q04_lights_" + nm[lv]); }
                VitaLights.Tone = 0; VitaLights.Set(3, true); yield return new WaitForSeconds(2.2f); yield return Shot("q05_lights_warm"); VitaLights.Tone = 1; yield return new WaitForSeconds(0.5f);
                if (VitaNav.I != null) { VitaNav.I.TestRoute(4); yield return new WaitForSeconds(1.5f); _log.AppendLine("route test: " + VitaNav.MapState); yield return Shot("q06_route_and_map"); }
            }
            Vector3 kp, kl;
            if (p && VitaPacks.PortalView(out kp, out kl))
            {
                p.TeleportTo(kp + Vector3.up * 0.3f, 0f); yield return new WaitForSeconds(0.5f); p.Look(kl); yield return new WaitForSeconds(6f); _log.AppendLine("outdoor: " + VitaOutdoor.Counts + "; map: " + VitaNav.MapState + "; room fill outside " + VitaLights.Amb.ToString("0.00")); yield return Shot("q07_fountain");
                var to = kl - kp; to.y = 0; p.TeleportTo(kp + to * 0.55f + Vector3.up * 0.3f, 0f); yield return new WaitForSeconds(0.4f); p.Look(kl + Vector3.up * 1.5f); yield return new WaitForSeconds(2.5f); yield return Shot("q08_fountain_close");
            }
            // teleport audit: every destination the menus offer. A landing passes when you end up standing within 2 m of the spot, on a floor, half a second later.
            if (p)
            {
                var dests = VitaNav.Destinations(); int bad = 0;
                foreach (var kv in dests)
                {
                    Vector3 want; try { want = kv.Value(); } catch (Exception e) { bad++; _log.AppendLine("teleport FAIL " + kv.Key + ": " + e.Message); continue; }
                    yield return new WaitForSeconds(0.5f); var at = p.transform.position; var flat = at - want; flat.y = 0; bool floor = Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore);
                    if (flat.magnitude > 2f || Mathf.Abs(at.y - want.y) > 1.5f || !floor) { bad++; _log.AppendLine("teleport FAIL " + kv.Key + ": wanted " + want.ToString("0.0") + " landed " + at.ToString("0.0") + (floor ? "" : " no floor under you")); }
                }
                _log.AppendLine("teleport: " + (dests.Count - bad) + " of " + dests.Count + " destinations land correctly");
                _g.ToMenu(); yield return new WaitForSeconds(0.6f); p.TeleportTo(p.transform.position - p.transform.forward * 6f, 0f); yield return new WaitForSeconds(0.6f); _log.AppendLine("walked away, menu clean: " + VitaGame.MenuClean);
            }
            _log.AppendLine("errors: " + _errs); _log.AppendLine("finished in " + (Time.realtimeSinceStartup - t0).ToString("0") + " s"); System.IO.File.WriteAllText("Logs/quick.txt", _log.ToString());
            VitaTour.Running = false; _g.ToMenu();
        }
    }
}
