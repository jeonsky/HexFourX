using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HexFourX.EditorTools
{
    /// <summary>
    /// 메뉴 한 번으로 빌드하고, itch.io에 바로 올릴 수 있는 zip까지 만든다.
    /// 게임은 씬 없이 코드(GameBootstrap)가 전부 만들기 때문에, 빌드용 빈 씬 하나만 있으면 된다.
    /// </summary>
    public static class HexFourXBuild
    {
        const string Version = "1.3.0";
        const string Scene = "Assets/Scenes/Main.unity";

        [MenuItem("HexFourX/빌드/웹 (itch.io용)", priority = 100)]
        static void Web()
        {
            if (!Ready(BuildTargetGroup.WebGL, BuildTarget.WebGL)) return;
            PlayerSettings.WebGL.template = "PROJECT:HexFourX";
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;          // 서버가 압축 헤더를 안 보내도 열리게
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;              // 새 버전을 올렸을 때 예전 캐시가 남지 않게
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;

            string dir = "Builds/Web", zip = $"Builds/HexFourX_v{Version}_web.zip";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (!Build(BuildTarget.WebGL, dir)) return;
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(dir, zip);
            Debug.Log($"[HexFourX] 웹 빌드 완료: {zip} ({new FileInfo(zip).Length / 1048576f:0.0}MB)");
            EditorUtility.RevealInFinder(zip);
        }

        [MenuItem("HexFourX/빌드/맥 앱", priority = 101)]
        static void Mac()
        {
            if (!Ready(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX)) return;
            string app = $"Builds/Mac/HexFourX_v{Version}.app";
            if (Build(BuildTarget.StandaloneOSX, app)) EditorUtility.RevealInFinder(app);
        }

        static bool Ready(BuildTargetGroup group, BuildTarget target)
        {
            if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("HexFourX 빌드", "Play를 멈춘 뒤 다시 눌러 주세요.", "확인"); return false; }
            if (!BuildPipeline.IsBuildTargetSupported(group, target)) { EditorUtility.DisplayDialog("HexFourX 빌드", $"Unity Hub에서 {target} 모듈을 먼저 설치해 주세요.", "확인"); return false; }

            PlayerSettings.companyName = "jeonsky";
            PlayerSettings.productName = "HexFourX";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.runInBackground = true;

            if (!EnsureScene()) return false;
            if (!EnsureLitMaterial()) return false;
            KeepFogShaders();
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>빌드용 빈 씬이 없으면 만든다 (예전 SampleScene은 지워져 있다).</summary>
        static bool EnsureScene()
        {
            if (!File.Exists(Scene))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
                Directory.CreateDirectory(Path.GetDirectoryName(Scene));
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!EditorSceneManager.SaveScene(s, Scene)) { Debug.LogError("[HexFourX] 빌드용 씬을 저장하지 못했어요."); return false; }
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            return true;
        }

        const string LitPath = "Assets/HexFourXArt/Resources/HexArt/Materials/HexLit.mat";

        /// <summary>
        /// 게임은 머티리얼을 코드로 만들어서, 빌드에 URP Lit 셰이더가 안 들어가면 전부 분홍색이 된다.
        /// Resources에 URP Lit 머티리얼을 하나 두면 셰이더(발광 포함)가 빌드에 같이 들어간다.
        /// </summary>
        static bool EnsureLitMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(LitPath);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) { Debug.LogError("[HexFourX] URP Lit 셰이더를 찾지 못했어요."); return false; }
                Directory.CreateDirectory(Path.GetDirectoryName(LitPath));
                m = new Material(sh) { name = "HexLit" };
                AssetDatabase.CreateAsset(m, LitPath);
            }
            m.EnableKeyword("_EMISSION");                // 계절 서리처럼 더하는 색을 쓰는 변형도 빌드에 남긴다
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return true;
        }

        /// <summary>빌드용 씬엔 안개 설정이 없어서, 그대로 두면 안개 셰이더가 빠진다. 선형 안개를 남긴다.</summary>
        static void KeepFogShaders()
        {
            Object gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var so = new SerializedObject(gs);
            SerializedProperty strip = so.FindProperty("m_FogStripping"), linear = so.FindProperty("m_FogKeepLinear");
            if (strip == null || linear == null) return;
            strip.intValue = 1;          // 1 = Custom
            linear.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static bool Build(BuildTarget target, string path)
        {
            Directory.CreateDirectory("Builds");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = path, target = target, options = BuildOptions.None });
            if (r.summary.result == BuildResult.Succeeded) return true;
            Debug.LogError($"[HexFourX] 빌드 실패: 에러 {r.summary.totalErrors}개. 콘솔의 빨간 줄을 확인해 주세요.");
            return false;
        }
    }
}
