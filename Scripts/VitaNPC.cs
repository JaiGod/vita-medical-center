// VITA Medical Center: one person in the hospital. Patients, staff and visitors: how they stand, lie, breathe, show distress and speak.
using UnityEngine;

namespace Vita
{
    // A rigged person (MakeHuman / MPFB model, Mixamo-style bone names, Humanoid avatar). The resting pose is baked in Blender.
    // This script places the person and animates the skeleton every frame: breathing, weight shift, talking gestures, looking at the
    // player, and the patient behaviours the scenarios drive (pain, struggling to breathe, choking, relief).
    public class VitaNPC : MonoBehaviour
    {
        public bool lying, talk; public Vector3 standPos, lookAt;          // standing
        public Vector3 hipsTarget, torsoDir, faceDir, legDir;              // lying
        public int act;                                                    // 0 calm, 1 bleeding, 2 anaphylaxis, 3 choking
        public float distress;                                             // 0..1, set by the game
        Transform _hips, _sp0, _sp1, _sp2, _neck, _head, _la, _lfa, _lh, _ra, _rfa, _rh, _lul, _rul, _lf, _rf, _lt;
        Transform[] _bones; Quaternion[] _rest; float _seed, _look, _phase, _impulse, _d; Vector3 _fwd; bool _ok;

        Transform B(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith(":" + n) || t.name == n) return t; return null; }
        public Vector3 Chest { get { return _sp2 ? _sp2.position : transform.position + Vector3.up * 1.3f; } }
        public Vector3 Belly { get { return _sp0 ? _sp0.position + Vector3.up * 0.04f : transform.position + Vector3.up * 1.05f; } }
        public void Hit() { _impulse = 1f; }
        // turn on the spot to face someone (used while talking)
        public void Face(Vector3 target)
        {
            if (lying || !_ok) return; var want = target - standPos; want.y = 0; if (want.sqrMagnitude < 0.01f) return; var cur = _fwd; cur.y = 0; if (cur.sqrMagnitude < 1e-4f) return;
            float a = Vector3.SignedAngle(cur, want, Vector3.up), step = Mathf.Clamp(a, -140f * Time.deltaTime, 140f * Time.deltaTime);
            transform.RotateAround(standPos, Vector3.up, step); _fwd = Quaternion.AngleAxis(step, Vector3.up) * cur;
        }

