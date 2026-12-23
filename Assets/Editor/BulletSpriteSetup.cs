#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-shot assignment of the brass round sprite to the Vector and SCAR. After it has run,
/// the Projectile Sprite fields can be changed freely in the Inspector.
/// </summary>
[InitializeOnLoad]
public static class BulletSpriteSetup
{
    private const string BulletPath = "Assets/Art/Projectiles/bullet_brass.png";

    // The projectile prefab is scaled to 0.15, so 7 pixels per unit makes the 16 px round about 0.34 units long.
    private const float PixelsPerUnit = 7f;

    private static string DoneKey => "AlienShooter.BrassBulletSetup:" + Application.dataPath;

    static BulletSpriteSetup()
    {
        EditorApplication.delayCall += AssignToScene;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += AssignToScene;
        };
    }

    private static void AssignToScene()
    {
        if (EditorPrefs.GetBool(DoneKey, false) || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += AssignToScene;
            return;
        }

        GameObject player = GameObject.Find("Player");
        Transform vector = player != null ? player.transform.Find("WeaponPivot/Vector") : null;
        Transform scar = player != null ? player.transform.Find("WeaponPivot/SCAR") : null;
        if (vector == null || scar == null)
            return;

        Sprite sprite = LoadBulletSprite();
        if (sprite == null)
            return;

        Scene scene = SceneManager.GetActiveScene();
        bool wasDirty = scene.isDirty;

        Assign(vector, sprite);
        Assign(scar, sprite);
        EditorSceneManager.MarkSceneDirty(scene);

        // Do not save over edits the user has not saved yet.
        if (!wasDirty)
            EditorSceneManager.SaveScene(scene);

        EditorPrefs.SetBool(DoneKey, true);
        Debug.Log("[BulletSpriteSetup] Brass round assigned to both guns" + (wasDirty ? "; save the scene to keep it." : " and scene saved."));
    }

    private static void Assign(Transform weaponTransform, Sprite sprite)
    {
        SerializedObject serializedWeapon = new SerializedObject(weaponTransform.GetComponent<Weapon>());
        serializedWeapon.FindProperty("projectileSprite").objectReferenceValue = sprite;
        serializedWeapon.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Sprite LoadBulletSprite()
    {
        TextureImporter importer = AssetImporter.GetAtPath(BulletPath) as TextureImporter;
        if (importer == null)
            return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(BulletPath);
    }
}
#endif
