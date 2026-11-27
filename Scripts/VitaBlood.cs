// VITA Medical Center: the bleeding wound. Blood flow, the pool that grows, and how pressure and the tourniquet slow and stop it.
using UnityEngine;

namespace Vita
{
    // Bleeding you can read: a wet stain soaking the trouser leg, blood pulsing out with each heartbeat,
    // and a pool spreading on the mattress as the estimated blood loss rises. Everything is generated in code.
    public class VitaBlood : MonoBehaviour
    {
        Transform _stain, _pool; ParticleSystem _ps; Material _stainMat; float _beat; Vector3 _wound, _axis, _side;

        public static VitaBlood Create(Transform wound, Transform tq, Transform bayRoot)
        {
            var go = new GameObject("Blood_" + bayRoot.name); var b = go.AddComponent<VitaBlood>();
            b._wound = wound.position; var a = tq.position - wound.position; a.y = 0; b._axis = a.normalized;
            var centre = bayRoot.position + b._axis * Vector3.Dot(wound.position - bayRoot.position, b._axis);
            var s = wound.position - centre; s.y = 0; b._side = s.sqrMagnitude > 1e-5f ? s.normalized : Vector3.Cross(Vector3.up, b._axis);
            b.Build(); b.Show(false); return b;
        }

        static Material Lit(Color c, float smooth, Texture2D tex, bool transparent)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (tex) m.SetTexture("_BaseMap", tex);
            if (transparent)
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetOverrideTag("RenderType", "Transparent"); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            }
            return m;
        }

        // irregular soaked patch with runs of blood down both sides of the leg (u = around the leg, v = along it)
        static Texture2D StainTexture()
        {
            int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, true); var px = new Color[n * n]; var rnd = new System.Random(11);
            float[] dripV = new float[7], dripLen = new float[7], dripW = new float[7];
            for (int i = 0; i < 7; i++) { dripV[i] = 0.34f + 0.05f * i + (float)rnd.NextDouble() * 0.03f; dripLen[i] = 0.22f + (float)rnd.NextDouble() * 0.26f; dripW[i] = 0.012f + (float)rnd.NextDouble() * 0.014f; }
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n, du = (u - 0.5f) * 1.9f, dv = (v - 0.5f) * 1.25f;
                    float r = Mathf.Sqrt(du * du + dv * dv) + (Mathf.PerlinNoise(u * 9f, v * 9f) - 0.5f) * 0.16f + (Mathf.PerlinNoise(u * 31f, v * 31f) - 0.5f) * 0.05f;
                    float al = Mathf.SmoothStep(0.30f, 0.20f, r);
                    for (int i = 0; i < 7; i++)
                    {
                        float side = Mathf.Abs(u - 0.5f); float w = dripW[i] * (1f - side / (dripLen[i] + 0.08f)) + (Mathf.PerlinNoise(u * 20f, i * 3.1f) - 0.5f) * 0.01f;
                        if (side < dripLen[i] + 0.06f && w > 0) al = Mathf.Max(al, Mathf.SmoothStep(w, w * 0.4f, Mathf.Abs(v - dripV[i] - Mathf.Sin(u * 14f + i) * 0.012f)));
                    }
                    float dark = 0.55f + 0.45f * Mathf.PerlinNoise(u * 6f + 3f, v * 6f) - 0.25f * Mathf.SmoothStep(0.16f, 0.0f, r);
                    px[y * n + x] = new Color(0.36f * dark, 0.012f * dark, 0.012f * dark, al * 0.96f);
                }
            t.SetPixels(px); t.Apply(true); t.wrapMode = TextureWrapMode.Clamp; return t;
        }

        void Build()
        {
            // stain: a curved patch wrapped over the top of the thigh
            const float R = 0.092f; int nu = 28, nv = 14; var vs = new Vector3[(nu + 1) * (nv + 1)]; var uv = new Vector2[vs.Length]; var tr = new int[nu * nv * 6]; int k = 0;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv, th = (u - 0.5f) * 2f * 112f * Mathf.Deg2Rad;
                    vs[j * (nu + 1) + i] = _axis * ((v - 0.5f) * 0.26f) + (Vector3.up * Mathf.Cos(th) + _side * Mathf.Sin(th)) * R; uv[j * (nu + 1) + i] = new Vector2(u, v);
                }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                { int a = j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1; tr[k++] = a; tr[k++] = c; tr[k++] = b; tr[k++] = b; tr[k++] = c; tr[k++] = d; }
            var me = new Mesh { vertices = vs, uv = uv, triangles = tr }; me.RecalculateNormals(); me.RecalculateBounds();
            var sg = new GameObject("Stain"); sg.transform.SetParent(transform, false); sg.transform.position = _wound - Vector3.up * (R - 0.004f);
            sg.AddComponent<MeshFilter>().sharedMesh = me; var mr = sg.AddComponent<MeshRenderer>(); _stainMat = Lit(Color.white, 0.82f, StainTexture(), true); _stainMat.SetFloat("_Cull", 0); mr.sharedMaterial = _stainMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _stain = sg.transform;
            // pool: irregular puddle on the mattress beside the leg
            int seg = 40; var pv = new Vector3[seg + 1]; var pt = new int[seg * 3]; pv[0] = Vector3.zero;
            for (int i = 0; i < seg; i++) { float an = i / (float)seg * Mathf.PI * 2f; float rr = 0.5f * (0.72f + 0.42f * Mathf.PerlinNoise(Mathf.Cos(an) * 1.3f + 5f, Mathf.Sin(an) * 1.3f + 5f)); pv[i + 1] = new Vector3(Mathf.Cos(an) * rr, 0, Mathf.Sin(an) * rr); }
            for (int i = 0; i < seg; i++) { pt[i * 3] = 0; pt[i * 3 + 1] = 1 + (i + 1) % seg; pt[i * 3 + 2] = 1 + i; }
            var pm = new Mesh { vertices = pv, triangles = pt }; pm.RecalculateNormals(); pm.RecalculateBounds();
            var pg = new GameObject("Pool"); pg.transform.SetParent(transform, false); pg.transform.position = _wound + _side * 0.13f - _axis * 0.04f - Vector3.up * 0.152f;
            pg.AddComponent<MeshFilter>().sharedMesh = pm; var pr = pg.AddComponent<MeshRenderer>(); pr.sharedMaterial = Lit(new Color(0.20f, 0.004f, 0.006f), 0.93f, null, false); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _pool = pg.transform;
            // pulsing bleed
            var go = new GameObject("Spurt"); go.transform.SetParent(transform, false); go.transform.position = _wound + Vector3.up * 0.004f; go.transform.rotation = Quaternion.LookRotation((Vector3.up + _side * 0.9f).normalized);
            _ps = go.AddComponent<ParticleSystem>(); _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main; main.loop = true; main.playOnAwake = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.012f); main.startColor = new Color(0.42f, 0.01f, 0.01f, 1f); main.gravityModifier = 1.3f; main.maxParticles = 300; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _ps.emission; em.rateOverTime = 0f; var sh = _ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 0.006f;
            var rr2 = go.GetComponent<ParticleSystemRenderer>(); var psh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var pmx = new Material(psh); if (pmx.HasProperty("_BaseColor")) pmx.SetColor("_BaseColor", new Color(0.42f, 0.01f, 0.01f, 1f)); rr2.sharedMaterial = pmx;
        }

        public void Show(bool on) { _stain.gameObject.SetActive(on); _pool.gameObject.SetActive(on); if (!on && _ps) _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); if (on) Set(0, 1, 80); }

        // loss in mL, rate 0..1 (1 = uncontrolled), heart rate in beats per minute
        public void Set(float loss, float rate, float hr)
        {
            float g = Mathf.Clamp01(loss / 900f);
            _stainMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, Mathf.Lerp(0.78f, 1f, g)));
            _pool.localScale = Vector3.one * Mathf.Lerp(0.02f, 0.46f, Mathf.Clamp01(loss / 1600f));
            _beat -= Time.deltaTime;
            if (rate > 0.03f && _beat <= 0f) { _beat = 60f / Mathf.Max(40f, hr); if (!_ps.isPlaying) _ps.Play(); _ps.Emit(Mathf.RoundToInt(Mathf.Lerp(3f, 26f, rate))); }
        }
    }
}
