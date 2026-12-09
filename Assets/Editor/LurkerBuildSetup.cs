// Editor build hook: creates and registers the optional Lurker prefab, then wires its scene spawner.
using System;
using System.Linq;
using Fusion;
using ForgottenBuild;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class LurkerBuildSetup : IPreprocessBuildWithReport
{
    private const string PlayerPrefabPath = "Assets/GameObject/NetworkApe.prefab";
    private const string LurkerPrefabPath = "Assets/Resources/ForgottenBuild/NetworkedLurker.prefab";
    private const string MainScenePath = "Assets/Scenes/Main.unity";

    public int callbackOrder => 10000;

    [MenuItem("Gilla/Setup Forgotten Build Lurker")]
    public static void SetupFromMenu()
    {
        EnsureSetup();
        Debug.Log("[ForgottenBuild] Lurker prefab and Main scene spawner are configured.");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        EnsureSetup();
    }

    private static void EnsureSetup()
    {
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab == null)
            throw new BuildFailedException("Could not find the original Gilla player prefab at " + PlayerPrefabPath);

        NetworkApe playerModelSource = playerPrefab.GetComponent<NetworkApe>();
        if (playerModelSource == null || playerModelSource.ape == null)
            throw new BuildFailedException("The Gilla player prefab is missing NetworkApe or its visual model reference.");

        EnsureLurkerPrefab(playerModelSource);
        EnsureMainSceneSpawner();

        // The Fusion prefab table is generated from assets labelled FusionPrefab.
        // Rebuild only after the new prefab has been saved and labelled.
        try
        {
            GillaFusionSetup.Run();
        }
        catch (Exception exception)
        {
            throw new BuildFailedException("Fusion prefab table rebuild failed for the Lurker: " + exception);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void EnsureLurkerPrefab(NetworkApe playerModelSource)
    {
        string folder = "Assets/Resources/ForgottenBuild";
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Resources", "ForgottenBuild");

        GameObject root = new GameObject("NetworkedLurker");
        try
        {
            root.AddComponent<NetworkObject>();
            root.AddComponent<NetworkTransform>();

            AudioSource ambience = root.AddComponent<AudioSource>();
            ambience.playOnAwake = false;
            ambience.loop = true;
            ambience.spatialBlend = 1f;
            ambience.volume = 0.28f;
            ambience.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/AudioClip/Gilla_RoomTone.ogg");

            AudioSource stinger = root.AddComponent<AudioSource>();
            stinger.playOnAwake = false;
            stinger.loop = false;
            stinger.spatialBlend = 1f;
            stinger.volume = 0.9f;

            NetworkedLurker lurker = root.AddComponent<NetworkedLurker>();
            SerializedObject serialized = new SerializedObject(lurker);
            serialized.FindProperty("playerModelSource").objectReferenceValue = playerModelSource;
            serialized.FindProperty("ambienceSource").objectReferenceValue = ambience;
            serialized.FindProperty("stingerSource").objectReferenceValue = stinger;

            AudioClip[] stingers = new[]
            {
                "Assets/AudioClip/Grinner_Jumpscare_1.ogg",
                "Assets/AudioClip/Grinner_Jumpscare_2.ogg",
                "Assets/AudioClip/Grinner_Jumpscare_3.ogg",
                "Assets/AudioClip/Skull3_Jumpscare_1.ogg",
                "Assets/AudioClip/Stare3_Jumpscare_1.ogg"
            }.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip != null).ToArray();

            SerializedProperty clips = serialized.FindProperty("eerieStingers");
            clips.arraySize = stingers.Length;
            for (int i = 0; i < stingers.Length; i++)
                clips.GetArrayElementAtIndex(i).objectReferenceValue = stingers[i];

            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, LurkerPrefabPath);
            if (prefab == null)
                throw new BuildFailedException("Unity could not save the Lurker prefab.");

            AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
            EditorUtility.SetDirty(prefab);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void EnsureMainSceneSpawner()
    {
        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        NetworkedLurkerDirector director = UnityEngine.Object.FindObjectsByType<NetworkedLurkerDirector>(FindObjectsSortMode.None).FirstOrDefault();

        if (director == null)
        {
            GameObject host = new GameObject("ForgottenBuild_LurkerDirector");
            SceneManager.MoveGameObjectToScene(host, scene);
            director = host.AddComponent<NetworkedLurkerDirector>();
        }

        NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(LurkerPrefabPath);
        if (prefab == null)
            throw new BuildFailedException("The generated Lurker prefab has no NetworkObject component.");

        SerializedObject serialized = new SerializedObject(director);
        serialized.FindProperty("lurkerPrefab").objectReferenceValue = prefab;
        serialized.FindProperty("enabledInRooms").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);

        if (!EditorSceneManager.SaveScene(scene))
            throw new BuildFailedException("Unity could not save the Main scene with the Lurker director.");
    }
}