        void Start()
        {
            _hips = B("Hips"); _sp0 = B("Spine"); _sp1 = B("Spine1"); _sp2 = B("Spine2"); _neck = B("Neck"); _head = B("Head");
            _la = B("LeftArm"); _lfa = B("LeftForeArm"); _lh = B("LeftHand"); _ra = B("RightArm"); _rfa = B("RightForeArm"); _rh = B("RightHand");
            _lul = B("LeftUpLeg"); _rul = B("RightUpLeg"); _lf = B("LeftFoot"); _rf = B("RightFoot"); _lt = B("LeftToeBase");
            if (_hips == null || _la == null || _lf == null || _lt == null || _head == null) { enabled = false; return; }
            var an = GetComponent<Animator>(); if (an) an.enabled = false;      // no Animator Controller yet: this script drives the bones
            _seed = Random.value * 10f;
            var f = _lt.position - _lf.position; f.y = 0; var fwd = f.sqrMagnitude > 1e-6f ? f.normalized : transform.forward;
            if (lying)
            {
                var r = Quaternion.LookRotation(faceDir, torsoDir) * Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up));
                transform.rotation = r * transform.rotation; transform.position += hipsTarget - _hips.position; _fwd = faceDir;
            }
            else
            {
                var want = lookAt - standPos; want.y = 0; want.Normalize();
                transform.rotation = Quaternion.FromToRotation(fwd, want) * transform.rotation;
                var p = transform.position; var d = standPos - _hips.position; transform.position = new Vector3(p.x + d.x, p.y, p.z + d.z);
                float low = Mathf.Min(_lf.position.y, _rf.position.y); transform.position += Vector3.up * (standPos.y + 0.075f - low); _fwd = want;
            }
            _bones = new[] { _sp0, _sp1, _sp2, _neck, _head, _la, _lfa, _ra, _rfa, _lul, _rul };
            _rest = new Quaternion[_bones.Length]; for (int i = 0; i < _bones.Length; i++) _rest[i] = _bones[i] ? _bones[i].localRotation : Quaternion.identity;
            _ok = true;
        }

        // rotate a bone so that direction "from" turns toward "to" by deg degrees
        static void Tilt(Transform b, Vector3 from, Vector3 to, float deg) { if (b) { var ax = Vector3.Cross(from, to); if (ax.sqrMagnitude > 1e-8f) b.rotation = Quaternion.AngleAxis(deg, ax.normalized) * b.rotation; } }
        static void Aim(Transform bone, Transform child, Vector3 dir, float w) { if (bone && child && w > 0.001f) bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(child.position - bone.position, dir), w) * bone.rotation; }

        void HandsToThroat(Vector3 up, Vector3 fwd, Vector3 right, float w)
        {
            foreach (var a in new[] { new[] { _la, _lfa, _lh }, new[] { _ra, _rfa, _rh } })
            {
                if (a[0] == null || a[1] == null || a[2] == null) continue;
                var o = right * Mathf.Sign(Vector3.Dot(a[0].position - _hips.position, right));
                Aim(a[0], a[1], (fwd * 0.75f - up * 0.55f + o * 0.35f).normalized, w);
                var throat = _head.position - up * 0.12f + fwd * 0.09f + o * 0.03f; Aim(a[1], a[2], (throat - a[1].position).normalized, w);
            }
        }

        void LateUpdate()
        {
            if (!_ok) return;
            for (int i = 0; i < _bones.Length; i++) if (_bones[i]) _bones[i].localRotation = _rest[i];
            float dt = Time.deltaTime, t = Time.time + _seed; _d = Mathf.MoveTowards(_d, Mathf.Clamp01(distress), dt * 0.6f); _impulse = Mathf.MoveTowards(_impulse, 0f, dt * 2.2f);
            Vector3 up = lying ? torsoDir : Vector3.up, fwd = _fwd, right = Vector3.Cross(up, fwd).normalized;
            _phase += dt * Mathf.PI * 2f * Mathf.Lerp(0.24f, 0.85f, _d); float br = Mathf.Sin(_phase);
            Tilt(_sp2, up, -fwd, br * Mathf.Lerp(1.3f, 4.5f, _d)); Tilt(_sp1, up, -fwd, br * 0.6f);                       // breathing
            if (!lying)
            {
                Tilt(_sp0, up, right, Mathf.Sin(t * 0.45f) * 1.3f);                                                              // weight shift
                Tilt(_la, -up, fwd, Mathf.Sin(t * 0.6f) * 2.5f); Tilt(_ra, -up, fwd, -Mathf.Sin(t * 0.6f) * 2.5f);
                if (talk && act == 0)
                {
                    float g = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, Mathf.Sin(t * 0.8f))), g2 = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, Mathf.Sin(t * 0.8f + 2.4f)));
                    Tilt(_ra, -up, fwd, g * 14f); Tilt(_rfa, -up, fwd, g * (62f + Mathf.Sin(t * 5f) * 8f)); Tilt(_la, -up, fwd, g2 * 10f); Tilt(_lfa, -up, fwd, g2 * 48f);
                    Tilt(_head, up, fwd, Mathf.Sin(t * 2.1f) * 3f);
                }
                if (act == 3)
                {
                    HandsToThroat(up, fwd, right, _d);
                    Tilt(_sp0, up, fwd, 14f * _d + 30f * _impulse + Mathf.Sin(t * 6f) * 2f * _d); Tilt(_sp1, up, fwd, 8f * _d + 14f * _impulse); Tilt(_head, up, fwd, 10f * _d);
                }
                if (VitaGame.Head)
                {
                    var to = VitaGame.Head.position - _head.position; var flat = to; flat.y = 0;
                    bool see = act == 0 && to.magnitude < 5f && Vector3.Angle(fwd, flat) < 70f;
                    _look = Mathf.MoveTowards(_look, see ? 1f : 0f, dt * 1.5f);
                    if (_look > 0.001f) _head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fwd, to.normalized), _look * 0.7f) * _head.rotation;
                }
                return;
            }
            if (act == 1)
            {
                if (_head) _head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.15f) * 24f * _d, up) * _head.rotation;                // head rolls in pain
                Tilt(_ra, -up, fwd, (0.5f + 0.5f * Mathf.Sin(t * 0.9f)) * 22f * _d); Tilt(_rfa, -up, fwd, (0.5f + 0.5f * Mathf.Sin(t * 0.9f + 1f)) * 40f * _d);
                Tilt(_rul, -up, fwd, Mathf.Sin(t * 9f) * 1.2f * _d);
            }
            else if (act == 2)
            {
                HandsToThroat(up, fwd, right, Mathf.SmoothStep(0f, 1f, _d));
                Tilt(_head, up, -fwd, 9f * _d); if (_head) _head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 1.6f) * 10f * _d, up) * _head.rotation;
            }
        }
    }
}
