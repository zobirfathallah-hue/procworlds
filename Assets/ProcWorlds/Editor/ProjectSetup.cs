using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProcWorlds.EditorTools
{
    /// <summary>
    /// Configure le projet sans clic : pipeline URP, scène principale, réglages WebGL.
    /// Utilisé automatiquement à l'ouverture du projet (si URP n'est pas encore actif) et par le build GitHub Actions.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string SettingsDir = "Assets/Settings";
        public const string UrpPath = SettingsDir + "/PW_URP.asset";
        public const string ScenePath = "Assets/Scenes/Main.unity";

        static ProjectSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (GraphicsSettings.defaultRenderPipeline == null || !File.Exists(ScenePath))
                {
                    Debug.Log("[ProcWorlds] Première ouverture : configuration automatique (URP + scène).");
                    SetupAll(openScene: true);
                }
            };
        }

        [MenuItem("ProcWorlds/0. Configurer le projet (URP + scène + WebGL)")]
        public static void SetupFromMenu() => SetupAll(openScene: true);

        public static void SetupAll(bool openScene)
        {
            EnsureURP();
            EnsurePlayerSettings();
            EnsureScene(openScene);
            AssetDatabase.SaveAssets();
        }

        public static UniversalRenderPipelineAsset EnsureURP()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpPath);
            if (asset == null)
            {
                if (!AssetDatabase.IsValidFolder(SettingsDir)) AssetDatabase.CreateFolder("Assets", "Settings");
                asset = UniversalRenderPipelineAsset.Create();
                // Crée Assets/UniversalRenderer.asset avec les données de post-process par défaut.
                asset.LoadBuiltinRendererData(RendererType.UniversalRenderer);
                AssetDatabase.CreateAsset(asset, UrpPath);
            }

            asset.supportsHDR = true;
            asset.msaaSampleCount = 1; // MSAA + render pass natif = erreurs « Missing resolve surface » sur iPhone (WebGL)
            asset.shadowDistance = 260f;
            asset.shadowCascadeCount = 2;
            asset.mainLightShadowmapResolution = 2048;
            var so = new SerializedObject(asset);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetBool(so, "m_RequireDepthTexture", true);
            SetBool(so, "m_MainLightShadowsSupported", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            foreach (var rd in AssetDatabase.FindAssets("t:UniversalRendererData").Select(g => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g))))
            {
                if (rd == null) continue;
                var rso = new SerializedObject(rd);
                SetBool(rso, "m_UseNativeRenderPass", false);
                rso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rd);
            }

            GraphicsSettings.defaultRenderPipeline = asset;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
            QualitySettings.SetQualityLevel(current, false);

            // Paramètres globaux URP (méthode interne : appel par réflexion, sans risque si elle change).
            try
            {
                var t = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
                var m = t?.GetMethod("Ensure", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null) m.Invoke(null, m.GetParameters().Length == 1 ? new object[] { true } : null);
            }
            catch (Exception e) { Debug.LogWarning("[ProcWorlds] URP global settings : " + e.Message); }

            AssetDatabase.SaveAssets();
            return asset;
        }

        static void SetBool(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = v;
        }

        public static void EnsurePlayerSettings()
        {
            PlayerSettings.productName = "ProcWorlds";
            PlayerSettings.companyName = "ProcWorlds";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // GitHub Pages ne sert pas les en-têtes Brotli/Gzip
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
            PlayerSettings.WebGL.dataCaching = true;
            // Noms de fichiers = hash du contenu : un navigateur ne peut plus mélanger l'ancien framework.js et le nouveau .wasm.
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            if (Directory.Exists("Assets/WebGLTemplates/ProcWorlds")) PlayerSettings.WebGL.template = "PROJECT:ProcWorlds";
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            PlayerSettings.runInBackground = true;

            // Le code utilise l'ancien Input Manager (aucun paquet à installer) : on force ce mode.
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps != null && ps.Length > 0)
            {
                var so = new SerializedObject(ps[0]);
                var p = so.FindProperty("activeInputHandler");
                if (p != null && p.intValue != 0) { p.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        public static void EnsureScene(bool open)
        {
            if (!File.Exists(ScenePath))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 1500f;
                cam.fieldOfView = 65f;
                camGo.AddComponent<AudioListener>();
                var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                cam.allowMSAA = false;
                camGo.transform.position = new Vector3(0, 80, -150);

                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

                var gen = new GameObject("StageGenerator").AddComponent<StageGenerator>();
                gen.cam = cam;
                gen.sun = sun;

                var view = camGo.AddComponent<ViewController>();
                view.generator = gen;

                var hud = new GameObject("HUD").AddComponent<HUD>();
                hud.generator = gen;
                hud.view = view;

                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (open) EditorSceneManager.OpenScene(ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    /// <summary>Point d'entrée du build en ligne de commande (GitHub Actions / GameCI).</summary>
    public static class CIBuild
    {
        public static void BuildWebGL()
        {
            try
            {
                ProjectSetup.SetupAll(openScene: false);

                string path = GetArg("-customBuildPath") ?? "build/WebGL/WebGL";
                Directory.CreateDirectory(path);
                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ProjectSetup.ScenePath },
                    locationPathName = path,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None,
                };
                var report = BuildPipeline.BuildPlayer(opts);
                Debug.Log($"[ProcWorlds] Build : {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} Mo, {report.summary.totalErrors} erreur(s)");
                if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
                else EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
