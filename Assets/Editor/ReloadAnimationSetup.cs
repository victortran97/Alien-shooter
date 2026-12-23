#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Assigns the reload sprite sheets to the Vector and SCAR weapons in the open scene.
/// Weapons that already have a sheet are left untouched.
/// </summary>
[InitializeOnLoad]
public static class ReloadAnimationSetup
{
    private const string VectorSheetPath = "Assets/Art/guns/guns/animations/vector reload sprite sheet.png";
    private const string ScarSheetPath = "Assets/Art/GUNS_V1.00/V1.00/Sprite-sheets/Assault_rifle_V1.00/WEAPON/[RELOAD] Assault_rifle_V1.00 - Reload.png";

    static ReloadAnimationSetup()
    {
        EditorApplication.delayCall += AssignToScene;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += AssignToScene;
        };
    }

    [MenuItem("Tools/Alien Shooter/Setup Reload Animations")]
    private static void AssignToScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AssignToScene;
            return;
        }

        GameObject player = GameObject.Find("Player");
        Transform pivot = player != null ? player.transform.Find("WeaponPivot") : null;
        if (pivot == null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        bool wasDirty = scene.isDirty;

        // Vector: frames 22+ of the sheet only add a "RELOAD" caption, so they are not used.
        bool changed = Assign(pivot.Find("Vector"), VectorSheetPath, new Vector2Int(512, 512), 22, new Vector2(0.5f, 0.5f));
        // SCAR: the gun sits 8 px lower in the 96x64 frames than in the 96x32 idle sprite.
        changed |= Assign(pivot.Find("SCAR"), ScarSheetPath, new Vector2Int(96, 64), 16, new Vector2(0.5f, 0.625f));

        if (!changed)
            return;

        EditorSceneManager.MarkSceneDirty(scene);

        // Do not save over edits the user has not saved yet.
        if (!wasDirty)
            EditorSceneManager.SaveScene(scene);

        Debug.Log("[ReloadAnimationSetup] Reload animations assigned" + (wasDirty ? "; save the scene to keep them." : " and scene saved."));
    }

    private static bool Assign(Transform weaponTransform, string sheetPath, Vector2Int frameSize, int frameCount, Vector2 pivot)
    {
        Weapon weapon = weaponTransform != null ? weaponTransform.GetComponent<Weapon>() : null;
        if (weapon == null)
            return false;

        SerializedObject serializedWeapon = new SerializedObject(weapon);
        SerializedProperty sheet = serializedWeapon.FindProperty("reloadSheet");
        if (sheet.objectReferenceValue != null)
            return false;

        SpriteRenderer renderer = weapon.GetComponent<SpriteRenderer>();
        Texture2D texture = ImportSheet(sheetPath, renderer);
        if (texture == null)
        {
            Debug.LogWarning("[ReloadAnimationSetup] Missing reload sheet: " + sheetPath);
            return false;
        }

        sheet.objectReferenceValue = texture;
        serializedWeapon.FindProperty("reloadFrameSize").vector2IntValue = frameSize;
        serializedWeapon.FindProperty("reloadFrameCount").intValue = frameCount;
        serializedWeapon.FindProperty("reloadFramePivot").vector2Value = pivot;
        serializedWeapon.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    private static Texture2D ImportSheet(string path, SpriteRenderer idleRenderer)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return null;

        // Keep the sheet at its original resolution so the frame rectangles stay exact.
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 16384;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;

        if (idleRenderer != null && idleRenderer.sprite != null)
            importer.filterMode = idleRenderer.sprite.texture.filterMode;

        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
#endif
