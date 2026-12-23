#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-shot editor setup for the two-weapon loadout (Vector + SCAR).
/// Runs automatically once after the scripts are imported, and can be re-run from
/// Tools > Alien Shooter > Setup Weapon System.
/// </summary>
[InitializeOnLoad]
public static class WeaponSystemSetup
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";
    private const string ProjectilePath = "Assets/Prefabs/Projectile.prefab";
    private const string VectorSpritePath = "Assets/Art/guns/guns/full sized/vector full size.png";
    private const string ScarSpritePath = "Assets/Art/GUNS_V1.00/V1.00/PNG/[design] Assault_rifle_V1.00.png";

    private const string PivotName = "WeaponPivot";

    private static string DoneKey => "AlienShooter.WeaponSystemSetup.v3:" + Application.dataPath;
    private static string VisualTuningKey => "AlienShooter.WeaponSystemVisualTuning.v3:" + Application.dataPath;

    private sealed class WeaponConfig
    {
        public string ObjectName;
        public string DisplayName;
        public Sprite Sprite;
        public Vector3 LocalPosition;
        public float UniformScale;
        public Vector2 FirePointLocalPosition;
        public float LegacyUniformScale;
        public Vector2 LegacyFirePointLocalPosition;
        public float FireRate;
        public int Damage;
        public float ProjectileSpeed;
        public int MagazineSize;
        public int ReserveAmmo;
        public float ReloadTime;
    }

    static WeaponSystemSetup()
    {
        if (EditorPrefs.GetBool(DoneKey, false) && EditorPrefs.GetBool(VisualTuningKey, false))
            return;

        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += RunPendingTasks;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += RunPendingTasks;
    }

    private static void RunPendingTasks()
    {
        bool needsSetup = !EditorPrefs.GetBool(DoneKey, false);
        bool needsTuning = !EditorPrefs.GetBool(VisualTuningKey, false);

        if (!needsSetup && !needsTuning)
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RunPendingTasks;
            return;
        }

        if (needsSetup)
        {
            AutoSetup();
            if (!EditorPrefs.GetBool(DoneKey, false))
                return;
        }

        if (!EditorPrefs.GetBool(VisualTuningKey, false))
            AutoApplyVisualTuning();

        if (EditorPrefs.GetBool(DoneKey, false) && EditorPrefs.GetBool(VisualTuningKey, false))
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
    }

    private static void AutoSetup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogWarning("[WeaponSystemSetup] SampleScene is not the active scene. Open it and use Tools > Alien Shooter > Setup Weapon System.");
            return;
        }

        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            Debug.LogError("[WeaponSystemSetup] Could not find 'Player' in SampleScene.");
            return;
        }

        if (IsAlreadySetUp(player))
        {
            EditorPrefs.SetBool(DoneKey, true);
            return;
        }

        try
        {
            RunSetup(scene, player);
            EditorPrefs.SetBool(DoneKey, true);
            EditorPrefs.SetBool(VisualTuningKey, true);
        }
        catch (System.Exception exception)
        {
            Debug.LogError("[WeaponSystemSetup] Setup failed: " + exception);
        }
    }

    /// <summary>
    /// Fixes the in-scene gun sprites created by the first setup pass: the 512x512 PNGs have a lot
    /// of transparent padding and were scaled far too large, covering the player. This also moves
    /// the weapons to the side of the player and aligns each FirePoint with the visible muzzle.
    /// Values that no longer match the old defaults are treated as manual tweaks and left alone.
    /// </summary>
    private static void AutoApplyVisualTuning()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            Debug.LogWarning("[WeaponSystemSetup] SampleScene is not the active scene. Open it and use Tools > Alien Shooter > Setup Weapon System.");
            return;
        }

        GameObject player = GameObject.Find("Player");
        Transform pivot = player != null ? player.transform.Find(PivotName) : null;
        if (pivot == null)
            return;

        Sprite vectorSprite = LoadSprite(VectorSpritePath);
        Sprite scarSprite = LoadSprite(ScarSpritePath);

        WeaponConfig vectorConfig = CreateVectorConfig();
        vectorConfig.Sprite = vectorSprite;
        WeaponConfig scarConfig = CreateScarConfig();
        scarConfig.Sprite = scarSprite;

        bool changed = false;
        changed |= ApplyVisualTuning(pivot.Find("Vector"), vectorConfig);
        changed |= ApplyVisualTuning(pivot.Find("SCAR"), scarConfig);
        changed |= ApplyHudIconTuning(scarSprite);

        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (EditorSceneManager.SaveScene(scene))
                Debug.Log("[WeaponSystemSetup] Fixed weapon sprite sizes/positions, SCAR sprite and muzzle FirePoints; scene saved.");
            else
                Debug.LogWarning("[WeaponSystemSetup] Weapon visual tuning applied in memory but the scene could not be saved.");
        }

        EditorPrefs.SetBool(VisualTuningKey, true);
    }

    private static bool ApplyHudIconTuning(Sprite scarSprite)
    {
        if (scarSprite == null)
            return false;

        GameObject canvasObject = GameObject.Find("Canvas");
        Transform hudTransform = canvasObject != null ? canvasObject.transform.Find("HUD") : null;
        Transform weaponsPanel = hudTransform != null ? hudTransform.Find("Weapons") : null;
        Transform slot2Background = weaponsPanel != null ? weaponsPanel.Find("Weapon 2 Background") : null;
        Transform slot2Icon = slot2Background != null ? slot2Background.Find("Weapon 2") : null;
        if (slot2Icon == null)
            return false;

        Image iconImage = slot2Icon.GetComponent<Image>();
        if (iconImage == null)
            return false;

        bool changed = false;

        if (iconImage.sprite != scarSprite)
        {
            iconImage.sprite = scarSprite;
            changed = true;
        }

        if (!iconImage.preserveAspect)
        {
            iconImage.preserveAspect = true;
            changed = true;
        }

        // The sliced SCAR sprite is 96x32 (tightly cropped), unlike the padded 512x512 Vector art.
        Vector3 iconScale = new Vector3(0.5f, 0.5f, 1f);
        if ((slot2Icon.localScale - iconScale).sqrMagnitude > 0.0001f)
        {
            slot2Icon.localScale = iconScale;
            changed = true;
        }

        return changed;
    }

    private static bool ApplyVisualTuning(Transform weapon, WeaponConfig config)
    {
        if (weapon == null)
            return false;

        bool changed = false;

        if (config.Sprite != null)
        {
            SpriteRenderer renderer = weapon.GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sprite != config.Sprite)
            {
                renderer.sprite = config.Sprite;
                changed = true;
            }
        }

        Vector3 scale = weapon.localScale;
        if (Mathf.Approximately(scale.x, config.LegacyUniformScale)
            && Mathf.Approximately(scale.y, config.LegacyUniformScale))
        {
            weapon.localScale = new Vector3(config.UniformScale, config.UniformScale, 1f);
            changed = true;
        }

        if (weapon.localPosition.sqrMagnitude < 0.0001f)
        {
            weapon.localPosition = config.LocalPosition;
            changed = true;
        }

        Transform firePoint = weapon.Find("FirePoint");
        if (firePoint != null && changed)
        {
            Vector3 fp = firePoint.localPosition;
            Vector2 fp2 = new Vector2(fp.x, fp.y);
            if ((fp2 - config.LegacyFirePointLocalPosition).sqrMagnitude < 0.0001f)
            {
                firePoint.localPosition = new Vector3(
                    config.FirePointLocalPosition.x,
                    config.FirePointLocalPosition.y,
                    0f);
            }
        }

        return changed;
    }

    private static WeaponConfig CreateVectorConfig()
    {
        return new WeaponConfig
        {
            ObjectName = "Vector",
            DisplayName = "Vector",
            LocalPosition = new Vector3(0.40f, -0.18f, 0f),
            UniformScale = 0.68f,
            // The 512x512 PNG is mostly transparent padding; the visible gun spans x 184..315,
            // y 224..291. Muzzle = right edge at the barrel centre (image y ~249.5).
            FirePointLocalPosition = new Vector2(0.66f, 0.065f),
            LegacyUniformScale = 2.6f,
            LegacyFirePointLocalPosition = new Vector2(0.34f, 0.033f),
            FireRate = 12f,
            Damage = 12,
            ProjectileSpeed = 18f,
            MagazineSize = 30,
            ReserveAmmo = 120,
            ReloadTime = 1.6f,
        };
    }

    private static WeaponConfig CreateScarConfig()
    {
        return new WeaponConfig
        {
            ObjectName = "SCAR",
            DisplayName = "SCAR",
            LocalPosition = new Vector3(0.42f, -0.24f, 0f),
            UniformScale = 1.1f,
            // [design] Assault_rifle_V1.00.png is a 96x32 slice; the visible gun spans x 3..85,
            // y 3..30. Muzzle = right edge (x 85) at the barrel centre (image y ~9).
            FirePointLocalPosition = new Vector2(0.42f, 0.07f),
            LegacyUniformScale = 2.2f,
            LegacyFirePointLocalPosition = new Vector2(0.43f, 0f),
            FireRate = 6f,
            Damage = 25,
            ProjectileSpeed = 20f,
            MagazineSize = 25,
            ReserveAmmo = 100,
            ReloadTime = 2.0f,
        };
    }

    private static bool IsAlreadySetUp(GameObject player)
    {
        if (player.GetComponent<WeaponSwitcher>() == null)
            return false;

        Transform pivot = player.transform.Find(PivotName);
        if (pivot == null || pivot.Find("Vector") == null || pivot.Find("SCAR") == null)
            return false;

        GameObject canvasObject = GameObject.Find("Canvas");
        Transform weaponsPanel = canvasObject != null ? canvasObject.transform.Find("HUD/Weapons") : null;
        return weaponsPanel != null && weaponsPanel.GetComponent<WeaponUI>() != null;
    }

    [MenuItem("Tools/Alien Shooter/Setup Weapon System")]
    private static void SetupFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Weapon System", "Exit Play Mode before running the weapon setup.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            EditorUtility.DisplayDialog("Weapon System", "Open Assets/Scenes/SampleScene.unity first.", "OK");
            return;
        }

        GameObject player = GameObject.Find("Player");
        if (player == null)
        {
            EditorUtility.DisplayDialog("Weapon System", "Could not find 'Player' in the scene.", "OK");
            return;
        }

        try
        {
            RunSetup(scene, player);
            EditorPrefs.SetBool(DoneKey, true);
            EditorPrefs.SetBool(VisualTuningKey, true);
        }
        catch (System.Exception exception)
        {
            Debug.LogError("[WeaponSystemSetup] Setup failed: " + exception);
            EditorUtility.DisplayDialog("Weapon System", "Setup failed: " + exception.Message, "OK");
        }
    }

    private static void RunSetup(Scene scene, GameObject player)
    {
        // ------------------------------------------------------------------
        // 1. Assets
        // ------------------------------------------------------------------
        Sprite vectorSprite = LoadSprite(VectorSpritePath);
        Sprite scarSprite = LoadSprite(ScarSpritePath);

        if (vectorSprite == null || scarSprite == null)
            throw new System.Exception("Could not load the gun sprites. Check the PNG import settings.");

        GameObject projectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
        if (projectilePrefab == null)
            throw new System.Exception("Missing projectile prefab: " + ProjectilePath);

        InputActionReference moveRef = FindActionReference("Move");
        InputActionReference lookRef = FindActionReference("Look");
        InputActionReference shootRef = FindActionReference("Shoot");
        InputActionReference slot1Ref = FindActionReference("Previous");
        InputActionReference slot2Ref = FindActionReference("Next");
        InputActionReference reloadRef = FindActionReference("Reload");

        if (shootRef == null || slot1Ref == null || slot2Ref == null)
            throw new System.Exception("Could not resolve Shoot/Previous/Next input actions.");

        if (reloadRef == null)
            Debug.LogWarning("[WeaponSystemSetup] 'Reload' action was not found in InputSystem_Actions.inputactions. R-key reload is not wired.");

        // ------------------------------------------------------------------
        // 2. Clean up previous setup (keeps the original Player components intact)
        // ------------------------------------------------------------------
        Transform oldPivot = player.transform.Find(PivotName);
        if (oldPivot != null)
            Object.DestroyImmediate(oldPivot.gameObject);

        Weapon oldWeaponOnPlayer = player.GetComponent<Weapon>();
        if (oldWeaponOnPlayer != null)
            Object.DestroyImmediate(oldWeaponOnPlayer);

        Transform oldFirePoint = player.transform.Find("Fire Point");
        if (oldFirePoint != null)
            Object.DestroyImmediate(oldFirePoint.gameObject);

        WeaponSwitcher oldSwitcher = player.GetComponent<WeaponSwitcher>();
        if (oldSwitcher != null)
            Object.DestroyImmediate(oldSwitcher);

        // ------------------------------------------------------------------
        // 3. WeaponPivot (aims at the mouse, holds both guns)
        // ------------------------------------------------------------------
        GameObject pivot = new GameObject(PivotName);
        pivot.transform.SetParent(player.transform, false);
        pivot.transform.localPosition = Vector3.zero;
        pivot.transform.localRotation = Quaternion.identity;
        pivot.transform.localScale = Vector3.one;

        WeaponHolder holder = pivot.AddComponent<WeaponHolder>();
        SetObjectReference(holder, "aimAction", lookRef);

        SpriteRenderer playerRenderer = player.GetComponent<SpriteRenderer>();
        Material spriteMaterial = playerRenderer != null ? playerRenderer.sharedMaterial : null;
        const int weaponSortingOrder = 1;

        // ------------------------------------------------------------------
        // 4. Weapons: slot 1 = Vector, slot 2 = SCAR
        // ------------------------------------------------------------------
        WeaponConfig vectorConfig = CreateVectorConfig();
        vectorConfig.Sprite = vectorSprite;
        WeaponConfig scarConfig = CreateScarConfig();
        scarConfig.Sprite = scarSprite;

        Weapon vectorWeapon = CreateWeapon(pivot.transform, vectorConfig, projectilePrefab, spriteMaterial, weaponSortingOrder);
        Weapon scarWeapon = CreateWeapon(pivot.transform, scarConfig, projectilePrefab, spriteMaterial, weaponSortingOrder);

        // Only the starting weapon is active in the scene; the switcher enforces this at runtime too.
        scarWeapon.gameObject.SetActive(false);

        // If an earlier prototype weapon rig exists under Player (e.g. a 'Weapon' child with a
        // WeaponHolder), keep it in the scene but disable it so it cannot fight the new pivot.
        Transform legacyRig = player.transform.Find("Weapon");
        if (legacyRig != null && legacyRig != pivot.transform)
        {
            WeaponHolder legacyHolder = legacyRig.GetComponent<WeaponHolder>();
            if (legacyHolder != null)
                SetObjectReference(legacyHolder, "aimAction", lookRef);

            if (legacyHolder != null
                && legacyRig.GetComponent<Weapon>() == null
                && legacyRig.gameObject.activeSelf)
            {
                legacyRig.gameObject.SetActive(false);
                Debug.Log("[WeaponSystemSetup] Disabled the earlier prototype rig '" + legacyRig.name + "' under Player (kept in the scene).");
            }
        }

        // ------------------------------------------------------------------
        // 5. WeaponSwitcher on Player (single owner of Shoot / slot / Reload input)
        // ------------------------------------------------------------------
        WeaponSwitcher switcher = player.AddComponent<WeaponSwitcher>();
        SerializedObject switcherSo = new SerializedObject(switcher);
        SetObjectArray(switcherSo.FindProperty("weapons"), new Object[] { vectorWeapon, scarWeapon });
        switcherSo.FindProperty("startingIndex").intValue = 0;
        switcherSo.FindProperty("shootAction").objectReferenceValue = shootRef;
        switcherSo.FindProperty("slot1Action").objectReferenceValue = slot1Ref;
        switcherSo.FindProperty("slot2Action").objectReferenceValue = slot2Ref;
        switcherSo.FindProperty("reloadAction").objectReferenceValue = reloadRef;
        switcherSo.ApplyModifiedPropertiesWithoutUndo();

        // Re-wire the Player's existing input references as well (fileIDs can change after an input asset reimport).
        PlayerController playerController = player.GetComponent<PlayerController>();
        if (playerController != null)
        {
            SerializedObject playerControllerSo = new SerializedObject(playerController);
            SetObjectReference(playerControllerSo, "moveAction", moveRef);
            SetObjectReference(playerControllerSo, "aimAction", lookRef);
            playerControllerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------
        // 6. HUD slots + WeaponUI on Canvas/HUD/Weapons
        // ------------------------------------------------------------------
        GameObject canvasObject = GameObject.Find("Canvas");
        Transform hudTransform = canvasObject != null ? canvasObject.transform.Find("HUD") : null;
        Transform weaponsPanel = hudTransform != null ? hudTransform.Find("Weapons") : null;

        if (weaponsPanel == null)
            throw new System.Exception("Could not find Canvas/HUD/Weapons in the scene.");

        Transform slot1Background = weaponsPanel.Find("Weapon 1 Background");
        Transform slot2Background = weaponsPanel.Find("Weapon 2 Background");
        Transform slot1Icon = slot1Background != null ? slot1Background.Find("Weapon 1") : null;
        Transform slot2Icon = slot2Background != null ? slot2Background.Find("Weapon 2") : null;
        Transform bulletTransform = weaponsPanel.Find("Bullet");
        Transform ammoTextTransform = bulletTransform != null ? bulletTransform.Find("Text (TMP)") : null;

        if (slot1Background == null || slot2Background == null || slot1Icon == null || slot2Icon == null || ammoTextTransform == null)
            throw new System.Exception("HUD weapon slots are missing or renamed. Expected Weapon 1/2 Background, Weapon 1/2 and Bullet/Text (TMP).");

        Image slot1BackgroundImage = slot1Background.GetComponent<Image>();
        Image slot2BackgroundImage = slot2Background.GetComponent<Image>();
        Image slot1IconImage = slot1Icon.GetComponent<Image>();
        Image slot2IconImage = slot2Icon.GetComponent<Image>();
        TMP_Text ammoText = ammoTextTransform.GetComponent<TMP_Text>();

        if (slot1BackgroundImage == null || slot2BackgroundImage == null || slot1IconImage == null || slot2IconImage == null || ammoText == null)
            throw new System.Exception("HUD weapon slot components are missing Image/TMP_Text.");

        slot1IconImage.sprite = vectorSprite;
        slot1IconImage.preserveAspect = true;
        slot2IconImage.sprite = scarSprite;
        slot2IconImage.preserveAspect = true;

        // The 512x512 Vector art has large transparent padding, so its icon is scaled up; the
        // SCAR art is a tightly cropped 96x32 slice, so it only needs a small icon scale.
        slot1Icon.localScale = new Vector3(1.7f, 1.7f, 1f);
        slot2Icon.localScale = new Vector3(0.5f, 0.5f, 1f);
        slot1Icon.localPosition = Vector3.zero;
        slot2Icon.localPosition = Vector3.zero;

        WeaponUI oldUi = weaponsPanel.GetComponent<WeaponUI>();
        if (oldUi != null)
            Object.DestroyImmediate(oldUi);

        WeaponUI weaponUI = weaponsPanel.gameObject.AddComponent<WeaponUI>();
        SerializedObject uiSo = new SerializedObject(weaponUI);
        uiSo.FindProperty("weaponSwitcher").objectReferenceValue = switcher;
        uiSo.ApplyModifiedPropertiesWithoutUndo();

        // ------------------------------------------------------------------
        // 7. Save the scene
        // ------------------------------------------------------------------
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.Exception("Unity could not save " + scene.path);

        AssetDatabase.SaveAssets();
        Debug.Log("[WeaponSystemSetup] Vector + SCAR weapon system created and saved in " + scene.path);
    }

    private static Weapon CreateWeapon(
        Transform pivot,
        WeaponConfig config,
        GameObject projectilePrefab,
        Material spriteMaterial,
        int sortingOrder)
    {
        GameObject weaponObject = new GameObject(config.ObjectName);
        weaponObject.transform.SetParent(pivot, false);
        weaponObject.transform.localPosition = config.LocalPosition;
        weaponObject.transform.localRotation = Quaternion.identity;
        weaponObject.transform.localScale = new Vector3(config.UniformScale, config.UniformScale, 1f);

        SpriteRenderer renderer = weaponObject.AddComponent<SpriteRenderer>();
        renderer.sprite = config.Sprite;
        renderer.color = Color.white;
        renderer.sortingOrder = sortingOrder;
        if (spriteMaterial != null)
            renderer.sharedMaterial = spriteMaterial;

        GameObject firePointObject = new GameObject("FirePoint");
        firePointObject.transform.SetParent(weaponObject.transform, false);
        firePointObject.transform.localPosition = config.FirePointLocalPosition;
        firePointObject.transform.localRotation = Quaternion.identity;
        firePointObject.transform.localScale = Vector3.one;

        Weapon weapon = weaponObject.AddComponent<Weapon>();
        SerializedObject weaponSo = new SerializedObject(weapon);
        weaponSo.FindProperty("weaponName").stringValue = config.DisplayName;
        const string sounds = "Assets/Audio/Snake's Authentic Gun Sounds And More/Snake's Authentic Gun Sounds/";
        bool vector = config.ObjectName == "Vector";
        string shot = vector ? "Isolated/5.56/WAV/556 Single Isolated WAV.wav" : "Full Sound/7.62x39/WAV/762x39 Single WAV.wav";
        string reload = sounds + "Reloads, Cycling & More/WAV/" + (vector ? "Angel Mag" : "AR") + " Reload Part ";
        weaponSo.FindProperty("shotSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(sounds + shot);
        weaponSo.FindProperty("magazineOut").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(reload + "1 WAV.wav");
        weaponSo.FindProperty("magazineIn").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(reload + "2 WAV.wav");
        weaponSo.FindProperty("projectilePrefab").objectReferenceValue = projectilePrefab;
        weaponSo.FindProperty("firePoint").objectReferenceValue = firePointObject.transform;
        weaponSo.FindProperty("fireRate").floatValue = config.FireRate;
        weaponSo.FindProperty("damage").intValue = config.Damage;
        weaponSo.FindProperty("projectileSpeed").floatValue = config.ProjectileSpeed;
        weaponSo.FindProperty("magazineSize").intValue = config.MagazineSize;
        weaponSo.FindProperty("reserveAmmo").intValue = config.ReserveAmmo;
        weaponSo.FindProperty("reloadTime").floatValue = config.ReloadTime;
        weaponSo.FindProperty("infiniteReserve").boolValue = false;
        weaponSo.ApplyModifiedPropertiesWithoutUndo();

        return weapon;
    }

    private static Sprite LoadSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError("[WeaponSystemSetup] Missing texture at " + path);
            return null;
        }

        bool changed = false;

        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }

        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            changed = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }

        if (changed)
            importer.SaveAndReimport();

        // Single textures expose the sprite as the asset itself; sliced (Multiple) textures such
        // as the SCAR art expose their slices as sub-assets.
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

        return sprite;
    }

    private static InputActionReference FindActionReference(string actionName)
    {
        return AssetDatabase.LoadAllAssetsAtPath(ActionsPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(reference =>
                reference.action != null && reference.action.name == actionName);
    }

    private static void SetObjectReference(Object target, string propertyName, Object value)
    {
        SerializedObject serializedObject = new SerializedObject(target);
        SetObjectReference(serializedObject, propertyName, value);
        serializedObject.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObjectReference(SerializedObject serializedObject, string propertyName, Object value)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            Debug.LogWarning("[WeaponSystemSetup] Property '" + propertyName + "' not found on " + serializedObject.targetObject.GetType().Name);
            return;
        }

        property.objectReferenceValue = value;
    }

    private static void SetObjectArray(SerializedProperty property, Object[] values)
    {
        if (property == null)
        {
            Debug.LogWarning("[WeaponSystemSetup] Array property not found while wiring WeaponUI/WeaponSwitcher.");
            return;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
#endif
