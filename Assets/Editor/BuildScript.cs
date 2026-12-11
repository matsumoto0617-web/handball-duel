using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HandballBuild
{
    /// <summary>
    /// プロジェクトを開いたときに必要な素材（マテリアルなど）がなければ作る。
    /// </summary>
    [InitializeOnLoad]
    public static class EnsureAssets
    {
        const string MatPath = "Assets/Resources/Materials/Lit.mat";

        static EnsureAssets() { EditorApplication.delayCall += Run; }

        public static void Run()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(MatPath) == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MatPath));
                var m = new Material(Shader.Find("Standard")) { enableInstancing = true };
                AssetDatabase.CreateAsset(m, MatPath);
                AssetDatabase.SaveAssets();
            }
            // 旧来の Input（Input.GetMouseButton など）を使うので、入力方式を「両方」にしておく
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps != null && ps.Length > 0)
            {
                var so = new SerializedObject(ps[0]);
                var p = so.FindProperty("activeInputHandler");
                if (p != null && p.intValue == 1) { p.intValue = 2; so.ApplyModifiedProperties(); }
            }
        }
    }

    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Handball/WebGL でビルド")]
        public static void BuildWebGL()
        {
            EnsureAssets.Run();
            MixamoSetup.Run();

            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            PlayerSettings.companyName = "matsumoto";
            PlayerSettings.productName = "ハンドボール対決";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.template = "PROJECT:Handball";
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            QualitySettings.shadowResolution = ShadowResolution.Medium;

            string outPath = Arg("-customBuildPath") ?? "Builds/WebGL";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            Debug.Log($"[HandballBuild] result={sum.result} size={sum.totalSize / 1048576f:0.0}MB errors={sum.totalErrors} out={outPath}");
            if (Application.isBatchMode) EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
    }
}
