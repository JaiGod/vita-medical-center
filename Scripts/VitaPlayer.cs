// VITA Medical Center: the desktop player. Walking, looking, clicking to use things, and a safety net if the player ever falls out of the building.
using UnityEngine;
using UnityEngine.InputSystem;

namespace Vita
{
    // Mouse + keyboard player, used when no headset is running.
    // WASD move, mouse look, Shift run, LMB or E pick up / use / put back, hold F press on the wound, hold R twist the windlass, Esc free the mouse.
    [RequireComponent(typeof(CharacterController))]
    public class VitaPlayer : MonoBehaviour
    {
        public Camera cam; public VitaItem held;
        CharacterController _cc; float _yaw, _pitch, _vy;
        public bool Driving { get; private set; }
        public void SetDriving(bool on) { Driving = on; _cc.enabled = !on; if (!on) cam.transform.localPosition = new Vector3(0, 1.62f, 0); }
        public bool PressHeld { get; private set; }
        public bool TwistHeld { get; private set; }

        public static VitaPlayer Create(Vector3 pos, float yaw)
        {
            var go = new GameObject("VitaPlayer");
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.25f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.3f;
            var p = go.AddComponent<VitaPlayer>();
            var c = new GameObject("Camera"); c.tag = "MainCamera"; c.transform.SetParent(go.transform, false); c.transform.localPosition = new Vector3(0, 1.62f, 0);
            p.cam = c.AddComponent<Camera>(); p.cam.nearClipPlane = 0.05f; p.cam.farClipPlane = 1500f; p.cam.fieldOfView = 70f;
            c.AddComponent<AudioListener>();
            var ud = c.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); ud.renderPostProcessing = true; ud.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            p.TeleportTo(pos, yaw);
            return p;
        }

        void Awake() { _cc = GetComponent<CharacterController>(); }

        public void TeleportTo(Vector3 feet, float yaw)
        {
            if (_cc == null) _cc = GetComponent<CharacterController>();
            _cc.enabled = false; transform.position = feet + Vector3.up * 0.05f; _yaw = yaw; _pitch = 0; _cc.enabled = true; Seated = false; VitaSfx.Whoosh();
        }

