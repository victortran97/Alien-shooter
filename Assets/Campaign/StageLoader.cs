using UnityEngine;
using UnityEngine.SceneManagement;

namespace AlienCampaign
{
    public class StageLoader : MonoBehaviour
    {
        public static readonly string[] Scenes = {
            "Boot", "01_LandingZone", "02_StorageBay", "03_Crossroads",
            "04_Foundry", "05_HiveSpine", "06_Core"
        };
        public static string PathFor(int index) => $"Assets/Campaign/Scenes/{Scenes[index]}.unity";

        void Start() => Load(1);

        public static void Load(int index)
        {
            Time.timeScale = 1;
            string path = PathFor(index);
#if UNITY_EDITOR
            // Allow the campaign to run without editing the project's build list.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(path);
#endif
        }
    }
}
