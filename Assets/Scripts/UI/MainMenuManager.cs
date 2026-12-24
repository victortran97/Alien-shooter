using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AlienCampaign;

public sealed class MainMenuManager : MonoBehaviour
{
    [SerializeField] private string gameplayScene = "Boot";
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private Button startButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;

    private MenuOverlay overlay;
    private bool loading;

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        foreach (var hud in FindObjectsByType<GameplayHud>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            hud.gameObject.SetActive(false);
        overlay = MenuOverlay.Create(musicOverride: menuMusic);
        startButton.onClick.AddListener(StartGame);
        settingsButton.onClick.AddListener(OpenSettings);
        quitButton.onClick.AddListener(Quit);
        startButton.Select();
    }

    private void OpenSettings()
    {
        mainPanel.SetActive(false);
        overlay.OpenSettings(() =>
        {
            mainPanel.SetActive(true);
            settingsButton.Select();
        });
    }

    private void StartGame()
    {
        if (loading) return;
        loading = true;
        if (Application.CanStreamedLevelBeLoaded(gameplayScene))
        {
            SceneManager.LoadScene(gameplayScene);
            return;
        }

#if UNITY_EDITOR
        StageLoader.Load(0);
#else
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded("Boot") ? "Boot" : "SampleScene");
#endif
    }

    private static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
