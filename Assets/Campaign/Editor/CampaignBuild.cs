using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AlienCampaign
{
    public static class CampaignBuild
    {
        [MenuItem("Tools/Alien Shooter/Check Current Stage")]
        static void CheckStage()
        {
            var stage = Object.FindAnyObjectByType<StageController>();
            if (!stage || !stage.player || !stage.director)
            {
                Debug.LogWarning("Open a numbered campaign scene first.");
                return;
            }
            Physics2D.SyncTransforms();
            var marks = stage.director.GetComponentsInChildren<SpawnMarker>();
            int issues = 0;
            foreach (var m in marks)
            {
                Vector2 p = m.transform.position;
                if (m.enemy && m.wave > 0 &&
                    Vector2.Distance(stage.player.transform.position, p) >= 7 &&
                    !Physics2D.OverlapCircleAll(p, .8f).Any(c => !c.isTrigger) &&
                    !marks.Any(other => other != m && Vector2.Distance(p, other.transform.position) < 2))
                    continue;
                Debug.LogWarning($"Check {m.name}: prefab, wave number, start distance or clearance.", m);
                issues++;
            }
            Debug.Log($"{stage.title}: {marks.Length} spawn markers, {issues} flagged.");
        }

        [MenuItem("Tools/Alien Shooter/Build Windows Campaign", false, 100)]
        static void Build()
        {
            string path = EditorUtility.SaveFilePanel("Build Windows Campaign", "", "AlienShooter", "exe");
            if (string.IsNullOrEmpty(path)) return;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainMenu.unity" }
                    .Concat(Enumerable.Range(0, StageLoader.Scenes.Length).Select(StageLoader.PathFor))
                    .ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                Debug.LogError($"Campaign build: {report.summary.result}");
        }
    }
}
