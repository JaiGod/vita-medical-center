// VITA Medical Center: the headset menu. One board for everything you need in VR, opened with B or by clicking the left thumbstick.
// It always appears in front of your face, is drawn on top of walls so nothing can hide it, and follows you if you turn away.
// Pages: HOME (where you are, what to do, your score), TELEPORT (jump to any floor, place or room), SETTINGS (sound, graphics, sky, weather), HELP (the buttons).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vita
{
    public class VitaVrMenu : MonoBehaviour
    {
        static VitaVrMenu _i; VitaGame _g; GameObject _cv; int _page, _room; Text _live; float _liveT;
        static readonly string[] Tabs = { "HOME", "TELEPORT", "SETTINGS", "HELP" };
        static readonly Color Blue = new Color(0.12f, 0.26f, 0.46f), Green = new Color(0.08f, 0.42f, 0.2f), Grey = new Color(0.26f, 0.28f, 0.32f), Gold = new Color(0.55f, 0.4f, 0.08f);

        public static bool IsOpen { get { return _i != null && _i._cv != null && _i._cv.activeSelf; } }
        public static void Toggle(VitaGame g)
        {
            if (_i == null) { _i = new GameObject("VITA_VrMenu").AddComponent<VitaVrMenu>(); _i._g = g; }
            if (_i._cv == null) { _i._cv = g.WorldCanvas("VITA_VrMenu_Canvas", new Vector2(1500, 1300), Vector3.zero, Vector3.forward); var bg = _i._cv.AddComponent<Image>(); bg.color = new Color(0.02f, 0.05f, 0.09f, 0.97f); bg.raycastTarget = false; VitaUi.OnTop(_i._cv); _i._cv.SetActive(false); }
            bool open = !_i._cv.activeSelf; _i._cv.SetActive(open); if (open) { _i.Place(); _i.Show(_i._page); VitaSfx.Play2D("tick", 0.5f); }
        }
        public static void Close() { if (_i != null && _i._cv != null) _i._cv.SetActive(false); }

        void Place()
        {
            var h = VitaGame.Head; if (h == null) return; var f = h.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = Vector3.forward; f.Normalize();
            _cv.transform.position = h.position + f * 1.15f - Vector3.up * 0.1f; _cv.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
        }
        void Clear() { for (int k = _cv.transform.childCount - 1; k >= 0; k--) Destroy(_cv.transform.GetChild(k).gameObject); _live = null; }
        void Btn(string label, float x, float y, float w, float h, Color c, Action a) { _g.Btn(_cv.transform, label, new Vector2(x, y), new Vector2(w, h), c, a); }
        Text Body(string s, int size, float top) { var t = _g.Label(_cv.transform, size, TextAnchor.UpperCenter, Color.white, new Vector2(60, top)); t.text = s; return t; }

        void Show(int page)
        {
            _page = Mathf.Clamp(page, 0, Tabs.Length - 1); Clear();
            for (int k = 0; k < Tabs.Length; k++) { int p = k; Btn(Tabs[k], -540 + k * 300, 560, 280, 110, k == _page ? Gold : Blue, () => Show(p)); }
            Btn("X", 660, 560, 110, 110, new Color(0.45f, 0.1f, 0.1f), Close);
            if (_page == 0) Home(); else if (_page == 1) Teleport(); else if (_page == 2) Settings(); else Help();
        }

        // ---------------------------------------------------------------- HOME: live information
        string Info()
        {
            var h = VitaGame.Head; string where = "the hospital"; if (h != null && VitaRooms.I != null) { foreach (var r in VitaRooms.I.rooms) if (Mathf.Abs(h.position.x - r.centre.x) < r.half.x && Mathf.Abs(h.position.z - r.centre.z) < r.half.z && Mathf.Abs(h.position.y - r.centre.y) < 3f) { where = r.n; break; } }
            if (h != null && VitaFloors.Count > 1) { for (int k = 1; k < VitaFloors.Count; k++) if (Mathf.Abs(h.position.y - 1.6f - VitaFloors.Pad(k).y) < 2.2f) where = "Level " + (k + 1); }
            string doing = _g.Running ? (_g.CurMode == Mode.Certification ? "CERTIFICATION: " : "TRAINING: ") + _g.CurScn : _g.CurMode == Mode.Menu ? "At the training menu. Pick an emergency to begin." : "Free roam. Open TELEPORT to go anywhere.";
            return "<size=40><color=#9fd0ff>You are in</color>  <b>" + where + "</b>\n<color=#9fd0ff>Right now</color>  " + doing + "\n<color=#9fd0ff>Score</color>  " + _g.Xp.ToString("N0") + " XP\n" +
                   "<color=#9fd0ff>Floor missions done</color>  " + VitaFloors.TasksDone + " of " + VitaFloors.TaskCount + "\n<color=#9fd0ff>Frame rate</color>  " + VitaQuality.Fps.ToString("0") + " fps   <color=#9fd0ff>Graphics</color>  " + VitaQuality.Name + "\n<color=#9fd0ff>Weather</color>  " + VitaWeather.ModeName + "   <color=#9fd0ff>Sky</color>  " + VitaPacks.SkyName + "</size>";
        }
        void Home()
        {
            _live = Body(Info(), 40, 190);
            Btn("WHAT DO I DO NEXT?", -360, -170, 680, 150, Green, () => { if (_g.Running && _g.CurMode == Mode.Training) _g.RepeatHint(); else VitaVoices.Assistant(_g.Running ? "assist_cert" : "assist_hello"); });
            Btn("TRAINING MENU", 360, -170, 680, 150, Green, () => { Close(); _g.ToMenu(); });
            Btn("MORE MODULES", -360, -340, 680, 150, Blue, () => { Close(); VitaDrills.Run(_g, -1, null); });
            Btn("MULTIPLAYER " + (VitaNet.On ? "ON" : "OFF"), 360, -340, 680, 150, Blue, () => { VitaNet.Toggle(); Show(0); });
            Btn("CLOSE", 0, -520, 520, 130, Grey, Close);
        }

        // ---------------------------------------------------------------- TELEPORT
        void Go(Vector3 feet, Vector3 look) { Close(); _g.TeleportTo(feet, look); }
        void Teleport()
        {
            Body("<size=40><color=#9fd0ff>Aim at a place and pull the trigger.</color></size>", 40, 190);
            Btn("TRAINING MENU", -480, 300, 440, 130, Green, () => { Close(); _g.ToMenu(); });
            Btn("MAIN LOBBY", 0, 300, 440, 130, Blue, () => { Vector3 p; if (VitaCrowd.TryMap(99f, 7.7f, out p)) Go(p, p + Vector3.forward * 3f); });
            Btn("FRONT ENTRANCE", 480, 300, 440, 130, Blue, () => { Vector3 p, q; if (VitaCrowd.TryMap(103.7f, -10f, out p) && VitaCrowd.TryMap(103.7f, 0f, out q)) Go(p, q); });
            for (int k = 0; k < Mathf.Min(4, VitaFloors.Count); k++) { int fl = k; Btn("LEVEL " + (k + 1), -540 + k * 360, 140, 330, 130, Blue, () => Go(VitaFloors.Pad(fl) + (VitaFloors.LookAt(fl) - VitaFloors.Pad(fl)).normalized * 2.5f, VitaFloors.LookAt(fl))); }
            Btn("PARK AND PORTALS", -360, -20, 680, 130, Blue, () => { Vector3 p, l; if (VitaPacks.PortalView(out p, out l)) Go(p, l); });
            Btn("TRAUMA BAY", 360, -20, 680, 130, Blue, () => { Vector3 p, q; if (VitaCrowd.TryMap(119.1f, 34.4f, out p) && VitaCrowd.TryMap(119.1f, 37f, out q)) Go(p, q); });
            int n = VitaRooms.I != null ? VitaRooms.I.rooms.Count : 0;
            if (n > 0)
            {
                _room = ((_room % n) + n) % n; Body("\n\n\n\n\n\n\n\n\n\n\n\n<size=42><color=#9fd0ff>Any room (" + (_room + 1) + " of " + n + ")</color>\n<b><color=#ffdd33>" + VitaRooms.I.rooms[_room].n + "</color></b></size>", 40, 190);
                Btn("< BACK", -480, -400, 400, 140, Blue, () => { _room--; Show(1); }); Btn("GO THERE", 0, -400, 460, 140, Green, () => { var r = VitaRooms.I.rooms[_room]; var p = VitaRooms.SafeSpot(r); Go(p, r.centre); }); Btn("NEXT >", 480, -400, 400, 140, Blue, () => { _room++; Show(1); });
            }
            Btn("CLOSE", 0, -560, 420, 100, Grey, Close);
        }

        // ---------------------------------------------------------------- SETTINGS
        void Row(string name, string value, float y, int row, bool two)
        {
            var t = _g.Label(_cv.transform, 40, TextAnchor.UpperLeft, Color.white, new Vector2(80, 650 - y - 28)); t.text = "<b>" + name + "</b>   <color=#ffdd33>" + value + "</color>";
            if (two) { Btn("-", 330, y, 170, 110, Blue, () => { VitaSettings.Adjust(row, -1); Show(2); }); Btn("+", 530, y, 170, 110, Blue, () => { VitaSettings.Adjust(row, 1); Show(2); }); }
            else Btn("CHANGE", 430, y, 370, 110, Blue, () => { VitaSettings.Adjust(row, 1); Show(2); });
        }
        void Settings()
        {
            Row("Sound", VitaSettings.MasterPct + " %", 400, 0, true); Row("Music", VitaSettings.MusicPct + " %", 270, 1, true);
            Row("Graphics quality", VitaQuality.Name, 140, 4, false); Row("Weather", VitaWeather.ModeName, 10, 3, false); Row("Sky", VitaPacks.SkyName, -120, 5, false);
            Row("Multiplayer (same network)", VitaNet.On ? "On" : "Off", -250, 7, false);
            Row("Hallway lights", VitaLights.LevelName, -380, 8, true);
            Body("\n\n\n\n\n\n\n\n\n\n\n\n\n\n\n\n\n\n\n<size=32><color=#9fd0ff>Low graphics hides decorative effects for the smoothest picture in the headset.</color></size>", 32, 190);
            Btn("CLOSE", 0, -540, 520, 120, Grey, Close);
        }

        // ---------------------------------------------------------------- HELP
        void Help()
        {
            Body("<size=40><b>YOUR CONTROLLER BUTTONS</b>\n\n<color=#9fd0ff>Right trigger</color>   press a button, use a tool\n<color=#9fd0ff>Grip</color>   pick up and hold\n<color=#9fd0ff>Left stick</color>   walk     <color=#9fd0ff>Right stick</color>   turn\n" +
                 "<color=#9fd0ff>B, or click the left stick</color>   open and close this menu\n<color=#9fd0ff>Y or the menu button</color>   back to the training menu\n\n<b>GETTING AROUND</b>\nTELEPORT jumps to any floor, place or room.\nAt an elevator, stand on the glowing pad for two seconds.\nIn the park, walk into a stone portal.\n\n<b>UPSTAIRS</b>\nRead a board on the wall, then stand on its yellow pad.</size>", 40, 190);
            Btn("CLOSE", 0, -540, 520, 120, Grey, Close);
        }

        void Update()
        {
            if (_cv == null || !_cv.activeSelf) return; var h = VitaGame.Head; if (h == null) return;
            var to = _cv.transform.position - h.position; var hf = h.forward; hf.y = 0f; var tf = to; tf.y = 0f;
            if (to.magnitude > 2.4f || (hf.sqrMagnitude > 0.01f && tf.sqrMagnitude > 0.01f && Vector3.Angle(hf, tf) > 65f)) Place();      // never lost behind you or left behind
            _liveT -= Time.unscaledDeltaTime; if (_live != null && _liveT <= 0f) { _liveT = 0.5f; _live.text = Info(); }
        }
    }
}
