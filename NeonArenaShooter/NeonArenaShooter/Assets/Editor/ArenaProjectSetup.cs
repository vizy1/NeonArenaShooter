using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ArenaProjectSetup
{
    private const string ScenePath = "Assets/Scenes/Main.unity";

    static ArenaProjectSetup()
    {
        EditorApplication.delayCall += EnsureMainScene;
    }

    private static void EnsureMainScene()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += EnsureMainScene;
            return;
        }

        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateStartupObjects();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("Neon Arena: стартовая сцена с Main Camera и ArenaBootstrap создана автоматически.");
        }

        EnsureLegacyInputEnabled();
        EnsureBuildSceneIncluded();

        Scene active = SceneManager.GetActiveScene();
        if (!active.IsValid() || string.IsNullOrEmpty(active.path))
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    private static void EnsureLegacyInputEnabled()
    {
#if UNITY_6000_0_OR_NEWER
        // Gameplay scripts currently use UnityEngine.Input (the legacy Input Manager).
        // Keep this backend enabled so keyboard/mouse controls work in the Editor and builds.
        try
        {
            Type profileType = typeof(EditorWindow).Assembly.GetType("UnityEditor.Build.Profile.BuildProfile");
            if (profileType == null)
                return;

            FieldInfo globalSettingsField = profileType.GetField("s_GlobalPlayerSettings",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (globalSettingsField == null)
                return;

            UnityEngine.Object globalPlayerSettings = globalSettingsField.GetValue(null) as UnityEngine.Object;
            if (globalPlayerSettings == null)
                return;

            SerializedObject serializedSettings = new SerializedObject(globalPlayerSettings);
            SerializedProperty inputHandler = serializedSettings.FindProperty("activeInputHandler");
            if (inputHandler != null && inputHandler.intValue != 0)
            {
                inputHandler.intValue = 0; // 0 = Input Manager (Old)
                serializedSettings.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                Debug.Log("Neon Arena: включён Input Manager (Old), используемый управлением игры.");
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Neon Arena: не удалось автоматически проверить Active Input Handling. " + exception.Message +
                " Проверьте Edit > Project Settings > Player > Active Input Handling и выберите Input Manager (Old). ");
        }
#endif
    }

    private static void EnsureBuildSceneIncluded()
    {
        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        for (int i = 0; i < current.Length; i++)
        {
            if (current[i].path == ScenePath)
            {
                if (!current[i].enabled)
                {
                    current[i] = new EditorBuildSettingsScene(ScenePath, true);
                    EditorBuildSettings.scenes = current;
                    Debug.Log("Neon Arena: Main.unity включена в Build Settings.");
                }
                return;
            }
        }

        EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[current.Length + 1];
        for (int i = 0; i < current.Length; i++)
            updated[i] = current[i];
        updated[current.Length] = new EditorBuildSettingsScene(ScenePath, true);
        EditorBuildSettings.scenes = updated;
        Debug.Log("Neon Arena: Main.unity добавлена в Build Settings.");
    }

    private static void CreateStartupObjects()
    {
        GameObject bootstrap = new GameObject("Arena Bootstrap");
        bootstrap.AddComponent<ArenaBootstrap>();

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 1.57f, -76f);
        cameraObject.transform.rotation = Quaternion.identity;
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.fieldOfView = 92f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 180f;
        cameraObject.AddComponent<AudioListener>();
    }

    [MenuItem("Neon Arena/Repair Startup Scene and Build Settings")]
    private static void RepairStartupScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        Scene scene;
        if (File.Exists(ScenePath))
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        else
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        bool hasBootstrap = false;
        bool hasMainCamera = false;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].GetComponent<ArenaBootstrap>() != null)
                hasBootstrap = true;
            Camera[] cameras = roots[i].GetComponentsInChildren<Camera>(true);
            for (int c = 0; c < cameras.Length; c++)
            {
                if (cameras[c] != null && cameras[c].CompareTag("MainCamera"))
                    hasMainCamera = true;
            }
        }

        if (!hasBootstrap)
        {
            GameObject bootstrap = new GameObject("Arena Bootstrap");
            bootstrap.AddComponent<ArenaBootstrap>();
        }

        if (!hasMainCamera)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 1.57f, -76f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 92f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 180f;
            cameraObject.AddComponent<AudioListener>();
        }

        EnsureBuildSceneIncluded();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Neon Arena: стартовая сцена восстановлена. Нажмите Play для запуска.");
    }

    [MenuItem("Neon Arena/Open Main Scene")]
    private static void OpenMainScene()
    {
        if (!File.Exists(ScenePath))
        {
            RepairStartupScene();
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EnsureBuildSceneIncluded();
    }

    [MenuItem("Neon Arena/Build Windows x64")]
    private static void BuildWindows()
    {
        EnsureMainScene();
        if (!File.Exists(ScenePath))
        {
            Debug.LogError("Neon Arena: Main.unity не найдена. Запустите Repair Startup Scene.");
            return;
        }

        EnsureBuildSceneIncluded();
        string buildDirectory = "Builds/Windows";
        Directory.CreateDirectory(buildDirectory);

        BuildPlayerOptions options = new BuildPlayerOptions();
        options.scenes = new[] { ScenePath };
        options.locationPathName = buildDirectory + "/NeonArenaShooter.exe";
        options.target = BuildTarget.StandaloneWindows64;
        options.options = BuildOptions.None;

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
            Debug.Log("Windows x64 build created: " + options.locationPathName);
        else
            Debug.LogError("Build failed. Check the Console for details.");
    }
}
