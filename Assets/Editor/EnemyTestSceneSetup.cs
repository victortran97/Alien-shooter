using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EnemyTestSceneSetup
{
    private const string PrefabFolder = "Assets/Prefabs/";

    private static readonly string[] PrefabNames =
    {
        "Enemy_Blue",
        "Enemy_Imp",
        "Enemy_Beholder",
        "Enemy_Ghost",
        "Enemy_Spider"
    };

    private static readonly string[] PlacementNames =
    {
        "Enemy_Imp",
        "Enemy_Beholder",
        "Enemy_Ghost",
        "Enemy_Spider"
    };

    private static readonly Vector3[] PlacementPositions =
    {
        new Vector3(-6f, 2f, 0f),
        new Vector3(-6f, -2f, 0f),
        new Vector3(-1.5f, 4.2f, 0f),
        new Vector3(1.5f, -3.8f, 0f)
    };

    [MenuItem("Tools/Alien Shooter/Add Enemy Test Pack To Open Scene")]
    public static void AddEnemyTestPack()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(
                "Enemy Test Pack",
                "Exit Play Mode before adding test enemies.",
                "OK"
            );
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Add Enemy Test Pack");

        ConfigureSpawnManager();
        int added = AddTestInstances();
        Undo.CollapseUndoOperations(undoGroup);

        if (added > 0)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        Debug.Log(
            $"Enemy Test Pack: added {added} test enemies " +
            "(already-present ones are skipped)."
        );
    }

    private static void ConfigureSpawnManager()
    {
        SpawnManager spawnManager = Object.FindAnyObjectByType<SpawnManager>();
        if (spawnManager == null)
            return;

        SerializedObject serialized = new SerializedObject(spawnManager);
        SerializedProperty list = serialized.FindProperty("enemyPrefabs");

        if (list != null)
        {
            list.arraySize = PrefabNames.Length;
            for (int i = 0; i < PrefabNames.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = LoadPrefab(PrefabNames[i]);
            }
        }

        SerializedProperty single = serialized.FindProperty("enemyPrefab");
        if (single != null && single.objectReferenceValue == null)
        {
            single.objectReferenceValue = LoadPrefab("Enemy_Blue");
        }

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(spawnManager);
        EditorSceneManager.MarkSceneDirty(spawnManager.gameObject.scene);
    }

    private static int AddTestInstances()
    {
        int added = 0;

        for (int i = 0; i < PlacementNames.Length; i++)
        {
            string prefabName = PlacementNames[i];
            if (FindExisting(prefabName))
                continue;

            GameObject prefab = LoadPrefab(prefabName);
            if (prefab == null)
            {
                Debug.LogWarning(
                    $"Enemy Test Pack: missing prefab {PrefabFolder}{prefabName}.prefab"
                );
                continue;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (instance == null)
                continue;

            instance.name = prefabName;
            instance.transform.position = PlacementPositions[i];
            Undo.RegisterCreatedObjectUndo(instance, $"Create {prefabName}");
            added++;
        }

        return added;
    }

    private static bool FindExisting(string objectName)
    {
        EnemyHealth[] enemies = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null && enemies[i].gameObject.name == objectName)
                return true;
        }

        return false;
    }

    private static GameObject LoadPrefab(string prefabName)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>(
            PrefabFolder + prefabName + ".prefab"
        );
    }
}
