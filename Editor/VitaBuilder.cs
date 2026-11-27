// Builds the VITA Medical Center VR scene from the Blender export. Menu: VITA > Build scene. Also run from the command line (-executeMethod Vita.EditorTools.VitaBuilder.Batch).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.AI.Navigation;

namespace Vita.EditorTools
{
    [Serializable] class Meta { public string[] text; }

    public static class VitaBuilder
    {
        const string Model = "Assets/VITA/Models/VITA_L1.fbx", ScenePath = "Assets/VITA/Scenes/VITA_Hospital.unity";
        static void Log(string m) { Debug.Log("[VITA] " + m); Directory.CreateDirectory("Logs"); File.AppendAllText("Logs/vita_build.txt", DateTime.Now.ToString("HH:mm:ss ") + m + "\n"); }

        public static void Batch()
        {
            try { Build(); Log("DONE"); EditorApplication.Exit(0); }
            catch (Exception e) { Log("FAILED " + e); EditorApplication.Exit(1); }
        }

        // Play is requested through SessionState so the request survives the script reload Unity does at start-up (a delayCall is lost in that reload).
        public static void PlayTest() { EditorSceneManager.OpenScene(ScenePath); SessionState.SetBool("vita_play", true); ArmPlay(); }
        [InitializeOnLoadMethod] static void ArmPlay() { if (!SessionState.GetBool("vita_play", false)) return; EditorApplication.update -= TryPlay; EditorApplication.update += TryPlay; }
        static void TryPlay()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) { SessionState.SetBool("vita_play", false); EditorApplication.update -= TryPlay; return; }
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("VITA/Build scene")]
        public static void Build()
        {
            ConfigureURP();
            PlayerSettings.productName = "VITA Medical Center VR"; PlayerSettings.companyName = "JaKing"; PlayerSettings.colorSpace = ColorSpace.Linear;
            var mi = AssetImporter.GetAtPath(Model) as ModelImporter;
            if (mi == null) throw new Exception("model not found: " + Model);
            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.bakeAxisConversion = true; mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.External; mi.materialName = ModelImporterMaterialName.BasedOnMaterialName; mi.materialSearch = ModelImporterMaterialSearch.Local;
            mi.indexFormat = ModelImporterIndexFormat.Auto; mi.SaveAndReimport();
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/VITA/People" }))
            {
                var pi = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) as ModelImporter; if (pi == null) continue;
                pi.importCameras = false; pi.importLights = false; pi.importAnimation = false; pi.animationType = ModelImporterAnimationType.Human;
                pi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; pi.materialLocation = ModelImporterMaterialLocation.External;
                pi.materialName = ModelImporterMaterialName.BasedOnMaterialName; pi.materialSearch = ModelImporterMaterialSearch.Local; pi.SaveAndReimport();
            }
            var wi = AssetImporter.GetAtPath("Assets/VITA/Models/VITA_World.fbx") as ModelImporter;
            if (wi != null)
            {
                wi.importCameras = false; wi.importLights = false; wi.importAnimation = false; wi.bakeAxisConversion = true; wi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                wi.materialLocation = ModelImporterMaterialLocation.External; wi.materialName = ModelImporterMaterialName.BasedOnMaterialName; wi.materialSearch = ModelImporterMaterialSearch.Local; wi.SaveAndReimport();
            }
            FixMaterials();
            BuildScene();
        }

        static void ConfigureURP()
        {
            Directory.CreateDirectory("Assets/VITA/Settings");
            var asset = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/VITA/Settings" }).Select(g => AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(a => a != null);
            if (asset == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, "Assets/VITA/Settings/VITA_URP_Renderer.asset");
                asset = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(asset, "Assets/VITA/Settings/VITA_URP.asset");
            }
            foreach (var g in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/VITA/Settings" }))
            {
                var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g))); var rm = so.FindProperty("m_RenderingMode");
                if (rm != null) { rm.intValue = 2; so.ApplyModifiedProperties(); }     // Forward+ : many ceiling lights
            }
            asset.msaaSampleCount = 4; asset.shadowDistance = 40f; EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            QualitySettings.SetQualityLevel(cur, false); AssetDatabase.SaveAssets(); Log("URP assigned: " + AssetDatabase.GetAssetPath(asset));
        }

        static void FixMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit"); int n = 0, em = 0, gl = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/VITA/Models", "Assets/VITA/People" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m == null) continue; n++;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.grey);
                if (m.shader != lit && lit != null) { m.shader = lit; m.SetColor("_BaseColor", c); }
                string nm = m.name;
                if (nm.Contains("Lit_") || nm.Contains("Light_Panel") || nm.Contains("LED") || nm.Contains("Sign_Text") || nm.Contains("Target_Site"))
                {
                    float k = nm.Contains("Light_Panel") || nm.Contains("LED") ? 2.5f : 1.6f;
                    m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * k); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; em++;
                }
                if (nm.Contains("Glass"))
                {
                    m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetOverrideTag("RenderType", "Transparent");
                    m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.22f)); m.SetFloat("_Smoothness", 0.95f); gl++;
                }
                if (AssetDatabase.GetAssetPath(m).Contains("/People/"))
                {
                    m.SetFloat("_Smoothness", 0.25f);
                    string l = nm.ToLowerInvariant();
                    if (l.Contains("eyebrow") || l.Contains("eyelash") || l.Contains("afro") || l.Contains("bob0") || l.Contains("braid") || l.Contains("long0") || l.Contains("ponytail") || l.Contains("short0"))
                    { m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cutoff", 0.35f); m.SetFloat("_Cull", 0); m.renderQueue = 2450; m.SetOverrideTag("RenderType", "TransparentCutout"); }
                }
                EditorUtility.SetDirty(m);
            }
            // tiled floors and wall panels: the level has UVs in metres, so the tiling value is 1 / (metres per texture repeat)
            int tiled = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/VITA/Textures" }))
            {
                var tp = AssetDatabase.GUIDToAssetPath(g); var ti = AssetImporter.GetAtPath(tp) as TextureImporter; if (ti == null) continue; bool nrm = tp.EndsWith("_N.png"); var want = nrm ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != want || ti.anisoLevel != 8 || ti.wrapMode != TextureWrapMode.Repeat) { ti.textureType = want; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.mipmapEnabled = true; ti.sRGBTexture = !nrm; ti.SaveAndReimport(); }
            }
            string[] key = { "Floor_Vinyl", "Floor_Terrazzo", "Floor_Tile", "Floor_Carpet", "M_Int_Wall" }; string[] tex = { "T_Floor_Vinyl", "T_Floor_Terrazzo", "T_Floor_Ceramic", "T_Floor_Carpet", "T_Wall_Panel" };
            Vector2[] scl = { new Vector2(1 / 1.2f, 1 / 1.2f), new Vector2(1 / 2.4f, 1 / 2.4f), new Vector2(1 / 0.6f, 1 / 0.6f), new Vector2(1f, 1f), new Vector2(1 / 1.2f, 1 / 3.0f) }; float[] smo = { 0.30f, 0.42f, 0.40f, 0.04f, 0.10f };
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/VITA/Models" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m == null || m.name.Contains("Wall_Base")) continue;
                for (int k = 0; k < key.Length; k++)
                {
                    if (!m.name.Contains(key[k])) continue; var a = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VITA/Textures/" + tex[k] + ".png"); var nm2 = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/VITA/Textures/" + tex[k] + "_N.png"); if (a == null) break;
                    m.SetTexture("_BaseMap", a); m.SetTextureScale("_BaseMap", scl[k]); if (nm2 != null) { m.SetTexture("_BumpMap", nm2); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
                    string mn = m.name; Color bc = mn.Contains("Vinyl_Blue") ? new Color(0.17f, 0.37f, 0.57f) : mn.Contains("Vinyl_Grey") ? new Color(0.56f, 0.59f, 0.61f) : mn.Contains("Vinyl_Light") ? new Color(0.68f, 0.72f, 0.74f) : mn.Contains("Vinyl_Warm") ? new Color(0.62f, 0.56f, 0.47f)
                        : k == 1 ? new Color(0.80f, 0.78f, 0.74f) : k == 2 ? new Color(0.74f, 0.78f, 0.80f) : k == 3 ? new Color(0.22f, 0.29f, 0.38f) : Color.white;
                    m.SetColor("_BaseColor", bc); m.SetFloat("_Smoothness", smo[k]); EditorUtility.SetDirty(m); tiled++; break;
                }
            }
            AssetDatabase.SaveAssets(); Log("materials " + n + ", emissive " + em + ", glass " + gl + ", tiled " + tiled);
        }

        static Type T(string name) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(name); if (t != null) return t; } return null; }

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); root.name = "VITA_L1";
            var text = new HashSet<string>();
            var metaPath = "Assets/VITA/Models/vita_meta.json";
            if (File.Exists(metaPath)) foreach (var s in JsonUtility.FromJson<Meta>(File.ReadAllText(metaPath)).text) text.Add(s);
            var tpArea = T("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea");
            int cols = 0, items = 0, doors = 0, tp = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject; string n = go.name; if (mf.sharedMesh == null || text.Contains(n)) continue;
                if (n.StartsWith("ITEM_"))
                {
                    var bc = go.AddComponent<BoxCollider>(); var s = bc.size * 1.4f; bc.size = new Vector3(Mathf.Max(s.x, 0.06f), Mathf.Max(s.y, 0.06f), Mathf.Max(s.z, 0.06f));
                    var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
                    var g = go.AddComponent<XRGrabInteractable>(); g.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous; g.throwOnDetach = false; g.useDynamicAttach = true;
                    var it = go.AddComponent<Vita.VitaItem>(); it.kind = n.Contains("GlovesBox") ? "Gloves" : n.Contains("Tourniquet") ? "Tourniquet" : n.Contains("TimeMarker") ? "TimeMarker" : "Other";
                    items++; continue;
                }
                if (n.StartsWith("DOOR_"))
                {
                    go.AddComponent<BoxCollider>(); var d = go.AddComponent<Vita.AutoDoor>(); var b = mf.sharedMesh.bounds;
                    int up = 0; float bestUp = 0; for (int i = 0; i < 3; i++) { var ax = Vector3.zero; ax[i] = 1; float a = Mathf.Abs(Vector3.Dot(go.transform.TransformDirection(ax), Vector3.up)); if (a > bestUp) { bestUp = a; up = i; } }
                    int w = -1; for (int i = 0; i < 3; i++) if (i != up && (w < 0 || b.size[i] > b.size[w])) w = i;
                    var axis = Vector3.zero; axis[w] = 1; d.axisLocal = axis; d.width = b.size[w] * go.transform.lossyScale[w]; d.sign = b.center[w] >= 0 ? -1f : 1f;
                    d.slide = mf.sharedMesh.name.Contains("slide") || d.width >= 1.25f || n.StartsWith("DOOR_Ext"); doors++; continue;
                }
                if (n.Contains("Ceiling") || n.EndsWith("_Lights") || n.StartsWith("SIGN_")) continue;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; cols++; go.isStatic = true;
                if (tpArea != null && (n.Contains("_Floor_") || (n.StartsWith("SITE_") && mf.GetComponent<Renderer>().bounds.size.y < 0.4f))) { go.AddComponent(tpArea); tp++; }
            }
            Log("colliders " + cols + ", items " + items + ", doors " + doors + ", teleport areas " + tp);
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f; sun.color = new Color(1f, 0.96f, 0.9f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(40, 150, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.40f, 0.42f, 0.45f); RenderSettings.ambientEquatorColor = new Color(0.33f, 0.34f, 0.35f); RenderSettings.ambientGroundColor = new Color(0.20f, 0.20f, 0.21f);
            // a real light under every second ceiling panel modelled in Blender (each panel is one box = 24 vertices)
            int pl = 0; var plRoot = new GameObject("PanelLights");
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.EndsWith("_Lights") || mf.sharedMesh == null) continue;
                var v = mf.sharedMesh.vertices; if (v.Length % 24 != 0) { Log(mf.name + " vertex count " + v.Length + " is not a multiple of 24: no panel lights"); continue; }
                for (int i = 0; i + 24 <= v.Length; i += 48)
                {
                    var c = Vector3.zero; for (int k = 0; k < 24; k++) c += v[i + k]; c /= 24f;
                    var l = new GameObject("PL_" + pl).AddComponent<Light>(); l.type = LightType.Point; l.range = 6.5f; l.intensity = 3.2f; l.shadows = LightShadows.None; l.color = new Color(1f, 0.97f, 0.93f);
                    l.transform.position = mf.transform.TransformPoint(c) + Vector3.down * 0.3f; l.transform.SetParent(plRoot.transform, true); pl++;
                }
            }
            Log("panel lights " + pl);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            foreach (var tag in new[] { "TB1", "SIMA" })
            {
                var sl = GameObject.Find("EQ_" + tag + "_SurgicalLights"); if (sl == null) continue;
                var bb = sl.GetComponent<Renderer>().bounds; var l = new GameObject("Light_" + tag + "_Surgical").AddComponent<Light>();
                l.type = LightType.Spot; l.spotAngle = 75; l.range = 5; l.intensity = 12f; l.color = new Color(1f, 0.98f, 0.95f); l.shadows = LightShadows.Soft;
                l.transform.position = new Vector3(bb.center.x, bb.min.y - 0.05f, bb.center.z); l.transform.rotation = Quaternion.Euler(90, 0, 0);
            }
            // post-processing: filmic tone mapping, soft bloom on lights and screens, a little contrast, faint vignette
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, "Assets/VITA/Settings/VITA_PostFX.asset");
            var tm = prof.Add<Tonemapping>(false); tm.mode.Override(TonemappingMode.Neutral);
            var bl = prof.Add<Bloom>(false); bl.intensity.Override(0.3f); bl.threshold.Override(1.05f); bl.scatter.Override(0.6f);
            var ca = prof.Add<ColorAdjustments>(false); ca.postExposure.Override(-0.45f); ca.contrast.Override(22f); ca.saturation.Override(8f);
            var vg = prof.Add<Vignette>(false); vg.intensity.Override(0.16f); vg.smoothness.Override(0.5f);
            foreach (var comp in prof.components) AssetDatabase.AddObjectToAsset(comp, prof);
            EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
            var vol = new GameObject("PostFX_Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
            foreach (var tag in new[] { "TB1", "SIMA", "SIMB" })
            {
                var br = GameObject.Find("BAY_" + tag + "_Root"); if (br == null) continue;
                var rp = new GameObject("ReflectionProbe_" + tag).AddComponent<ReflectionProbe>(); rp.transform.position = br.transform.position + Vector3.up * 1.6f; rp.size = new Vector3(7f, 3.4f, 7f);
                rp.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime; rp.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake; rp.boxProjection = true;
            }
            GameObject rig = null; var rg = AssetDatabase.FindAssets("XR Origin (XR Rig) t:Prefab").FirstOrDefault();
            if (rg != null) { rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(rg)), scene); foreach (var cd in rig.GetComponentsInChildren<UniversalAdditionalCameraData>(true)) cd.renderPostProcessing = true; rig.SetActive(false); Log("XR rig added"); }
            else Log("XR Origin prefab not found: desktop mode only");
            foreach (var x in root.GetComponentsInChildren<Transform>(true)) if (x.name.StartsWith("XTMP_Ambulance")) x.gameObject.SetActive(false);
            // the wider world: city, park, factories, low-poly trees and every vehicle
            var wpf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VITA/Models/VITA_World.fbx");
            if (wpf != null)
            {
                var world = (GameObject)PrefabUtility.InstantiatePrefab(wpf, scene); world.name = "VITA_World"; int cars = 0, wc = 0;
                foreach (Transform t in world.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("CAR_") && !t.name.Contains("Helicopter"))
                    {
                        var mfs = t.GetComponentsInChildren<MeshFilter>(); if (mfs.Length == 0) continue; bool first = true; var lb = new Bounds();
                        foreach (var cmf in mfs)
                        {
                            if (cmf.sharedMesh == null) continue; var mb = cmf.sharedMesh.bounds;
                            for (int ci = 0; ci < 8; ci++)
                            {
                                var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((ci & 1) == 0 ? -1 : 1, (ci & 2) == 0 ? -1 : 1, (ci & 4) == 0 ? -1 : 1));
                                var lp = t.InverseTransformPoint(cmf.transform.TransformPoint(corner)); if (first) { lb = new Bounds(lp, Vector3.zero); first = false; } else lb.Encapsulate(lp);
                            }
                        }
                        var bc = t.gameObject.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size * 0.97f;
                        var rb = t.gameObject.AddComponent<Rigidbody>(); rb.mass = 1300; rb.isKinematic = true; rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; rb.interpolation = RigidbodyInterpolation.Interpolate;
                        var car = t.gameObject.AddComponent<Vita.VitaCar>(); car.fwdLocal = bc.size.x >= bc.size.z ? Vector3.left : Vector3.back; cars++;
                    }
                }
                foreach (var mf in world.GetComponentsInChildren<MeshFilter>(true))
                {
                    string n = mf.name; if (n.StartsWith("XW_") || mf.GetComponentInParent<Vita.VitaCar>() != null || mf.sharedMesh == null) continue;
                    if (mf.GetComponent<Renderer>().bounds.size.magnitude < 1.5f) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; mf.gameObject.isStatic = true; wc++;
                }
                Log("world: cars " + cars + ", colliders " + wc);
            }
            else Log("VITA_World.fbx not found");
            // walkable map for route guidance (doors are left out so routes pass through them)
            try
            {
                foreach (var d in root.GetComponentsInChildren<Vita.AutoDoor>(true)) d.gameObject.layer = 2;
                var m0 = GameObject.Find("SPAWN_Menu"); var m2 = GameObject.Find("SPAWN_Certification");
                var surf = root.AddComponent<NavMeshSurface>(); surf.collectObjects = CollectObjects.Volume; surf.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders; surf.layerMask = ~(1 << 2);
                var mid = (m0.transform.position + m2.transform.position) * 0.5f; surf.center = root.transform.InverseTransformPoint(new Vector3(mid.x, 1.5f, mid.z)); surf.size = new Vector3(360f, 6f, 360f);
                var dcs = new List<Collider>(); foreach (var dr in root.GetComponentsInChildren<Vita.AutoDoor>()) foreach (var dc in dr.GetComponents<Collider>()) if (dc.enabled) { dc.enabled = false; dcs.Add(dc); }      // doors open by themselves, so they must not cut the walkable area
                Physics.SyncTransforms(); surf.BuildNavMesh(); foreach (var dc in dcs) dc.enabled = true; if (surf.navMeshData != null) { AssetDatabase.CreateAsset(surf.navMeshData, "Assets/VITA/Scenes/VITA_NavMesh.asset"); Log("navmesh built"); }
            }
            catch (Exception e) { Log("navmesh skipped: " + e.Message); }
            PlacePeople(scene);
            var game = new GameObject("VITA_Game").AddComponent<Vita.VitaGame>(); game.xrRig = rig;
            Directory.CreateDirectory("Assets/VITA/Scenes"); EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }; AssetDatabase.SaveAssets();
            Log("scene saved " + ScenePath);
        }

        // ---------------------------------------------------------------- people: rigged MakeHuman models placed as staff, visitors and patients
        static Vita.VitaNPC Person(UnityEngine.SceneManagement.Scene scene, string model, string name)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/VITA/People/" + model + ".fbx"); if (pf == null) { Log("missing person " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene); go.name = "NPC_" + name;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
            return go.AddComponent<Vita.VitaNPC>();
        }

        static void PlacePeople(UnityEngine.SceneManagement.Scene scene)
        {
            var m0 = GameObject.Find("SPAWN_Menu"); var m1 = GameObject.Find("SPAWN_Training"); var m2 = GameObject.Find("SPAWN_Certification");
            if (m0 == null || m1 == null || m2 == null) { Log("no spawn markers: people skipped"); return; }
            // Blender (x, y) -> Unity (x, z), solved from the three markers whose Blender coordinates are known
            Vector2 b0 = new Vector2(47.3f, 10.5f), b1 = new Vector2(34.075f, 10.6f) - b0, b2 = new Vector2(123.0f, 31.6f) - b0;
            Vector3 u0 = m0.transform.position, u1 = m1.transform.position - u0, u2 = m2.transform.position - u0; float det = b1.x * b2.y - b2.x * b1.y;
            Func<float, float, Vector3> U = (x, y) => { float dx = x - b0.x, dy = y - b0.y; float a = (dx * b2.y - b2.x * dy) / det, b = (b1.x * dy - dx * b1.y) / det; var p = u0 + u1 * a + u2 * b; p.y = 0; return p; };
            int n = 0;
            object[][] staff =
            {
                new object[] { "Nurse_F", "Nurse_Station_A", 97.5f, 21.2f, 101.5f, 19.6f }, new object[] { "Nurse_M", "Nurse_Station_B", 99.0f, 20.6f, 97.5f, 21.2f },
                new object[] { "Doctor_F", "Physician_ED", 93.2f, 24.6f, 97.0f, 21.0f }, new object[] { "Tech_F", "Registrar", 88.2f, 5.6f, 92.0f, 5.6f },
                new object[] { "Medic_M", "Paramedic", 124.9f, 28.4f, 122.0f, 32.0f }, new object[] { "Nurse_M", "Transport", 83.6f, 13.5f, 90.0f, 13.5f },
                new object[] { "Doctor_M", "Sim_Instructor", 28.6f, 13.3f, 31.0f, 15.0f }, new object[] { "Tech_F", "Sim_Technician", 37.4f, 7.6f, 36.0f, 5.9f },
                new object[] { "Nurse_F", "Skills_Coach", 42.9f, 15.2f, 40.0f, 14.0f }, new object[] { "Visitor_F", "Visitor_A", 95.0f, 8.4f, 99.0f, 6.0f },
                new object[] { "Visitor_M", "Visitor_B", 100.5f, 7.2f, 96.0f, 8.0f }, new object[] { "Doctor_M", "Trauma_Lead", 116.5f, 30.2f, 119.0f, 34.0f }
            };
            foreach (var s in staff)
            {
                var npc = Person(scene, (string)s[0], (string)s[1]); if (npc == null) continue;
                npc.standPos = U((float)s[2], (float)s[3]); npc.lookAt = U((float)s[4], (float)s[5]); npc.transform.position = npc.standPos; n++;
                string role = (string)s[1]; npc.talk = role.StartsWith("Nurse_Station") || role == "Sim_Instructor" || role == "Visitor_B";
            }
            foreach (var tag in new[] { "TB1", "SIMA" })
            {
                var w = GameObject.Find("MARK_" + tag + "_Wound"); var tq = GameObject.Find("MARK_" + tag + "_TQ"); var root = GameObject.Find("BAY_" + tag + "_Root"); if (w == null || tq == null || root == null) continue;
                var a = tq.transform.position - w.transform.position; a.y = 0; a.Normalize();
                var c = root.transform.position + a * Vector3.Dot(w.transform.position - root.transform.position, a); c.y = w.transform.position.y - 0.085f;
                var npc = Person(scene, "Patient_M_Incline", "Patient_" + tag); if (npc == null) continue;
                float cs = Mathf.Cos(25f * Mathf.Deg2Rad), sn = Mathf.Sin(25f * Mathf.Deg2Rad);
                npc.act = 1; npc.lying = true; npc.hipsTarget = c + a * 0.27f; npc.torsoDir = a * cs + Vector3.up * sn; npc.faceDir = -a * sn + Vector3.up * cs; npc.legDir = -a; npc.transform.position = npc.hipsTarget; n++;
                foreach (var nm in new[] { "EQ_" + tag + "_Patient", "EQ_" + tag + "_Patient_Manikin" }) { var old = GameObject.Find(nm); if (old) old.SetActive(false); }
            }
            var st = GameObject.Find("EQ_SIMB_ExamStretcher"); var site = GameObject.Find("DISPLAY_SIMB_InjectionSite"); var rb = GameObject.Find("BAY_SIMB_Root"); var man = GameObject.Find("EQ_SIMB_Patient_Manikin");
            if (st && site && rb && man)
            {
                var bb = st.GetComponent<Renderer>().bounds; var ax = bb.size.x > bb.size.z ? Vector3.right : Vector3.forward;
                var head = -ax * Mathf.Sign(Vector3.Dot(site.transform.position - rb.transform.position, ax));
                var npc = Person(scene, "Patient_F", "Patient_SIMB");
                if (npc != null)
                {
                    var hp = rb.transform.position; hp.y = man.GetComponent<Renderer>().bounds.center.y;
                    npc.act = 2; npc.lying = true; npc.hipsTarget = hp; npc.torsoDir = head; npc.faceDir = Vector3.up; npc.legDir = -head; npc.transform.position = hp; man.SetActive(false); n++;
                }
            }
            var cmk = GameObject.Find("EQ_SIMB_ChokingManikin");
            if (cmk && rb)
            {
                var cnpc = Person(scene, "Visitor_M", "Choking_SIMB");
                if (cnpc != null) { var cp = cmk.GetComponent<Renderer>().bounds.center; cp.y = 0; cnpc.act = 3; cnpc.standPos = cp; cnpc.lookAt = U(40.6f, 9.0f); cnpc.transform.position = cp; cmk.SetActive(false); n++; }
            }
            Log("people placed " + n);
        }
    }
}