        void Update()
        {
            var kb = Keyboard.current; var ms = Mouse.current; if (kb == null || ms == null) return;
            if (transform.position.y < -40f) { var home = GameObject.Find("SPAWN_Menu"); if (home) { TeleportTo(home.transform.position, 0f); _vy = 0; VitaUi.Toast("You left the map. Back to the training menu.", 3f); } }      // never fall forever
            if (VitaTour.Running) { transform.rotation = Quaternion.Euler(0, _yaw, 0); cam.transform.localRotation = Quaternion.Euler(_pitch, 0, 0); if (!Driving && _cc.enabled) { _vy = _cc.isGrounded ? -1f : _vy - 9.8f * Time.deltaTime; _cc.Move(Vector3.up * _vy * Time.deltaTime); } Hover = ""; return; }      // the self-test drives the player; stray keys must not
            if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (VitaGame.Busy) { Hover = ""; return; }
            if (Driving) { Hover = ""; return; }
            bool click = ms.leftButton.wasPressedThisFrame;
            if (click && Cursor.lockState != CursorLockMode.Locked) { Cursor.lockState = CursorLockMode.Locked; click = false; }
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                var d = ms.delta.ReadValue() * 0.08f * LookSpeed; _yaw += d.x; _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
            }
            transform.rotation = Quaternion.Euler(0, _yaw, 0); cam.transform.localRotation = Quaternion.Euler(_pitch, 0, 0);
            float x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), z = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
            var mv = (transform.right * x + transform.forward * z); if (mv.sqrMagnitude > 1) mv.Normalize();
            float sp = kb.leftShiftKey.isPressed ? 4.0f : 1.8f;
            if (Seated) mv = Vector3.zero; Speed01 = mv.magnitude * sp / 4f; Grounded = _cc.isGrounded;
            _vy = _cc.isGrounded ? (kb.spaceKey.wasPressedThisFrame && !Seated ? 4.4f : -1f) : _vy - 9.8f * Time.deltaTime;
            _cc.Move((mv * sp + Vector3.up * _vy) * Time.deltaTime);
            PressHeld = kb.fKey.isPressed; TwistHeld = kb.rKey.isPressed;
            if (ms.rightButton.wasPressedThisFrame && held != null) { Drop(); return; }
            if (click || kb.eKey.wasPressedThisFrame)
            {
                var ray = new Ray(cam.transform.position, cam.transform.forward);
                if (VitaGame.I != null && VitaGame.I.DesktopClick(ray, held)) { }
                else if (held == null) TryPick();
                else Drop();
            }
            if (held != null) { held.transform.position = Vector3.Lerp(held.transform.position, cam.transform.TransformPoint(0.30f, -0.22f, 0.62f), Mathf.Clamp01(Time.deltaTime * 18f)); held.transform.rotation = cam.transform.rotation * _heldRot; Hover = "Holding " + Nice(held) + "   [click] use it on the patient   [right-click] put it back"; }
            else { var a = Aimed(); Hover = a ? "[click] pick up " + Nice(a) : ""; }
        }

        public string Hover = ""; public static float LookSpeed = 1f; public bool Seated; public float Speed01 { get; private set; } public bool Grounded { get; private set; }
        Quaternion _heldRot; Vector3 _heldScale = Vector3.one;
        public void ReleaseHeld() { if (held != null) { held.transform.localScale = _heldScale; held = null; } }
        VitaItem Aimed()
        {
            var hits = Physics.SphereCastAll(new Ray(cam.transform.position, cam.transform.forward), 0.22f, 3.4f, ~0, QueryTriggerInteraction.Collide);
            VitaItem best = null; float bd = 99f;
            foreach (var h in hits)
            {
                var it = h.collider.GetComponentInParent<VitaItem>(); if (it == null || it.used) continue;
                float off = Vector3.Cross(cam.transform.forward, it.transform.position - cam.transform.position).magnitude;      // prefer the item nearest the centre dot
                if (off < bd) { bd = off; best = it; }
            }
            return best;
        }
        static string Nice(VitaItem it) { var n = it.name; int i = n.IndexOf('_', 5); return (i > 0 ? n.Substring(i + 1) : n).Replace('_', ' '); }

        void TryPick()
        {
            var best = Aimed(); if (best == null) return;
            held = best; best.held = true; var c = best.GetComponent<Collider>(); if (c) c.enabled = false;
            _heldRot = Quaternion.Inverse(cam.transform.rotation) * best.transform.rotation; _heldScale = best.transform.localScale;
            float big = 0.05f; foreach (var r in best.GetComponentsInChildren<Renderer>()) big = Mathf.Max(big, Mathf.Max(r.bounds.size.x, Mathf.Max(r.bounds.size.y, r.bounds.size.z)));
            best.transform.localScale = _heldScale * Mathf.Clamp(0.11f / big, 0.3f, 1f);      // big items shrink in the hand so they never block the view
            if (VitaGame.I) VitaGame.I.OnGrab(best);
            if (best.kind == "Gloves") Drop();          // gloves go on straight away; the box returns to the cart
        }

        public void Drop()
        {
            if (held == null) return;
            var it = held; ReleaseHeld(); it.held = false;
            var c = it.GetComponent<Collider>(); if (c) c.enabled = true;
            it.ReturnHome();
        }

        public void Look(Vector3 target)
        {
            var v = target - cam.transform.position; _yaw = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; _pitch = -Mathf.Asin(Mathf.Clamp(v.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0, _yaw, 0); cam.transform.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        // is the player "putting a hand" on this point? (hold F while looking at it from arm's reach)
        public bool AimNear(Vector3 p, float maxDeg = 9f, float maxDist = 1.7f)
        {
            var v = p - cam.transform.position;
            return v.magnitude < maxDist && Vector3.Angle(cam.transform.forward, v) < maxDeg;
        }
    }
}
