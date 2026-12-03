using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.OpenXR;

public static class MatrixBuild
{
    const string ScenePath = "Assets/Matrix.unity";

    public static void BuildAndroid()
    {
        var sdk = System.Environment.GetEnvironmentVariable("MATRIX_ANDROID_SDK");
        if (!string.IsNullOrEmpty(sdk)) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdk;
        PlayerSettings.productName = "Matrix MR";
        PlayerSettings.companyName = "LocalMR";
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "localmr.matrixmr");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.colorSpace = ColorSpace.Linear;
        EditorUserBuildSettings.buildAppBundle = false;

        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        foreach (var feature in settings.GetFeatures<UnityEngine.XR.OpenXR.Features.OpenXRFeature>())
        {
            var name = feature.GetType().Name;
            if (name == "MetaXRFeature" || name == "OculusTouchControllerProfile" || name == "MetaQuestFeature")
                feature.enabled = true;
        }

        const string pipelinePath = "Assets/MatrixURP.asset";
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (!pipeline)
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, "Assets/MatrixRenderer.asset");
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var serialized = new SerializedObject(pipeline);
            var renderers = serialized.FindProperty("m_RendererDataList");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(pipeline, pipelinePath);
        }
        pipeline.supportsHDR = false;
        EditorUtility.SetDirty(pipeline);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = null;

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rig = new GameObject("Quest XR Rig");
        rig.AddComponent<OVRManager>().isInsightPassthroughEnabled = true;
        rig.AddComponent<OVRCameraRig>();
        var layer = rig.AddComponent<OVRPassthroughLayer>();
        layer.overlayType = OVROverlay.OverlayType.Underlay;
        var bootstrap = new GameObject("Matrix MR").AddComponent<MatrixBootstrap>();
        bootstrap.effectShader = Shader.Find("MatrixMR/Composite");
        bootstrap.glyphAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Shaders/GlyphAtlas.png");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/Matrix-MR.apk", BuildTarget.Android, BuildOptions.None);
        Debug.Log($"MatrixMR build: {report.summary.result}");
        if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Matrix MR APK build failed.");
    }
}

