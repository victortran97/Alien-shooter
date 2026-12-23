using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuManager : MonoBehaviour
{
    [SerializeField] private string gameplayScene = "SampleScene";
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
        SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(gameplayScene) ? gameplayScene : "Boot");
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
