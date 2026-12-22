using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Slices the Tiny Enemies Vol1 sheets and generates AnimationClips, AnimatorControllers and
/// enemy prefabs inside Unity. Existing artwork is never modified: each sheet is copied into
/// "Tiny Enemies Vol1/Sprites" and the copy is sliced as a Multiple sprite sheet.
///
/// Batch usage:
///   Unity.exe -batchmode -projectPath <project> -executeMethod TinyEnemiesSetup.BuildAll -quit -logFile <log>
///   Unity.exe -batchmode -projectPath <project> -executeMethod TinyEnemiesSetup.VerifyAll -quit -logFile <log>
/// Menu: Tools > Alien Shooter > Tiny Enemies > Rebuild All / Verify All
/// </summary>
public static class TinyEnemiesSetup
{
    private const string Root = "Assets/Tiny Enemies Vol1";
    private const int Cell = 16;
    private const float Ppu = 16f;
    private const string ExistingEnemyPrefabPath = "Assets/Prefabs/Enemy.prefab";
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string DefaultEnemy = "Imp";
    private const string DefaultPalette = "Red";
    private const string DefaultDirection = "Right";
    private const float DeathHoldPadding = 0.1f;

    private static readonly string[] Directions = { "Down", "Right", "Up", "Left" };
    private static readonly int[] StandardDirRows = { 0, 1, 2, 3 };
    private static readonly int[] ToadDirRows = { 0, 3, 2, 1 };

    private sealed class ClipRecipe
    {
        public string ClipName;
        public int Col;
        public int FrameCount;
        public string SpriteGroup;
        public float Fps;
        public bool Loop;
        public int SkipWhenRowInBlockAtLeast = -1;
        public bool SharedPerPalette;
    }

    private sealed class EnemyDef
    {
        public string Name;
        public string File;
        public int Cols;
        public string[] Palettes;
        public int[] DirRows = StandardDirRows;
        public List<ClipRecipe> Recipes = new List<ClipRecipe>();
    }

    private sealed class SliceInfo
    {
        public string Name;
        public int Row;
        public int Col;
        public int BottomLeftX;
        public int BottomLeftY;
        public GUID Guid;
    }

    private static ClipRecipe Clip(string clipName, int col, int frameCount, string spriteGroup, float fps, bool loop)
    {
        return new ClipRecipe { ClipName = clipName, Col = col, FrameCount = frameCount, SpriteGroup = spriteGroup, Fps = fps, Loop = loop };
    }

    private static ClipRecipe CombinedHit()
    {
        return Clip("Hit", 0, 1, "HitDeath", 8f, false);
    }

    private static List<EnemyDef> BuildDefs()
    {
        var defs = new List<EnemyDef>();

        // Bear: IDLE 0-3, WALK 4-7, ATK 8-11, HIT/DEATH 12-15 (combined, 4 cells)
        defs.Add(new EnemyDef
        {
            Name = "Bear", File = "Bear_16x16.png", Cols = 16,
            Palettes = new[] { "Brown", "Gold", "Blue", "White" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                CombinedHitAt(12),
                Clip("Death", 12, 4, "HitDeath", 8f, false),
            }
        });

        // Beholder: IDLE 0-3, WALK 4-7, ATK 8-11, PROJECTILE 12-15, HIT 16-19, DEATH 20-23
        defs.Add(new EnemyDef
        {
            Name = "Beholder", File = "Beholder_16x16.png", Cols = 24,
            Palettes = new[] { "Navy", "Teal", "Red", "Blue", "Green" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                Clip("Projectile", 12, 4, "Projectile", 12f, true),
                Clip("Hit", 16, 4, "Hit", 8f, false),
                Clip("Death", 20, 4, "Death", 8f, false),
            }
        });

        // Creature: IDLE 0-3, WALK 4-7, ATK 8-11, HIT/DEATH 12-15 (combined, 4 cells)
        defs.Add(new EnemyDef
        {
            Name = "Creature", File = "Creature_16x16.png", Cols = 16,
            Palettes = new[] { "Blue", "Teal", "Orange", "Red", "Purple" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                CombinedHitAt(12),
                Clip("Death", 12, 4, "HitDeath", 8f, false),
            }
        });

        // Ghost: IDLE 0-3, WALK 4-7, ATK 8-11, HIT/DEATH 12-13 (combined, 2 cells), extras at 14 and 15
        defs.Add(new EnemyDef
        {
            Name = "Ghost", File = "Ghost_16x16.png", Cols = 16,
            Palettes = new[] { "White", "Red", "Blue", "Green", "Yellow", "Grey" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                CombinedHitAt(12),
                Clip("Death", 12, 2, "HitDeath", 8f, false),
            }
        });

        // Imp: IDLE 0-3, WALK 4-7, ATK 8-11, PROJECTILE 12-15, HIT/DEATH 16-19 (combined, 4 cells)
        defs.Add(new EnemyDef
        {
            Name = "Imp", File = "Imp_16x16.png", Cols = 20,
            Palettes = new[] { "Red", "Cyan", "Green", "Blue", "Yellow" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                Clip("Projectile", 12, 4, "Projectile", 12f, true),
                CombinedHitAt(16),
                Clip("Death", 16, 4, "HitDeath", 8f, false),
            }
        });

        // Mushrooms: IDLE 0-3, WALK 4-7, ATK 8-11, HIT 12-15, DEATH 16-19 (separate)
        defs.Add(new EnemyDef
        {
            Name = "Mushrooms", File = "Mushrooms_16x16.png", Cols = 20,
            Palettes = new[] { "Red", "Teal", "Pink", "Green", "Brown", "Blue" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                Clip("Hit", 12, 4, "Hit", 8f, false),
                Clip("Death", 16, 4, "Death", 8f, false),
            }
        });

        // Necromancer: IDLE/WALK 0-3 (shared), ATK 4-7, PROJECTILE 8-11, HIT/DEATH 12-15 (combined)
        defs.Add(new EnemyDef
        {
            Name = "Necromancer", File = "Necromancer_16x16.png", Cols = 16,
            Palettes = new[] { "Purple", "Red", "Blue", "Brown" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 0, 4, "Idle", 10f, true),
                Clip("Attack", 4, 4, "Attack", 12f, false),
                new ClipRecipe { ClipName = "Projectile", Col = 8, FrameCount = 4, SpriteGroup = "Projectile", Fps = 12f, Loop = true, SkipWhenRowInBlockAtLeast = 2 },
                CombinedHitAt(12),
                Clip("Death", 12, 4, "HitDeath", 8f, false),
            }
        });

