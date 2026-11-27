// One class per file: Unity can only keep a saved link to a component whose file has the same name as the class.
// (AutoDoor used to live inside VitaItem.cs, and the saved scene lost almost every door script because of it.)
using UnityEngine;

namespace Vita
{
    // Doors open when the player walks up. Sliding leaves move sideways, swing leaves turn on the hinge (object origin).
    public class AutoDoor : MonoBehaviour
    {
        [System.NonSerialized] public bool locked; [System.NonSerialized] public string lockedBy = ""; bool _lockChecked; public bool slide; public Vector3 axisLocal = Vector3.right; public float width = 1f; public float sign = 1f;
        float _t, _lastTarget, _prevT; Bounds _bounds; Vector3 _w0, _wd; Vector3 _p0, _dirParent, _center; Quaternion _r0; Vector3 _upLocal; Collider _col;

        void Start()
        {
            _p0 = transform.localPosition; _r0 = transform.localRotation;
            var r = GetComponent<Renderer>(); _center = r ? r.bounds.center : transform.position; _bounds = r ? r.bounds : new Bounds(transform.position, Vector3.one);
            // wide glazed leaves and the entrance doors slide; ordinary room doors swing
            if (width >= 1.25f || name.StartsWith("DOOR_Ext")) slide = true;
            if (name.StartsWith("DOOR_Ext") && (name.EndsWith("_L") || name.EndsWith("_R")))
            {   // the two entrance leaves must slide apart, away from each other
                var other = GameObject.Find(name.Substring(0, name.Length - 1) + (name.EndsWith("_L") ? "R" : "L")); var orr = other ? other.GetComponent<Renderer>() : null;
                if (orr) sign = Vector3.Dot(_center - orr.bounds.center, transform.TransformDirection(axisLocal)) >= 0f ? 1f : -1f;
            }
            var wd = transform.TransformDirection(axisLocal).normalized * sign;
            _dirParent = transform.parent ? transform.parent.InverseTransformDirection(wd) : wd; _w0 = transform.position; _wd = wd;
            _upLocal = transform.InverseTransformDirection(Vector3.up);
            _col = GetComponent<Collider>();
        }

        public Vector3 Centre { get { return _center; } } public Bounds Closed { get { return _bounds; } } public float Open { get { return _t; } } public float Moved { get { return (transform.position - _w0).magnitude; } }
        // distance to the nearest part of the closed door, so wide doors open from either end
        bool Near(Vector3 p) { var q = _bounds.ClosestPoint(new Vector3(p.x, _bounds.center.y, p.z)); float dx = q.x - p.x, dz = q.z - p.z; return dx * dx + dz * dz < 2.4f * 2.4f; }

        void Update()
        {
            if (!_lockChecked && Time.timeSinceLevelLoad > 2.5f)
            {   // A door with fixed equipment right behind it (a bed headwall, a cabinet) stays shut: opening it would only show a dead end. Checked once the scene has settled.
                _lockChecked = true; var n = _bounds.size.x < _bounds.size.z ? Vector3.right : Vector3.forward; var a0 = new Vector3(_bounds.center.x, _bounds.min.y, _bounds.center.z) - n;
                foreach (var bh in Physics.CapsuleCastAll(a0 + Vector3.up * 0.45f, a0 + Vector3.up * 1.5f, 0.22f, n, 2f, ~0, QueryTriggerInteraction.Ignore))
                { var hc = bh.collider; if (bh.distance <= 0f || bh.normal.y > 0.6f || hc.attachedRigidbody || !hc.name.StartsWith("EQ_") || hc.GetComponent<AutoDoor>()) continue; locked = true; lockedBy = hc.name; break; }
            }
            if (locked) return;
            var h = VitaGame.Head; if (h == null) return;
            float target = Near(h.position) ? 1f : 0f; var desk = VitaGame.I ? VitaGame.I.Desk : null; if (target < 1f && desk && Near(desk.transform.position)) target = 1f;      // the body counts too (third-person view)
            if (target < 1f) foreach (var mv in VitaCrowd.Movers) { if (mv == null) continue; float mx = mv.position.x - _center.x, mz = mv.position.z - _center.z; if (mx * mx + mz * mz < 2.9f) { target = 1f; break; } }
            if (target != _lastTarget) { _lastTarget = target; if (Time.timeSinceLevelLoad > 1.5f) VitaSfx.Door(_center, slide, target > 0.5f); }
            _t = Mathf.MoveTowards(_t, target, Time.deltaTime * 1.6f);
            float e = Mathf.SmoothStep(0, 1, _t);
            if (slide) transform.position = _w0 + _wd * (width * 0.94f * e);      // moved in world space, so it works whatever scale the imported model uses
            else transform.localRotation = _r0 * Quaternion.AngleAxis(88f * e * sign, _upLocal);
            if (_col) _col.enabled = _t < 0.05f;
            if (_t <= 0f && _prevT > 0f && Time.timeSinceLevelLoad > 1.5f) VitaSfx.DoorShut(_center, slide); _prevT = _t;
        }
    }
}
