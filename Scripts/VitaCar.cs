// One class per file so the saved scene keeps its link to this script (see AutoDoor.cs).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Vita
{
    // A parked car you can get into and drive (keyboard). [G] get in / out, WASD drive, Space brake.
    public class VitaCar : MonoBehaviour
    {
        public static VitaCar Current; public static readonly List<VitaCar> All = new List<VitaCar>();
        public Vector3 fwdLocal = Vector3.left; Rigidbody _rb; float _speed;
        void Awake() { _rb = GetComponent<Rigidbody>(); All.Add(this); }
        void OnDestroy() { All.Remove(this); }
        public Vector3 Fwd { get { var f = transform.TransformDirection(fwdLocal); f.y = 0; return f.normalized; } }
        public Vector3 Centre { get { var c = GetComponent<Collider>(); return c ? c.bounds.center : transform.position; } }

        public static string Tick(VitaPlayer p)
        {
            var kb = Keyboard.current; if (kb == null || p == null) return "";
            if (Current != null)
            {
                if (kb.gKey.wasPressedThisFrame) { Current.Exit(p); return ""; }
                Current.Drive(kb, p); return "Driving   [W][S] accelerate / reverse   [A][D] steer   [Space] brake   [F] flip direction   [G] get out";
            }
            VitaCar best = null; float bd = 3.6f;
            foreach (var c in All) { float d = (c.Centre - p.transform.position).magnitude; if (d < bd) { bd = d; best = c; } }
            if (best == null) return "";
            if (kb.gKey.wasPressedThisFrame) { best.Enter(p); return ""; }
            return "[G] drive this vehicle";
        }

        public void Enter(VitaPlayer p) { Current = this; _speed = 0; _rb.isKinematic = true; p.SetDriving(true); p.cam.transform.position = Centre - Fwd * 7.5f + Vector3.up * 3.2f; }

        public void Exit(VitaPlayer p)
        {
            Current = null; _speed = 0; var f = Fwd; var side = Vector3.Cross(Vector3.up, f); var c = Centre; var best = c + side * 2.3f;
            foreach (float sg in new[] { 1f, -1f, 1.6f, -1.6f }) { var cand = c + side * 2.3f * sg; if (!Physics.CheckSphere(cand + Vector3.up * 1.1f, 0.4f)) { best = cand; break; } }
            RaycastHit h; best.y = Physics.Raycast(best + Vector3.up * 3f, Vector3.down, out h, 12f) ? h.point.y : c.y - 0.7f;
            p.SetDriving(false); p.TeleportTo(best, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
        }

        // arcade driving without physics: the car slides along the ground, stops at walls and other cars, and never tips over
        void Drive(Keyboard kb, VitaPlayer p)
        {
            if (kb.fKey.wasPressedThisFrame) fwdLocal = -fwdLocal;
            float thr = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0), st = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), dt = Time.deltaTime;
            _speed = Mathf.MoveTowards(_speed, thr * (thr > 0 ? 15f : 6f), (thr != 0 ? 7f : 4f) * dt); if (kb.spaceKey.isPressed) _speed = Mathf.MoveTowards(_speed, 0, 24f * dt);
            if (Mathf.Abs(_speed) > 0.3f) transform.Rotate(Vector3.up, st * 60f * dt * Mathf.Clamp(_speed / 5f, -1f, 1f), Space.World);
            var col = GetComponent<Collider>(); var c = col.bounds.center; var dir = Fwd * Mathf.Sign(_speed); float reach = Mathf.Abs(_speed) * dt + 2.7f; bool blocked = false;
            if (Mathf.Abs(_speed) > 0.05f)
                foreach (var hit in Physics.SphereCastAll(c + Vector3.up * 0.2f, 0.7f, dir, reach)) { if (hit.collider == col || hit.normal.y > 0.6f || hit.collider.isTrigger) continue; blocked = true; break; }
            if (blocked) _speed = 0; else transform.position += Fwd * _speed * dt;
            float bottom = transform.position.y - col.bounds.min.y; float gy = float.NegativeInfinity;
            foreach (var hit in Physics.RaycastAll(c + Vector3.up * 2f, Vector3.down, 8f)) if (hit.collider != col && hit.point.y > gy && hit.normal.y > 0.5f) gy = hit.point.y;
            if (!float.IsNegativeInfinity(gy)) { var tp = transform.position; tp.y = Mathf.Lerp(tp.y, gy + bottom + 0.02f, Mathf.Clamp01(dt * 10f)); transform.position = tp; }
            c = col.bounds.center; var cam = p.cam.transform; var want = c - Fwd * 7.5f + Vector3.up * 3.2f;
            cam.position = Vector3.Lerp(cam.position, want, Mathf.Clamp01(dt * 6f)); cam.rotation = Quaternion.LookRotation(c + Vector3.up * 0.8f - cam.position);
        }
    }
}
