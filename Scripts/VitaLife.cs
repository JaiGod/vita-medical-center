// VITA Medical Center: the systems that make the hospital feel lived in.
// Spoken dialogue with a different voice per person, the VITA Assist helper, weather, smartboards, supply pickups, and the player's body (sit, jump, dance, third person).
// Built in code at run time. Voices are Windows text-to-speech recordings in Resources/Voice. No purchased assets.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Vita
{
    // ------------------------------------------------------------------------------------------------------------------
    public class VitaVoices : MonoBehaviour
    {
        static VitaVoices _i; AudioSource _src, _ai; readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<int, string> Tags = new Dictionary<int, string>();
        // who in the scene is built from which character model; the model decides the voice
        static readonly string[] Who = { "Nurse_Station_A", "Nurse_F", "Nurse_Station_B", "Nurse_M", "Physician_ED", "Doctor_F", "Registrar", "Tech_F", "Paramedic", "Medic_M", "Transport", "Nurse_M", "Sim_Instructor", "Doctor_M",
                                         "Sim_Technician", "Tech_F", "Skills_Coach", "Nurse_F", "Visitor_A", "Visitor_F", "Visitor_B", "Visitor_M", "Trauma_Lead", "Doctor_M" };
        public static readonly string[] Models = { "Visitor_F", "Visitor_M", "Doctor_F", "Doctor_M", "Medic_M", "Nurse_F", "Nurse_M", "Tech_F" };
        public static readonly string[] ThanksLines = {
            "Thank you. I told the vending machine my troubles earlier. It gave me change.",
            "Thanks. The doctor told me to watch my step, so now I count them. I'm at eleven.",
            "Well done. That is exactly what I would have done.",
            "Good work. Calm hands, clear head. Keep that up.",
            "Nice job. I've been waiting so long my phone battery needed first aid.",
            "Thank you. They say laughter is the best medicine. The pharmacy still charged me for the other kind.",
            "Thanks, that helped. My bandage and I are very attached now.",
            "Thank you. Around here the only thing still critical is the coffee." };

        public static void Create(VitaGame g)
        {
            var go = new GameObject("VITA_Voices"); _i = go.AddComponent<VitaVoices>(); _i._src = go.AddComponent<AudioSource>(); _i._src.spatialBlend = 0.55f; _i._src.minDistance = 1.5f; _i._src.maxDistance = 14f; _i._src.rolloffMode = AudioRolloffMode.Linear;
            var a = new GameObject("Assistant"); a.transform.SetParent(go.transform, false); _i._ai = a.AddComponent<AudioSource>(); _i._ai.spatialBlend = 0f;
            var ch = a.AddComponent<AudioChorusFilter>(); ch.dryMix = 0.7f; ch.wetMix1 = 0.35f; ch.wetMix2 = 0.2f; ch.wetMix3 = 0.1f; ch.delay = 22f; ch.rate = 0.5f; ch.depth = 0.03f;     // a light synthetic sheen so the assistant does not sound like a person in the room
            foreach (var c in Resources.LoadAll<AudioClip>("Voice")) _i._clips[c.name] = c;
        }
        public static void Tag(VitaNPC n, string instanceName)
        {
            if (n == null || instanceName == null) return; string m = "Visitor_F"; for (int k = 0; k < Who.Length; k += 2) if (instanceName.Contains(Who[k])) { m = Who[k + 1]; break; }
            Tags[n.GetInstanceID()] = m;
        }
        public static string Model(VitaNPC n) { string m; return n != null && Tags.TryGetValue(n.GetInstanceID(), out m) ? m : "Visitor_F"; }
        public static bool Speaking { get { return _i != null && _i._src.isPlaying; } }
        public static bool AssistantSpeaking { get { return _i != null && _i._ai.isPlaying; } }
        AudioClip Find(string prefix, string model)
        {
            AudioClip c; if (_clips.TryGetValue(prefix + model, out c)) return c; string g = model.EndsWith("_F") ? "_F" : "_M";
            foreach (var kv in _clips) if (kv.Key.StartsWith(prefix) && kv.Key.EndsWith(g)) return kv.Value;
            foreach (var kv in _clips) if (kv.Key.StartsWith(prefix)) return kv.Value; return null;
        }
        void Speak(VitaNPC npc, AudioClip c) { if (c == null) return; if (npc) transform.position = npc.Chest; _src.Stop(); _src.clip = c; _src.Play(); }
        public static void Say(VitaNPC npc, int ti, int line) { if (_i == null) return; _i.Speak(npc, _i.Find("talk_" + ti + "_" + line + "_", Model(npc))); }
        public static void Thanks(VitaNPC npc, int ti)
        {
            if (_i == null) return; string m = Model(npc); int k = Mathf.Max(0, Array.IndexOf(Models, m)); _i.Speak(npc, _i.Find("thanks_", m));
            VitaUi.Toast("<color=#ffdd66><b>" + (m.StartsWith("Visitor") ? "Patient" : m.Substring(0, m.IndexOf('_'))) + ":</b></color>  " + ThanksLines[k], 6f);
        }
        public static void Assistant(string key) { if (_i == null) return; AudioClip c; if (_i._clips.TryGetValue(key, out c)) { _i._ai.Stop(); _i._ai.clip = c; _i._ai.Play(); } }
        public static void Hush() { if (_i != null) _i._ai.Stop(); }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // VITA Assist: press V. It tells you what to do next, answers typed questions from the built-in first-aid cards,
    // tells a joke or the hospital's story, and can hand a question to Google in your browser. It is locked during Certification.
    public class VitaAssist : MonoBehaviour
    {
        static VitaAssist _i; VitaGame _g; RectTransform _panel; Text _body, _input; string _q = "", _answer = ""; int _openFrame, _story, _joke; bool _open;
        class Card { public string keys, title, text; }
        readonly List<Card> _cards = new List<Card>();
        public static readonly string[] Story = {
            "VITA Medical Center began as a small emergency clinic beside the ambulance route. Vita is the Latin word for life.",
            "Its founders noticed that the first few minutes decided most outcomes, long before a patient reached a doctor. So they built a teaching wing: the Simulation Center.",
            "Every new volunteer starts where you are standing. Learn to stop bleeding, treat anaphylaxis and clear an airway. Then prove it against the clock.",
            "The purpose of this hospital is simple: more people who know what to do before help arrives." };
        public static readonly string[] Jokes = {
            "I would tell you a joke about a tourniquet, but it is a bit tight.",
            "Why did the stethoscope get promoted? It always listened.",
            "I asked the heart monitor for a beat. It gave me a steady one.",
            "My favourite exercise is a brisk walk to the vending machine." };

        public static void Create(VitaGame g)
        {
            if (VitaUi.Top == null) return; _i = new GameObject("VITA_Assist").AddComponent<VitaAssist>(); _i._g = g;
            var p = VitaUi.Img(VitaUi.Top.transform, new Vector2(0, 40), new Vector2(1100, 600), new Color(0.02f, 0.05f, 0.09f, 0.95f)); _i._panel = p.rectTransform;
            VitaUi.Img(p.transform, new Vector2(0, 297), new Vector2(1100, 6), new Color(0.25f, 0.88f, 1f));
            VitaUi.Txt(p.transform, new Vector2(0, 252), new Vector2(1040, 60), 38, new Color(0.25f, 0.88f, 1f), TextAnchor.MiddleLeft, true).text = "VITA ASSIST";
            _i._body = VitaUi.Txt(p.transform, new Vector2(0, 10), new Vector2(1040, 400), 27, Color.white, TextAnchor.UpperLeft);
            VitaUi.Img(p.transform, new Vector2(0, -232), new Vector2(1040, 56), new Color(1, 1, 1, 0.08f));
            _i._input = VitaUi.Txt(p.transform, new Vector2(0, -232), new Vector2(1010, 56), 28, Color.white, TextAnchor.MiddleLeft);
            VitaUi.Txt(p.transform, new Vector2(0, -276), new Vector2(1040, 30), 19, new Color(0.62f, 0.7f, 0.78f)).text = "Type a question, then Enter.   Try: nosebleed, burn, choking, joke, story, weather.   Tab: look it up on Google.   Esc: close.";
            p.gameObject.SetActive(false); _i.BuildCards();
        }
        void BuildCards()
        {
            var h = VitaGame.HintText; string[] nm = { "Severe bleeding", "Anaphylaxis (severe allergic reaction)", "Choking adult" }; string[] kw = { "bleeding bleed blood hemorrhage tourniquet wound cut pressure", "anaphylaxis allergy allergic reaction epinephrine injector epipen hives swelling", "choking choke airway cough breathe back blows thrust heimlich" };
            for (int s = 0; s < 3 && s < h.Length; s++) _cards.Add(new Card { keys = kw[s], title = nm[s], text = string.Join("\n", Number(h[s])) });
            foreach (var t in VitaRooms.NeedList) _cards.Add(new Card { keys = (t[0] + " " + t[1] + " " + t[2]).ToLower(), title = "\"" + t[0] + "\"", text = "<color=#33ff66>Do:</color>  " + t[2] + "\n<color=#ff6655>Do not:</color>  " + t[3] + ".  " + t[4] + "." });
        }
        static string[] Number(string[] a) { var o = new string[a.Length]; for (int k = 0; k < a.Length; k++) o[k] = (k + 1) + ".  " + a[k]; return o; }

        string Advice()
        {
            if (_g.CurMode == Mode.Certification && _g.Running) return "Certification is running, so I have to stay quiet. Trust your training. I will be here when the timer stops.";
            if (_g.CurMode == Mode.Training && _g.Running && _g.HintIndex >= 0)
            {
                var h = VitaGame.HintText[(int)_g.CurScn]; int k = Mathf.Clamp(_g.HintIndex, 0, h.Length - 1); _g.RepeatHint();
                return "You are in Training.  Your next step:\n<color=#ffdd33><b>" + h[k] + "</b></color>\nFollow the coloured sparkles to the right spot.";
            }
            var r = VitaRooms.I; string prog = r ? "\nSo far you have visited " + r.SeenCount + " of " + r.rooms.Count + " rooms and helped " + r.HelpedCount + " people." : "";
            return "You are free to explore.  Look for a  <color=#ffcc22><b>!</b></color>  above someone's head and press H to talk to them.\nN gives directions, T teleports, M opens the training menu, and a green cross means spare supplies." + prog;
        }

        string Answer(string q)
        {
            string s = q.ToLower().Trim(); if (s.Length == 0 || s == "help" || s.Contains("what do i do") || s.Contains("next")) return Advice();
            if (s.Contains("joke") || s.Contains("funny")) { int k = _joke++ % Jokes.Length; VitaVoices.Assistant("assist_joke_" + k); return Jokes[k]; }
            if (s.Contains("story") || s.Contains("history") || s.Contains("about") || s.Contains("purpose") || s.Contains("hospital")) { int k = _story++ % Story.Length; VitaVoices.Assistant("assist_story_" + k); return "<b>Our story, part " + (k + 1) + " of " + Story.Length + "</b>\n" + Story[k] + "\n<size=22>Ask again for the next part.</size>"; }
            if (s.Contains("weather") || s.Contains("rain") || s.Contains("forecast") || s.Contains("storm")) return VitaWeather.Report;
            if (s.Contains("exit") || s.Contains("outside") || s.Contains("where") || s.Contains("find") || s.Contains("map")) return "Press X and I will draw the route to the nearest exit.  N lists every room,  T teleports,  Tab opens the full map.";
            if (_g.CurMode == Mode.Certification && _g.Running) return "I cannot answer first-aid questions during Certification. That is the test.";
            // search the first-aid cards
            var words = new List<string>(); foreach (var w in s.Split(new[] { ' ', ',', '.', '?', '!', '\'' }, StringSplitOptions.RemoveEmptyEntries)) { string x = w; if (x.EndsWith("ing") && x.Length > 5) x = x.Substring(0, x.Length - 3); else if (x.EndsWith("s") && x.Length > 3) x = x.Substring(0, x.Length - 1); if (x.Length >= 3 && x != "the" && x != "and" && x != "has" && x != "have" && x != "what" && x != "how" && x != "for" && x != "with") words.Add(x); }
            Card best = null, second = null; int bs = 0, ss = 0;
            foreach (var c in _cards) { int sc = 0; foreach (var w in words) if (c.keys.Contains(w)) sc += 2; if (sc > bs) { second = best; ss = bs; best = c; bs = sc; } else if (sc > ss) { second = c; ss = sc; } }
            if (best == null) { VitaVoices.Assistant("assist_none"); return "I do not have a card for that. Press Tab and I will open a Google search in your browser, or try a word like nosebleed, burn, sprain, faint or sting."; }
            VitaVoices.Assistant("assist_found");
            return "<b>" + best.title + "</b>\n" + best.text + (second != null && ss >= bs ? "\n\n<b>" + second.title + "</b>\n" + second.text : "") + "\n<size=21><color=#9fb4c8>Training content. In a real emergency call your local emergency number.</color></size>";
        }

        public static void Demo(string q) { if (_i == null) return; _i.Show(true); _i._answer = _i.Answer(q); _i._body.text = _i._answer; _i._input.text = "<color=#40e0ff>></color>  " + q; }
        public static void Close() { if (_i != null && _i._open) _i.Show(false); }
        void OnText(char ch) { if (!_open || Time.frameCount <= _openFrame + 1) return; if (ch >= ' ' && ch != 127 && _q.Length < 60) _q += ch; }
        void Show(bool on)
        {
            _open = on; VitaGame.Typing = on; _panel.gameObject.SetActive(on); var kb = Keyboard.current;
            if (kb != null) { kb.onTextInput -= OnText; if (on) kb.onTextInput += OnText; }
            if (on) { _openFrame = Time.frameCount; _q = ""; _answer = Advice(); if (!(_g.CurMode == Mode.Training && _g.Running)) VitaVoices.Assistant(_g.CurMode == Mode.Certification && _g.Running ? "assist_cert" : "assist_hello"); VitaSfx.Play2D("tick", 0.6f); }
            else VitaVoices.Hush();
        }
        void OnDisable() { var kb = Keyboard.current; if (kb != null) kb.onTextInput -= OnText; if (_open) VitaGame.Typing = false; }

        void Update()
        {
            var kb = Keyboard.current; if (kb == null || _panel == null || VitaGame.IntroOn || VitaSettings.Open) return;
            if (!_open) { if (kb.vKey.wasPressedThisFrame && !VitaNav.PanelOpen && !VitaRooms.Talking) Show(true); return; }
            if (kb.escapeKey.wasPressedThisFrame) { Show(false); return; }
            if (kb.backspaceKey.wasPressedThisFrame && _q.Length > 0) _q = _q.Substring(0, _q.Length - 1);
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { _answer = Answer(_q); _q = ""; VitaSfx.Play2D("tick", 0.5f); }
            if (kb.tabKey.wasPressedThisFrame)
            {
                if (_g.CurMode == Mode.Certification && _g.Running) _answer = "No looking things up during Certification.";
                else { string q = _q.Trim().Length > 0 ? _q.Trim() : "first aid basics"; Application.OpenURL("https://www.google.com/search?q=" + Uri.EscapeDataString(q + " first aid Red Cross")); _answer = "I opened a Google search for \"" + q + "\" in your browser."; VitaVoices.Assistant("assist_web"); }
            }
            _body.text = _answer; _input.text = "<color=#40e0ff>></color>  " + _q + (Mathf.FloorToInt(Time.unscaledTime * 2f) % 2 == 0 ? "_" : "");
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Weather outside: sunny, partly cloudy, overcast, rain, thunderstorm, fog. It changes the sun, the sky, the haze, the rain and the sound,
    // and it feeds the environment tracker at the top of the screen and on the smartboards.
    public class VitaWeather : MonoBehaviour
    {
        struct P { public float sun, amb, fog, exp, atm, rain, wind; public Color tint, fogCol; public int temp, aqi; }
        static readonly string[] Names = { "Sunny", "Partly cloudy", "Overcast", "Rain", "Thunderstorm", "Fog" };
        public static int TempOffset; public static bool Snowy; public static float RainAmount { get { return _i ? _i._p.rain : 0f; } } static string Nm(int k) { return Snowy && k == 3 ? "Snow" : Snowy && k == 4 ? "Snowstorm" : Names[k]; }      // the season shifts the temperature and turns rain into snow
        static readonly P[] Tab = {
            new P { sun = 1.00f, amb = 1.00f, fog = 0.0004f, exp = 1.30f, atm = 1.00f, rain = 0f,    wind = 0.10f, tint = new Color(0.50f, 0.50f, 0.50f), fogCol = new Color(0.72f, 0.80f, 0.90f), temp = 74, aqi = 38 },
            new P { sun = 0.82f, amb = 0.95f, fog = 0.0008f, exp = 1.15f, atm = 1.15f, rain = 0f,    wind = 0.20f, tint = new Color(0.56f, 0.56f, 0.55f), fogCol = new Color(0.74f, 0.79f, 0.86f), temp = 70, aqi = 41 },
            new P { sun = 0.42f, amb = 0.82f, fog = 0.0022f, exp = 0.85f, atm = 1.60f, rain = 0f,    wind = 0.30f, tint = new Color(0.70f, 0.70f, 0.70f), fogCol = new Color(0.66f, 0.69f, 0.73f), temp = 64, aqi = 46 },
            new P { sun = 0.24f, amb = 0.68f, fog = 0.0045f, exp = 0.62f, atm = 1.90f, rain = 0.60f, wind = 0.45f, tint = new Color(0.72f, 0.73f, 0.75f), fogCol = new Color(0.52f, 0.56f, 0.61f), temp = 58, aqi = 31 },
            new P { sun = 0.12f, amb = 0.52f, fog = 0.0065f, exp = 0.40f, atm = 2.20f, rain = 1.00f, wind = 0.90f, tint = new Color(0.62f, 0.64f, 0.70f), fogCol = new Color(0.36f, 0.39f, 0.45f), temp = 55, aqi = 28 },
            new P { sun = 0.30f, amb = 0.78f, fog = 0.0200f, exp = 0.80f, atm = 1.70f, rain = 0f,    wind = 0.05f, tint = new Color(0.78f, 0.78f, 0.78f), fogCol = new Color(0.74f, 0.76f, 0.78f), temp = 52, aqi = 58 } };
        static readonly int[] Seq = { 0, 1, 2, 3, 4, 3, 2, 5, 1 };

        static VitaWeather _i; VitaGame _g; int _seq, _cur, _next, _fixed = -1; float _blend = 1f, _hold = 55f, _flash, _bolt = 9f, _thunder = -1f, _probe; bool _indoor, _flashOn;
        Light _sun; float _sun0; Color _sunCol0, _aSky, _aEq, _aGr; Material _sky, _skyBase; ParticleSystem _rain; AudioSource _rainA, _windA; AudioLowPassFilter _lpf; Text _hud; P _p;

        public static string ModeName { get { return _i == null ? "Sunny" : _i._fixed < 0 ? "Auto (" + Nm(_i.Now) + ")" : Nm(_i._fixed); } }
        int Now { get { return _blend > 0.5f ? _next : _cur; } }
        public static string Line
        {
            get
            {
                if (_i == null) return ""; int tf = Mathf.RoundToInt(_i._p.temp + TempOffset + Mathf.Sin(Time.time * 0.05f)), aq = _i._p.aqi;
                return string.Format("{0}    {1}    {2}°F / {3}°C    Air quality {4} {5}", DateTime.Now.ToString("HH:mm"), Nm(_i.Now), tf, Mathf.RoundToInt((tf - 32) * 5f / 9f), aq, aq <= 50 ? "Good" : "Moderate");
            }
        }
        public static string Report
        {
            get
            {
                if (_i == null) return "Weather is not available."; int a = Seq[(_i._seq + 1) % Seq.Length], b = Seq[(_i._seq + 2) % Seq.Length];
                string alert = _i.Now == 4 ? "\n<color=#ff6655>Alert: thunderstorm. Expect more arrivals at the emergency entrance. Roads are slick.</color>" : _i.Now == 5 ? "\n<color=#ffcc22>Advisory: fog. Ambulance response times may be longer.</color>" : _i.Now == 3 ? "\n<color=#ffcc22>Advisory: rain. Wet floor at the entrances.</color>" : "";
                return "<b>Outside now</b>\n" + Line + string.Format("\nWind {0:0} mph", 3f + _i._p.wind * 28f) + "\n<b>Forecast</b>\n" + (_i._fixed >= 0 ? "Held at " + Names[_i._fixed] + " in Settings." : "Next: " + Names[a] + " in about " + Mathf.CeilToInt(Mathf.Max(0f, _i._hold) / 60f) + " min.  Later: " + Names[b] + ".") + alert;
            }
        }
        public static float Sun { get { return _i ? _i._p.sun : 1f; } } public static float Wind { get { return _i ? _i._p.wind : 0.1f; } }
        public static bool Storm { get { return _i && _i._p.rain > 0.85f; } } public static bool Indoor { get { return _i && _i._indoor; } } public static void FlashNow() { if (_i) _i._flash = 0.4f; }
        public static void Force(int state) { if (_i == null) return; _i._fixed = state; if (state >= 0) _i.Go(state, 3f); else _i._hold = 20f; }
        public static void Step(int dir) { if (_i == null) return; _i._fixed += dir; if (_i._fixed > 5) _i._fixed = -1; if (_i._fixed < -1) _i._fixed = 5; if (_i._fixed >= 0) _i.Go(_i._fixed, 6f); else _i._hold = 5f; }
        float _blendTime = 25f;
        void Go(int to, float time) { _cur = Now; _next = to; _blend = 0f; _blendTime = time; }

        public static void Create(VitaGame g)
        {
            _i = new GameObject("VITA_Weather").AddComponent<VitaWeather>(); _i._g = g; _i.Build();
        }
        // a sky from a pack replaces the weather sky; null puts the weather sky back. Storms still darken it.
        public static void UseSky(Material m) { if (_i == null) return; _i._sky = m ? new Material(m) : _i._skyBase; if (_i._sky) RenderSettings.skybox = _i._sky; DynamicGI.UpdateEnvironment(); }
        void Build()
        {
            _sun = RenderSettings.sun; if (_sun == null) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && (_sun == null || l.intensity > _sun.intensity)) _sun = l;
            if (_sun) { _sun0 = _sun.intensity; _sunCol0 = _sun.color; }
            _aSky = RenderSettings.ambientSkyColor; _aEq = RenderSettings.ambientEquatorColor; _aGr = RenderSettings.ambientGroundColor;
            if (RenderSettings.skybox && RenderSettings.skybox.HasProperty("_Exposure")) { _sky = new Material(RenderSettings.skybox); RenderSettings.skybox = _sky; } _skyBase = _sky;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; _p = Tab[0];

            // rain: thin streaks that fall around you and stop on roofs and floors
            var go = new GameObject("Rain"); go.transform.SetParent(transform, false); go.transform.rotation = Quaternion.Euler(90f, 0, 0); _rain = go.AddComponent<ParticleSystem>(); _rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = _rain.main; m.loop = true; m.playOnAwake = false; m.startLifetime = 1.3f; m.startSpeed = new ParticleSystem.MinMaxCurve(19f, 23f); m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f); m.startColor = new Color(0.80f, 0.86f, 0.96f, 0.30f);
            m.maxParticles = 7000; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0f;
            var em = _rain.emission; em.rateOverTime = 0f; var sh = _rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(36f, 36f, 0.5f);
            var col = _rain.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D; col.quality = ParticleSystemCollisionQuality.Medium; col.bounce = 0f; col.lifetimeLoss = 1f; col.radiusScale = 0.1f; col.collidesWith = ~0; col.enableDynamicColliders = false;
            var rr = go.GetComponent<ParticleSystemRenderer>(); rr.renderMode = ParticleSystemRenderMode.Stretch; rr.velocityScale = 0.035f; rr.lengthScale = 1f; rr.sharedMaterial = Mat();
            var sp = new GameObject("Splash"); sp.transform.SetParent(go.transform, false); var sps = sp.AddComponent<ParticleSystem>(); sps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sps.main; sm.loop = false; sm.playOnAwake = false; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.28f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f); sm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f); sm.startColor = new Color(0.9f, 0.94f, 1f, 0.35f); sm.gravityModifier = 1f; sm.maxParticles = 3000; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var se = sps.emission; se.rateOverTime = 0f; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) }); var ss = sps.shape; ss.shapeType = ParticleSystemShapeType.Hemisphere; ss.radius = 0.02f; sp.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat();
            var sub = _rain.subEmitters; sub.enabled = true; sub.AddSubEmitter(sps, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
            _rain.Play();

            var ag = new GameObject("RainAudio"); ag.transform.SetParent(transform, false); _rainA = ag.AddComponent<AudioSource>(); _rainA.clip = VitaSfx.Get("rain"); _rainA.loop = true; _rainA.volume = 0f; _rainA.spatialBlend = 0f; _rainA.Play();
            _lpf = ag.AddComponent<AudioLowPassFilter>(); _lpf.cutoffFrequency = 22000f;
            var wg = new GameObject("WindAudio"); wg.transform.SetParent(transform, false); _windA = wg.AddComponent<AudioSource>(); _windA.clip = VitaSfx.Get("wind"); _windA.loop = true; _windA.volume = 0f; _windA.spatialBlend = 0f; _windA.Play();

            if (VitaUi.Top != null) { _hud = VitaUi.Txt(VitaUi.Top.transform, Vector2.zero, new Vector2(1000, 34), 21, new Color(0.86f, 0.92f, 1f)); VitaUi.Corner(_hud.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -8)); VitaUi.Shadow(_hud); }
        }
        static Material Mat()
        {
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit"); var m = new Material(sh); m.mainTexture = VitaUi.Soft().texture; return m;
        }
        static P Mix(P a, P b, float t)
        {
            return new P { sun = Mathf.Lerp(a.sun, b.sun, t), amb = Mathf.Lerp(a.amb, b.amb, t), fog = Mathf.Lerp(a.fog, b.fog, t), exp = Mathf.Lerp(a.exp, b.exp, t), atm = Mathf.Lerp(a.atm, b.atm, t), rain = Mathf.Lerp(a.rain, b.rain, t), wind = Mathf.Lerp(a.wind, b.wind, t),
                           tint = Color.Lerp(a.tint, b.tint, t), fogCol = Color.Lerp(a.fogCol, b.fogCol, t), temp = Mathf.RoundToInt(Mathf.Lerp(a.temp, b.temp, t)), aqi = Mathf.RoundToInt(Mathf.Lerp(a.aqi, b.aqi, t)) };
        }

        void Update()
        {
            float dt = Time.deltaTime; var head = VitaGame.Head; if (VitaGame.IntroOn) dt = 0f;
            if (_blend < 1f) _blend = Mathf.Min(1f, _blend + dt / _blendTime);
            else if (_fixed < 0) { _hold -= dt; if (_hold <= 0f) { int was = Now; _seq = (_seq + 1) % Seq.Length; Go(Seq[_seq], 25f); _hold = UnityEngine.Random.Range(70f, 110f); if (Seq[_seq] != was && Seq[_seq] >= 3) VitaUi.Toast("<color=#9fd0ff><b>Weather update:</b></color>  " + Names[Seq[_seq]] + " is moving in.", 5f); } }
            float s = _blend * _blend * (3f - 2f * _blend); _p = Mix(Tab[_cur], Tab[_next], s);

            // lightning: two quick flashes, then thunder a moment later
            bool storm = _p.rain > 0.85f; _flashOn = false;
            if (storm) { _bolt -= dt; if (_bolt <= 0f) { _bolt = UnityEngine.Random.Range(6f, 15f); _flash = 0.4f; VitaStrike.Fire(_indoor, UnityEngine.Random.value < 0.3f); } }      // a real bolt: you see it, then the thunder arrives later the farther away it hit
            if (_flash > 0f) { _flash -= dt; _flashOn = _flash > 0.24f || (_flash < 0.16f && _flash > 0.04f); }
            if (_thunder >= 0f) { _thunder -= dt; if (_thunder < 0f) VitaSfx.Play2D("thunder", _indoor ? 0.45f : 0.95f, UnityEngine.Random.Range(0.85f, 1.1f)); }

            float fl = _flashOn ? 1f : 0f;
            if (_sun) { _sun.intensity = _sun0 * (_p.sun + fl * 2.5f); _sun.color = Color.Lerp(new Color(0.72f, 0.78f, 0.9f), _sunCol0, Mathf.Clamp01(_p.sun)); }
            float am = (_p.amb + fl * 0.9f) * VitaLights.Amb; RenderSettings.ambientSkyColor = _aSky * am; RenderSettings.ambientEquatorColor = _aEq * am; RenderSettings.ambientGroundColor = _aGr * am;
            RenderSettings.fogDensity = _p.fog; RenderSettings.fogColor = _p.fogCol * (1f + fl * 0.6f);
            if (_sky) { if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", (_sky == _skyBase ? _p.exp : Mathf.Clamp(_p.exp, 0.25f, 1.15f)) + fl * 1.2f); if (_sky.HasProperty("_AtmosphereThickness")) _sky.SetFloat("_AtmosphereThickness", _p.atm); if (_sky.HasProperty("_SkyTint")) _sky.SetColor("_SkyTint", _p.tint); }

            if (head)
            {
                _probe -= Time.deltaTime; if (_probe <= 0f) { _probe = 0.3f; _indoor = Physics.Raycast(head.position, Vector3.up, 40f, ~0, QueryTriggerInteraction.Ignore); }
                _rain.transform.position = new Vector3(head.position.x, head.position.y + 15f, head.position.z);
            }
            var em = _rain.emission; em.rateOverTime = Snowy ? 0f : _p.rain * 4200f * Mathf.Clamp(VitaQuality.Fx, 0.3f, 1f);
            var vel = _rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = _p.wind * 5f; vel.y = 0f; vel.z = _p.wind * 1.5f;
            _rainA.volume = Mathf.MoveTowards(_rainA.volume, Snowy ? 0f : _p.rain * (_indoor ? 0.32f : 0.8f), Time.deltaTime * 0.6f); _lpf.cutoffFrequency = Mathf.MoveTowards(_lpf.cutoffFrequency, _indoor ? 900f : 22000f, Time.deltaTime * 30000f);
            _windA.volume = Mathf.MoveTowards(_windA.volume, _p.wind * (_indoor ? 0.10f : 0.5f), Time.deltaTime * 0.4f);
            if (_hud) _hud.text = VitaGame.IntroOn || VitaGame.MenuClean ? "" : Line;
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Smartboards: wall screens in the busy rooms. Aim at a tab and click (or press K) to change the page.
    // Pages: environment tracker, hospital news, the hospital's story, patient education, department status, break room.
    public class VitaBoards : MonoBehaviour
    {
        class Board { public Transform t; public RectTransform rt; public Text title, body, foot; public Image[] tabs; public int page; public string room; public float refresh; }
        static readonly string[] Tabs = { "WEATHER", "NEWS", "OUR STORY", "FIRST AID", "STATUS", "BREAK" };
        static readonly string[] RoomKeys = { "Waiting", "Lounge", "Debrief", "Nurse Station", "Registration", "Skills Lab", "Imaging Reception", "Physician Workroom", "Results Pending", "Consult", "Sim Center Office", "Triage 1" };
        static VitaBoards _i; VitaGame _g; readonly List<Board> _boards = new List<Board>(); int _aid, _story, _joke;

        public static void Create(VitaGame g) { _i = new GameObject("VITA_Boards").AddComponent<VitaBoards>(); _i._g = g; _i.StartCoroutine(_i.Build()); }
        public static int Count { get { return _i ? _i._boards.Count : 0; } }
        public static bool First(out Vector3 pos, out Vector3 fwd) { pos = fwd = Vector3.zero; if (_i == null || _i._boards.Count == 0) return false; var b = _i._boards[0]; pos = b.t.position; fwd = b.t.forward; return true; }

        IEnumerator Build()
        {
            yield return new WaitForSeconds(1.2f); var rooms = VitaRooms.I; if (rooms == null) yield break;
            var doors = new List<Vector3>(); foreach (var d in FindObjectsByType<AutoDoor>(FindObjectsSortMode.None)) { var r = d.GetComponent<Renderer>(); doors.Add(r ? r.bounds.center : d.transform.position); }
            foreach (var r in rooms.rooms)
            {
                bool want = false; foreach (var k in RoomKeys) if (r.n.Contains(k)) want = true; if (!want) continue;
                Vector3 best = Vector3.zero, bestIn = Vector3.zero; float bestD = 1.6f; Vector3[] ins = { Vector3.left, Vector3.right, Vector3.back, Vector3.forward };
                foreach (var inward in ins)
                {
                    bool xw = Mathf.Abs(inward.x) > 0.5f; if ((xw ? r.half.z : r.half.x) < 1.0f) continue;
                    var p = r.centre - inward * ((xw ? r.half.x : r.half.z) - 0.14f); p.y = r.centre.y + 1.6f; float dd = 99f; foreach (var d in doors) { var v = d - p; v.y = 0; dd = Mathf.Min(dd, v.magnitude); }
                    if (dd <= bestD) continue; if (Physics.CheckBox(p + inward * 0.4f, new Vector3(xw ? 0.25f : 0.8f, 0.5f, xw ? 0.8f : 0.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!SolidWall(p, inward, xw)) continue;      // never hang a screen over a window or an opening
                    best = p; bestIn = inward; bestD = dd;
                }
                if (bestIn == Vector3.zero) continue; Make(r.n, best, bestIn);
            }
        }

        static bool Glass(RaycastHit h)
        {
            var mc = h.collider as MeshCollider; var r = h.collider.GetComponent<Renderer>(); if (mc == null || mc.sharedMesh == null || r == null) return false;
            try { int tri = h.triangleIndex * 3; var mesh = mc.sharedMesh; for (int k = 0; k < mesh.subMeshCount && k < r.sharedMaterials.Length; k++) { var d = mesh.GetSubMesh(k); if (tri >= d.indexStart && tri < d.indexStart + d.indexCount) return r.sharedMaterials[k] != null && r.sharedMaterials[k].name.Contains("Glass"); } } catch (Exception) { }
            return false;
        }
        static bool SolidWall(Vector3 p, Vector3 inward, bool xw)
        {
            var along = xw ? Vector3.forward : Vector3.right;
            foreach (float a in new[] { -0.62f, 0f, 0.62f }) foreach (float y in new[] { -0.38f, 0.38f })
            {
                RaycastHit h; if (!Physics.Raycast(p + along * a + Vector3.up * y + inward * 0.3f, -inward, out h, 0.75f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (!h.collider.name.StartsWith("INT_") || Glass(h)) return false;
            }
            return true;
        }

        void Make(string room, Vector3 pos, Vector3 inward)
        {
            var go = _g.WorldCanvas("Smartboard_" + room, new Vector2(1500, 900), pos, -inward); var b = new Board { t = go.transform, rt = (RectTransform)go.transform, room = room };
            go.AddComponent<Image>().color = new Color(0.01f, 0.012f, 0.016f, 1f);
            VitaUi.Img(go.transform, Vector2.zero, new Vector2(1460, 860), new Color(0.03f, 0.07f, 0.12f, 1f)); VitaUi.Img(go.transform, new Vector2(0, 300), new Vector2(1460, 4), new Color(0.25f, 0.88f, 1f));
            b.title = VitaUi.Txt(go.transform, new Vector2(0, 250), new Vector2(1380, 70), 46, Color.white, TextAnchor.MiddleLeft, true);
            b.body = VitaUi.Txt(go.transform, new Vector2(0, -60), new Vector2(1380, 520), 37, new Color(0.9f, 0.94f, 1f), TextAnchor.UpperLeft); b.body.lineSpacing = 1.12f;
            b.foot = VitaUi.Txt(go.transform, new Vector2(0, -398), new Vector2(1380, 40), 24, new Color(0.6f, 0.7f, 0.8f), TextAnchor.MiddleLeft);
            b.tabs = new Image[Tabs.Length];
            for (int k = 0; k < Tabs.Length; k++)
            {
                var p = new Vector2(-610 + k * 244, 362); int page = k;
                if (_g.IsVr) _g.Btn(go.transform, Tabs[k], p, new Vector2(232, 76), new Color(0.10f, 0.2f, 0.32f), () => { b.page = page; b.refresh = 0f; VitaSfx.At(b.t.position, "tick", 0.7f); });
                else { b.tabs[k] = VitaUi.Img(go.transform, p, new Vector2(232, 76), new Color(0.10f, 0.2f, 0.32f)); VitaUi.Txt(b.tabs[k].transform, Vector2.zero, new Vector2(232, 76), 27, Color.white, TextAnchor.MiddleCenter, true).text = Tabs[k]; b.tabs[k].gameObject.AddComponent<VitaButtonFx>(); }
            }
            b.page = _boards.Count % Tabs.Length; _boards.Add(b);
        }

        string Page(Board b, out string title)
        {
            var r = VitaRooms.I;
            switch (b.page)
            {
                case 0: title = "ENVIRONMENT TRACKER"; return VitaWeather.Report;
                case 1:
                    title = "VITA NEWS"; int helped = r ? r.HelpedCount : 0, ready = r ? r.ReadyCount : 0;
                    return "•  " + (helped == 0 ? "New volunteer starts first shift today. Say hello." : "Volunteer responder has helped " + helped + " people this shift.") +
                           "\n•  " + (ready == 0 ? "Rooms are waiting to be reset. Hold H at a blue marker." : ready + " rooms reported ready for the next patient.") +
                           "\n•  Weather desk: " + VitaWeather.ModeName.Replace("Auto (", "").Replace(")", "") + " outside right now." +
                           "\n•  Simulation Center: bleeding, anaphylaxis and choking drills run all day." +
                           "\n•  Reminder: gloves on before you touch a wound. Every time.";
                case 2: title = "OUR STORY   " + (_story % VitaAssist.Story.Length + 1) + " / " + VitaAssist.Story.Length; return VitaAssist.Story[_story % VitaAssist.Story.Length] + "\n\n<size=28><color=#9fb4c8>Press this tab again for the next part.</color></size>";
                case 3:
                    string[] nm = { "SEVERE BLEEDING", "ANAPHYLAXIS", "CHOKING" }; int s = _aid % 3; title = "PATIENT EDUCATION:  " + nm[s]; var h = VitaGame.HintText[s]; var sb = new System.Text.StringBuilder();
                    for (int k = 0; k < h.Length; k++) sb.Append("<color=#40e0ff><b>").Append(k + 1).Append("</b></color>   ").Append(h[k]).Append('\n'); return sb.ToString() + "<size=28><color=#9fb4c8>Press this tab again for the next emergency.</color></size>";
                case 4:
                    title = "DEPARTMENT STATUS"; if (r == null) return "No data yet.";
                    return Meter("Rooms visited", r.SeenCount, r.rooms.Count) + "\n" + Meter("People helped", r.HelpedCount, Mathf.Max(1, r.rooms.Count - 3)) + "\n" + Meter("Rooms ready", r.ReadyCount, Mathf.Max(1, r.rooms.Count - 3)) + "\n\nResponder score:  <b>" + _g.Xp.ToString("n0") + " XP</b>\nSound phase:  " + (_g.Music ? _g.Music.Phase : "STABLE");
                default: title = "BREAK ROOM"; return "<b>Joke of the shift</b>\n" + VitaAssist.Jokes[_joke % VitaAssist.Jokes.Length] + "\n\n<b>Did you know?</b>\nAn adult has about five litres of blood. Losing more than one and a half is life threatening, which is why bleeding control comes first.\n\n<size=28><color=#9fb4c8>Press Z to sit down. Press B if you feel like dancing.</color></size>";
            }
        }
        static string Meter(string name, int v, int max) { int n = Mathf.Clamp(Mathf.RoundToInt(24f * v / Mathf.Max(1, max)), 0, 24); return name + "\n<color=#33ff88>" + new string('|', n) + "</color><color=#33475c>" + new string('|', 24 - n) + "</color>   " + v + " / " + max; }

        void Press(Board b, int tab)
        {
            if (tab < 0) tab = (b.page + 1) % Tabs.Length;
            if (tab == b.page) { if (tab == 2) _story++; else if (tab == 3) _aid++; else if (tab == 5) _joke++; }
            b.page = tab; b.refresh = 0f; VitaSfx.At(b.t.position, "tick", 0.7f); if (b.tabs[tab]) VitaButtonFx.Pulse(b.tabs[tab].gameObject);
        }

        void Update()
        {
            var head = VitaGame.Head; if (head == null || _boards.Count == 0) return; var kb = Keyboard.current; var ms = Mouse.current; Board aimed = null; int aimedTab = -1;
            foreach (var b in _boards)
            {
                var v = b.t.position - head.position; if (v.sqrMagnitude > 144f) continue;
                b.refresh -= Time.deltaTime; if (b.refresh <= 0f) { b.refresh = 0.5f; string title; b.body.text = Page(b, out title); b.title.text = title; if (b.tabs[0]) for (int k = 0; k < b.tabs.Length; k++) b.tabs[k].color = k == b.page ? new Color(0.14f, 0.5f, 0.7f) : new Color(0.10f, 0.2f, 0.32f); }
                if (_g.IsVr || VitaGame.Busy) continue;
                // is the centre dot on this screen, with nothing in the way?
                var pl = new Plane(b.t.forward, b.t.position); var ray = new Ray(head.position, head.forward); float e;
                if (!pl.Raycast(ray, out e) || e > 3.6f) continue; var lp = b.t.InverseTransformPoint(ray.GetPoint(e)); if (!b.rt.rect.Contains(lp)) continue;
                RaycastHit hit; if (Physics.Raycast(ray, out hit, e - 0.12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                aimed = b; if (lp.y > 324f && lp.y < 400f) { int k = Mathf.FloorToInt((lp.x + 732f) / 244f); if (k >= 0 && k < Tabs.Length) aimedTab = k; }
            }
            foreach (var b in _boards) if (b.foot) b.foot.text = _g.IsVr ? "Point at a tab and pull the trigger." : b == aimed ? "<color=#ffdd33>Click a tab, or press K for the next page.</color>" : "Walk up and aim at the screen.   " + b.room;
            if (aimed == null) return;
            if (kb != null && kb.kKey.wasPressedThisFrame) Press(aimed, -1);
            else if (ms != null && ms.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked) Press(aimed, aimedTab);
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // Green crosses: spare supplies that appear at random places in the building. Walk into one to collect it.
    public class VitaPickups : MonoBehaviour
    {
        class Item { public Transform t; public Vector3 p; public float respawn, spark; public bool on; }
        static VitaPickups _i; VitaGame _g; readonly List<Item> _items = new List<Item>(); int _found; readonly List<Vector3> _doors = new List<Vector3>();

        public static void Create(VitaGame g) { _i = new GameObject("VITA_Pickups").AddComponent<VitaPickups>(); _i._g = g; _i.StartCoroutine(_i.Build()); }
        public static int Count { get { int n = 0; if (_i) foreach (var it in _i._items) if (it.on) n++; return n; } }
        IEnumerator Build()
        {
            yield return new WaitForSeconds(1.5f);
            foreach (var d in FindObjectsByType<AutoDoor>(FindObjectsSortMode.None)) { var r = d.GetComponent<Renderer>(); _doors.Add(r ? r.bounds.center : d.transform.position); }
            for (int k = 0; k < 7; k++)
            {
                var go = new GameObject("SupplyCross"); go.transform.SetParent(transform, false); var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(300, 300); rt.localScale = Vector3.one * 0.0012f;
                VitaUi.Img(go.transform, Vector2.zero, new Vector2(300, 300), new Color(0.2f, 1f, 0.45f, 0.35f), VitaUi.Soft());
                VitaUi.Img(go.transform, Vector2.zero, new Vector2(64, 200), new Color(0.25f, 1f, 0.5f)); VitaUi.Img(go.transform, Vector2.zero, new Vector2(200, 64), new Color(0.25f, 1f, 0.5f));
                var it = new Item { t = go.transform }; _items.Add(it); Place(it);
            }
        }
        void Place(Item it)
        {
            var rooms = VitaRooms.I; it.on = false; it.t.gameObject.SetActive(false); if (rooms == null || rooms.rooms.Count == 0) return;
            for (int tries = 0; tries < 40; tries++)
            {
                var r = rooms.rooms[UnityEngine.Random.Range(0, rooms.rooms.Count)]; if (r.half.x < 1.1f || r.half.z < 1.1f) continue;
                var p = r.centre + new Vector3(UnityEngine.Random.Range(-r.half.x + 0.8f, r.half.x - 0.8f), 0, UnityEngine.Random.Range(-r.half.z + 0.8f, r.half.z - 0.8f));
                if (Physics.CheckSphere(p + Vector3.up * 1.0f, 0.42f, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool nearDoor = false; foreach (var d in _doors) { var v = d - p; v.y = 0; if (v.sqrMagnitude < 2.25f) nearDoor = true; }
                bool crowded = false; foreach (var o in _items) if (o != it && o.on && (o.p - p).sqrMagnitude < 36f) crowded = true; if (nearDoor || crowded) continue;
                it.p = p + Vector3.up * 1.2f; it.on = true; it.t.gameObject.SetActive(true); return;
            }
            it.respawn = 10f;
        }
        void Update()
        {
            var head = VitaGame.Head; if (head == null) return; float dt = Time.deltaTime;
            foreach (var it in _items)
            {
                if (!it.on) { if (it.respawn > 0f) { it.respawn -= dt; if (it.respawn <= 0f) Place(it); } continue; }
                var v = it.p - head.position; float d2 = v.sqrMagnitude; if (d2 > 900f) continue;
                it.t.position = it.p + Vector3.up * 0.08f * Mathf.Sin(Time.time * 2.2f + it.p.x); it.t.rotation = Quaternion.LookRotation(new Vector3(v.x, 0, v.z).sqrMagnitude > 0.01f ? new Vector3(v.x, 0, v.z) : Vector3.forward);
                it.t.localScale = Vector3.one * 0.0012f * (1f + 0.1f * Mathf.Sin(Time.time * 4f));
                it.spark -= dt; if (it.spark <= 0f && d2 < 200f) { it.spark = 1.3f; VitaFx.Burst(it.p, new Color(0.25f, 1f, 0.5f), 6); }
                var h = new Vector3(v.x, 0, v.z);
                if (h.sqrMagnitude < 1.0f && Mathf.Abs(v.y) < 1.6f && !VitaGame.Busy)
                {
                    _found++; it.on = false; it.t.gameObject.SetActive(false); it.respawn = UnityEngine.Random.Range(25f, 45f); VitaFx.Burst(it.p, new Color(0.25f, 1f, 0.5f), 70);
                    if (VitaGame.I) VitaGame.I.Award(40, "Supplies collected (" + _found + ")");
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------------
    // The player's body: P switches first and third person, Z sits and stands, Space jumps, B dances.
    public class VitaView : MonoBehaviour
    {
        public static bool Third; static VitaView _i; VitaGame _g; GameObject _av; Renderer[] _rends; bool _shown = true, _dance, _autoThird; float _eye = 1.62f, _ph, _dt; AudioSource _beat;
        Transform _hips, _spine, _la, _ra, _lfa, _rfa, _lul, _rul, _ll, _rl, _lf, _rf; Transform[] _bones; Quaternion[] _rest; Vector3 _localFwd = Vector3.forward;

        public static void Create(VitaGame g)
        {
            Third = false; _i = new GameObject("VITA_View").AddComponent<VitaView>(); _i._g = g; _i._beat = _i.gameObject.AddComponent<AudioSource>(); _i._beat.loop = true; _i._beat.volume = 0.5f; _i._beat.spatialBlend = 0f;
        }
        public static void TogglePov() { if (_i == null) return; Third = !Third; _i._autoThird = false; VitaUi.Toast(Third ? "Third-person view.  P: back to first person." : "First-person view.", 2.5f); }

        Transform B(string n) { foreach (var t in _av.GetComponentsInChildren<Transform>(true)) if (t.name == n || t.name.EndsWith(":" + n)) return t; return null; }
        bool MakeAvatar()
        {
            if (_av) return true; VitaNPC src = null;
            foreach (var n in FindObjectsByType<VitaNPC>(FindObjectsSortMode.None)) { if (n.lying || n.act != 0 || n.name.StartsWith("NPC_Room")) continue; if (src == null || n.name.Contains("Paramedic")) src = n; }
            if (src == null) return false;
            _av = Instantiate(src.gameObject); _av.name = "PlayerAvatar"; var comp = _av.GetComponent<VitaNPC>(); if (comp) DestroyImmediate(comp);
            foreach (var c in _av.GetComponentsInChildren<Collider>(true)) Destroy(c); var an = _av.GetComponent<Animator>(); if (an) an.enabled = false;
            _rends = _av.GetComponentsInChildren<Renderer>(true);
            _hips = B("Hips"); _spine = B("Spine1"); _la = B("LeftArm"); _ra = B("RightArm"); _lfa = B("LeftForeArm"); _rfa = B("RightForeArm"); _lul = B("LeftUpLeg"); _rul = B("RightUpLeg"); _ll = B("LeftLeg"); _rl = B("RightLeg"); _lf = B("LeftFoot"); _rf = B("RightFoot");
            if (_hips == null || _lul == null || _lf == null || _rf == null) { Destroy(_av); _av = null; return false; }
            _bones = new[] { _spine, _la, _ra, _lfa, _rfa, _lul, _rul, _ll, _rl }; _rest = new Quaternion[_bones.Length]; for (int k = 0; k < _bones.Length; k++) _rest[k] = _bones[k] ? _bones[k].localRotation : Quaternion.identity;
            var toe = B("LeftToeBase"); var f = toe ? toe.position - _lf.position : _av.transform.forward; f.y = 0; if (f.sqrMagnitude < 1e-5f) f = _av.transform.forward; _localFwd = Quaternion.Inverse(_av.transform.rotation) * f.normalized;
            return true;
        }
        void Show(bool on) { if (_av == null || _shown == on) return; _shown = on; foreach (var r in _rends) if (r) r.enabled = on; }
        static void Rot(Transform b, Vector3 axis, float deg) { if (b) b.rotation = Quaternion.AngleAxis(deg, axis) * b.rotation; }

        void Update()
        {
            var p = _g ? _g.Desk : null; var kb = Keyboard.current; if (p == null || kb == null || VitaGame.Busy || p.Driving) return;
            if (kb.pKey.wasPressedThisFrame) TogglePov();
            if (kb.zKey.wasPressedThisFrame) { p.Seated = !p.Seated; _dance = false; VitaUi.Toast(p.Seated ? "Sitting.  Z or any move key: stand up." : "Standing.", 2f); }
            if (p.Seated && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed || kb.spaceKey.wasPressedThisFrame)) p.Seated = false;
            if (kb.bKey.wasPressedThisFrame)
            {
                _dance = !_dance; p.Seated = false;
                if (_dance) { if (!Third) { Third = true; _autoThird = true; } _beat.clip = VitaSfx.Get("beat"); _beat.Play(); VitaUi.Toast("Dance mode.  B: stop.", 2.5f); }
            }
            if (_dance && p.Speed01 > 0.3f) _dance = false;
            if (!_dance && _beat.isPlaying) { _beat.Stop(); if (_autoThird) { Third = false; _autoThird = false; } }
        }

        void LateUpdate()
        {
            var p = _g ? _g.Desk : null; if (p == null || p.cam == null) return; float dt = Time.deltaTime;
            if (p.Driving) { Show(false); return; }
            var cam = p.cam.transform; _eye = Mathf.Lerp(_eye, p.Seated ? 1.10f : 1.62f, dt * 8f);
            if (!Third || !MakeAvatar()) { cam.localPosition = new Vector3(0, _eye, 0); Show(false); return; }
            var pivot = p.transform.position + Vector3.up * (_eye + 0.05f); var want = pivot + cam.rotation * new Vector3(0.4f, 0.25f, -2.5f); var dir = want - pivot; float dist = dir.magnitude; dir /= dist; RaycastHit h;
            if (Physics.SphereCast(pivot, 0.18f, dir, out h, dist, ~0, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(0.35f, h.distance - 0.05f);
            cam.position = pivot + dir * dist; Show(true);

            // pose the body
            var root = _av.transform; Vector3 F = p.transform.forward, R = p.transform.right; _dt += dt; float spd = p.Speed01;
            var cur = root.rotation * _localFwd; cur.y = 0; root.Rotate(Vector3.up, Vector3.SignedAngle(cur, F, Vector3.up) + (_dance ? Mathf.Sin(_dt * 3.1416f) * 16f : 0f), Space.World);
            for (int k = 0; k < _bones.Length; k++) if (_bones[k]) _bones[k].localRotation = _rest[k];
            float bounce = 0f;
            if (_dance)
            {
                float s = Mathf.Sin(_dt * 6.2832f), s2 = Mathf.Sin(_dt * 12.566f); bounce = Mathf.Abs(s2) * 0.05f; Rot(_spine, F, s * 9f);
                Rot(_la, F, -(110f + 28f * s2)); Rot(_ra, F, 110f - 28f * s2); Rot(_lfa, F, -30f * s); Rot(_rfa, F, 30f * s);
                Rot(_lul, R, -24f * Mathf.Max(0f, s)); Rot(_ll, R, 44f * Mathf.Max(0f, s)); Rot(_rul, R, -24f * Mathf.Max(0f, -s)); Rot(_rl, R, 44f * Mathf.Max(0f, -s));
            }
            else if (p.Seated) { Rot(_lul, R, -88f); Rot(_rul, R, -88f); Rot(_ll, R, 88f); Rot(_rl, R, 88f); Rot(_spine, R, -5f); }
            else if (!p.Grounded) { Rot(_lul, R, -32f); Rot(_rul, R, -12f); Rot(_ll, R, 46f); Rot(_rl, R, 22f); Rot(_la, F, -34f); Rot(_ra, F, 34f); }
            else if (spd > 0.04f)
            {
                _ph += dt * (4.5f + 6f * spd); float a = Mathf.Clamp01(spd * 3f), s = Mathf.Sin(_ph);
                Rot(_lul, R, -30f * s * a); Rot(_rul, R, 30f * s * a); Rot(_ll, R, 34f * Mathf.Max(0f, Mathf.Sin(_ph + 1.3f)) * a); Rot(_rl, R, 34f * Mathf.Max(0f, -Mathf.Sin(_ph + 1.3f)) * a); Rot(_la, R, 24f * s * a); Rot(_ra, R, -24f * s * a);
            }
            var d = p.transform.position - _hips.position; root.position += new Vector3(d.x, 0, d.z);
            float low = Mathf.Min(_lf.position.y, _rf.position.y); root.position += Vector3.up * (p.transform.position.y + 0.07f + bounce - low);
        }
    }

    // A lightning strike you can see: a jagged, branching bolt from the cloud to the ground, a flash that lights the buildings, sparks where it lands,
    // and thunder that arrives late in proportion to the distance (sound travels about 343 metres a second). [L] calls one down on the desktop.
    public class VitaStrike : MonoBehaviour
    {
        static VitaStrike _i; Material _mat; static float _last = -99f;
        static void Init() { if (_i) return; _i = new GameObject("VITA_Lightning").AddComponent<VitaStrike>(); var sh = Shader.Find("Universal Render Pipeline/Unlit"); if (sh == null) sh = Shader.Find("Sprites/Default"); _i._mat = new Material(sh); _i._mat.SetColor("_BaseColor", new Color(3.2f, 3.6f, 5f, 1f)); _i._mat.color = new Color(3.2f, 3.6f, 5f, 1f); }
        public static void Create() { Init(); }
        public static void Fire(bool indoor, bool close)
        {
            Init(); var head = VitaGame.Head; if (head == null || Time.time - _last < 0.8f) return; _last = Time.time;
            float dist = close ? UnityEngine.Random.Range(38f, 75f) : UnityEngine.Random.Range(90f, 260f); float ang = UnityEngine.Random.Range(0f, 6.2832f);
            if (!indoor) { var f = head.forward; f.y = 0; if (f.sqrMagnitude > 0.01f) ang = Mathf.Atan2(f.z, f.x) + UnityEngine.Random.Range(-0.9f, 0.9f); }      // outdoors it lands where you are looking, so you see it
            var ground = new Vector3(head.position.x + Mathf.Cos(ang) * dist, 0f, head.position.z + Mathf.Sin(ang) * dist);
            RaycastHit rh; if (Physics.Raycast(ground + Vector3.up * 150f, Vector3.down, out rh, 300f, ~0, QueryTriggerInteraction.Ignore)) ground = rh.point;
            _i.StartCoroutine(_i.Run(ground, dist, indoor));
        }
        LineRenderer Line(Transform parent, List<Vector3> pts, float width)
        {
            var g = new GameObject("Bolt"); g.transform.SetParent(parent, false); var l = g.AddComponent<LineRenderer>(); l.sharedMaterial = _mat; l.useWorldSpace = true; l.positionCount = pts.Count; l.SetPositions(pts.ToArray());
            l.widthCurve = new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(1, 1f)); l.widthMultiplier = width; l.numCapVertices = 2; l.numCornerVertices = 1; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.receiveShadows = false; return l;
        }
        IEnumerator Run(Vector3 ground, float dist, bool indoor)
        {
            var root = new GameObject("Strike").transform; float w = Mathf.Clamp(dist * 0.011f, 0.5f, 2.6f);
            var top = ground + new Vector3(UnityEngine.Random.Range(-45f, 45f), 210f, UnityEngine.Random.Range(-45f, 45f)); var main = new List<Vector3>(); int n = 22;
            for (int k = 0; k <= n; k++) { float u = k / (float)n; var q = Vector3.Lerp(top, ground, u); float j = 11f * Mathf.Sin(u * 3.1416f) + 2f; if (k > 0 && k < n) q += new Vector3(UnityEngine.Random.Range(-j, j), UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-j, j)); main.Add(q); }
            // the main channel and its forks come from the Lightning Bolt pack when it is installed (they re-shape every few frames); the hand-made lines are the fallback
            var lines = new List<LineRenderer>(); var pk = VitaPacks.Bolt(root, top, ground, w * 2.6f, 0.06f, 6); bool pack = pk != null; lines.Add(pack ? pk : Line(root, main, w));
            for (int b = 0; b < 5; b++)
            {   // forks that die out before the ground
                int s0 = UnityEngine.Random.Range(3, n - 5); var q = main[s0]; var dir = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.9f, -0.35f), UnityEngine.Random.Range(-1f, 1f)).normalized; var pts = new List<Vector3> { q }; int m = UnityEngine.Random.Range(4, 8);
                for (int k = 0; k < m; k++) { q += dir * UnityEngine.Random.Range(7f, 14f) + new Vector3(UnityEngine.Random.Range(-4f, 4f), UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-4f, 4f)); pts.Add(q); }
                var fk = pack ? VitaPacks.Bolt(root, pts[0], pts[pts.Count - 1], w * 1.1f, 0.12f, 5) : null; lines.Add(fk != null ? fk : Line(root, pts, w * 0.38f));
            }
            var lg = new GameObject("StrikeLight"); lg.transform.SetParent(root, false); lg.transform.position = ground + Vector3.up * 30f; var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.color = new Color(0.75f, 0.85f, 1f); li.range = dist * 1.6f + 90f; li.shadows = LightShadows.None;
            VitaWeather.FlashNow(); VitaFx.Burst(ground + Vector3.up * 0.4f, new Color(1f, 0.95f, 0.7f), 90);
            // thunder: late by the distance, sharper and louder the closer it hit, muffled indoors
            float delay = dist / 343f, loud = Mathf.Clamp01(1.15f - dist / 300f) * (indoor ? 0.5f : 1f); StartCoroutine(Thunder(delay, dist, loud));
            // the bolt flickers: the leader, two return strokes, then it fades
            float[] on = { 0f, 0.09f, 0.15f, 0.25f, 0.31f, 0.42f }; float t = 0f;
            while (t < 0.55f)
            {
                t += Time.deltaTime; float a = (t < on[1]) ? 1f : (t < on[2]) ? 0f : (t < on[3]) ? 0.85f : (t < on[4]) ? 0f : (t < on[5]) ? 0.6f * (1f - (t - on[4]) / (on[5] - on[4])) + 0.15f : 0f;
                foreach (var l in lines) l.enabled = a > 0.02f; li.intensity = a * (dist < 90f ? 900f : 450f);
                yield return null;
            }
            Destroy(root.gameObject);
        }
        IEnumerator Thunder(float delay, float dist, float loud)
        {
            yield return new WaitForSeconds(delay);
            if (dist < 110f) { VitaSfx.Play2D("crack", Mathf.Min(1f, loud * 1.1f), UnityEngine.Random.Range(0.92f, 1.06f)); yield return new WaitForSeconds(0.25f); }
            VitaSfx.Play2D("thunder", Mathf.Max(0.18f, loud * 0.95f), UnityEngine.Random.Range(0.8f, 1.05f));
        }
        void Update()
        {
            var kb = Keyboard.current; if (kb == null || VitaGame.Busy || VitaTour.Running) return;
            if (kb.lKey.wasPressedThisFrame) { if (!VitaWeather.Storm) { VitaWeather.Force(4); VitaUi.Toast("<color=#9fd0ff><b>Thunderstorm called in.</b></color>  Press L again for a strike.", 4f); } Fire(VitaWeather.Indoor, true); }
        }
    }

    // The lobby radio. Switch it on and it plays music from that spot in the room: loud beside it, quieter with every step away, and muffled once a wall
    // is between you and it, the way real sound behaves. Any audio files in Assets/Resources/Radio become its stations; until then it plays a built-in tune.
    public class VitaRadio : MonoBehaviour
    {
        static VitaRadio _i; VitaGame _g; AudioSource _src; AudioLowPassFilter _lp; TextMesh _label; Renderer _lamp; Material _lampM; class Dancer { public VitaBody b; public Vector3 p; public int style; public float ph; } readonly List<Dancer> _dancers = new List<Dancer>(); ParticleSystem _party; bool _dancersMade; readonly List<Transform> _cones = new List<Transform>(); readonly float[] _buf = new float[256]; float _level, _noteT; readonly List<AudioClip> _tracks = new List<AudioClip>(); int _track = -1; float _cool, _wallT; bool _wall, _told; Vector3 _pos;
        public static bool On { get { return _i && _i._track >= 0; } } public static Vector3 Position { get { return _i ? _i._pos : Vector3.zero; } } public static int Stations { get { return _i ? _i._tracks.Count : 0; } }
        public static void Create(VitaGame g) { _i = new GameObject("VITA_Radio").AddComponent<VitaRadio>(); _i._g = g; _i.StartCoroutine(_i.WhenReady()); }
        IEnumerator WhenReady() { Vector3 t; for (int k = 0; k < 40; k++) { if (VitaCrowd.TryMap(100f, 6f, out t)) break; yield return new WaitForSeconds(0.5f); } yield return new WaitForSeconds(1f); Build(); }      // the building map is ready a moment after start
        static GameObject Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c)
        {
            var o = GameObject.CreatePrimitive(t); o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale; var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); o.GetComponent<Renderer>().sharedMaterial = m; return o;
        }
        void Build()
        {
            // main lobby = the ED waiting room behind the entrance doors; stand the radio in the first free corner
            Vector3 a, b; if (!VitaCrowd.TryMap(90.15f, 3.45f, out a) || !VitaCrowd.TryMap(108f, 12f, out b)) { Debug.LogWarning("VITA radio: building map not ready"); return; }
            float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), z0 = Mathf.Min(a.z, b.z), z1 = Mathf.Max(a.z, b.z), y = a.y; Vector3 c = new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f); Vector3 spot = c; bool found = false;
            for (float inset = 0.55f; inset < 3f && !found; inset += 0.45f)
                foreach (var q in new[] { new Vector3(x0 + inset, y, z1 - inset), new Vector3(x1 - inset, y, z1 - inset), new Vector3(x0 + inset, y, z0 + inset), new Vector3(x1 - inset, y, z0 + inset), new Vector3(c.x, y, z1 - inset), new Vector3(x0 + inset, y, c.z), new Vector3(x1 - inset, y, c.z) })
                    if (VitaRooms.Free(q)) { spot = q; found = true; break; }
            transform.position = spot; var face = c - spot; face.y = 0; transform.rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward);
            Part(transform, PrimitiveType.Cube, new Vector3(0, 0.36f, 0), new Vector3(0.5f, 0.72f, 0.4f), new Color(0.42f, 0.29f, 0.18f));                                         // side table
            Part(transform, PrimitiveType.Cube, new Vector3(0, 0.87f, 0), new Vector3(0.44f, 0.26f, 0.16f), new Color(0.1f, 0.33f, 0.36f));                                        // radio body
            foreach (float sx in new[] { -0.12f, 0.12f }) { var sp = Part(transform, PrimitiveType.Cylinder, new Vector3(sx, 0.87f, 0.082f), new Vector3(0.15f, 0.006f, 0.15f), new Color(0.06f, 0.06f, 0.07f)); sp.transform.localRotation = Quaternion.Euler(90, 0, 0); Destroy(sp.GetComponent<Collider>()); _cones.Add(sp.transform); }
            var ant = Part(transform, PrimitiveType.Cylinder, new Vector3(0.17f, 1.17f, -0.04f), new Vector3(0.012f, 0.18f, 0.012f), new Color(0.8f, 0.8f, 0.82f)); ant.transform.localRotation = Quaternion.Euler(0, 0, -14f); Destroy(ant.GetComponent<Collider>());
            var lamp = Part(transform, PrimitiveType.Sphere, new Vector3(0, 1.03f, 0.05f), Vector3.one * 0.04f, Color.red); Destroy(lamp.GetComponent<Collider>()); _lamp = lamp.GetComponent<Renderer>(); _lampM = _lamp.sharedMaterial; _lampM.EnableKeyword("_EMISSION");
            var lg = new GameObject("Label"); lg.transform.SetParent(transform, false); lg.transform.localPosition = new Vector3(0, 1.5f, 0); _label = lg.AddComponent<TextMesh>(); var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); _label.font = f; lg.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            _label.fontSize = 70; _label.characterSize = 0.016f; _label.anchor = TextAnchor.MiddleCenter; _label.alignment = TextAlignment.Center; _label.color = new Color(0.6f, 0.9f, 1f);
            _pos = transform.position + Vector3.up * 0.9f;
            var sg = new GameObject("Speaker"); sg.transform.SetParent(transform, false); sg.transform.localPosition = new Vector3(0, 0.9f, 0.1f); _src = sg.AddComponent<AudioSource>(); _src.loop = true; _src.playOnAwake = false;
            // 3D sound: full volume within 2 m, then it falls away with distance (halves each time the distance doubles) and is gone by 38 m
            _src.spatialBlend = 1f; _src.rolloffMode = AudioRolloffMode.Logarithmic; _src.minDistance = 2f; _src.maxDistance = 38f; _src.dopplerLevel = 0f; _src.spread = 50f; _src.volume = 0.9f; _lp = sg.AddComponent<AudioLowPassFilter>(); _lp.cutoffFrequency = 22000f;
            foreach (var cl in Resources.LoadAll<AudioClip>("Radio")) _tracks.Add(cl); _tracks.Sort((p, q) => string.CompareOrdinal(p.name, q.name));
            if (_tracks.Count == 0) { var st = VitaSfx.Get("lobby"); st.name = "VITA Lobby Tune"; _tracks.Add(st); }
            _party = VitaOutdoor.Fx(transform, _pos + Vector3.up * 0.3f, 0f, 2.6f, 0.8f, 2.2f, 0.07f, 0.16f, new Color(1f, 0.4f, 0.7f, 1f), new Color(0.4f, 0.9f, 1f, 1f), -0.05f, ParticleSystemShapeType.Sphere, 0.25f, 400);
            var pm = _party.main; var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.35f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.9f, 0.3f), 0.33f), new GradientColorKey(new Color(0.4f, 1f, 0.6f), 0.66f), new GradientColorKey(new Color(0.45f, 0.75f, 1f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }); pm.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            Show();
        }
        // When the radio is on, a few people gather round it and dance badly on purpose. They go back to being nobody when it is switched off.
        IEnumerator MakeDancers()
        {
            _dancersMade = true; var pool = new List<VitaNPC>(); foreach (var n in FindObjectsByType<VitaNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (!n.lying && n.act == 0 && !n.name.StartsWith("NPC_Room_")) pool.Add(n);
            pool.Sort((x, y) => string.CompareOrdinal(x.name, y.name)); if (pool.Count == 0) yield break; var c = transform.position; int made = 0;
            for (int k = 0; k < 28 && made < 5; k++)
            {
                float a = k * 2.399f, d = 1.9f + (k % 4) * 0.7f; var q = new Vector3(c.x + Mathf.Cos(a) * d, c.y, c.z + Mathf.Sin(a) * d); if (!VitaRooms.Free(q)) continue; bool close = false; foreach (var o in _dancers) if ((o.p - q).sqrMagnitude < 1.1f) close = true; if (close) continue;
                var b = VitaBody.Make(pool[(made * 3 + 1) % pool.Count], "Dancer_" + made); if (b == null) continue; _dancers.Add(new Dancer { b = b, p = q, style = made % 3, ph = made * 0.37f }); made++; yield return null;
            }
        }
        void LateUpdate()
        {
            bool on = _track >= 0; var head = VitaGame.Head; bool near = head && (head.position - _pos).sqrMagnitude < 45f * 45f;
            foreach (var dn in _dancers)
            {
                if (dn.b == null || dn.b.go == null) continue; if (dn.b.go.activeSelf != (on && near)) dn.b.go.SetActive(on && near); if (!on || !near) continue;
                float t = Time.time * 1.9f + dn.ph; var f = _pos - dn.p; f.y = 0; f = Quaternion.Euler(0, Mathf.Sin(t * 1.3f) * (dn.style == 1 ? 55f : 25f) + (dn.style == 0 ? Mathf.Floor(t * 0.25f) * 90f : 0f), 0) * f.normalized;
                dn.b.Face(f); dn.b.Dance(f, t, dn.style); dn.b.Ground(dn.p, dn.style == 0 ? 0.12f * Mathf.Abs(Mathf.Sin(t * 6.2832f)) : 0.03f * Mathf.Abs(Mathf.Sin(t * 6.2832f)));
            }
            if (_party) { var pe = _party.emission; pe.rateOverTime = on && near ? (18f + 90f * _level) * VitaQuality.Fx : 0f; }
        }
        public static int Dancers { get { return _i ? _i._dancers.Count : 0; } }
        void Show()
        {
            bool on = _track >= 0; if (_lampM) { var col = on ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.2f, 0.15f); _lampM.SetColor("_BaseColor", col); _lampM.SetColor("_EmissionColor", col * 2f); }
            if (_label) _label.text = on ? "RADIO  ON\n" + _tracks[_track].name.Replace('_', ' ') + (_tracks.Count > 1 ? "\nstation " + (_track + 1) + " of " + _tracks.Count : "") : "RADIO\n" + (_g != null && _g.IsVr ? "touch to play" : "press U or click to play");
        }
        public static void Next()
        {
            if (_i == null || _i._cool > 0f) return; _i._cool = 0.8f; _i._track++; if (_i._track >= _i._tracks.Count) _i._track = -1;
            if (_i._track >= 0 && !_i._dancersMade) _i.StartCoroutine(_i.MakeDancers());
            if (_i._track >= 0) { _i._src.clip = _i._tracks[_i._track]; _i._src.Play(); VitaSfx.Play2D("tick", 0.5f); if (!_i._told) { _i._told = true; VitaUi.Toast("<color=#9fd0ff><b>Radio on.</b></color>  Walk away and the music gets quieter. Go behind a wall and it gets muffled.", 6f); } }
            else { _i._src.Stop(); VitaSfx.Play2D("tick", 0.5f, 0.7f); }
            _i.Show();
        }
        void Update()
        {
            _cool -= Time.deltaTime; var head = VitaGame.Head; if (head == null || _src == null) return; float d = (head.position - _pos).magnitude;
            if (_label && d < 25f) { var look = _label.transform.position - head.position; look.y = 0; if (look.sqrMagnitude > 0.01f) _label.transform.rotation = Quaternion.LookRotation(look); }
            // the radio moves with its music: the speaker cones and the lamp pulse with the loudness, and it throws coloured sparks on the strong beats
            float lv = 0f; if (_track >= 0 && _src.isPlaying && d < 30f) { _src.GetOutputData(_buf, 0); float sum = 0f; foreach (var v in _buf) sum += v * v; lv = Mathf.Sqrt(sum / _buf.Length); }
            float was = _level; _level = Mathf.Lerp(_level, Mathf.Clamp01(lv * 9f), Time.deltaTime * 18f); _noteT -= Time.deltaTime;
            foreach (var cn in _cones) cn.localScale = new Vector3(0.15f * (1f + 0.35f * _level), 0.006f, 0.15f * (1f + 0.35f * _level)); if (_lamp) _lamp.transform.localScale = Vector3.one * 0.04f * (1f + 1.6f * _level);
            if (_track >= 0 && _level > 0.32f && _level > was + 0.02f && _noteT <= 0f && d < 14f) { _noteT = 0.45f; VitaFx.Burst(_pos + Vector3.up * 0.25f, Color.HSVToRGB((Time.time * 0.13f) % 1f, 0.55f, 1f), 5); }
            if (_track >= 0)
            {
                // a wall between you and the radio takes the treble out and some of the volume, checked a few times a second
                _wallT -= Time.deltaTime; if (_wallT <= 0f) { _wallT = 0.25f; _wall = false; RaycastHit h; var to = head.position - _pos; if (Physics.Raycast(_pos, to.normalized, out h, to.magnitude - 0.3f, ~0, QueryTriggerInteraction.Ignore)) _wall = h.collider.name.StartsWith("INT_") || h.collider.name.StartsWith("STR_") || h.collider.name.StartsWith("EXT_") || h.collider.GetComponent<AutoDoor>(); }
                float cut = Mathf.Lerp(22000f, 3500f, Mathf.InverseLerp(4f, 30f, d)) * (_wall ? 0.22f : 1f); _lp.cutoffFrequency = Mathf.Lerp(_lp.cutoffFrequency, cut, Time.deltaTime * 6f);
                _src.volume = Mathf.MoveTowards(_src.volume, _wall ? 0.5f : 0.9f, Time.deltaTime * 1.5f);
                if (_g != null && _g.Music && d < 22f && !_g.Running) _g.Music.Hush(Mathf.InverseLerp(22f, 8f, d) * 0.85f);      // the game's own background music steps back near the radio
            }
            if (VitaGame.Busy || VitaTour.Running || d > 3.2f) return;
            if (_g != null && _g.IsVr) { foreach (var hnd in _g.Hands) if (hnd && (hnd.position - _pos).magnitude < 0.3f) { Next(); break; } return; }
            var kb = Keyboard.current; var ms = Mouse.current; var desk = _g != null ? _g.Desk : null;
            if ((kb != null && kb.uKey.wasPressedThisFrame) || (ms != null && ms.leftButton.wasPressedThisFrame && desk != null && desk.AimNear(_pos, 10f, 3.2f))) Next();
        }
    }

    // People in the waiting areas talk to each other. Each voice comes from the person who is speaking, so it is loud beside them,
    // fades as you walk away and is silent across the building.
    public class VitaChatter : MonoBehaviour
    {
        static VitaChatter _i; AudioSource _a, _b; readonly List<AudioClip[]> _pairs = new List<AudioClip[]>(); int _k;
        static readonly string[] Subs = {
            "How long have you been waiting?", "About twenty minutes. The nurse said it won't be long.",
            "My son cut his hand in the kitchen. I pressed a clean towel on it, hard.", "That's exactly right. Pressure stops the bleeding.",
            "Did you hear that thunder? I hope the ambulances are okay out there.", "They train for storms. They'll be fine.",
            "I always carry my allergy pen now. Last year scared me.", "Good thinking. My daughter keeps hers in her backpack.",
            "The coffee machine here is surprisingly good.", "Don't tell anyone, or the line will get longer.",
            "They taught us CPR at school last week. Push hard and fast.", "Two pushes every second. I remember that part too." };
        public static int Exchanges { get { return _i ? _i._pairs.Count : 0; } }
        AudioSource _g; readonly List<AudioClip> _greets = new List<AudioClip>(); float _greetCool; static readonly string[] GreetSubs = { "Hello there.", "Good morning.", "Excuse me, coming through.", "Thank you for what you do.", "Nice day, isn't it?", "Hi! Stay safe." };
        // a passer-by says hello when you walk close: the voice comes from where they are
        public static void Greet(Vector3 at, int seed)
        {
            if (_i == null || _i._greets.Count == 0 || Time.time < _i._greetCool || VitaGame.IntroOn || (VitaGame.I && VitaGame.I.Running)) return; _i._greetCool = Time.time + 9f;
            if (VitaGame.MenuClean) return; if (_i._g == null) _i._g = _i.Src("G"); int k = Mathf.Abs(seed + (int)(Time.time * 0.1f)) % _i._greets.Count; _i._g.transform.position = at; _i._g.clip = _i._greets[k]; _i._g.Play(); VitaUi.Toast("<color=#ffdd66>Passer-by:</color>  " + GreetSubs[k % GreetSubs.Length], 3f);
        }
        public static void Create() { _i = new GameObject("VITA_Chatter").AddComponent<VitaChatter>(); _i._a = _i.Src("A"); _i._b = _i.Src("B"); for (int k = 0; k < 6; k++) { var x = Resources.Load<AudioClip>("Voice/chat_" + k + "_a"); var y = Resources.Load<AudioClip>("Voice/chat_" + k + "_b"); if (x && y) _i._pairs.Add(new[] { x, y }); } for (int k = 0; k < 6; k++) { var gc = Resources.Load<AudioClip>("Voice/greet_" + k); if (gc) _i._greets.Add(gc); } _i.StartCoroutine(_i.Run()); }
        AudioSource Src(string n)
        {
            var g = new GameObject("Voice" + n); g.transform.SetParent(transform, false); var s = g.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1.2f; s.maxDistance = 18f; s.dopplerLevel = 0f; s.volume = 0.95f; return s;
        }
        IEnumerator Run()
        {
            yield return new WaitForSeconds(8f);
            while (true)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(5f, 11f));
                var head = VitaGame.Head; var seats = VitaCrowd.SeatHeads; if (head == null || seats.Count < 2 || _pairs.Count == 0 || VitaGame.IntroOn || (VitaGame.I && VitaGame.I.Running)) continue;
                // the two seated people nearest each other, among those within earshot of the player
                int ia = -1, ib = -1; float best = 6f * 6f;
                for (int x = 0; x < seats.Count; x++) { if ((seats[x] - head.position).sqrMagnitude > 30f * 30f) continue; for (int y = x + 1; y < seats.Count; y++) { float d = (seats[x] - seats[y]).sqrMagnitude; if (d < best && d > 0.2f) { best = d; ia = x; ib = y; } } }
                if (ia < 0) continue; var pr = _pairs[_k % _pairs.Count]; int sub = (_k % _pairs.Count) * 2; _k++;
                _a.transform.position = seats[ia]; _a.clip = pr[0]; _a.Play(); if ((seats[ia] - head.position).magnitude < 7f) VitaUi.Toast("<color=#ffdd66>Visitor:</color>  " + Subs[sub], pr[0].length + 0.5f);
                yield return new WaitForSeconds(pr[0].length + 0.5f);
                _b.transform.position = seats[ib]; _b.clip = pr[1]; _b.Play(); if ((seats[ib] - head.position).magnitude < 7f) VitaUi.Toast("<color=#9fd0ff>Visitor:</color>  " + Subs[sub + 1], pr[1].length + 0.5f);
                yield return new WaitForSeconds(pr[1].length);
            }
        }
    }

    // Life in the sky above the hospital: flocks of birds that flap and wheel, airliners crossing high up with a white trail, and the
    // medevac helicopter that circles in and flies off again. Each has its own 3D sound, so it gets louder as it comes closer. Birds and
    // the helicopter stay away during a thunderstorm.
    public class VitaSky : MonoBehaviour
    {
        class Bird { public Transform t, l, r; public Vector3 off; public float ph; }
        class Flock { public List<Bird> birds = new List<Bird>(); public float rad, h, sp, ang, chirp; }
        static VitaSky _i; Vector3 _c; readonly List<Flock> _flocks = new List<Flock>(); Transform _plane, _heli, _rotor, _tailRotor; AudioSource _planeSnd, _heliSnd; Vector3 _pA, _pB; float _pT = -1f, _pDur, _pNext = 25f, _hT = -1f, _hNext = 50f, _hAng0; Material _dark, _white, _red, _glass;
        public static int Birds { get { int n = 0; if (_i) foreach (var f in _i._flocks) n += f.birds.Count; return n; } } public static bool HeliUp { get { return _i && _i._hT >= 0f; } } public static bool PlaneUp { get { return _i && _i._pT >= 0f; } }
        public static void Create() { _i = new GameObject("VITA_Sky").AddComponent<VitaSky>(); _i.StartCoroutine(_i.WhenReady()); }
        IEnumerator WhenReady() { Vector3 t; for (int k = 0; k < 40; k++) { if (VitaCrowd.TryMap(100f, 6f, out t)) break; yield return new WaitForSeconds(0.5f); } Build(); _built = true; } bool _built;
        public static void Demo() { if (_i == null) return; _i._pNext = 0f; _i._hNext = 0f; }      // bring a plane and the helicopter in now
        static Material Mat(string shader, Color c) { var m = new Material(Shader.Find(shader)); m.SetColor("_BaseColor", c); return m; }
        static Transform Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
        { var o = GameObject.CreatePrimitive(t); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale; o.transform.localEulerAngles = euler; var r = o.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o.transform; }
        static AudioSource Snd(Transform t, string key, float min, float max)
        { var a = t.gameObject.AddComponent<AudioSource>(); a.clip = VitaSfx.Get(key); a.loop = true; a.playOnAwake = false; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = min; a.maxDistance = max; a.dopplerLevel = 0.6f; a.volume = 0.9f; return a; }
        void Build()
        {
            if (!VitaCrowd.TryMap(103.7f, 2f, out _c)) _c = Vector3.zero; _c.y = 0f;
            _dark = Mat("Universal Render Pipeline/Unlit", new Color(0.09f, 0.09f, 0.1f)); _white = Mat("Universal Render Pipeline/Lit", new Color(0.93f, 0.94f, 0.95f)); _red = Mat("Universal Render Pipeline/Lit", new Color(0.8f, 0.1f, 0.08f)); _glass = Mat("Universal Render Pipeline/Lit", new Color(0.1f, 0.16f, 0.22f));
            var cam = Camera.main; if (cam && cam.farClipPlane < 1200f) cam.farClipPlane = 1200f;
            // birds: three flocks in a loose V, each bird two wings that flap
            for (int f = 0; f < 3; f++)
            {
                var fl = new Flock { rad = 55f + 40f * f, h = 30f + 14f * f, sp = (f % 2 == 0 ? 1f : -1f) * (0.10f - 0.02f * f), ang = f * 2.1f, chirp = 4f + f * 3f };
                for (int b = 0; b < 7; b++)
                {
                    var g = new GameObject("Bird").transform; g.SetParent(transform, false); int side = b == 0 ? 0 : (b % 2 == 0 ? 1 : -1); int row = (b + 1) / 2;
                    var bd = Part(g, PrimitiveType.Cube, Vector3.zero, new Vector3(0.12f, 0.1f, 0.5f), Vector3.zero, _dark);
                    var l = new GameObject("L").transform; l.SetParent(g, false); Part(l, PrimitiveType.Cube, new Vector3(-0.42f, 0, 0), new Vector3(0.84f, 0.025f, 0.3f), Vector3.zero, _dark);
                    var r = new GameObject("R").transform; r.SetParent(g, false); Part(r, PrimitiveType.Cube, new Vector3(0.42f, 0, 0), new Vector3(0.84f, 0.025f, 0.3f), Vector3.zero, _dark);
                    fl.birds.Add(new Bird { t = g, l = l, r = r, off = new Vector3(side * row * 2.4f, UnityEngine.Random.Range(-0.6f, 0.6f), -row * 2.1f), ph = UnityEngine.Random.Range(0f, 6f) });
                }
                _flocks.Add(fl);
            }
            // airliner
            _plane = new GameObject("Airliner").transform; _plane.SetParent(transform, false);
            Part(_plane, PrimitiveType.Capsule, Vector3.zero, new Vector3(4f, 17f, 4f), new Vector3(90, 0, 0), _white); Part(_plane, PrimitiveType.Cube, new Vector3(0, -0.4f, 0.5f), new Vector3(34f, 0.4f, 5f), Vector3.zero, _white);
            Part(_plane, PrimitiveType.Cube, new Vector3(0, 0.4f, -14.5f), new Vector3(12f, 0.3f, 3f), Vector3.zero, _white); Part(_plane, PrimitiveType.Cube, new Vector3(0, 3f, -14.5f), new Vector3(0.4f, 5.5f, 3.5f), Vector3.zero, _red);
            foreach (float ex in new[] { -8f, 8f }) Part(_plane, PrimitiveType.Capsule, new Vector3(ex, -1.5f, 2f), new Vector3(1.6f, 2.4f, 1.6f), new Vector3(90, 0, 0), _glass);
            foreach (float tx in new[] { -8f, 8f })
            { var tg = new GameObject("Trail"); tg.transform.SetParent(_plane, false); tg.transform.localPosition = new Vector3(tx, -1.5f, -3f); var tr = tg.AddComponent<TrailRenderer>(); tr.time = 9f; tr.startWidth = 2.2f; tr.endWidth = 9f; tr.sharedMaterial = Mat("Universal Render Pipeline/Unlit", Color.white); tr.startColor = new Color(1, 1, 1, 0.85f); tr.endColor = new Color(1, 1, 1, 0f); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            _planeSnd = Snd(_plane, "jet", 45f, 900f); _planeSnd.volume = 0.16f; _plane.gameObject.SetActive(false);
            // medevac helicopter
            _heli = new GameObject("Medevac").transform; _heli.SetParent(transform, false);
            Part(_heli, PrimitiveType.Capsule, Vector3.zero, new Vector3(2.2f, 2.6f, 2.2f), new Vector3(90, 0, 0), _white); Part(_heli, PrimitiveType.Sphere, new Vector3(0, 0.1f, 1.7f), new Vector3(1.9f, 1.6f, 1.8f), Vector3.zero, _glass);
            Part(_heli, PrimitiveType.Cube, new Vector3(0, 0.35f, -4.4f), new Vector3(0.45f, 0.5f, 5f), Vector3.zero, _white); Part(_heli, PrimitiveType.Cube, new Vector3(0, 1.2f, -6.6f), new Vector3(0.15f, 1.9f, 0.9f), Vector3.zero, _red);
            Part(_heli, PrimitiveType.Cube, new Vector3(0, 0f, -0.2f), new Vector3(2.26f, 0.5f, 1.2f), Vector3.zero, _red);                                                      // red band
            foreach (float sx in new[] { -1f, 1f }) Part(_heli, PrimitiveType.Cube, new Vector3(sx, -1.5f, 0.2f), new Vector3(0.12f, 0.12f, 4f), Vector3.zero, _dark);        // skids
            _rotor = new GameObject("Rotor").transform; _rotor.SetParent(_heli, false); _rotor.localPosition = new Vector3(0, 1.45f, 0); Part(_rotor, PrimitiveType.Cube, Vector3.zero, new Vector3(11f, 0.06f, 0.45f), Vector3.zero, _dark); Part(_rotor, PrimitiveType.Cube, Vector3.zero, new Vector3(0.45f, 0.06f, 11f), Vector3.zero, _dark);
            _tailRotor = new GameObject("TailRotor").transform; _tailRotor.SetParent(_heli, false); _tailRotor.localPosition = new Vector3(0.2f, 1.3f, -6.7f); Part(_tailRotor, PrimitiveType.Cube, Vector3.zero, new Vector3(0.05f, 2f, 0.22f), Vector3.zero, _dark);
            var bl = new GameObject("Beacon"); bl.transform.SetParent(_heli, false); bl.transform.localPosition = new Vector3(0, -1.1f, 0); var bli = bl.AddComponent<Light>(); bli.type = LightType.Point; bli.color = new Color(1f, 0.15f, 0.1f); bli.range = 30f; bli.intensity = 0f; bli.shadows = LightShadows.None;
            _heliSnd = Snd(_heli, "heli", 22f, 380f); _heli.gameObject.SetActive(false);
        }
        void Update()
        {
            if (!_built) return;
            float dt = Time.deltaTime; bool storm = VitaWeather.Storm; var head = VitaGame.Head;
            foreach (var fl in _flocks)
            {
                fl.ang += fl.sp * dt; var centre = _c + new Vector3(Mathf.Cos(fl.ang) * fl.rad, fl.h + Mathf.Sin(Time.time * 0.3f + fl.rad) * 3f, Mathf.Sin(fl.ang) * fl.rad);
                var fwd = new Vector3(-Mathf.Sin(fl.ang), 0, Mathf.Cos(fl.ang)) * Mathf.Sign(fl.sp); var rot = Quaternion.LookRotation(fwd);
                foreach (var b in fl.birds)
                {
                    if (b.t.gameObject.activeSelf == storm) b.t.gameObject.SetActive(!storm); if (storm) continue;
                    b.t.position = centre + rot * b.off + Vector3.up * Mathf.Sin(Time.time * 1.3f + b.ph) * 0.4f; b.t.rotation = rot * Quaternion.Euler(0, 0, -fl.sp * 120f);
                    float flap = Mathf.Sin(Time.time * 9f + b.ph) * 38f; b.l.localEulerAngles = new Vector3(0, 0, -flap); b.r.localEulerAngles = new Vector3(0, 0, flap);
                }
                if (!storm && head) { fl.chirp -= dt; if (fl.chirp <= 0f) { fl.chirp = UnityEngine.Random.Range(5f, 12f); if ((centre - head.position).magnitude < 110f && !VitaWeather.Indoor) VitaSfx.At(centre, "chirp", 0.9f, UnityEngine.Random.Range(0.9f, 1.25f)); } }
            }
            // keep aircraft in the background: a distant rumble outdoors, barely there indoors
            { bool inside = VitaWeather.Indoor; float pv = inside ? 0.04f : 0.16f, hv = inside ? 0.14f : 0.5f; if (_planeSnd) _planeSnd.volume = Mathf.MoveTowards(_planeSnd.volume, pv, dt * 0.4f); if (_heliSnd) _heliSnd.volume = Mathf.MoveTowards(_heliSnd.volume, hv, dt * 0.6f); }
            // airliner: a straight pass high overhead every minute or two
            if (_pT < 0f) { _pNext -= dt; if (_pNext <= 0f) { float a = UnityEngine.Random.Range(0f, 6.2832f); var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-dir.z, 0, dir.x) * UnityEngine.Random.Range(-160f, 160f); float h = UnityEngine.Random.Range(230f, 320f); _pA = _c + side - dir * 900f + Vector3.up * h; _pB = _c + side + dir * 900f + Vector3.up * h; _pDur = 26f; _pT = 0f; _plane.position = _pA; _plane.rotation = Quaternion.LookRotation(dir); _plane.gameObject.SetActive(true); foreach (var tr in _plane.GetComponentsInChildren<TrailRenderer>()) tr.Clear(); _planeSnd.Play(); } }
            else { _pT += dt; _plane.position = Vector3.Lerp(_pA, _pB, _pT / _pDur); if (_pT >= _pDur) { _pT = -1f; _pNext = UnityEngine.Random.Range(55f, 120f); _planeSnd.Stop(); _plane.gameObject.SetActive(false); } }
            // helicopter: flies in, makes a full circle over the hospital and leaves; not in a thunderstorm
            if (_hT < 0f) { _hNext -= dt; if (_hNext <= 0f && !storm) { _hT = 0f; _hAng0 = UnityEngine.Random.Range(0f, 6.2832f); _heli.gameObject.SetActive(true); _heliSnd.Play(); if (!VitaGame.IntroOn) VitaUi.Toast("<color=#9fd0ff><b>Medevac helicopter overhead.</b></color>  Listen: it gets louder as it comes closer.", 5f); } }
            else
            {
                _hT += dt; float total = 46f, u = _hT / total; Vector3 pos; Vector3 f2;
                float inOut = u < 0.25f ? 1f - u / 0.25f : u > 0.75f ? (u - 0.75f) / 0.25f : 0f;      // 1 far away, 0 over the hospital
                float ang = _hAng0 + u * 6.2832f * 1.25f, rad = 85f + inOut * 420f, hgt = 42f + inOut * 70f; pos = _c + new Vector3(Mathf.Cos(ang) * rad, hgt, Mathf.Sin(ang) * rad);
                f2 = pos - _heli.position; if (f2.sqrMagnitude > 0.0001f && _hT > dt * 1.5f) { f2.y *= 0.3f; _heli.rotation = Quaternion.Slerp(_heli.rotation, Quaternion.LookRotation(f2.normalized) * Quaternion.Euler(8f, 0, 0), dt * 3f); }
                _heli.position = pos; _rotor.Rotate(0, 1500f * dt, 0, Space.Self); _tailRotor.Rotate(2200f * dt, 0, 0, Space.Self);
                var bli = _heli.GetComponentInChildren<Light>(); if (bli) bli.intensity = (Time.time % 1f) < 0.12f ? 900f : 0f;
                if (u >= 1f || storm) { _hT = -1f; _hNext = UnityEngine.Random.Range(80f, 150f); _heliSnd.Stop(); _heli.gameObject.SetActive(false); }
            }
            var kb = Keyboard.current; if (kb != null && !VitaGame.Busy && !VitaTour.Running && kb.yKey.wasPressedThisFrame) { Demo(); VitaUi.Toast("Sky traffic called in: watch for the plane and the helicopter.", 4f); }
        }
    }

    // Makes fountain jets breathe: each jet's launch speed swells and eases on its own slow rhythm, so the water rises and falls instead of holding one shape.
    public class VitaFountainPulse : MonoBehaviour
    {
        struct J { public ParticleSystem ps; public float speed, amp, rate, phase; }
        readonly List<J> _j = new List<J>();
        public void Add(ParticleSystem ps, float speed, float amp, float rate, float phase) { _j.Add(new J { ps = ps, speed = speed, amp = amp, rate = rate, phase = phase }); }
        void Update()
        {
            foreach (var j in _j) { if (!j.ps) continue; var m = j.ps.main; float k = 1f + j.amp * Mathf.Sin(Time.time * j.rate + j.phase) + j.amp * 0.4f * Mathf.Sin(Time.time * j.rate * 2.7f + 1.3f); m.startSpeed = new ParticleSystem.MinMaxCurve(j.speed * k * 0.94f, j.speed * k * 1.06f); }
        }
    }

    // Nothing outside stands still. Trees, bushes and hedges sway with the wind (harder in a storm), fountain jets pulse and throw real droplets
    // with a splashing sound, water surfaces bob and shimmer, flags and banners flutter, and leaves drift past you when you are outdoors.
    // It finds these objects by name when the game starts and writes what it found to Logs/outdoor.txt.
    public class VitaOutdoor : MonoBehaviour
    {
        class Mover { public float h; public Transform t; public Vector3 pivot, pos0, scale0; public Quaternion rot0; public float ph, amp; public int kind; }      // 0 sway, 1 jet pulse, 2 water bob, 3 flutter
        static VitaOutdoor _i; readonly List<Mover> _m = new List<Mover>(); readonly List<Material> _waterMats = new List<Material>(); readonly List<Transform> _spin = new List<Transform>(); readonly List<Light> _beacons = new List<Light>(); ParticleSystem _leaves; int _frozen, _fountains; readonly int[] _n = new int[4];
        public static string Counts { get { return _i == null ? "not started" : "trees and plants " + _i._n[0] + ", fountain jets " + _i._n[1] + ", water surfaces " + _i._n[2] + ", flags " + _i._n[3] + ", fountains " + _i._fountains + ", could not move (baked static) " + _i._frozen; } }
        public static void Create() { TreeMats.Clear(); TreeRends.Clear(); LeafBoost = 1f; _i = new GameObject("VITA_Outdoor").AddComponent<VitaOutdoor>(); _i.StartCoroutine(_i.Build()); }
        static bool Has(string n, params string[] k) { foreach (var x in k) if (n.Contains(x)) return true; return false; }
        static bool Indoors(Vector3 p) { var r = VitaRooms.I; if (r == null) return false; foreach (var q in r.rooms) if (Mathf.Abs(p.x - q.centre.x) <= q.half.x && Mathf.Abs(p.z - q.centre.z) <= q.half.z && p.y < q.centre.y + 4f) return true; return false; }
        IEnumerator Build()
        {
            yield return new WaitForSeconds(3f); var other = new Dictionary<string, int>(); var found = new System.Text.StringBuilder(); var names = new System.Text.StringBuilder(); var fountains = new List<Bounds>(); Bounds fb = new Bounds(); bool haveF = false; int scanned = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (++scanned % 400 == 0) yield return null; var t = r.transform; string n = (t.name + " " + (t.parent ? t.parent.name : "")).ToLowerInvariant(); if (n.StartsWith("int_") || n.StartsWith("door_") || n.StartsWith("eq_")) continue;
                int kind = Has(n, "jet", "spray", "spout", "arc") && Has(n, "fount", "water", "jet") ? 1 : Has(n, "tree", "canopy", "foliage", "leaf", "leaves", "bush", "shrub", "hedge", "palm", "pine", "plant", "grass", "flower", "crown") ? 0 : Has(n, "flag", "banner", "pennant", "windsock") ? 3 : Has(n, "water", "pond", "pool", "lake") ? 2 : -1;
                var b = r.bounds; if (Indoors(b.center)) continue;
                if ((kind == 0 || kind == 3) && (b.size.x > 25f || b.size.z > 25f)) kind = -1;      // one mesh holding every hedge or planter on the site cannot lean as a single piece
                if (kind < 0 && Has(n, "coolingtower_fan", "_fan", "rotor", "turbine")) { _spin.Add(t); continue; }
                if (kind < 0 && Has(n, "coolingtower_body", "flue", "chimney", "stack", "silo_cap") && _steam < 14) { _steam++; Fx(transform, new Vector3(b.center.x, b.max.y, b.center.z), 9f, 9f, 1.2f, 2.2f, 2.5f, 4.5f, new Color(1f, 1f, 1f, 0.28f), new Color(0.9f, 0.92f, 0.95f, 0.2f), -0.01f, ParticleSystemShapeType.Circle, Mathf.Max(0.5f, Mathf.Min(b.extents.x, b.extents.z) * 0.6f), 120, 3.2f); }
                if (kind < 0 && Has(n, "ambulance") && Has(n, "body")) { var lg = new GameObject("Beacon"); lg.transform.position = new Vector3(b.center.x, b.max.y + 0.15f, b.center.z); lg.transform.SetParent(transform, true); var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 14f; li.intensity = 0f; li.shadows = LightShadows.None; _beacons.Add(li); }
                if (Has(n, "fount", "water", "jet", "basin")) names.AppendLine("  " + t.name + "  centre " + b.center.ToString("0.0") + " size " + b.size.ToString("0.0"));
                if (kind < 0) { if (Has(n, "fount") && !Has(n, "apron", "road", "sign") && b.size.x < 30f && b.size.z < 30f && b.size.y > 1f) fountains.Add(b); string key = System.Text.RegularExpressions.Regex.Replace(t.name, @"[\d_. ]+$", ""); key = System.Text.RegularExpressions.Regex.Replace(key, @"_\d+", ""); int c0; other.TryGetValue(key, out c0); other[key] = c0 + 1; continue; }
                if ((kind == 1 || kind == 2) && b.size.x < 30f && b.size.z < 30f) { if (!haveF) { fb = b; haveF = true; } else fb.Encapsulate(b); }
                if (r.isPartOfStaticBatch) { _frozen++; continue; }
                if (_m.Count >= 1500) continue;
                var mv = new Mover { t = t, pivot = new Vector3(b.center.x, b.min.y, b.center.z), pos0 = t.position, rot0 = t.rotation, scale0 = t.localScale, ph = UnityEngine.Random.Range(0f, 6.28f) + b.center.x * 0.13f + b.center.z * 0.09f, kind = kind, h = b.size.y, amp = kind == 0 ? Mathf.Clamp(9f / Mathf.Max(1.5f, b.size.y), 0.5f, 3.2f) : 1f };
                if (kind == 0) { TreeRends.Add(r); foreach (var tm in r.sharedMaterials) if (tm && !TreeMats.Contains(tm)) TreeMats.Add(tm); }
                _m.Add(mv); _n[kind]++; if (_n[kind] <= 6) found.AppendLine("  kind " + kind + ": " + t.name);
                if (kind == 2) { var mat = r.material; _waterMats.Add(mat); }
            }
            _pollen = Fx(transform, Vector3.zero, 0f, 9f, 0.05f, 0.25f, 0.03f, 0.07f, new Color(1f, 0.97f, 0.7f, 0.9f), new Color(0.8f, 1f, 0.85f, 0.9f), -0.004f, ParticleSystemShapeType.Sphere, 16f, 260);      // sunlit specks floating in the air outdoors
            if (haveF) fountains.Add(fb); foreach (var fo in fountains) Fountain(fo); _fountains = fountains.Count;
            Leaves(); _done = true;
            try
            {
                var keys = new List<string>(other.Keys); keys.Sort((x, y) => other[y].CompareTo(other[x])); var sb = new System.Text.StringBuilder(Counts + "\n" + ("fountains running " + _fountains) + "\nsteam plumes " + _steam + "\nfans spinning " + _spin.Count + ", ambulance beacons " + _beacons.Count + "\nwater-like objects:\n" + names + "examples:\n" + found + "outdoor objects left still (name: count):\n");
                for (int k = 0; k < keys.Count && k < 60; k++) sb.AppendLine("  " + keys[k] + ": " + other[keys[k]]);
                System.IO.File.WriteAllText("Logs/outdoor.txt", sb.ToString());
            }
            catch (Exception) { }
        }
        static Material Soft(Color c) { var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"); var m = new Material(sh); m.mainTexture = VitaUi.Soft().texture; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c; if (m.HasProperty("_Surface")) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetInt("_SrcBlend", 5); m.SetInt("_DstBlend", 10); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; } return m; }
        // A fountain made of water, not smoke: thin streaks that stretch along their flight, a tall centre jet that breathes up and down,
        // a ring of separate jets arcing in to the middle, splashes where they land, a light mist and ripple rings on the basin.
        void Fountain(Bounds b)
        {
            float rad = Mathf.Max(1.2f, Mathf.Min(b.extents.x, b.extents.z)), top = Mathf.Max(2.5f, b.size.y); var c = new Vector3(b.center.x, b.min.y, b.center.z);
            var water = Soft(new Color(0.62f, 0.84f, 1f, 0.95f)); var mist = Soft(new Color(0.9f, 0.96f, 1f, 0.5f)); var pulse = new GameObject("FountainPulse").AddComponent<VitaFountainPulse>(); pulse.transform.SetParent(transform, false);
            Func<float, Gradient> Fade = a => { var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.9f, 1f), 1f) }, new[] { new GradientAlphaKey(a, 0f), new GradientAlphaKey(a * 0.8f, 0.75f), new GradientAlphaKey(0f, 1f) }); return g; };
            Func<string, Vector3, Material, bool, ParticleSystem> Make = (name, pos, mat, streak) =>
            {
                var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(-90f, 0, 0); var ps = go.AddComponent<ParticleSystem>(); var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startColor = Color.white;
                var rr = go.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = mat; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rr.receiveShadows = false;
                if (streak) { rr.renderMode = ParticleSystemRenderMode.Stretch; rr.velocityScale = 0.055f; rr.lengthScale = 1.6f; rr.cameraVelocityScale = 0f; }
                return ps;
            };
            // 1. centre jet: a narrow column that rises above the sculpture and falls back as a crown
            {
                var ps = Make("FountainJet", c + Vector3.up * (top - 0.15f), water, true); var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.25f, 1.55f); m.startSpeed = new ParticleSystem.MinMaxCurve(6.2f, 7.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f); m.gravityModifier = 1.15f; m.maxParticles = 1400;
                var em = ps.emission; em.rateOverTime = 620f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5.5f; sh.radius = 0.06f; var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.9f);
                VitaQuality.Register(ps, 620f); pulse.Add(ps, 6.8f, 0.14f, 0.55f, 0f);
            }
            // 2. ring of twelve separate jets leaning in towards the middle
            {
                var ps = Make("FountainRing", c + Vector3.up * 0.5f, water, true); var m = ps.main; m.startLifetime = 1.15f; m.startSpeed = new ParticleSystem.MinMaxCurve(5.6f, 6.1f); m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f); m.gravityModifier = 1.15f; m.maxParticles = 1800;
                var em = ps.emission; em.rateOverTime = 1100f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = rad * 0.66f; sh.radiusThickness = 0f; sh.arc = 360f; sh.arcMode = ParticleSystemShapeMultiModeValue.Loop; sh.arcSpread = 1f / 12f; sh.arcSpeed = 7f;
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.radial = new ParticleSystem.MinMaxCurve(-rad * 0.5f); var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.85f);
                VitaQuality.Register(ps, 1100f); pulse.Add(ps, 5.85f, 0.10f, 0.8f, 1.7f);
            }
            // 3. splashes kicked up where the water lands
            {
                var ps = Make("FountainSplash", c + Vector3.up * 0.45f, water, true); var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f); m.gravityModifier = 1.2f; m.maxParticles = 500;
                var em = ps.emission; em.rateOverTime = 420f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 55f; sh.radius = rad * 0.28f; var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(0.8f); VitaQuality.Register(ps, 420f);
            }
            // 4. a little mist hanging over the basin
            {
                var ps = Make("FountainMist", c + Vector3.up * 0.8f, mist, false); var m = ps.main; m.startLifetime = 2.6f; m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f); m.gravityModifier = -0.015f; m.maxParticles = 90;
                var em = ps.emission; em.rateOverTime = 26f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = rad * 0.45f; var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.07f, 0.35f), new GradientAlphaKey(0f, 1f) }); col.color = g; VitaQuality.Register(ps, 26f);
            }
            // 5. ripple rings spreading across the water
            {
                var ps = Make("FountainRipple", c + Vector3.up * 0.42f, mist, false); var m = ps.main; m.startLifetime = 1.8f; m.startSpeed = 0f; m.startSize = 0.3f; m.gravityModifier = 0f; m.maxParticles = 120;
                var em = ps.emission; em.rateOverTime = 45f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = rad * 0.72f; var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 3.6f)));
                var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.4f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;
                ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard; VitaQuality.Register(ps, 45f);
            }
            var sg = new GameObject("FountainSound"); sg.transform.SetParent(transform, false); sg.transform.position = b.center; var a = sg.AddComponent<AudioSource>(); a.clip = VitaSfx.Get("rain"); a.loop = true; a.pitch = 1.3f; a.volume = 0.6f; a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 3f; a.maxDistance = 45f; a.dopplerLevel = 0f; a.Play();
        }
        // one call makes a looping particle effect; used all over for steam, exhaust, sparkles and party lights
        public static ParticleSystem Fx(Transform parent, Vector3 pos, float rate, float life, float speedMin, float speedMax, float sizeMin, float sizeMax, Color c0, Color c1, float gravity, ParticleSystemShapeType shape, float radius, int max, float grow = 1f)
        {
            var go = new GameObject("Fx"); go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(-90f, 0, 0); var ps = go.AddComponent<ParticleSystem>(); var m = ps.main; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = life; m.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax); m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax); m.gravityModifier = gravity; m.maxParticles = max; m.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            var em = ps.emission; em.rateOverTime = rate; var sh = ps.shape; sh.shapeType = shape; sh.radius = radius; if (shape == ParticleSystemShapeType.Cone) sh.angle = 12f;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            if (grow != 1f) { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, grow))); }
            var rr = go.GetComponent<ParticleSystemRenderer>(); if (_fxMat == null) _fxMat = Soft(Color.white); rr.sharedMaterial = _fxMat; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; VitaQuality.Register(ps, rate); return ps;
        }
        public static readonly List<Material> TreeMats = new List<Material>(); public static readonly List<Renderer> TreeRends = new List<Renderer>(); public static float LeafBoost = 1f; public static bool Ready { get { return _i && _i._done; } } bool _done;
        static Material _fxMat; ParticleSystem _pollen; int _steam; readonly List<ParticleSystem> _treeLeaf = new List<ParticleSystem>(), _treeGlow = new List<ParticleSystem>(); float _treeT;
        // The trees nearest you shed leaves and petals and shimmer; the emitters hop to whichever trees are closest as you move, so every tree you can see up close is alive.
        void TreeFx(Vector3 hp, float wind)
        {
            if (_treeLeaf.Count == 0)
                for (int k = 0; k < 18; k++)
                {
                    var lf = Fx(transform, Vector3.zero, 0f, 5.5f, 0.1f, 0.5f, 0.09f, 0.2f, new Color(0.3f, 0.7f, 0.2f, 1f), new Color(1f, 0.6f, 0.75f, 1f), 0.07f, ParticleSystemShapeType.Sphere, 2.4f, 260); var lm = lf.main; var g = new Gradient();
                    g.SetKeys(new[] { new GradientColorKey(new Color(0.3f, 0.72f, 0.22f), 0f), new GradientColorKey(new Color(0.75f, 0.85f, 0.25f), 0.4f), new GradientColorKey(new Color(0.95f, 0.6f, 0.2f), 0.7f), new GradientColorKey(new Color(1f, 0.7f, 0.82f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }); lm.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor }; lm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                    var rot = lf.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f); var vel = lf.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 0.8f; vel.y = -0.2f; vel.z = 0.35f; _treeLeaf.Add(lf);
                    _treeGlow.Add(Fx(transform, Vector3.zero, 0f, 2.2f, 0.05f, 0.3f, 0.04f, 0.1f, new Color(1f, 1f, 0.75f, 1f), new Color(0.8f, 1f, 0.8f, 1f), -0.02f, ParticleSystemShapeType.Sphere, 2.8f, 120));
                }
            var near = new List<Mover>(); foreach (var mv in _m) { if (mv.kind != 0 || mv.t == null || mv.h < 2.5f) continue; float dx = mv.pivot.x - hp.x, dz = mv.pivot.z - hp.z; if (dx * dx + dz * dz < 75f * 75f) near.Add(mv); }
            near.Sort((x, y) => ((x.pivot - hp).sqrMagnitude).CompareTo((y.pivot - hp).sqrMagnitude));
            for (int k = 0; k < _treeLeaf.Count; k++)
            {
                var le = _treeLeaf[k].emission; var ge = _treeGlow[k].emission; if (k >= near.Count) { le.rateOverTime = 0f; ge.rateOverTime = 0f; continue; }
                var at = near[k].pivot + Vector3.up * near[k].h * 0.72f; _treeLeaf[k].transform.position = at; _treeGlow[k].transform.position = at; var sh = _treeLeaf[k].shape; sh.radius = Mathf.Clamp(near[k].h * 0.3f, 1.2f, 4f);
                le.rateOverTime = (VitaWeather.Storm ? 34f : 12f + 22f * wind) * LeafBoost * VitaQuality.Fx; ge.rateOverTime = (VitaWeather.Storm ? 0f : 14f) * VitaQuality.Fx;
            }
        }
        void Leaves()
        {
            var go = new GameObject("DriftingLeaves"); go.transform.SetParent(transform, false); _leaves = go.AddComponent<ParticleSystem>(); var m = _leaves.main; m.loop = true; m.startLifetime = 7f; m.startSpeed = 0.2f; m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f); m.maxParticles = 220; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0.03f;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.6f, 0.2f, 0.9f), new Color(0.75f, 0.55f, 0.15f, 0.9f)); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var em = _leaves.emission; em.rateOverTime = 0f; var sh = _leaves.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34f, 5f, 34f);
            var rot = _leaves.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f); var vel = _leaves.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.x = 1.2f; vel.y = -0.25f; vel.z = 0.5f;
            var rr = go.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = Soft(Color.white); rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void LateUpdate()
        {
            var head = VitaGame.Head; if (head == null) return; float wind = Mathf.Clamp01(VitaWeather.Wind), time = Time.time, gust = 1.25f + 2.6f * wind + (0.35f + 0.6f * wind) * Mathf.Sin(time * 0.35f); Vector3 hp = head.position;
            foreach (var mv in _m)
            {
                if (mv.t == null) continue; float dx = mv.pivot.x - hp.x, dz = mv.pivot.z - hp.z; if (dx * dx + dz * dz > VitaQuality.TreeDist * VitaQuality.TreeDist) continue;
                if (mv.kind == 0 || mv.kind == 3)
                {   // lean about the base so the trunk stays planted
                    float sp = mv.kind == 3 ? 5.5f : 1.25f, a = mv.amp * gust * (mv.kind == 3 ? 4f : 1f);
                    var q = Quaternion.Euler(Mathf.Sin(time * sp + mv.ph) * a + Mathf.Sin(time * sp * 2.7f + mv.ph * 1.7f) * a * 0.3f, 0f, Mathf.Cos(time * sp * 0.8f + mv.ph * 1.3f) * a * 0.8f);
                    float br = mv.kind == 0 ? 1f + 0.018f * Mathf.Sin(time * 1.9f + mv.ph * 2.3f) * gust : 1f; mv.t.rotation = q * mv.rot0; mv.t.localScale = mv.scale0 * br; mv.t.position = mv.pivot + q * ((mv.pos0 - mv.pivot) * br);      // leans from the base and the crown breathes a little
                }
                else if (mv.kind == 1) { float f = 1f + 0.07f * Mathf.Sin(time * 3.2f + mv.ph) + 0.03f * Mathf.Sin(time * 7.1f + mv.ph * 2f); mv.t.localScale = mv.scale0 * f; mv.t.position = mv.pivot + (mv.pos0 - mv.pivot) * f; }
                else mv.t.position = mv.pos0 + Vector3.up * (0.012f * Mathf.Sin(time * 1.6f + mv.ph));
            }
            foreach (var wm in _waterMats) if (wm) { var off = new Vector2(time * 0.03f, time * 0.021f); if (wm.HasProperty("_BaseMap")) wm.SetTextureOffset("_BaseMap", off); if (wm.HasProperty("_BumpMap")) wm.SetTextureOffset("_BumpMap", off * 1.7f); }
            foreach (var sp in _spin) if (sp) sp.Rotate(0f, 240f * Time.deltaTime, 0f, Space.World);
            for (int k = 0; k < _beacons.Count; k++) { var li = _beacons[k]; if (!li) continue; float ph = (time * 2.2f + k * 0.37f) % 1f; bool red = ph < 0.25f, blue = ph > 0.5f && ph < 0.75f; li.color = red ? new Color(1f, 0.1f, 0.1f) : new Color(0.15f, 0.3f, 1f); li.intensity = red || blue ? 60f : 0f; }
            _treeT -= Time.deltaTime; if (_treeT <= 0f) { _treeT = 0.6f; TreeFx(hp, wind); }
            if (_pollen) { var pe = _pollen.emission; pe.rateOverTime = VitaWeather.Indoor || VitaWeather.Storm ? 0f : 26f * VitaQuality.Fx; _pollen.transform.position = hp + Vector3.up * 1.5f; }
            if (_leaves) { var em = _leaves.emission; bool outside = !VitaWeather.Indoor; em.rateOverTime = outside ? (14f + 30f * wind) * LeafBoost * VitaQuality.Fx : 0f; _leaves.transform.position = hp + Vector3.up * 3f; var vel = _leaves.velocityOverLifetime; vel.x = 1f + 4f * wind; }
        }
    }

    // Traffic: ordinary cars and a police car that drive themselves along the roads around the hospital. Each car feels for the road ahead of it
    // (three probes: ahead, ahead-left, ahead-right) and steers to stay on it, so it follows whatever roads the site has and turns at junctions.
    // Engines and the siren are 3D sounds: they grow as a car approaches and fade as it leaves. What it found is added to Logs/outdoor.txt.
    public class VitaTraffic : MonoBehaviour
    {
        class Car { public Transform t; public Vector3 fwd; public float speed, lift, turn, stuck, blink; public bool police; public Light a, b; }
        static VitaTraffic _i; readonly List<Car> _cars = new List<Car>(); string _note = "not started";
        public static string Report { get { return _i ? _i._note : "not started"; } } public static int Count { get { return _i ? _i._cars.Count : 0; } }
        public static void Create() { _i = new GameObject("VITA_Traffic").AddComponent<VitaTraffic>(); _i.StartCoroutine(_i.Build()); }
        static bool Road(Collider c) { if (c == null) return false; string n = c.name.ToLowerInvariant(); if (n.Contains("sign") || n.Contains("kerb") || n.Contains("curb") || n.Contains("side")) return false; return n.Contains("road") || n.Contains("street") || n.Contains("asphalt") || n.Contains("drive") || n.Contains("lane") || n.Contains("tarmac") || n.Contains("pavement") || n.Contains("carriage"); }
        static bool Probe(Vector3 p, out RaycastHit h) { return Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out h, 80f, ~0, QueryTriggerInteraction.Ignore); }
        IEnumerator Build()
        {
            yield return new WaitForSeconds(5f); Vector3 c; if (!VitaCrowd.TryMap(103.7f, -6f, out c) || VitaCar.All.Count == 0) { _note = "traffic: no map or no car models"; yield break; }
            var starts = new List<Vector3>(); var seen = new Dictionary<string, int>(); var rnd = new System.Random(11);
            for (int k = 0; k < 900 && starts.Count < 40; k++)
            {
                float a = (float)rnd.NextDouble() * 6.2832f, d = 25f + (float)rnd.NextDouble() * 330f; RaycastHit h; var q = c + new Vector3(Mathf.Cos(a) * d, 0, Mathf.Sin(a) * d);
                if (Probe(q, out h)) { if (Road(h.collider)) starts.Add(h.point); else { string key = System.Text.RegularExpressions.Regex.Replace(h.collider.name, @"[\d_. ]+$", ""); int n0; seen.TryGetValue(key, out n0); seen[key] = n0 + 1; } }
                if (k % 60 == 59) yield return null;
            }
            if (starts.Count < 3)
            {
                var keys = new List<string>(seen.Keys); keys.Sort((x, y) => seen[y].CompareTo(seen[x])); var sb = new System.Text.StringBuilder("traffic: no drivable road found (" + starts.Count + " hits). Ground objects seen from above: ");
                for (int k = 0; k < keys.Count && k < 25; k++) sb.Append(keys[k]).Append(' ').Append(seen[keys[k]]).Append("; "); _note = sb.ToString(); Save(); yield break;
            }
            int made = 0;
            for (int k = 0; k < 9 && k < starts.Count; k++)
            {
                var src = VitaCar.All[(k * 37 + 5) % VitaCar.All.Count]; if (src == null) continue; var g = Instantiate(src.gameObject); g.name = k == 0 ? "PoliceCar" : "TrafficCar_" + k;
                foreach (var vc in g.GetComponentsInChildren<VitaCar>()) Destroy(vc); foreach (var rb in g.GetComponentsInChildren<Rigidbody>()) Destroy(rb); foreach (var col in g.GetComponentsInChildren<Collider>()) Destroy(col);
                RaycastHit gh; float lift = 0.6f; if (Probe(src.transform.position, out gh)) lift = Mathf.Clamp(src.transform.position.y - gh.point.y, 0f, 2f);
                var car = new Car { t = g.transform, fwd = src.fwdLocal, speed = k == 0 ? 11f : 6.5f + (k % 4), lift = lift, police = k == 0 };
                var p = starts[(k * 7) % starts.Count]; g.transform.position = p + Vector3.up * lift; float yaw = (float)rnd.NextDouble() * 360f; g.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.FromToRotation(src.transform.TransformDirection(src.fwdLocal), Vector3.forward) * src.transform.rotation;
                var eg = g.AddComponent<AudioSource>(); eg.clip = VitaSfx.Get(k == 0 ? "siren" : "engine"); eg.loop = true; eg.spatialBlend = 1f; eg.rolloffMode = AudioRolloffMode.Logarithmic; eg.minDistance = k == 0 ? 9f : 4f; eg.maxDistance = k == 0 ? 220f : 70f; eg.volume = k == 0 ? 0.5f : 0.6f; eg.dopplerLevel = 0.8f; eg.Play();
                if (car.police)
                {   // light bar, blue and red, and the word POLICE on both sides
                    var b = new Bounds(g.transform.position, Vector3.zero); foreach (var r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds); var sh = Shader.Find("Universal Render Pipeline/Lit");
                    for (int e = 0; e < 2; e++)
                    {
                        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bar.GetComponent<Collider>()); bar.transform.position = new Vector3(b.center.x, b.max.y + 0.08f, b.center.z) + g.transform.right * (e == 0 ? -0.3f : 0.3f); bar.transform.rotation = g.transform.rotation; bar.transform.localScale = new Vector3(0.5f, 0.14f, 0.3f); bar.transform.SetParent(g.transform, true);
                        var m = new Material(sh); var col = e == 0 ? new Color(1f, 0.1f, 0.1f) : new Color(0.1f, 0.3f, 1f); m.SetColor("_BaseColor", col); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", col * 3f); bar.GetComponent<Renderer>().sharedMaterial = m;
                        var li = bar.AddComponent<Light>(); li.type = LightType.Point; li.color = col; li.range = 18f; li.intensity = 0f; li.shadows = LightShadows.None; if (e == 0) car.a = li; else car.b = li;
                        var tg = new GameObject("POLICE"); tg.transform.position = new Vector3(b.center.x, b.center.y + 0.1f, b.center.z) + g.transform.right * (e == 0 ? -(b.extents.x + b.extents.z) * 0.5f : (b.extents.x + b.extents.z) * 0.5f) * 0.72f; tg.transform.rotation = Quaternion.LookRotation(g.transform.right * (e == 0 ? 1f : -1f)); tg.transform.SetParent(g.transform, true);
                        var tm = tg.AddComponent<TextMesh>(); var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tm.font = f; tg.GetComponent<MeshRenderer>().sharedMaterial = f.material; tm.text = "POLICE"; tm.fontSize = 60; tm.characterSize = 0.035f; tm.anchor = TextAnchor.MiddleCenter; tm.color = new Color(0.2f, 0.45f, 1f);
                    }
                }
                { var bb = new Bounds(g.transform.position, Vector3.zero); foreach (var r in g.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds); var ex = VitaOutdoor.Fx(g.transform, g.transform.position - g.transform.forward * (Mathf.Max(bb.extents.x, bb.extents.z) * 0.95f) - Vector3.up * (lift * 0.5f), 14f, 1.4f, 0.2f, 0.6f, 0.18f, 0.32f, new Color(0.75f, 0.75f, 0.78f, 0.35f), new Color(0.6f, 0.6f, 0.62f, 0.25f), -0.02f, ParticleSystemShapeType.Sphere, 0.05f, 40, 3f); }      // exhaust
                _cars.Add(car); made++; yield return null;
            }
            _note = "traffic: " + made + " cars driving (1 police), from " + starts.Count + " road points"; Save();
        }
        void Save() { try { System.IO.File.AppendAllText("Logs/outdoor.txt", "\n" + _note + "\n"); } catch (Exception) { } }
        void Update()
        {
            float dt = Time.deltaTime; var head = VitaGame.Head;
            foreach (var c in _cars)
            {
                if (c.t == null) continue; var f = c.t.forward; f.y = 0; f.Normalize(); var pos = c.t.position - Vector3.up * c.lift; RaycastHit h;
                // feel for the road 7 m ahead: straight, left and right. Keep straight when possible, otherwise take the side that still has road.
                bool ahead = Probe(pos + f * 7f, out h) && Road(h.collider); var l = Quaternion.Euler(0, -38f, 0) * f; var r = Quaternion.Euler(0, 38f, 0) * f;
                bool left = Probe(pos + l * 7f, out h) && Road(h.collider), right = Probe(pos + r * 7f, out h) && Road(h.collider);
                float steer = 0f; if (!ahead) steer = right && !left ? 1f : left && !right ? -1f : right && left ? (c.turn >= 0 ? 1f : -1f) : (c.turn >= 0 ? 1.6f : -1.6f);
                if (steer != 0f) c.turn = steer; float sp = c.speed * (ahead ? 1f : left || right ? 0.55f : 0.2f);
                if (!ahead && !left && !right) { c.stuck += dt; if (c.stuck > 3f) { c.stuck = 0f; c.turn = -c.turn; } } else c.stuck = 0f;
                // do not drive through the player
                if (head) { var to = head.position - c.t.position; to.y = 0; if (to.magnitude < 9f && Vector3.Dot(to.normalized, f) > 0.75f) sp = 0f; }
                c.t.Rotate(0f, steer * 70f * dt, 0f, Space.World); f = c.t.forward; f.y = 0; f.Normalize(); var np = pos + f * sp * dt; if (Probe(np, out h)) np.y = Mathf.Lerp(pos.y, h.point.y, dt * 6f); c.t.position = np + Vector3.up * c.lift;
                if (c.police) { c.blink += dt * 3f; bool on = (c.blink % 1f) < 0.5f; if (c.a) c.a.intensity = on ? 70f : 0f; if (c.b) c.b.intensity = on ? 0f : 70f; }
            }
        }
    }

    // Seasons follow the real calendar in the United States: spring March to May, summer June to August, fall September to November, winter December to
    // February, and the holiday season (Christmas theme) from Thanksgiving to New Year's Eve. Each season recolours the trees, changes what falls from
    // the sky, and sets out its own decorations by the emergency entrance. The season board in the lobby shows a picture of each and lets you switch.
    public class VitaSeason : MonoBehaviour
    {
        public static readonly string[] Names = { "SPRING", "SUMMER", "FALL", "WINTER" }; static readonly string[] Themes = { "cherry blossom everywhere, pink petals in the air and fields of flowers", "Fourth of July fireworks and long sunny days", "falling leaves, pumpkins and Thanksgiving", "snow, lights and a Christmas tree" };
        static VitaSeason _i; VitaGame _g; int _cur = -1; bool _auto = true; readonly List<Color> _base = new List<Color>(); bool _haveBase; class Ground { public Material m; public Color c; public int kind; public string n; } readonly List<Ground> _ground = new List<Ground>(); bool _anyLeafy; ParticleSystem _flowers; ParticleSystem _snow, _petals, _fire; GameObject _decor; Text _title; float _fireT; Vector3 _gate;
        public static string Now { get { return _i && _i._cur >= 0 ? Names[_i._cur] + (_i._auto ? " (today's date)" : "") : "not set"; } }
        public static void Create(VitaGame g) { _i = new GameObject("VITA_Season").AddComponent<VitaSeason>(); _i._g = g; _i.StartCoroutine(_i.Run()); }
        // the fourth Thursday of November
        static DateTime Thanksgiving(int year) { var d = new DateTime(year, 11, 1); int toThu = ((int)DayOfWeek.Thursday - (int)d.DayOfWeek + 7) % 7; return d.AddDays(toThu + 21); }
        public static int ForDate(DateTime d) { if (d.Month == 12 || d.Month <= 2 || (d.Month == 11 && d.Date >= Thanksgiving(d.Year))) return 3; return d.Month <= 5 ? 0 : d.Month <= 8 ? 1 : 2; }
        IEnumerator Run()
        {
            for (int k = 0; k < 60 && !VitaOutdoor.Ready; k++) yield return new WaitForSeconds(0.5f);
            VitaCrowd.TryMap(103.7f, -9f, out _gate); _gate.y = 0f; RaycastHit gh; if (Physics.Raycast(_gate + Vector3.up * 20f, Vector3.down, out gh, 60f, ~0, QueryTriggerInteraction.Ignore)) _gate = gh.point;
            // Work on private copies of the tree materials. Recolouring the shared ones changes the saved asset in the editor, which is how the leaves were left pale after the first winter.
            var copy = new Dictionary<Material, Material>(); var leafGreen = new Color(0.33f, 0.58f, 0.3f);
            foreach (var m in VitaOutdoor.TreeMats) { if (!m) continue; string mn = m.name.ToLowerInvariant(); if ((mn.Contains("leav") || mn.Contains("leaf") || mn.Contains("canopy") || mn.Contains("foliage")) && m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", leafGreen); copy[m] = new Material(m) { name = m.name }; }
            foreach (var r in VitaOutdoor.TreeRends) { if (!r) continue; var ms = r.sharedMaterials; bool ch = false; for (int k = 0; k < ms.Length; k++) { Material cm; if (ms[k] && copy.TryGetValue(ms[k], out cm)) { ms[k] = cm; ch = true; } } if (ch) r.sharedMaterials = ms; }
            VitaOutdoor.TreeMats.Clear(); foreach (var kv in copy) VitaOutdoor.TreeMats.Add(kv.Value);
            foreach (var m in VitaOutdoor.TreeMats) { var bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white; _base.Add(bc); if (bc.g > bc.r * 1.05f && bc.g > bc.b * 1.05f) _anyLeafy = true; } _haveBase = true;
            // the ground changes too: lawns and parks (1), paving and plazas (2), roads (3). Each gets its own copy of its material so nothing else is recoloured.
            var seenG = new System.Text.StringBuilder(); int scanned = 0;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (++scanned % 500 == 0) yield return null; string n = r.name.ToLowerInvariant(); if (n.StartsWith("int_") || n.StartsWith("xw_") || n.StartsWith("eq_") || n.StartsWith("door_") || n.Contains("sign") || n.Contains("marking") || n.Contains("line") || n.Contains("text")) continue;
                var b = r.bounds; bool flat = b.size.y < Mathf.Max(b.size.x, b.size.z) * 0.12f && Mathf.Max(b.size.x, b.size.z) > 12f;
                int kind = n.Contains("lawn") || n.Contains("grass") || n.Contains("park") || n.Contains("garden") || n.Contains("loop_island") || n.Contains("ground") || n.Contains("terrain") || n.Contains("field") || n.Contains("verge") ? 1 : n.Contains("paving") || n.Contains("apron") || n.Contains("plaza") || n.Contains("walk") || n.Contains("yard") || n.Contains("pavement") || n.Contains("forecourt") ? 2 : n.Contains("road") ? 3 : 0;
                if (flat && kind == 0 && !n.Contains("hedge") && !n.Contains("planter") && seenG.Length < 1500) { var m0 = r.sharedMaterial; seenG.AppendLine("  not coloured: " + r.name + "  size " + b.size.ToString("0") + "  colour " + (m0 && m0.HasProperty("_BaseColor") ? m0.GetColor("_BaseColor").ToString("0.00") : "?")); }
                if (n.Contains("hedge")) kind = 4; else if (n.Contains("planter")) kind = 5;
                if (kind == 0 || (!flat && kind < 4)) continue; var mats = r.materials;
                foreach (var m in mats)
                {
                    if (!m || !m.HasProperty("_BaseColor")) continue; var c0 = m.GetColor("_BaseColor"); bool neutral = Mathf.Abs(c0.r - c0.g) < 0.05f && Mathf.Abs(c0.g - c0.b) < 0.05f && c0.r > 0.75f;      // benches, play equipment and containers keep their own colours
                    if (kind == 4 || neutral) _ground.Add(new Ground { m = m, c = c0, kind = kind, n = r.name });
                }
            }
            try { var sb = new System.Text.StringBuilder("tree materials " + VitaOutdoor.TreeMats.Count + " (any green: " + _anyLeafy + ")\n"); for (int k = 0; k < VitaOutdoor.TreeMats.Count && k < 12; k++) sb.AppendLine("  " + VitaOutdoor.TreeMats[k].name + "  colour " + _base[k].ToString("0.00") + "  texture " + (VitaOutdoor.TreeMats[k].mainTexture != null)); sb.AppendLine("ground pieces coloured " + _ground.Count); foreach (var gr in _ground) sb.AppendLine("  kind " + gr.kind + ": " + gr.n + "  colour " + gr.c.ToString("0.00")); sb.AppendLine("flat outdoor pieces left alone:"); sb.Append(seenG); System.IO.File.WriteAllText("Logs/season.txt", sb.ToString()); } catch (Exception) { }
            _snow = VitaOutdoor.Fx(transform, Vector3.zero, 0f, 7f, 0.3f, 0.9f, 0.05f, 0.13f, Color.white, new Color(0.92f, 0.96f, 1f, 1f), 0.045f, ParticleSystemShapeType.Sphere, 22f, 2600);
            _petals = VitaOutdoor.Fx(transform, Vector3.zero, 0f, 8f, 0.1f, 0.6f, 0.07f, 0.16f, new Color(1f, 0.62f, 0.8f, 1f), new Color(1f, 0.93f, 0.97f, 1f), 0.035f, ParticleSystemShapeType.Sphere, 24f, 6000);
            { var pv = _petals.velocityOverLifetime; pv.enabled = true; pv.space = ParticleSystemSimulationSpace.World; pv.x = new ParticleSystem.MinMaxCurve(0.3f, 1.6f); pv.y = new ParticleSystem.MinMaxCurve(-0.5f, -0.1f); pv.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f); var pr = _petals.rotationOverLifetime; pr.enabled = true; pr.z = new ParticleSystem.MinMaxCurve(-3f, 3f); }
            // flowers that stay where they land: thousands of them, planted only on lawns, parks and gardens
            _flowers = VitaOutdoor.Fx(transform, Vector3.zero, 0f, 100000f, 0f, 0f, 0.2f, 0.4f, Color.white, Color.white, 0f, ParticleSystemShapeType.Sphere, 0.01f, 9000); { var fc = _flowers.colorOverLifetime; fc.enabled = false; }
            _fire = VitaOutdoor.Fx(transform, Vector3.zero, 0f, 1.8f, 9f, 16f, 0.5f, 1.1f, new Color(1f, 0.3f, 0.3f, 1f), new Color(0.4f, 0.6f, 1f, 1f), 0.25f, ParticleSystemShapeType.Sphere, 0.5f, 900);
            Board(); Set(ForDate(DateTime.Now), true);
        }
        IEnumerator Flowers()
        {
            Color[] cols = { new Color(1f, 0.55f, 0.75f), new Color(1f, 0.75f, 0.88f), Color.white, new Color(1f, 0.85f, 0.3f), new Color(0.75f, 0.55f, 1f), new Color(1f, 0.4f, 0.55f) }; var rnd = new System.Random(21); int planted = 0;
            int want = Mathf.RoundToInt(8500f * Mathf.Min(1f, VitaQuality.Fx + 0.15f)); for (int k = 0; k < 26000 && planted < want; k++)
            {
                float a = (float)rnd.NextDouble() * 6.2832f, d = Mathf.Sqrt((float)rnd.NextDouble()) * 330f; RaycastHit h;
                if (Physics.Raycast(_gate + new Vector3(Mathf.Cos(a) * d, 60f, Mathf.Sin(a) * d), Vector3.down, out h, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    string n = h.collider.name.ToLowerInvariant();
                    if (n.Contains("lawn") || n.Contains("park") || n.Contains("garden") || n.Contains("loop_island") || n.Contains("grass"))
                    { var ep = new ParticleSystem.EmitParams { position = h.point + Vector3.up * (0.1f + (float)rnd.NextDouble() * 0.18f), startColor = cols[rnd.Next(cols.Length)], startSize = 0.16f + (float)rnd.NextDouble() * 0.26f, startLifetime = 100000f, velocity = Vector3.zero }; _flowers.Emit(ep, 1); planted++; }
                }
                if (k % 400 == 399) yield return null;
            }
            try { System.IO.File.AppendAllText("Logs/season.txt", "\nspring flowers planted " + planted + "\n"); } catch (Exception) { }
        }
        static GameObject Prim(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Color c, bool glow = false)
        { var o = GameObject.CreatePrimitive(t); Destroy(o.GetComponent<Collider>()); o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = scale; var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 2.5f); } o.GetComponent<Renderer>().sharedMaterial = m; return o; }
        void Decorate(int s)
        {
            if (_decor) Destroy(_decor); _decor = new GameObject("SeasonDecor"); _decor.transform.SetParent(transform, false); _decor.transform.position = _gate; var t = _decor.transform; var rnd = new System.Random(5 + s);
            if (s == 3)
            {   // Christmas tree with lights, a star and presents, and a snowman
                var tree = new GameObject("ChristmasTree").transform; tree.SetParent(t, false); tree.localPosition = new Vector3(6f, 0, 0);
                Prim(tree, PrimitiveType.Cylinder, new Vector3(0, 0.4f, 0), new Vector3(0.45f, 0.4f, 0.45f), new Color(0.38f, 0.25f, 0.15f));
                for (int k = 0; k < 6; k++) Prim(tree, PrimitiveType.Cylinder, new Vector3(0, 1.0f + k * 0.62f, 0), new Vector3(3.0f - k * 0.46f, 0.32f, 3.0f - k * 0.46f), new Color(0.07f, 0.4f + k * 0.02f, 0.16f));
                Prim(tree, PrimitiveType.Sphere, new Vector3(0, 4.85f, 0), Vector3.one * 0.5f, new Color(1f, 0.85f, 0.2f), true);
                Color[] bulbs = { new Color(1f, 0.15f, 0.15f), new Color(1f, 0.85f, 0.2f), new Color(0.2f, 0.5f, 1f), Color.white, new Color(0.2f, 1f, 0.4f) };
                for (int k = 0; k < 46; k++) { float h = 0.9f + (float)rnd.NextDouble() * 3.6f, r = (1.55f - (h - 0.9f) * 0.37f), a = (float)rnd.NextDouble() * 6.28f; Prim(tree, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), Vector3.one * 0.13f, bulbs[k % bulbs.Length], true); }
                var li = new GameObject("TreeLight").AddComponent<Light>(); li.transform.SetParent(tree, false); li.transform.localPosition = new Vector3(0, 2.5f, 0); li.type = LightType.Point; li.range = 14f; li.intensity = 45f; li.color = new Color(1f, 0.85f, 0.6f); li.shadows = LightShadows.None;
                VitaOutdoor.Fx(tree, tree.position + Vector3.up * 2.6f, 26f, 1.6f, 0.05f, 0.4f, 0.06f, 0.14f, new Color(1f, 0.9f, 0.4f, 1f), Color.white, -0.02f, ParticleSystemShapeType.Sphere, 1.7f, 120);
                Color[] wrap = { new Color(0.85f, 0.12f, 0.12f), new Color(0.15f, 0.4f, 0.85f), new Color(0.1f, 0.6f, 0.25f), new Color(0.9f, 0.75f, 0.15f) };
                for (int k = 0; k < 6; k++) { float a = k * 1.05f; float sz = 0.4f + (k % 3) * 0.14f; Prim(tree, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 2.1f, sz * 0.5f, Mathf.Sin(a) * 2.1f), Vector3.one * sz, wrap[k % wrap.Length]); }
                var sm = new GameObject("Snowman").transform; sm.SetParent(t, false); sm.localPosition = new Vector3(-6f, 0, 1f);
                Prim(sm, PrimitiveType.Sphere, new Vector3(0, 0.5f, 0), Vector3.one * 1.0f, Color.white); Prim(sm, PrimitiveType.Sphere, new Vector3(0, 1.22f, 0), Vector3.one * 0.72f, Color.white); Prim(sm, PrimitiveType.Sphere, new Vector3(0, 1.75f, 0), Vector3.one * 0.5f, Color.white);
                Prim(sm, PrimitiveType.Cylinder, new Vector3(0, 2.03f, 0), new Vector3(0.52f, 0.02f, 0.52f), new Color(0.06f, 0.06f, 0.06f)); Prim(sm, PrimitiveType.Cylinder, new Vector3(0, 2.2f, 0), new Vector3(0.32f, 0.16f, 0.32f), new Color(0.06f, 0.06f, 0.06f)); Prim(sm, PrimitiveType.Sphere, new Vector3(0, 1.75f, -0.26f), new Vector3(0.09f, 0.09f, 0.3f), new Color(1f, 0.5f, 0.1f));
            }
            else if (s == 2)
            {   // pumpkins and hay bales for Halloween and Thanksgiving
                for (int k = 0; k < 9; k++) { float sz = 0.45f + (float)rnd.NextDouble() * 0.5f; var pp = new Vector3((k % 2 == 0 ? 5f : -5f) + (float)rnd.NextDouble() * 2.4f - 1.2f, sz * 0.36f, (float)rnd.NextDouble() * 3f - 1f); Prim(t, PrimitiveType.Sphere, pp, new Vector3(sz, sz * 0.75f, sz), new Color(0.95f, 0.45f, 0.08f)); Prim(t, PrimitiveType.Cylinder, pp + Vector3.up * sz * 0.42f, new Vector3(0.07f, 0.09f, 0.07f), new Color(0.25f, 0.4f, 0.12f)); }
                foreach (float hx in new[] { -7.4f, 7.4f }) { Prim(t, PrimitiveType.Cube, new Vector3(hx, 0.4f, 0.5f), new Vector3(1.5f, 0.8f, 0.9f), new Color(0.86f, 0.72f, 0.3f)); Prim(t, PrimitiveType.Cube, new Vector3(hx, 1.15f, 0.5f), new Vector3(1.1f, 0.7f, 0.8f), new Color(0.82f, 0.68f, 0.28f)); }
            }
            else if (s == 0)
            {   // a red torii gate and a row of paper lanterns, with flower beds and painted eggs
                var red = new Color(0.82f, 0.13f, 0.1f); var tg = new GameObject("Torii").transform; tg.SetParent(t, false); tg.localPosition = new Vector3(0, 0, -7f);
                foreach (float px in new[] { -2.6f, 2.6f }) Prim(tg, PrimitiveType.Cylinder, new Vector3(px, 2.2f, 0), new Vector3(0.38f, 2.2f, 0.38f), red);
                Prim(tg, PrimitiveType.Cube, new Vector3(0, 4.55f, 0), new Vector3(7.4f, 0.34f, 0.6f), new Color(0.12f, 0.1f, 0.1f)); Prim(tg, PrimitiveType.Cube, new Vector3(0, 4.25f, 0), new Vector3(6.6f, 0.28f, 0.46f), red); Prim(tg, PrimitiveType.Cube, new Vector3(0, 3.5f, 0), new Vector3(5.6f, 0.26f, 0.32f), red);
                for (int k = 0; k < 8; k++) { var lp = new Vector3(-8.4f + k * 2.4f, 0, 3.4f); Prim(t, PrimitiveType.Cylinder, lp + Vector3.up * 0.9f, new Vector3(0.07f, 0.9f, 0.07f), new Color(0.2f, 0.16f, 0.14f)); Prim(t, PrimitiveType.Sphere, lp + Vector3.up * 2.05f, new Vector3(0.5f, 0.62f, 0.5f), k % 2 == 0 ? new Color(1f, 0.55f, 0.7f) : new Color(1f, 0.9f, 0.75f), true); }
                Color[] fl = { new Color(1f, 0.35f, 0.55f), new Color(1f, 0.85f, 0.2f), Color.white, new Color(0.65f, 0.45f, 0.95f), new Color(1f, 0.55f, 0.2f) };
                foreach (float bx in new[] { -5.5f, 5.5f }) { Prim(t, PrimitiveType.Cube, new Vector3(bx, 0.12f, 0.5f), new Vector3(3.4f, 0.24f, 1.4f), new Color(0.3f, 0.2f, 0.12f)); for (int k = 0; k < 26; k++) { var fp = new Vector3(bx + (float)rnd.NextDouble() * 3f - 1.5f, 0.48f + (float)rnd.NextDouble() * 0.2f, 0.5f + (float)rnd.NextDouble() * 1.1f - 0.55f); Prim(t, PrimitiveType.Cylinder, fp - Vector3.up * 0.14f, new Vector3(0.025f, 0.14f, 0.025f), new Color(0.2f, 0.6f, 0.2f)); Prim(t, PrimitiveType.Sphere, fp, Vector3.one * 0.17f, fl[k % fl.Length]); } }
                for (int k = 0; k < 7; k++) Prim(t, PrimitiveType.Sphere, new Vector3(-2.4f + k * 0.8f, 0.17f, 2.2f + (k % 2) * 0.3f), new Vector3(0.24f, 0.32f, 0.24f), new[] { new Color(1f, 0.6f, 0.75f), new Color(0.55f, 0.75f, 1f), new Color(1f, 0.9f, 0.45f), new Color(0.6f, 0.95f, 0.7f) }[k % 4]);
            }
            else
            {   // flag and bunting for the Fourth of July
                Prim(t, PrimitiveType.Cylinder, new Vector3(6f, 3f, 0), new Vector3(0.09f, 3f, 0.09f), new Color(0.75f, 0.75f, 0.78f)); for (int k = 0; k < 7; k++) Prim(t, PrimitiveType.Cube, new Vector3(6.95f, 5.75f - k * 0.16f, 0), new Vector3(1.8f, 0.16f, 0.03f), k % 2 == 0 ? new Color(0.78f, 0.12f, 0.16f) : Color.white); Prim(t, PrimitiveType.Cube, new Vector3(6.42f, 5.51f, -0.02f), new Vector3(0.74f, 0.64f, 0.03f), new Color(0.12f, 0.2f, 0.5f));
                for (int k = 0; k < 14; k++) Prim(t, PrimitiveType.Cube, new Vector3(-6.5f + k * 1.0f, 3.2f - Mathf.Sin(k / 13f * 3.1416f) * 0.5f, -0.6f), new Vector3(0.4f, 0.4f, 0.02f), new[] { new Color(0.78f, 0.12f, 0.16f), Color.white, new Color(0.12f, 0.2f, 0.5f) }[k % 3]).transform.localRotation = Quaternion.Euler(0, 0, 45f);
            }
        }
        public static void Set(int season, bool auto = false)
        {
            if (_i == null || !_i._haveBase) return; season = Mathf.Clamp(season, 0, 3); _i._cur = season; _i._auto = auto;
            // trees: only the leafy (green) materials change colour; trunks stay brown
            Color[] tint = { new Color(1f, 0.66f, 0.8f), Color.white, new Color(0.92f, 0.5f, 0.12f), new Color(0.93f, 0.96f, 1f) }; float[] amt = { 0.92f, 0f, 0.8f, 0.72f };      // spring is cherry blossom: every tree turns pink
            for (int k = 0; k < VitaOutdoor.TreeMats.Count && k < _i._base.Count; k++)
            {
                var m = VitaOutdoor.TreeMats[k]; var b = _i._base[k]; if (!m || !m.HasProperty("_BaseColor")) continue; bool leafy = b.g > b.r * 1.05f && b.g > b.b * 1.05f;
                // trees coloured by a texture or by the mesh have a plain white material: tint the whole tree instead, so the season still shows
                if (!_i._anyLeafy) m.SetColor("_BaseColor", season == 1 ? b : season == 3 ? Color.Lerp(b, new Color(1.5f, 1.55f, 1.65f), 0.75f) : season == 2 ? new Color(b.r * 1.5f, b.g * 0.72f, b.b * 0.35f, b.a) : new Color(b.r * 1.05f, b.g * 1.15f, b.b * 0.95f, b.a));
                else m.SetColor("_BaseColor", leafy ? Color.Lerp(b, tint[season], amt[season]) : b);
            }
            // ground: green lawns in spring and summer, dry gold in fall, snow in winter; paving is grey stone except under snow
            Color[] lawn = { new Color(0.42f, 0.72f, 0.3f), new Color(0.24f, 0.55f, 0.2f), new Color(0.6f, 0.52f, 0.24f), new Color(0.94f, 0.96f, 0.99f) }; Color pave = new Color(0.66f, 0.65f, 0.62f), snowPave = new Color(0.9f, 0.92f, 0.96f);
            Color road = new Color(0.2f, 0.2f, 0.22f), slush = new Color(0.5f, 0.52f, 0.56f); Color[] hedge = { new Color(0.3f, 0.58f, 0.22f), new Color(0.19f, 0.3f, 0.15f), new Color(0.42f, 0.36f, 0.14f), new Color(0.78f, 0.84f, 0.86f) }; Color[] soil = { new Color(0.36f, 0.26f, 0.17f), new Color(0.36f, 0.26f, 0.17f), new Color(0.33f, 0.25f, 0.17f), new Color(0.92f, 0.94f, 0.97f) };
            foreach (var gr in _i._ground) { if (!gr.m) continue; gr.m.SetColor("_BaseColor", gr.kind == 1 ? lawn[season] : gr.kind == 2 ? (season == 3 ? snowPave : pave) : gr.kind == 3 ? (season == 3 ? slush : road) : gr.kind == 4 ? hedge[season] : soil[season]); }
            VitaWeather.Snowy = season == 3; VitaWeather.TempOffset = season == 3 ? -38 : season == 2 ? -16 : season == 0 ? -9 : 10;
            VitaOutdoor.LeafBoost = season == 2 ? 3.2f : season == 3 ? 0f : season == 0 ? 0f : 0.8f; _i.Decorate(season); _i.StopCoroutine("Flowers"); if (_i._flowers) _i._flowers.Clear(); if (season == 0) _i.StartCoroutine("Flowers");
            if (_i._title) _i._title.text = "<b>SEASON:  " + Names[season] + "</b>" + (auto ? "   <size=34>set from today's date, " + DateTime.Now.ToString("MMMM d") + "</size>" : "") + "\n<size=34><color=#9fd0ff>" + Themes[season] + "</color></size>";
            if (!VitaGame.IntroOn && Time.timeSinceLevelLoad > 20f) VitaUi.Toast("<color=#9fd0ff><b>Season: " + Names[season] + ".</b></color>  Look for " + Themes[season] + ".", 5f);
        }
        void Board()
        {
            // a board in the main lobby: four season pictures to pick from, and a button that goes back to the real date
            Vector3 a, b; if (!VitaCrowd.TryMap(90.15f, 3.45f, out a) || !VitaCrowd.TryMap(108f, 12f, out b)) return; var c = (a + b) * 0.5f; Vector3 pos = c + Vector3.up * 1.7f, fwd = Vector3.forward; bool placed = false;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) { RaycastHit h; if (Physics.Raycast(c + Vector3.up * 1.7f, d, out h, 30f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name.StartsWith("INT_") && Mathf.Abs(h.normal.y) < 0.2f && (h.point - VitaRadio.Position).magnitude > 3f) { pos = h.point + h.normal * 0.06f; fwd = -h.normal; placed = true; break; } }
            if (!placed) return; var cv = _g.WorldCanvas("VITA_SeasonBoard", new Vector2(2300, 1250), pos, fwd); cv.AddComponent<Image>().color = new Color(0.02f, 0.05f, 0.09f, 0.95f);
            _title = _g.Label(cv.transform, 60, TextAnchor.UpperCenter, Color.white, new Vector2(40, 30));
            for (int k = 0; k < 4; k++)
            {
                int season = k; float x = -840 + k * 560; _g.Btn(cv.transform, Names[k], new Vector2(x, -330), new Vector2(520, 130), new Color(0.12f, 0.24f, 0.42f), () => Set(season));
                var tex = Resources.Load<Texture2D>("Seasons/" + Names[k].ToLowerInvariant()); if (tex) { var pic = new GameObject("Picture").AddComponent<RawImage>(); pic.transform.SetParent(cv.transform, false); pic.texture = tex; pic.raycastTarget = false; var prt = pic.rectTransform; prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f); prt.sizeDelta = new Vector2(520, 325); prt.anchoredPosition = new Vector2(x, -70); }
            }
            _g.Btn(cv.transform, "USE TODAY'S DATE", new Vector2(0, -510), new Vector2(760, 120), new Color(0.08f, 0.42f, 0.2f), () => Set(ForDate(DateTime.Now), true));
        }
        void LateUpdate()
        {
            var head = VitaGame.Head; if (head == null || _cur < 0 || _snow == null) return; bool outside = !VitaWeather.Indoor; var up = head.position + Vector3.up * 9f;
            var se = _snow.emission; se.rateOverTime = _cur == 3 && outside ? (260f + 900f * VitaWeather.RainAmount) * VitaQuality.Fx : 0f; _snow.transform.position = up; var pe = _petals.emission; pe.rateOverTime = _cur == 0 && outside ? 650f * VitaQuality.Fx : 0f; _petals.transform.position = up - Vector3.up * 2f;
            // summer: a firework goes up over the entrance every few seconds
            if (_cur == 1) { _fireT -= Time.deltaTime; if (_fireT <= 0f) { _fireT = UnityEngine.Random.Range(2.5f, 5f); _fire.transform.position = _gate + new Vector3(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(45f, 70f), UnityEngine.Random.Range(-60f, -10f)); var fm = _fire.main; var col = Color.HSVToRGB(UnityEngine.Random.value, 0.75f, 1f); fm.startColor = new ParticleSystem.MinMaxGradient(col, Color.white); _fire.Emit(220); VitaPacks.Firework(_fire.transform.position); if (outside) VitaSfx.At(_fire.transform.position, "crack", 0.35f, 1.5f); } }
        }
    }

    // Upper floors and the elevator. Three more levels are built above the emergency department, inside the tower: a corridor with patient rooms on both
    // sides, each with a bed, a monitor, a chair and a window. The elevator has a stop on every level. Step onto the glowing pad, press a floor on the
    // panel, and the car closes around you, rides (a hum, the floor number counting), chimes and opens on the new floor. Details go to Logs/floors.txt.
    public class VitaFloors : MonoBehaviour
    {
        class Stop { public Vector3 pad, look; public string name; public GameObject panel; }
        static VitaFloors _i; VitaGame _g; readonly List<Stop> _stops = new List<Stop>(); bool _riding; int _here; Material _floorM, _wallM, _ceilM, _steel, _lightM, _bedM, _sheetM, _darkM, _glassM; float _toastT;
        static readonly string[] FloorNames = { "LEVEL 1  ·  EMERGENCY", "LEVEL 2  ·  INPATIENT WARD", "LEVEL 3  ·  SURGERY AND ICU", "LEVEL 4  ·  CHILDREN'S FLOOR" };
        static readonly Color[] Accent = { new Color(0.2f, 0.5f, 0.85f), new Color(0.2f, 0.5f, 0.85f), new Color(0.1f, 0.62f, 0.6f), new Color(1f, 0.72f, 0.2f) };
        public static Vector3 Pad(int k) { return _i && k >= 0 && k < _i._stops.Count ? _i._stops[k].pad : Vector3.zero; } public static Vector3 LookAt(int k) { return _i && k >= 0 && k < _i._stops.Count ? _i._stops[k].look : Vector3.zero; } public static int Count { get { return _i ? _i._stops.Count : 0; } } public static bool Riding { get { return _i && _i._riding; } }
        public static void Create(VitaGame g) { Walks.Clear(); WalkNames.Clear(); _i = new GameObject("VITA_Floors").AddComponent<VitaFloors>(); _i._g = g; _i.StartCoroutine(_i.Build()); }
        static Material Lit(Color c, bool glow = false, float smooth = 0.2f) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.6f); } return m; }
        static Transform Box(Transform parent, Vector3 pos, Vector3 size, Material m, bool solid = true, PrimitiveType t = PrimitiveType.Cube)
        { var o = GameObject.CreatePrimitive(t); if (!solid) Destroy(o.GetComponent<Collider>()); o.transform.SetParent(parent, false); o.transform.localPosition = pos; o.transform.localScale = size; o.GetComponent<Renderer>().sharedMaterial = m; return o.transform; }
        static TextMesh Label(Transform parent, Vector3 pos, Vector3 facing, string text, float size, Color c)
        { var g = new GameObject("Label"); g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.LookRotation(-facing); var tm = g.AddComponent<TextMesh>(); var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tm.font = f; g.GetComponent<MeshRenderer>().sharedMaterial = f.material; tm.text = text; tm.fontSize = 80; tm.characterSize = size; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = c; return tm; }
        IEnumerator Build()
        {
            Vector3 t0; for (int k = 0; k < 40; k++) { if (VitaCrowd.TryMap(100f, 6f, out t0)) break; yield return new WaitForSeconds(0.5f); } yield return new WaitForSeconds(2.5f);
            var log = new System.Text.StringBuilder(); _floorM = Lit(new Color(0.84f, 0.86f, 0.88f), false, 0.35f); _wallM = Lit(new Color(0.94f, 0.95f, 0.96f), false, 0.1f); _ceilM = Lit(new Color(0.97f, 0.97f, 0.97f)); _steel = Lit(new Color(0.7f, 0.72f, 0.75f), false, 0.7f); _lightM = Lit(new Color(1f, 0.98f, 0.92f), true); VitaLights.AddMat(_lightM);
            _bedM = Lit(new Color(0.8f, 0.82f, 0.85f), false, 0.4f); _sheetM = Lit(new Color(0.96f, 0.97f, 0.98f)); _darkM = Lit(new Color(0.08f, 0.09f, 0.1f), false, 0.5f); _glassM = Lit(new Color(0.55f, 0.78f, 1f), true);
            // level 1 stop: in the Trauma Elevator Lobby
            Vector3 l1 = Vector3.zero, l1Look = Vector3.forward; bool haveL1 = false;
            if (VitaRooms.I != null) foreach (var r in VitaRooms.I.rooms) if (r.n.Contains("Elevator Lobby")) { bool alongX = r.half.x >= r.half.z; var end = r.centre + (alongX ? new Vector3(-(r.half.x - 1.1f), 0, 0) : new Vector3(0, 0, -(r.half.z - 1.1f))); l1 = VitaRooms.SafeSpot(r, end); l1Look = r.centre; haveL1 = true; break; }
            if (!haveL1) { log.AppendLine("no elevator lobby found: elevator not built"); System.IO.File.WriteAllText("Logs/floors.txt", log.ToString()); yield break; }
            _stops.Add(new Stop { pad = l1, look = l1Look, name = FloorNames[0] });
            // where the upper floors go: inside the tower above the department
            Bounds tb = new Bounds(); bool haveT = false; foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.name.StartsWith("ENV_Tower_Facade")) { if (!haveT) { tb = r.bounds; haveT = true; } else tb.Encapsulate(r.bounds); }
            float storey = 4.5f, baseY = l1.y; Vector3 centre; float L, W; bool turn;
            if (haveT && tb.size.y > storey * 2f + 3f) { float sx = Mathf.Min(tb.size.x - 2f, 46f), sz = Mathf.Min(tb.size.z - 2f, 46f); turn = sz > sx; L = turn ? sz : sx; W = Mathf.Min(turn ? sx : sz, 22f); centre = new Vector3(tb.center.x, 0, tb.center.z); log.AppendLine("tower " + tb.center.ToString("0.0") + " size " + tb.size.ToString("0.0")); }
            else { Vector3 a, b; VitaCrowd.TryMap(84f, 14f, out a); VitaCrowd.TryMap(124f, 34f, out b); centre = (a + b) * 0.5f; float sx = Mathf.Abs(a.x - b.x), sz = Mathf.Abs(a.z - b.z); turn = sz > sx; L = Mathf.Min(turn ? sz : sx, 44f); W = Mathf.Min(turn ? sx : sz, 20f); log.AppendLine("no tower shell found (" + (haveT ? "too short: " + tb.size.ToString("0.0") : "none") + "): floors stacked over the department"); }
            int levels = 3; if (haveT) levels = Mathf.Clamp(Mathf.FloorToInt((tb.max.y - baseY - 3.4f) / storey), 1, 3);
            for (int k = 1; k <= levels; k++)
            {
                var root = new GameObject("Floor_L" + (k + 1)).transform; root.SetParent(transform, false); // The tower model's own concrete slabs and columns sit at their own heights and cut through anything built inside it (players got stuck on them),
                // so the playable floors are stacked on top of the tower roof, clear of all of its structure.
                float roofTop = haveT ? tb.max.y : 0f; if (haveT) foreach (var rr in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (!rr.name.StartsWith("STR_Roof") && !rr.name.StartsWith("ENV_Roof") && !rr.name.StartsWith("MEP_Roof")) continue; var rb = rr.bounds; if (rb.max.y > roofTop && rb.max.y < tb.max.y + 15f && Mathf.Abs(rb.center.x - centre.x) < 40f && Mathf.Abs(rb.center.z - centre.z) < 40f) roofTop = rb.max.y; }      // clear of the roof penthouse too
                float y0 = haveT ? roofTop + 0.6f + storey * (k - 1) : baseY + storey * k;
                root.position = new Vector3(centre.x, y0, centre.z); root.rotation = Quaternion.Euler(0, turn ? 90f : 0f, 0);
                Level(root, L, W, k); Tasks(root, L, k); var padLocal = new Vector3(-L * 0.5f + 1.7f, 0.02f, 0); _stops.Add(new Stop { pad = root.TransformPoint(padLocal), look = root.TransformPoint(padLocal + Vector3.right * 6f), name = FloorNames[Mathf.Min(k, FloorNames.Length - 1)] });
                log.AppendLine("built " + FloorNames[Mathf.Min(k, 3)] + " at height " + root.position.y.ToString("0.0") + ", " + L.ToString("0") + " x " + W.ToString("0") + " m"); yield return null;
            }
            for (int k = 0; k < _stops.Count; k++) Station(k);
            log.AppendLine("elevator stops " + _stops.Count + ", level 1 pad at " + l1.ToString("0.0")); try { System.IO.File.WriteAllText("Logs/floors.txt", log.ToString()); } catch (Exception) { }
        }
        // one upper floor, built in local space: x runs along the corridor, z across it
        // every walk a visitor makes on the upper floors (corridor end to end, corridor into each room), kept so the test can walk them
        public static readonly List<KeyValuePair<Vector3, Vector3>> Walks = new List<KeyValuePair<Vector3, Vector3>>(); public static readonly List<string> WalkNames = new List<string>();
        const float Hall = 2.4f, DoorW = 2.2f;      // corridor half-width and doorway width: wide enough to walk two abreast and to turn in a headset
        void Level(Transform root, float L, float W, int k)
        {
            var accent = Lit(Accent[Mathf.Min(k, 3)], false, 0.3f); float h = 3.2f, hl = L * 0.5f, hw = W * 0.5f;
            Walks.Add(new KeyValuePair<Vector3, Vector3>(root.TransformPoint(new Vector3(-hl + 1.7f, 0, 0)), root.TransformPoint(new Vector3(hl - 1.2f, 0, 0)))); WalkNames.Add("L" + (k + 1) + " corridor, elevator to far end");
            Box(root, new Vector3(0, -0.15f, 0), new Vector3(L, 0.3f, W), _floorM); Box(root, new Vector3(0, h + 0.05f, 0), new Vector3(L, 0.1f, W), _ceilM);
            Box(root, new Vector3(0, h * 0.5f, hw), new Vector3(L, h, 0.25f), _wallM); Box(root, new Vector3(0, h * 0.5f, -hw), new Vector3(L, h, 0.25f), _wallM); Box(root, new Vector3(hl, h * 0.5f, 0), new Vector3(0.25f, h, W), _wallM); Box(root, new Vector3(-hl, h * 0.5f, 0), new Vector3(0.25f, h, W), _wallM);
            Box(root, new Vector3(0, 0.01f, 0), new Vector3(L - 0.6f, 0.02f, 0.3f), accent, false);      // coloured guide line down the corridor
            Label(root, new Vector3(-hl + 0.2f, 2.3f, 0), Vector3.right, FloorNames[Mathf.Min(k, 3)], 0.035f, Accent[Mathf.Min(k, 3)]);
            // lights: glowing panels down the corridor and a real light every other one
            int nl = Mathf.Max(2, Mathf.RoundToInt(L / 5f)); for (int i = 0; i < nl; i++) { float x = -hl + (i + 0.5f) * L / nl; Box(root, new Vector3(x, h - 0.02f, 0), new Vector3(1.6f, 0.04f, 0.5f), _lightM, false); if (i % 2 == 0) { var lg = new GameObject("Light"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(x, h - 0.5f, 0); var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 12f; li.intensity = 6f; li.color = new Color(1f, 0.97f, 0.9f); li.shadows = LightShadows.None; VitaLights.Add(li); } }
            // rooms on both sides
            float x0 = -hl + 3.6f, roomW = 5f; int n = Mathf.Max(1, Mathf.FloorToInt((L - 4.4f) / roomW)); float depth = hw - Hall - 0.25f; int num = 1;
            string[] kinds = k == 1 ? new[] { "ROOM" } : k == 2 ? new[] { "ICU", "OR", "RECOVERY" } : new[] { "KIDS", "PLAYROOM", "NURSERY" };
            for (int i = 0; i < n; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    { float xw = x0 + i * roomW + roomW * 0.5f; Walks.Add(new KeyValuePair<Vector3, Vector3>(root.TransformPoint(new Vector3(xw, 0, 0)), root.TransformPoint(new Vector3(xw, 0, side * (Hall + 2.6f))))); WalkNames.Add("L" + (k + 1) + " room " + (i * 2 + (side > 0 ? 2 : 1))); }
                    float xa = x0 + i * roomW, xc = xa + roomW * 0.5f, zc = side * Hall, zo = side * (hw - 0.125f); string kind = kinds[(i + (side > 0 ? 1 : 0)) % kinds.Length];
                    // corridor wall with a doorway, and the wall between this room and the next
                    float seg = (roomW - DoorW) * 0.5f; Box(root, new Vector3(xa + seg * 0.5f, h * 0.5f, zc), new Vector3(seg, h, 0.14f), _wallM); Box(root, new Vector3(xa + roomW - seg * 0.5f, h * 0.5f, zc), new Vector3(seg, h, 0.14f), _wallM); Box(root, new Vector3(xc, 2.35f + (h - 2.35f) * 0.5f, zc), new Vector3(DoorW, h - 2.35f, 0.14f), _wallM);
                    Box(root, new Vector3(xa, h * 0.5f, side * (Hall + depth * 0.5f)), new Vector3(0.12f, h, depth), _wallM); if (i == n - 1) Box(root, new Vector3(xa + roomW, h * 0.5f, side * (Hall + depth * 0.5f)), new Vector3(0.12f, h, depth), _wallM);
                    Box(root, new Vector3(xc, 1.0f, zc - side * 0.075f), new Vector3(seg * 2f + DoorW, 0.12f, 0.02f), accent, false);      // wall stripe
                    Label(root, new Vector3(xc, 2.45f, zc - side * 0.09f), new Vector3(0, 0, -side), kind + " " + (k + 1) + num.ToString("00"), 0.018f, new Color(0.15f, 0.2f, 0.3f)); num++;
                    // window, bed, pillow, blanket, bedside table, monitor on a pole, visitor chair
                    Box(root, new Vector3(xc, 1.7f, zo - side * 0.14f), new Vector3(2.4f, 1.3f, 0.03f), _glassM, false);
                    float bz = side * (hw - 0.25f - 1.15f); bool play = kind == "PLAYROOM";
                    if (!play)
                    {
                        Box(root, new Vector3(xc - 0.6f, 0.3f, bz), new Vector3(0.98f, 0.5f, 2.05f), _bedM); Box(root, new Vector3(xc - 0.6f, 0.62f, bz), new Vector3(0.9f, 0.16f, 1.95f), _sheetM, false);
                        Box(root, new Vector3(xc - 0.6f, 0.74f, bz + side * 0.72f), new Vector3(0.6f, 0.12f, 0.36f), _sheetM, false); Box(root, new Vector3(xc - 0.6f, 0.72f, bz - side * 0.3f), new Vector3(0.94f, 0.06f, 1.2f), accent, false);
                        Box(root, new Vector3(xc + 0.35f, 0.35f, bz + side * 0.75f), new Vector3(0.45f, 0.7f, 0.45f), _bedM); Box(root, new Vector3(xc + 0.9f, 0.9f, bz + side * 0.8f), new Vector3(0.05f, 1.8f, 0.05f), _steel, false); Box(root, new Vector3(xc + 0.9f, 1.55f, bz + side * 0.76f), new Vector3(0.5f, 0.36f, 0.06f), _darkM, false);
                        Box(root, new Vector3(xc + 0.9f, 1.55f, bz + side * 0.72f), new Vector3(0.42f, 0.05f, 0.01f), Lit(new Color(0.2f, 1f, 0.4f), true), false);
                        Box(root, new Vector3(xc + 1.5f, 0.25f, zc + side * 1.0f), new Vector3(0.5f, 0.5f, 0.5f), accent); Box(root, new Vector3(xc + 1.5f, 0.7f, zc + side * 1.0f + side * 0.22f), new Vector3(0.5f, 0.5f, 0.06f), accent, false);
                    }
                    else
                    {   // playroom: soft blocks, a ball pit of coloured balls and a low table
                        Color[] toy = { new Color(1f, 0.3f, 0.35f), new Color(0.25f, 0.6f, 1f), new Color(1f, 0.85f, 0.2f), new Color(0.3f, 0.85f, 0.45f), new Color(0.75f, 0.45f, 1f) };
                        for (int b = 0; b < 9; b++) Box(root, new Vector3(xc - 1.6f + (b % 3) * 0.55f, 0.25f + (b / 3) * 0.5f, bz + side * 0.5f), Vector3.one * 0.5f, Lit(toy[b % toy.Length]), b < 3);
                        for (int b = 0; b < 26; b++) Box(root, new Vector3(xc + 0.4f + (b % 6) * 0.26f, 0.13f + (b / 12) * 0.2f, bz - side * 0.4f + ((b / 6) % 2) * 0.28f), Vector3.one * 0.26f, Lit(toy[(b * 3) % toy.Length]), false, PrimitiveType.Sphere);
                        Box(root, new Vector3(xc, 0.28f, zc + side * 1.2f), new Vector3(1.1f, 0.06f, 0.7f), accent); foreach (float lx in new[] { -0.45f, 0.45f }) Box(root, new Vector3(xc + lx, 0.13f, zc + side * 1.2f), new Vector3(0.08f, 0.26f, 0.08f), _steel, false);
                    }
                }
            // a waiting corner at the far end of the corridor
            Box(root, new Vector3(hl - 0.75f, 0.25f, 0), new Vector3(0.7f, 0.5f, 2.2f), accent); Box(root, new Vector3(hl - 0.45f, 0.75f, 0), new Vector3(0.12f, 0.6f, 2.2f), accent, false); Box(root, new Vector3(hl - 0.8f, 0.3f, 1.25f), new Vector3(0.4f, 0.6f, 0.4f), Lit(new Color(0.55f, 0.35f, 0.2f)), false, PrimitiveType.Cylinder); Box(root, new Vector3(hl - 0.8f, 1.0f, 1.25f), new Vector3(0.8f, 0.9f, 0.8f), Lit(new Color(0.2f, 0.55f, 0.25f)), false, PrimitiveType.Sphere);
        }
        // the elevator stop on one level: a glowing pad, a steel door frame and the call panel with a button for every floor
        void Station(int k)
        {
            var st = _stops[k]; var root = new GameObject("ElevatorStop_" + (k + 1)).transform; root.SetParent(transform, false); root.position = st.pad; var f = st.look - st.pad; f.y = 0; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward; root.rotation = Quaternion.LookRotation(f);
            Box(root, new Vector3(0, 0.02f, 0), new Vector3(1.7f, 0.02f, 1.7f), Lit(new Color(0.2f, 0.9f, 1f), true), false, PrimitiveType.Cylinder);
            foreach (float sx in new[] { -1.05f, 1.05f }) Box(root, new Vector3(sx, 1.2f, -0.9f), new Vector3(0.14f, 2.4f, 0.14f), _steel, false); Box(root, new Vector3(0, 2.45f, -0.9f), new Vector3(2.24f, 0.22f, 0.16f), _steel, false);
            Label(root, new Vector3(0, 2.46f, -0.81f), Vector3.back, "ELEVATOR", 0.022f, new Color(0.1f, 0.95f, 1f));
            var cv = _g.WorldCanvas("VITA_ElevatorPanel_" + k, new Vector2(760, 250 + _stops.Count * 150), root.position + root.right * 1.25f + Vector3.up * 1.35f + f * 0.2f, -root.right + f * 0.35f); cv.AddComponent<Image>().color = new Color(0.03f, 0.06f, 0.1f, 0.96f);
            var title = _g.Label(cv.transform, 44, TextAnchor.UpperCenter, Color.white, new Vector2(20, 20)); title.text = "<b>ELEVATOR</b>\n<size=30><color=#9fd0ff>You are on " + st.name + "</color></size>";
            for (int j = _stops.Count - 1, row = 0; j >= 0; j--, row++) { int target = j; float y = (250 + _stops.Count * 150) * 0.5f - 190 - row * 150; _g.Btn(cv.transform, _stops[j].name, new Vector2(0, y), new Vector2(700, 130), j == k ? new Color(0.25f, 0.27f, 0.3f) : new Color(0.1f, 0.4f, 0.55f), () => Ride(target)); }
            st.panel = cv;
        }
        public static void Ride(int target) { if (_i == null || _i._riding || target < 0 || target >= _i._stops.Count) return; var head = VitaGame.Head; if (head == null) return; int here = _i.Nearest(head.position); if (here == target || (head.position - _i._stops[here].pad).magnitude > 4.5f) return; _i.StartCoroutine(_i.RideCo(here, target)); }
        int Nearest(Vector3 p) { int b = 0; float bd = float.MaxValue; for (int k = 0; k < _stops.Count; k++) { float d = (_stops[k].pad - p).sqrMagnitude; if (d < bd) { bd = d; b = k; } } return b; }
        IEnumerator RideCo(int from, int to)
        {
            _riding = true; VitaGame.Typing = true; var a = _stops[from]; var b = _stops[to];
            _g.TeleportTo(a.pad, a.look); yield return null;
            // the car closes around you
            var car = new GameObject("ElevatorCar").transform; car.position = a.pad; var f = a.look - a.pad; f.y = 0; f.Normalize(); car.rotation = Quaternion.LookRotation(f);
            Box(car, new Vector3(0, 1.3f, -1.1f), new Vector3(2.2f, 2.6f, 0.06f), _steel, false); Box(car, new Vector3(-1.1f, 1.3f, 0), new Vector3(0.06f, 2.6f, 2.2f), _steel, false); Box(car, new Vector3(1.1f, 1.3f, 0), new Vector3(0.06f, 2.6f, 2.2f), _steel, false); Box(car, new Vector3(0, 2.62f, 0), new Vector3(2.2f, 0.06f, 2.2f), _ceilM, false); Box(car, new Vector3(0, 2.57f, 0), new Vector3(1.2f, 0.03f, 1.2f), _lightM, false);
            var dl = Box(car, new Vector3(-1.65f, 1.3f, 1.1f), new Vector3(1.1f, 2.6f, 0.05f), _steel, false); var dr = Box(car, new Vector3(1.65f, 1.3f, 1.1f), new Vector3(1.1f, 2.6f, 0.05f), _steel, false);
            var lg = new GameObject("CarLight"); lg.transform.SetParent(car, false); lg.transform.localPosition = new Vector3(0, 2.2f, 0); var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 5f; li.intensity = 14f; li.shadows = LightShadows.None;
            var ind = Label(car, new Vector3(0, 2.15f, 1.06f), Vector3.back, (from + 1).ToString(), 0.05f, new Color(1f, 0.6f, 0.1f));
            VitaSfx.Play2D("hiss", 0.6f); for (float t = 0; t < 1f; t += Time.deltaTime / 0.9f) { float e = Mathf.SmoothStep(0, 1, t); dl.localPosition = new Vector3(-1.65f + 1.1f * e, 1.3f, 1.1f); dr.localPosition = new Vector3(1.65f - 1.1f * e, 1.3f, 1.1f); yield return null; }
            dl.localPosition = new Vector3(-0.55f, 1.3f, 1.1f); dr.localPosition = new Vector3(0.55f, 1.3f, 1.1f);
            // the ride: a hum, the number counting, and a gentle bob
            var hum = car.gameObject.AddComponent<AudioSource>(); hum.clip = VitaSfx.Get("engine"); hum.loop = true; hum.pitch = 0.55f; hum.volume = 0.5f; hum.spatialBlend = 0f; hum.Play(); int steps = Mathf.Abs(to - from), dir = to > from ? 1 : -1;
            for (int s = 1; s <= steps; s++) { for (float t = 0; t < 1.5f; t += Time.deltaTime) { hum.pitch = 0.55f + 0.12f * Mathf.Sin(t / 1.5f * Mathf.PI); yield return null; } ind.text = (dir > 0 ? "▲ " : "▼ ") + (from + 1 + s * dir); VitaSfx.Play2D("tick", 0.4f); }
            _g.TeleportTo(b.pad, b.look); yield return null; car.position = b.pad; var f2 = b.look - b.pad; f2.y = 0; f2.Normalize(); car.rotation = Quaternion.LookRotation(f2); ind.text = (to + 1).ToString();
            hum.Stop(); VitaSfx.Play2D("bell880", 0.7f); yield return new WaitForSeconds(0.35f); VitaSfx.Play2D("hiss", 0.6f);
            for (float t = 0; t < 1f; t += Time.deltaTime / 0.9f) { float e = Mathf.SmoothStep(0, 1, t); dl.localPosition = new Vector3(-0.55f - 1.1f * e, 1.3f, 1.1f); dr.localPosition = new Vector3(0.55f + 1.1f * e, 1.3f, 1.1f); yield return null; }
            Destroy(car.gameObject); VitaGame.Typing = false; _riding = false; VitaUi.Toast("<color=#9fd0ff><b>" + b.name + "</b></color>", 4f);
        }
        // ---- what each floor is for: three stations per floor. Read the case on the wall board, step on the glowing pad to check it off.
        float _padT; bool _padArmed;
        class Task { public Vector3 pos; public Renderer ring; public bool done; public int floor; }
        readonly List<Task> _tasks = new List<Task>(); Material _padM, _padDoneM, _boardM;
        static readonly string[] FloorJob = { "", "WARD ROUND: read each patient's vital signs", "SURGERY AND ICU: get clean, get ready, answer the alarm", "CHILDREN'S FLOOR: first aid for young patients" };
        static readonly string[][] Cases = {
            new string[0],
            new[] { "BED 1  |  STABLE\nHeart rate 78   Blood pressure 122/80\nOxygen 97%   Temperature 98.4 F\nAll four numbers are in the normal range.\nWhat to do: nothing new. Keep observing.",
                    "BED 2  |  FEVER\nHeart rate 112   Blood pressure 118/76\nOxygen 96%   Temperature 102.6 F\nHigh temperature and a fast heart rate.\nWhat to do: tell the nurse. This patient has a fever.",
                    "BED 3  |  LOW OXYGEN\nHeart rate 104   Blood pressure 130/84\nOxygen 88%   Temperature 98.9 F\nOxygen below 90% is an emergency.\nWhat to do: sit them upright and call the nurse now." },
            new[] { "STEP 1  |  CLEAN HANDS\nWash or sanitise your hands before you\ntouch any patient, and again afterwards.\nIt is the simplest way to stop infection.",
                    "STEP 2  |  PROTECT\nGloves on before you touch blood or wounds.\nMask and gown before you enter the\noperating room. Take them off at the door.",
                    "STEP 3  |  ICU ALARM\nHeart rate 38   Oxygen 91%\nA heart rate this slow with a sounding alarm\nis not yours to fix alone.\nWhat to do: call the rapid response team." },
            new[] { "CASE 1  |  NOSEBLEED\nSit the child down, leaning forward.\nPinch the soft part of the nose.\nDo not tilt the head back.",
                    "CASE 2  |  BEE STING\nScrape the stinger away, wash the skin\nand hold something cold on it.\nWatch for trouble breathing or swelling\nof the face: that needs 911.",
                    "CASE 3  |  ASTHMA\nKeep the child calm and sitting upright.\nHelp them use their own inhaler.\nIf it does not help, call 911." } };
        void Tasks(Transform root, float L, int k)
        {
            if (k < 1 || k >= Cases.Length) return; float hl = L * 0.5f, x0 = -hl + 3.6f, roomW = 5f; int n = Mathf.Max(1, Mathf.FloorToInt((L - 4.4f) / roomW));
            if (_padM == null) { _padM = Lit(new Color(1f, 0.78f, 0.2f), true); _padDoneM = Lit(new Color(0.25f, 0.95f, 0.45f), true); _boardM = Lit(new Color(0.05f, 0.09f, 0.16f), false, 0.3f); }
            Label(root, new Vector3(-hl + 0.2f, 1.75f, 0), Vector3.right, FloorJob[k] + "\nRead a board, then step on its yellow pad.", 0.012f, Color.white);
            for (int j = 0; j < 3; j++)
            {
                int i = Mathf.Clamp(1 + j * Mathf.Max(1, (n - 1) / 3), 1, Mathf.Max(1, n - 1)); float xa = x0 + i * roomW, side = (j % 2 == 0) ? 1f : -1f;
                var pad = Box(root, new Vector3(xa, 0.03f, 0), new Vector3(1.1f, 0.02f, 1.1f), _padM, false, PrimitiveType.Cylinder);
                Box(root, new Vector3(xa, 1.55f, side * (Hall - 0.09f)), new Vector3(2.3f, 1.25f, 0.04f), _boardM, false);
                Label(root, new Vector3(xa, 1.55f, side * (Hall - 0.12f)), new Vector3(0, 0, -side), Cases[k][j], 0.0075f, Color.white);
                _tasks.Add(new Task { pos = root.TransformPoint(new Vector3(xa, 0, 0)), ring = pad.GetComponent<Renderer>(), floor = k });
            }
        }
        public static int TaskCount { get { return _i ? _i._tasks.Count : 0; } } public static int TasksDone { get { int n = 0; if (_i) foreach (var t in _i._tasks) if (t.done) n++; return n; } }
        public static Vector3 TaskPos(int k) { return _i && k >= 0 && k < _i._tasks.Count ? _i._tasks[k].pos : Vector3.zero; }
        void TaskTick()
        {
            var head = VitaGame.Head; if (head == null || _tasks.Count == 0) return;
            foreach (var t in _tasks)
            {
                if (t.done) continue; var d = head.position - t.pos; if (d.y < -0.5f || d.y > 2.6f) continue; d.y = 0f; if (d.sqrMagnitude > 0.65f * 0.65f) continue;
                t.done = true; t.ring.sharedMaterial = _padDoneM; VitaSfx.Play2D("tick", 0.7f); int left = 0; foreach (var o in _tasks) if (o.floor == t.floor && !o.done) left++;
                if (left > 0) VitaUi.Toast("Checked. " + left + " more on this floor.", 3f);
                else { VitaUi.Toast(FloorNames[Mathf.Min(t.floor, FloorNames.Length - 1)] + " complete. +50 XP", 4.5f); VitaSfx.Win(); if (!VitaTour.Running && _g != null) _g.Award(50, "Floor complete"); }
                break;
            }
        }
        void Update()
        {
            TaskTick();
            // a hint the first time you stand by an elevator
            var head = VitaGame.Head; if (head == null || _stops.Count < 2 || _riding) return; _toastT -= Time.deltaTime; int k = Nearest(head.position);
            if ((head.position - _stops[k].pad).magnitude < 2.2f && _toastT <= 0f) { _toastT = 25f; VitaUi.Toast("<color=#9fd0ff><b>Elevator.</b></color>  Stand on the glowing pad for two seconds to go to the next floor, or pick a floor on the panel" + (_g.IsVr ? " (trigger)" : " (click, or Page Up / Page Down)") + ".", 6f); }
            {   // the easy way: stand on the pad and it takes you to the next floor (the top floor brings you back down). Step off and on again for another ride.
                var dp = head.position - _stops[k].pad; float dyp = dp.y; dp.y = 0f; bool on = dp.sqrMagnitude < 0.75f * 0.75f && dyp > -0.5f && dyp < 2.6f;
                if (!on) { _padArmed = true; _padT = 0f; }
                else if (_padArmed && !VitaGame.Busy && !VitaTour.Running)
                {
                    if (_padT == 0f) VitaUi.Toast("Elevator: going to " + _stops[(k + 1) % _stops.Count].name + ". Step off the pad to cancel.", 2.2f);
                    _padT += Time.deltaTime; if (_padT >= 2f) { _padArmed = false; _padT = 0f; Ride((k + 1) % _stops.Count); return; }
                }
            }
            var kb = Keyboard.current; if (kb != null && !VitaGame.Busy && !VitaTour.Running && (head.position - _stops[k].pad).magnitude < 3f) { if (kb.pageUpKey.wasPressedThisFrame) Ride(k + 1); else if (kb.pageDownKey.wasPressedThisFrame) Ride(k - 1); }
        }
    }
}
