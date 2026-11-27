// Imports downloaded Asset Store packages one at a time while the editor is open.
// Trigger: a text file Logs/import_assets.flag with one .unitypackage path per line. Progress goes to Logs/import_log.txt.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Vita.EditorTools
{
    public static class VitaAssetImport
    {
        static string Root { get { return Path.GetDirectoryName(Application.dataPath); } }
        static string Flag { get { return Path.Combine(Root, "Logs", "import_assets.flag"); } }
        static string LogFile { get { return Path.Combine(Root, "Logs", "import_log.txt"); } }
        static string SetupFlag { get { return Path.Combine(Root, "Logs", "pack_setup.flag"); } }
        static double _next;

        [InitializeOnLoadMethod]
        static void Arm() { EditorApplication.update -= Tick; EditorApplication.update += Tick; }

        const string Hospital = "Assets/VITA/Scenes/VITA_Hospital.unity";

        // Start-up entry point: makes sure the editor shows the hospital, not a pack's demo scene.
        [MenuItem("VITA/Open Hospital Scene")]
        public static void OpenHospital()
        {
            try
            {
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != Hospital)
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Hospital, UnityEditor.SceneManagement.OpenSceneMode.Single);
                Log("OPENED " + Hospital);
            }
            catch (Exception e) { Log("ERROR opening hospital :: " + e.Message); }
        }

        static void Log(string s)
        {
            try { File.AppendAllText(LogFile, DateTime.Now.ToString("HH:mm:ss") + " " + s + "\n"); } catch { }
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 2.0;
            bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;
            if (!File.Exists(Flag))
            {
                if (!busy && File.Exists(SetupFlag)) { try { File.Delete(SetupFlag); } catch { return; } SetupPacks(); }
                return;
            }
            if (busy) return;
            string[] lines;
            try { lines = File.ReadAllLines(Flag); } catch { return; }
            var rest = new List<string>(); string first = null;
            foreach (var l in lines)
            {
                var t = l.Trim(); if (t.Length == 0) continue;
                if (first == null) first = t; else rest.Add(t);
            }
            try { if (rest.Count > 0) File.WriteAllLines(Flag, rest.ToArray()); else File.Delete(Flag); } catch { return; }
            if (first == null) return;
            try
            {
                if (!File.Exists(first)) { Log("MISSING " + first); }
                else
                {
                    Log("IMPORT " + Path.GetFileName(first));
                    AssetDatabase.ImportPackage(first, false);
                    Log("DONE " + Path.GetFileName(first));
                }
            }
            catch (Exception e) { Log("ERROR " + Path.GetFileName(first) + " :: " + e.Message); }
            if (rest.Count == 0) Log("QUEUE EMPTY");
        }

        // ---------------------------------------------------------------- make the imported packs usable by the game
        // Built-in "Standard" materials are switched to URP Lit, and the prefabs and sky materials the game uses are copied into Resources/Packs.
        const string Packs = "Assets/Resources/Packs";

        static void Folder(string parent, string name) { if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name); }

        static void ToLit(Material m, Shader lit)
        {
            Texture tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null; Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null, metal = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null, occ = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
            float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.4f, glossScale = m.HasProperty("_GlossMapScale") ? m.GetFloat("_GlossMapScale") : 0.4f, mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f, metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            m.shader = lit; m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", col); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", metal ? glossScale : gloss);
            if (bump) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
            if (metal) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            if (occ) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
            if (mode > 0.5f && mode < 1.5f) { m.SetFloat("_AlphaClip", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            EditorUtility.SetDirty(m);
        }

        static int Copy(string src, string dstName)
        {
            string dst = Packs + "/" + dstName; if (AssetDatabase.LoadMainAssetAtPath(dst) != null) return 0;
            if (AssetDatabase.LoadMainAssetAtPath(src) == null) { Log("not found: " + src); return 0; }
            if (AssetDatabase.CopyAsset(src, dst)) return 1; Log("copy failed: " + src); return 0;
        }

        static int CopyByName(string file, string folder, string dstName)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return 0;
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); if (Path.GetFileNameWithoutExtension(p) != file || p.Contains("/Helpers/")) continue;
                return Copy(p, dstName);
            }
            Log("not found: " + file + " in " + folder); return 0;
        }

        // Unity-chan: her toon shaders are for the old render pipeline, so her materials move to URP Lit; the demo scripts (keyboard input, on-screen buttons) are stripped.
        static int UnityChan(Shader lit)
        {
            const string root = "Assets/unity-chan!"; if (lit == null || !AssetDatabase.IsValidFolder(root)) return 0; int conv = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { root }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m == null || m.shader == null) continue; string sn = m.shader.name; if (!sn.StartsWith("UnityChan/")) continue;
                bool tr = sn.Contains("Transparent"), ds = sn.Contains("Double-sided"); ToLit(m, lit); m.SetFloat("_Smoothness", 0.06f); m.SetFloat("_Metallic", 0f); m.SetColor("_BaseColor", Color.white);
                if (ds || tr) m.SetFloat("_Cull", 0f);
                if (tr) { m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; }
                EditorUtility.SetDirty(m); conv++;
            }
            Log("unity-chan: " + conv + " materials moved to URP Lit");
            string dst = Packs + "/UnityChan.prefab"; if (AssetDatabase.LoadMainAssetAtPath(dst) != null) return 0;
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(root + "/Unity-chan! Model/Prefabs/unitychan.prefab"); if (src == null) { Log("unity-chan prefab not found"); return 0; }
            var go = (GameObject)UnityEngine.Object.Instantiate(src);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) { if (mb == null) continue; if (mb.GetType().Name != "AutoBlink") UnityEngine.Object.DestroyImmediate(mb); }
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            var an = go.GetComponent<Animator>(); var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(root + "/Unity-chan! Model/Art/Animations/Animators/UnityChanLocomotions.controller");
            if (an != null && ctrl != null) { an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; }
            bool ok; PrefabUtility.SaveAsPrefabAsset(go, dst, out ok); UnityEngine.Object.DestroyImmediate(go); if (!ok) Log("unity-chan prefab could not be saved"); return ok ? 1 : 0;
        }

        // Builds the game as a standalone Windows program in <project>/../_build/VITA_MedicalCenter/. The result is written to Logs/build_result.txt.
        [MenuItem("VITA/Build Windows Game")]
        public static void BuildWindows()
        {
            string res = Path.Combine(Root, "Logs", "build_result.txt");
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Root, "..", "_build", "VITA_MedicalCenter")); Directory.CreateDirectory(dir);
                var opt = new BuildPlayerOptions { scenes = new[] { Hospital }, locationPathName = Path.Combine(dir, "VITA_MedicalCenter.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.None };
                var rep = BuildPipeline.BuildPlayer(opt); var sm = rep.summary;
                File.WriteAllText(res, "result " + sm.result + "\nerrors " + sm.totalErrors + "\nwarnings " + sm.totalWarnings + "\nsize MB " + (sm.totalSize / 1048576) + "\nseconds " + (int)sm.totalTime.TotalSeconds + "\npath " + opt.locationPathName + "\n");
            }
            catch (Exception e) { File.WriteAllText(res, "result Exception\n" + e.Message + "\n"); }
        }

        // Browser build for Unity Play. Gzip with a fallback so it runs on any web host, shaders that scripts look up by name are kept,
        // and the build folder is zipped afterwards for upload. Writes Logs/webgl_result.txt.
        [MenuItem("VITA/Build Web Game (Unity Play)")]
        public static void BuildWebGL()
        {
            string res = Path.Combine(Root, "Logs", "webgl_result.txt");
            try
            {
                File.WriteAllText(res, "started " + DateTime.Now.ToString("HH:mm:ss") + "\n");
                var so = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.GetGraphicsSettings()); var arr = so.FindProperty("m_AlwaysIncludedShaders"); int added = 0;
                foreach (var n in new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Particles/Lit", "Sprites/Default", "UI/Default" })
                {
                    var sh = Shader.Find(n); if (sh == null) continue; bool has = false; for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
                    if (!has) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; added++; }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true; PlayerSettings.WebGL.dataCaching = true;
                PlayerSettings.WebGL.memorySize = 512; PlayerSettings.WebGL.maximumMemorySize = 4096; PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly; PlayerSettings.runInBackground = false;
                string dir = Path.GetFullPath(Path.Combine(Root, "..", "_build", "VITA_Web")); if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir);
                var opt = new BuildPlayerOptions { scenes = new[] { Hospital }, locationPathName = dir, target = BuildTarget.WebGL, options = BuildOptions.None };
                var rep = BuildPipeline.BuildPlayer(opt); var sm = rep.summary;
                
                var errs = new System.Text.StringBuilder(); foreach (var st in rep.steps) foreach (var m in st.messages) if (m.type == LogType.Error || m.type == LogType.Exception) errs.AppendLine(m.content.Split('\n')[0]);
                File.AppendAllText(res, "result " + sm.result + "\nerrors " + sm.totalErrors + "\nwarnings " + sm.totalWarnings + "\nshaders added " + added + "\nsize MB " + (sm.totalSize / 1048576) + "\nseconds " + (int)sm.totalTime.TotalSeconds + "\npath " + dir + "\n" + errs + "finished\n");
            }
            catch (Exception e) { File.AppendAllText(res, "result Exception\n" + e + "\nfinished\n"); }
        }

        [MenuItem("VITA/Set Up Asset Packs")]
        public static void SetupPacks()
        {
            try
            {
                Folder("Assets", "Resources"); Folder("Assets/Resources", "Packs"); Folder(Packs, "Sky");
                var lit = Shader.Find("Universal Render Pipeline/Lit"); int conv = 0;
                foreach (var root in new[] { "Assets/OrdossFX", "Assets/Kevin Iglesias", "Assets/LightningBolt" })
                {
                    if (lit == null || !AssetDatabase.IsValidFolder(root)) continue;
                    foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { root }))
                    {
                        var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)); if (m == null || m.shader == null) continue; string sn = m.shader.name;
                        if (sn == "Standard" || sn == "Standard (Specular setup)" || sn.StartsWith("Legacy Shaders/Diffuse") || sn.StartsWith("Legacy Shaders/Bumped") || sn == "Hidden/InternalErrorShader") { ToLit(m, lit); conv++; }
                    }
                }
                int n = 0;
                foreach (var c in new[] { "Blue", "Green", "Purple", "Red", "Yellow" }) n += Copy("Assets/OrdossFX/StonePortal/Prefabs/Portal" + c + ".prefab", "Portal_" + c + ".prefab");
                n += Copy("Assets/LightningBolt/SimpleLightningBoltPrefab.prefab", "Bolt.prefab");
                n += CopyByName("CFXR4 Firework 1 Cyan-Purple (HDR)", "Assets/JMO Assets", "FX_Firework1.prefab");
                n += CopyByName("CFXR4 Falling Stars", "Assets/JMO Assets", "FX_FallingStars.prefab");
                n += CopyByName("PT_Fruit_Tree_01_green", "Assets/Polytope Studio", "Tree_Fruit.prefab");
                n += CopyByName("PT_Fruit_Tree_01_plums", "Assets/Polytope Studio", "Tree_Plum.prefab");
                n += CopyByName("PT_Generic_Shrub_01_green", "Assets/Polytope Studio", "Shrub.prefab");
                n += CopyByName("PT_Poppy_02", "Assets/Polytope Studio", "Poppy.prefab");
                n += CopyByName("PT_River_Rock_Pile_02", "Assets/Polytope Studio", "Rocks.prefab");
                try { n += UnityChan(lit); } catch (Exception e) { Log("unity-chan setup failed: " + e.Message); }
                int skies = 0, have = 0;
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g); if (p.StartsWith("Assets/Resources/") || p.StartsWith("Assets/VITA/")) continue;
                    if (!(p.StartsWith("Assets/Skybox/") || p.Contains("AllSky"))) continue;
                    var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null || m.shader == null || !m.shader.name.StartsWith("Skybox/") || m.shader.name == "Skybox/6 Sided") continue;      // each AllSky sky comes twice; the single-texture version is the one kept
                    string dst = Packs + "/Sky/" + Path.GetFileName(p); if (AssetDatabase.LoadMainAssetAtPath(dst) != null) { have++; continue; }
                    if (have + skies >= 14) break; if (AssetDatabase.CopyAsset(p, dst)) skies++;
                }
                AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
                Log("SETUP DONE: " + conv + " materials converted to URP Lit, " + n + " prefabs copied, " + skies + " skies copied (" + have + " already there)");
            }
            catch (Exception e) { Log("SETUP ERROR " + e.Message); }
        }
    }
}