        // Shadow: IDLE 0-3, WALK 4-7, ATK 8-11, HIT/DEATH 12-15 (combined, 4 cells)
        defs.Add(new EnemyDef
        {
            Name = "Shadow", File = "Shadow_16x16.png", Cols = 16,
            Palettes = new[] { "Yellow", "Teal", "Red", "Lime", "Blue" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                CombinedHitAt(12),
                Clip("Death", 12, 4, "HitDeath", 8f, false),
            }
        });

        // Spider: IDLE 0-3, WALK 4-7, ATK 8-11, DEATH 12-15 (Death only in the first row of each palette block)
        defs.Add(new EnemyDef
        {
            Name = "Spider", File = "Spider_16x16.png", Cols = 16,
            Palettes = new[] { "Blue", "Green", "Teal", "Red", "Brown" },
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                new ClipRecipe { ClipName = "Death", Col = 12, FrameCount = 4, SpriteGroup = "Death", Fps = 8f, Loop = false, SharedPerPalette = true },
            }
        });

        // Toad: IDLE 0-3, WALK 4-7, ATK 8-11, HIT/DEATH 12-13 (combined, 2 cells)
        // Direction rows are ordered Down, Left, Up, Right in the sheet (row 2 faces left, row 4 faces right).
        defs.Add(new EnemyDef
        {
            Name = "Toad", File = "Toad_16x16.png", Cols = 14,
            Palettes = new[] { "Blue", "Green", "Red", "Grey", "Pink" },
            DirRows = ToadDirRows,
            Recipes = new List<ClipRecipe>
            {
                Clip("Idle", 0, 4, "Idle", 6f, true),
                Clip("Walk", 4, 4, "Walk", 10f, true),
                Clip("Attack", 8, 4, "Attack", 12f, false),
                CombinedHitAt(12),
                Clip("Death", 12, 2, "HitDeath", 8f, false),
            }
        });

        return defs;
    }

    private static ClipRecipe CombinedHitAt(int col)
    {
        return new ClipRecipe { ClipName = "Hit", Col = col, FrameCount = 1, SpriteGroup = "HitDeath", Fps = 8f, Loop = false };
    }

    // ------------------------------------------------------------------ build

    [MenuItem("Tools/Alien Shooter/Tiny Enemies/Rebuild All")]
    public static void BuildAll()
    {
        var log = new StringBuilder();
        int totalSprites = 0, totalClips = 0, totalControllers = 0, totalPrefabs = 0, totalSkippedEmpty = 0;

        try
        {
            AssetDatabase.Refresh();
            var defs = BuildDefs();

            // Reuse the material from the existing Enemy prefab (never assume a built-in material).
            Material spriteMaterial = null;
            Sprite oldSprite = null;
            if (File.Exists(FullPath(ExistingEnemyPrefabPath)))
            {
                var oldRoot = PrefabUtility.LoadPrefabContents(ExistingEnemyPrefabPath);
                var oldRenderer = oldRoot.GetComponent<SpriteRenderer>();
                if (oldRenderer != null)
                {
                    spriteMaterial = oldRenderer.sharedMaterial;
                    oldSprite = oldRenderer.sprite;
                }
                PrefabUtility.UnloadPrefabContents(oldRoot);
            }

            log.AppendLine("Tiny Enemies build report - Unity " + Application.unityVersion + " - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            log.AppendLine("Material reused from existing Enemy.prefab: " + (spriteMaterial != null ? AssetDatabase.GetAssetPath(spriteMaterial) : "<none>"));
            log.AppendLine("Previous Enemy.prefab sprite: " + (oldSprite != null ? oldSprite.name : "<none>"));
            log.AppendLine();

            EnsureFolder(Root + "/Sprites");
            EnsureFolder(Root + "/Animations");
            EnsureFolder(Root + "/Animator Controllers");
            EnsureFolder(Root + "/Prefabs");

            var spriteMaps = new Dictionary<string, Dictionary<string, Sprite>>();
            var enemyReports = new List<string>();

            // 1. Slice each sheet copy into individual sprites.
            foreach (var def in defs)
            {
                int emptySkipped, duplicateExtrasSkipped;
                int spriteCount;
                var map = SliceSheet(def, out spriteCount, out emptySkipped, out duplicateExtrasSkipped);
                spriteMaps[def.Name] = map;
                totalSprites += spriteCount;
                totalSkippedEmpty += emptySkipped + duplicateExtrasSkipped;
                enemyReports.Add(string.Format(
                    "{0,-12} sheet={1,-22} cols={2,2} dataRows={3,2} palettes={4} sprites={5,4} skippedEmpty={6,3} skippedDuplicateExtras={7,2}",
                    def.Name, def.File, def.Cols, def.Palettes.Length * 4, def.Palettes.Length, spriteCount, emptySkipped, duplicateExtrasSkipped));
            }

            // 2. Clips, controllers and prefabs.
            var prefabReport = new StringBuilder();
            var variantReport = new StringBuilder();
            variantReport.AppendLine("Enemy\tPalette\tDirection\tController\tPrefab\tClips\tDeathLength\tDeathDelay");

            foreach (var def in defs)
            {
                var sheetSprites = spriteMaps[def.Name];
                int enemyClips = 0, enemyControllers = 0, enemyPrefabs = 0;

                // Ghost extras: two unlabelled single-cell extras (sparkle / burst ring), identical in every row.
                if (def.Name == "Ghost")
                {
                    enemyClips += CreateExtraClips(def, sheetSprites, log);
                }

                for (int block = 0; block < def.Palettes.Length; block++)
                {
                    string palette = def.Palettes[block];
                    int paletteClips = 0;
                    var sharedClips = new Dictionary<string, AnimationClip>();

                    // Shared per-palette clips (Spider Death) are built first from the Down row.
                    foreach (var recipe in def.Recipes.Where(r => r.SharedPerPalette))
                    {
                        string srcDir = Directions[Array.IndexOf(def.DirRows, 0)];
                        var frames = CollectFrames(sheetSprites, def, palette, srcDir, recipe);
                        string clipPath = SharedClipPath(def.Name, palette, recipe.ClipName);
                        EnsureFolder(Path.GetDirectoryName(clipPath).Replace('\\', '/'));
                        string clipName = def.Name + "_" + palette + "_" + recipe.ClipName;
                        var clip = CreateClipAsset(clipPath, clipName, frames, recipe.Fps, recipe.Loop);
                        sharedClips[recipe.ClipName] = clip;
                        paletteClips++;
                        enemyClips++;
                        totalClips++;
                    }

                    for (int dirIdx = 0; dirIdx < Directions.Length; dirIdx++)
                    {
                        string dir = Directions[dirIdx];
                        int rib = def.DirRows[dirIdx];
                        var clipMap = new Dictionary<string, AnimationClip>();

                        foreach (var recipe in def.Recipes)
                        {
                            if (recipe.SkipWhenRowInBlockAtLeast >= 0 && rib >= recipe.SkipWhenRowInBlockAtLeast)
                                continue;

                            AnimationClip clip;
                            if (recipe.SharedPerPalette)
                            {
                                clip = sharedClips[recipe.ClipName];
                            }
                            else
                            {
                                var frames = CollectFrames(sheetSprites, def, palette, dir, recipe);
                                string clipPath = VariantClipPath(def.Name, palette, dir, recipe.ClipName);
                                EnsureFolder(Path.GetDirectoryName(clipPath).Replace('\\', '/'));
                                string clipName = def.Name + "_" + palette + "_" + dir + "_" + recipe.ClipName;
                                clip = CreateClipAsset(clipPath, clipName, frames, recipe.Fps, recipe.Loop);
                                paletteClips++;
                                enemyClips++;
                                totalClips++;
                            }
                            clipMap[recipe.ClipName] = clip;
                        }

                        foreach (string required in new[] { "Idle", "Walk", "Attack", "Hit", "Death" })
                        {
                            if (!clipMap.ContainsKey(required))
                                throw new InvalidOperationException(def.Name + " " + palette + " " + dir + " is missing clip " + required);
                        }

                        // Animator controller
                        string controllerPath = ControllerPath(def.Name, palette, dir);
                        EnsureFolder(Path.GetDirectoryName(controllerPath).Replace('\\', '/'));
                        var controller = CreateController(controllerPath, clipMap);
                        enemyControllers++;
                        totalControllers++;

                        // Prefab
                        float deathDelay = clipMap["Death"].length + DeathHoldPadding;
                        string idleSpriteName = def.Name + "_" + palette + "_" + dir + "_Idle_f0";
                        Sprite idleSprite;
                        if (!sheetSprites.TryGetValue(idleSpriteName, out idleSprite))
                            throw new InvalidOperationException("Missing sprite " + idleSpriteName);

                        string prefabPath = PrefabPath(def.Name, palette, dir);
                        EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
                        string prefabName = def.Name + "_" + palette + "_" + dir;
                        CreateEnemyPrefab(prefabPath, prefabName, spriteMaterial, idleSprite, controller, deathDelay, def, clipMap);
                        enemyPrefabs++;
                        totalPrefabs++;

                        string clipList = string.Join(",", clipMap.Keys.OrderBy(k => k).ToArray());
                        variantReport.AppendLine(string.Join("\t", new[]
                        {
                            def.Name, palette, dir, controllerPath, prefabPath, clipList,
                            clipMap["Death"].length.ToString("0.###"), deathDelay.ToString("0.###")
                        }));

                        if (def.Name == DefaultEnemy && palette == DefaultPalette && dir == DefaultDirection)
                        {
                            UpdateExistingEnemyPrefab(spriteMaterial, idleSprite, controller, deathDelay, log);
                        }
                    }

                    enemyReports.Add(string.Format(
                        "  palette {0,-8} clips={1} controllers={2} prefabs={3}",
                        palette, paletteClips, Directions.Length, Directions.Length));
                }

                enemyReports.Add(string.Format(
                    "  TOTAL {0,-12} clips={1} controllers={2} prefabs={3}", def.Name, enemyClips, enemyControllers, enemyPrefabs));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            log.AppendLine("PER-ENEMY SUMMARY");
            foreach (string line in enemyReports) log.AppendLine(line);
            log.AppendLine();
            log.AppendLine("TOTALS");
            log.AppendLine("Sheets copied & sliced: " + defs.Count);
            log.AppendLine("Sprites sliced: " + totalSprites);
            log.AppendLine("Cells deliberately not sliced (empty frames + duplicate Ghost extras): " + totalSkippedEmpty);
            log.AppendLine("AnimationClips created: " + totalClips);
            log.AppendLine("AnimatorControllers created: " + totalControllers);
            log.AppendLine("Prefabs created: " + totalPrefabs);
            log.AppendLine("Existing prefab updated in place: " + ExistingEnemyPrefabPath + " (" + DefaultEnemy + " " + DefaultPalette + " " + DefaultDirection + ")");
            log.AppendLine();
            log.AppendLine(variantReport.ToString());

            File.WriteAllText(ProjectFile("TinyEnemiesBuildReport.txt"), log.ToString());
            File.WriteAllText(ProjectFile("TinyEnemiesVariants.tsv"), variantReport.ToString());
            Debug.Log("[TinyEnemiesSetup] Build complete. sprites=" + totalSprites + " clips=" + totalClips + " controllers=" + totalControllers + " prefabs=" + totalPrefabs);
        }
        catch (Exception ex)
        {
            Debug.LogError("[TinyEnemiesSetup] BuildAll failed: " + ex);
            try { File.WriteAllText(ProjectFile("TinyEnemiesBuildError.txt"), ex.ToString() + Environment.NewLine + log); } catch { }
            throw;
        }
    }

    private static Dictionary<string, Sprite> SliceSheet(EnemyDef def, out int spriteCount, out int emptySkipped, out int duplicateExtrasSkipped)
    {
        string sourcePath = FullPath(Root + "/" + def.File);
        string sheetDir = Root + "/Sprites/" + def.Name;
        EnsureFolder(sheetDir);
        string destAssetPath = sheetDir + "/" + def.File;
        string destFullPath = FullPath(destAssetPath);
        File.Copy(sourcePath, destFullPath, true);
        AssetDatabase.ImportAsset(destAssetPath, ImportAssetOptions.ForceUpdate);

        // Temporarily make readable to detect populated cells from pixels.
        var importer = AssetImporter.GetAtPath(destAssetPath) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("No TextureImporter for " + destAssetPath);
        importer.isReadable = true;
        importer.SaveAndReimport();

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(destAssetPath);
        if (texture == null) throw new InvalidOperationException("Texture failed to load: " + destAssetPath);
        int w = texture.width, h = texture.height;
        if (w != def.Cols * Cell) throw new InvalidOperationException(def.File + " width " + w + " does not match expected cols " + def.Cols);
        int totalRows = h / Cell;
        if (h % Cell != 0) throw new InvalidOperationException(def.File + " height " + h + " is not a multiple of 16");
        if (totalRows - 1 != def.Palettes.Length * 4)
            throw new InvalidOperationException(def.File + " data rows " + (totalRows - 1) + " does not match palette count " + def.Palettes.Length);
        Color32[] pixels = texture.GetPixels32();

        // Column -> (sprite group label, group start column)
        var colMap = new Dictionary<int, KeyValuePair<string, int>>();
        foreach (var recipe in def.Recipes)
        {
            for (int i = 0; i < recipe.FrameCount; i++)
                colMap[recipe.Col + i] = new KeyValuePair<string, int>(recipe.SpriteGroup, recipe.Col);
        }

        var slices = new List<SliceInfo>();
        emptySkipped = 0;
        duplicateExtrasSkipped = 0;

        for (int r = 1; r < totalRows; r++)
        {
            int block = (r - 1) / 4;
            int rib = (r - 1) % 4;
            string palette = def.Palettes[block];
            int dirIdx = Array.IndexOf(def.DirRows, rib);
            if (dirIdx < 0) throw new InvalidOperationException("Bad direction row mapping");
            string dir = Directions[dirIdx];

            for (int c = 0; c < def.Cols; c++)
            {
                if (def.Name == "Ghost" && c >= 14)
                {
                    // Ghost cols 14-15 are the same two extras in every row; sliced once below.
                    if (r > 1 && (IsOccupied(pixels, w, h, r, c))) duplicateExtrasSkipped++;
                    continue;
                }

                KeyValuePair<string, int> group;
                if (!colMap.TryGetValue(c, out group)) continue;

                if (!IsOccupied(pixels, w, h, r, c))
                {
                    emptySkipped++;
                    continue;
                }

                string name = def.Name + "_" + palette + "_" + dir + "_" + group.Key + "_f" + (c - group.Value);
                slices.Add(new SliceInfo
                {
                    Name = name, Row = r, Col = c,
                    BottomLeftX = c * Cell, BottomLeftY = h - (r + 1) * Cell,
                    Guid = GUID.Generate()
                });
            }
        }

        if (def.Name == "Ghost")
        {
            if (!IsOccupied(pixels, w, h, 1, 14) || !IsOccupied(pixels, w, h, 1, 15))
                throw new InvalidOperationException("Ghost extras are expected at row 1 cols 14-15");
            slices.Add(new SliceInfo { Name = "Ghost_Extra_Sparkle", Row = 1, Col = 14, BottomLeftX = 14 * Cell, BottomLeftY = h - 2 * Cell, Guid = GUID.Generate() });
            slices.Add(new SliceInfo { Name = "Ghost_Extra_Burst", Row = 1, Col = 15, BottomLeftX = 15 * Cell, BottomLeftY = h - 2 * Cell, Guid = GUID.Generate() });
        }

        spriteCount = slices.Count;

        var factory = new SpriteDataProviderFactories();
        factory.Init();

        ConfigureFinalImporterSettings(importer);
        var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        dataProvider.InitSpriteEditorDataProvider();

        // First attempt: standard Unity bottom-left texture coordinates.
        SetSpriteRects(dataProvider, slices, false);
        dataProvider.Apply();
        importer.SaveAndReimport();

        int bad = CountBadSlices(destAssetPath, slices, false);
        if (bad > 0)
        {
            Debug.LogWarning("[TinyEnemiesSetup] " + def.Name + ": " + bad + " slices did not match bottom-left rect convention, retrying with top-left rect coordinates.");
            importer = AssetImporter.GetAtPath(destAssetPath) as TextureImporter;
            dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();
            SetSpriteRects(dataProvider, slices, true);
            dataProvider.Apply();
            importer.SaveAndReimport();
            bad = CountBadSlices(destAssetPath, slices, true);
            if (bad > 0) throw new InvalidOperationException(def.Name + ": " + bad + " sprites have unexpected texture rects after import.");
        }

        importer = AssetImporter.GetAtPath(destAssetPath) as TextureImporter;
        if (importer.isReadable)
        {
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        var result = new Dictionary<string, Sprite>();
        foreach (var sp in AssetDatabase.LoadAllAssetsAtPath(destAssetPath).OfType<Sprite>())
        {
            if (result.ContainsKey(sp.name)) throw new InvalidOperationException("Duplicate sprite name " + sp.name + " in " + destAssetPath);
            result[sp.name] = sp;
        }
        if (result.Count != slices.Count)
            throw new InvalidOperationException(def.Name + ": expected " + slices.Count + " sprites but imported " + result.Count);

        Debug.Log("[TinyEnemiesSetup] Sliced " + def.Name + ": " + result.Count + " sprites (skipped empty=" + emptySkipped + ", duplicate extras=" + duplicateExtrasSkipped + ")");
        return result;
    }

    private static bool IsOccupied(Color32[] pixels, int w, int h, int row, int col)
    {
        int x0 = col * Cell;
        int yTop = h - row * Cell;
        for (int y = yTop - Cell; y < yTop; y++)
        {
            int rowOffset = y * w;
            for (int x = x0; x < x0 + Cell; x++)
                if (pixels[rowOffset + x].a > 0) return true;
        }
        return false;
    }

    private static void ConfigureFinalImporterSettings(TextureImporter importer)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = Ppu;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 2048;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.isReadable = false;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)SpriteImportMode.Multiple;
        settings.spritePixelsPerUnit = Ppu;
        settings.filterMode = FilterMode.Point;
        settings.mipmapEnabled = false;
        settings.alphaIsTransparency = true;
        settings.npotScale = TextureImporterNPOTScale.None;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteExtrude = 0;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
    }

    private static void SetSpriteRects(ISpriteEditorDataProvider dataProvider, List<SliceInfo> slices, bool topLeftCoordinates)
    {
        var rects = new SpriteRect[slices.Count];
        for (int i = 0; i < slices.Count; i++)
        {
            var s = slices[i];
            int y = topLeftCoordinates ? s.Row * Cell : s.BottomLeftY;
            rects[i] = new SpriteRect
            {
                name = s.Name,
                spriteID = s.Guid,
                rect = new Rect(s.Col * Cell, y, Cell, Cell),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }
        dataProvider.SetSpriteRects(rects);
    }

    private static List<Sprite> CollectFrames(Dictionary<string, Sprite> sprites, EnemyDef def, string palette, string dir, ClipRecipe recipe)
    {
        var frames = new List<Sprite>();
        for (int i = 0; i < recipe.FrameCount; i++)
        {
            string key = def.Name + "_" + palette + "_" + dir + "_" + recipe.SpriteGroup + "_f" + i;
            Sprite sprite;
            if (!sprites.TryGetValue(key, out sprite))
                throw new InvalidOperationException("Missing sprite '" + key + "' for clip " + recipe.ClipName + " (" + palette + " " + dir + ")");
            frames.Add(sprite);
        }
        return frames;
    }

    private static int CountBadSlices(string sheetAssetPath, List<SliceInfo> slices, bool topLeftCoordinates)
    {
        var sprites = new Dictionary<string, Sprite>();
        foreach (var sp in AssetDatabase.LoadAllAssetsAtPath(sheetAssetPath).OfType<Sprite>())
            sprites[sp.name] = sp;
        int bad = 0;
        foreach (var s in slices)
        {
            Sprite sp;
            if (!sprites.TryGetValue(s.Name, out sp)) { bad++; continue; }
            var r = sp.textureRect;
            if (Mathf.Abs(r.width - Cell) > 0.01f || Mathf.Abs(r.height - Cell) > 0.01f ||
                Mathf.Abs(r.x - s.Col * Cell) > 0.01f || Mathf.Abs(r.y - s.BottomLeftY) > 0.01f)
                bad++;
        }
        return bad;
    }

    private static AnimationClip CreateClipAsset(string assetPath, string clipName, List<Sprite> frames, float fps, bool loop)
    {
        DeleteAssetIfExists(assetPath);
        var clip = new AnimationClip();
        clip.name = clipName;
        clip.frameRate = fps;

        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new List<ObjectReferenceKeyframe>();
        for (int i = 0; i < frames.Count; i++)
            keys.Add(new ObjectReferenceKeyframe { time = i / fps, value = frames[i] });
        // Closing hold key: repeats the final sprite at frames.Count / fps so every frame,
        // including the last one, is displayed for a full 1 / fps interval.
        keys.Add(new ObjectReferenceKeyframe { time = frames.Count / fps, value = frames[frames.Count - 1] });

        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        AssetDatabase.CreateAsset(clip, assetPath);
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
    }

    private static int CreateExtraClips(EnemyDef def, Dictionary<string, Sprite> sprites, StringBuilder log)
    {
        string dir = Root + "/Animations/Ghost/Extras";
        EnsureFolder(dir);
        int created = 0;
        foreach (var pair in new[] { new KeyValuePair<string, string>("Ghost_Extra_Sparkle", "Sparkle"), new KeyValuePair<string, string>("Ghost_Extra_Burst", "Burst") })
        {
            Sprite sprite;
            if (!sprites.TryGetValue(pair.Key, out sprite)) throw new InvalidOperationException("Missing " + pair.Key);
            string clipPath = dir + "/" + pair.Key + ".anim";
            CreateClipAsset(clipPath, pair.Key, new List<Sprite> { sprite }, 6f, false);
            created++;
            log.AppendLine("Ghost extra clip: " + clipPath + " (unlabelled single-cell extra, named " + pair.Value + " by appearance)");
        }
        return created;
    }

    private static AnimatorController CreateController(string assetPath, Dictionary<string, AnimationClip> clips)
    {
        DeleteAssetIfExists(assetPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(assetPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsAttacking", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("IsHurt", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

        var sm = controller.layers[0].stateMachine;
        var idle = sm.AddState("Idle", new Vector3(260f, 0f, 0f));
        var walk = sm.AddState("Walk", new Vector3(260f, 90f, 0f));
        var attack = sm.AddState("Attack", new Vector3(260f, -100f, 0f));
        var hit = sm.AddState("Hit", new Vector3(260f, 180f, 0f));
        var death = sm.AddState("Death", new Vector3(560f, 40f, 0f));
        idle.motion = clips["Idle"];
        walk.motion = clips["Walk"];
        attack.motion = clips["Attack"];
        hit.motion = clips["Hit"];
        death.motion = clips["Death"];
        sm.defaultState = idle;

        // Locomotion blending.
        AddTransition(idle, walk, false, 0f, "IsMoving", AnimatorConditionMode.If);
        AddTransition(walk, idle, false, 0f, "IsMoving", AnimatorConditionMode.IfNot);

        // Attack can start from Idle or Walk only.
        AddTransition(idle, attack, false, 0f, "IsAttacking", AnimatorConditionMode.If);
        AddTransition(walk, attack, false, 0f, "IsAttacking", AnimatorConditionMode.If);

        // Hit can start from Idle or Walk only (does not interrupt Attack).
        AddTransition(idle, hit, false, 0f, "IsHurt", AnimatorConditionMode.If);
        AddTransition(walk, hit, false, 0f, "IsHurt", AnimatorConditionMode.If);

        // Locomotion resumes when Attack/Hit finish (exit time 1.0).
        AddTransition(attack, idle, true, 1f, null, AnimatorConditionMode.If);
        AddTransition(hit, idle, true, 1f, null, AnimatorConditionMode.If);

        // Death can interrupt anything and has no outgoing transitions.
        var toDeath = sm.AddAnyStateTransition(death);
        toDeath.hasExitTime = false;
        toDeath.exitTime = 0f;
        toDeath.hasFixedDuration = true;
        toDeath.duration = 0f;
        toDeath.offset = 0f;
        toDeath.canTransitionToSelf = false;
        toDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, bool hasExitTime, float exitTime, string parameter, AnimatorConditionMode mode)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = hasExitTime;
        t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = 0f;
        t.offset = 0f;
        if (!string.IsNullOrEmpty(parameter))
            t.AddCondition(mode, 0f, parameter);
        return t;
    }

    private static void CreateEnemyPrefab(string prefabPath, string prefabName, Material material, Sprite idleSprite, AnimatorController controller, float deathDelay, EnemyDef def, Dictionary<string, AnimationClip> clips)
    {
        DeleteAssetIfExists(prefabPath);
        var go = new GameObject(prefabName);
        go.tag = "Enemy";

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = idleSprite;
        if (material != null) sr.sharedMaterial = material;

        var col = go.AddComponent<BoxCollider2D>();
        col.size = Vector2.one;
        col.offset = Vector2.zero;
        col.isTrigger = false;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.simulated = true;
        rb.mass = 1f;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.05f;
        rb.gravityScale = 0f;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sleepMode = RigidbodySleepMode2D.StartAwake;

        var health = go.AddComponent<EnemyHealth>();
        var healthSo = new SerializedObject(health);
        healthSo.FindProperty("maxHealth").intValue = 100;
        healthSo.FindProperty("deathDelay").floatValue = deathDelay;
        healthSo.ApplyModifiedPropertiesWithoutUndo();

        var ai = go.AddComponent<EnemyAI>();
        var aiSo = new SerializedObject(ai);
        aiSo.FindProperty("player").objectReferenceValue = null;
        aiSo.FindProperty("detectionRange").floatValue = 8f;
        aiSo.FindProperty("loseTargetRange").floatValue = 10f;
        aiSo.FindProperty("attackRange").floatValue = 1.2f;
        aiSo.FindProperty("moveSpeed").floatValue = 3f;
        aiSo.FindProperty("attackDamage").intValue = 10;
        aiSo.FindProperty("attackCooldown").floatValue = 1f;
        aiSo.ApplyModifiedPropertiesWithoutUndo();

        var animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.updateMode = AnimatorUpdateMode.Normal;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.speed = 1f;

        go.AddComponent<EnemyAnimationDriver>();

        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        UnityEngine.Object.DestroyImmediate(go);
    }

    private static void UpdateExistingEnemyPrefab(Material material, Sprite idleSprite, AnimatorController controller, float deathDelay, StringBuilder log)
    {
        if (!File.Exists(FullPath(ExistingEnemyPrefabPath)))
            throw new InvalidOperationException("Existing Enemy prefab not found: " + ExistingEnemyPrefabPath);

        var root = PrefabUtility.LoadPrefabContents(ExistingEnemyPrefabPath);
        try
        {
            var sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) throw new InvalidOperationException("Enemy.prefab has no SpriteRenderer");
            sr.sprite = idleSprite;
            if (material != null) sr.sharedMaterial = material;

            var health = root.GetComponent<EnemyHealth>();
            if (health == null) throw new InvalidOperationException("Enemy.prefab has no EnemyHealth");
            var healthSo = new SerializedObject(health);
            var delayProp = healthSo.FindProperty("deathDelay");
            if (delayProp == null) throw new InvalidOperationException("EnemyHealth.deathDelay was not found; scripts may not have compiled.");
            delayProp.floatValue = deathDelay;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            var animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = 1f;

            if (root.GetComponent<EnemyAnimationDriver>() == null)
                root.AddComponent<EnemyAnimationDriver>();

            PrefabUtility.SaveAsPrefabAsset(root, ExistingEnemyPrefabPath);
            log.AppendLine("Updated " + ExistingEnemyPrefabPath + " in place: sprite=" + idleSprite.name + ", controller=" + AssetDatabase.GetAssetPath(controller) + ", deathDelay=" + deathDelay.ToString("0.###"));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ----------------------------------------------------------------- paths

    private static string VariantClipPath(string enemy, string palette, string dir, string clipName)
    {
        return Root + "/Animations/" + enemy + "/" + palette + "/" + enemy + "_" + palette + "_" + dir + "_" + clipName + ".anim";
    }

    private static string SharedClipPath(string enemy, string palette, string clipName)
    {
        return Root + "/Animations/" + enemy + "/" + palette + "/" + enemy + "_" + palette + "_" + clipName + ".anim";
    }

    private static string ControllerPath(string enemy, string palette, string dir)
    {
        return Root + "/Animator Controllers/" + enemy + "/" + palette + "/" + enemy + "_" + palette + "_" + dir + ".controller";
    }

    private static string PrefabPath(string enemy, string palette, string dir)
    {
        return Root + "/Prefabs/" + enemy + "/" + enemy + "_" + palette + "_" + dir + ".prefab";
    }

    private static string FullPath(string assetPath)
    {
        return Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string ProjectFile(string fileName)
    {
        return Path.Combine(Path.GetDirectoryName(Application.dataPath), fileName);
    }

    private static void EnsureFolder(string assetFolder)
    {
        assetFolder = assetFolder.Replace('\\', '/').TrimEnd('/');
        if (AssetDatabase.IsValidFolder(assetFolder)) return;
        string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
        string leaf = Path.GetFileName(assetFolder);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static void DeleteAssetIfExists(string assetPath)
    {
        if (File.Exists(FullPath(assetPath))) AssetDatabase.DeleteAsset(assetPath);
    }
}
