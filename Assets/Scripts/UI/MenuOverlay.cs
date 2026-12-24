using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-50)]
public sealed class MenuOverlay : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel, defeatPanel, settingsPanel;
    [SerializeField] private Button resume, settings, quitPause, restart, quitDefeat, back;
    [SerializeField] private Slider mainVolume, sfxVolume, musicVolume;
    [SerializeField] private TMP_Text mainValue, sfxValue, musicValue;
    [SerializeField] private TMP_Text kills, survival;
    [SerializeField] private CanvasGroup pauseFade, defeatFade, settingsFade;
    [SerializeField] private Button audioTab, controlsTab;
    [SerializeField] private GameObject audioPage, controlsPage;
    [SerializeField] private Image audioUnderline, controlsUnderline;
    [SerializeField] private AudioClip music, click, shot;

    private GameManager game;
    private PlayerController player;
    private Action returnFromSettings;
    private bool leaving;
    private float previousScale;

    public static MenuOverlay Create(GameManager owner = null, AudioClip musicOverride = null)
    {
        var menu = Instantiate(Resources.Load<GameObject>("MenuOverlay")).GetComponent<MenuOverlay>();
        menu.game = owner;
        menu.player = FindFirstObjectByType<PlayerController>();
        GameAudio.Initialize(musicOverride ? musicOverride : menu.music, menu.click, menu.shot);
        menu.audioTab.onClick.AddListener(() => menu.ShowTab(false));
        menu.controlsTab.onClick.AddListener(() => menu.ShowTab(true));

        menu.resume.onClick.AddListener(menu.Resume);
        menu.settings.onClick.AddListener(menu.OpenPauseSettings);
        menu.back.onClick.AddListener(menu.CloseSettings);
        menu.restart.onClick.AddListener(menu.Restart);
        menu.quitDefeat.onClick.AddListener(menu.QuitToMenu);
        menu.quitPause.onClick.AddListener(menu.QuitToMenu);
        Bind(menu.mainVolume, menu.mainValue, GameAudio.Channel.Main);
        Bind(menu.sfxVolume, menu.sfxValue, GameAudio.Channel.Sfx);
        Bind(menu.musicVolume, menu.musicValue, GameAudio.Channel.Music);
        return menu;
    }

    private static void Bind(Slider slider, TMP_Text label, GameAudio.Channel channel)
    {
        slider.SetValueWithoutNotify(GameAudio.GetVolume(channel));
        label.text = $"{slider.value:0}%";
        slider.onValueChanged.AddListener(value =>
        {
            label.text = $"{value:0}%";
            GameAudio.SetVolume(channel, value);
        });
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (leaving || keyboard == null) return;
        if (settingsPanel.activeSelf)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) CloseSettings();
            else if (keyboard.tabKey.wasPressedThisFrame) ShowTab(!controlsPage.activeSelf);
            return;
        }
        if (!keyboard.escapeKey.wasPressedThisFrame || !game || game.IsGameOver) return;
        if (pausePanel.activeSelf)
        {
            Resume();
            return;
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        SetCursorForUI(true);
        Reveal(pauseFade);
        resume.Select();
    }

    private void Reveal(CanvasGroup panel)
    {
        panel.gameObject.SetActive(true);
        StartCoroutine(FadeIn(panel));
    }

    private static System.Collections.IEnumerator FadeIn(CanvasGroup panel)
    {
        float duration = .18f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            if (!panel.gameObject.activeSelf) yield break;
            panel.alpha = Mathf.SmoothStep(0f, 1f, t / duration);
            yield return null;
        }
        panel.alpha = 1f;
    }

    private void Resume()
    {
        pausePanel.SetActive(false);
        Time.timeScale = previousScale;
        SetCursorForUI(false);
    }

    private void SetCursorForUI(bool visible)
    {
        if (!player) player = FindFirstObjectByType<PlayerController>();
        if (player) player.SetCursorForUI(visible);
    }

    private void OpenPauseSettings()
    {
        pausePanel.SetActive(false);
        OpenSettings(() =>
        {
            Reveal(pauseFade);
            settings.Select();
        });
    }

    public void OpenSettings(Action onBack)
    {
        returnFromSettings = onBack;
        SetCursorForUI(true);
        Reveal(settingsFade);
        ShowTab(false, false);
        mainVolume.Select();
    }

    private void ShowTab(bool controls, bool playSound = true)
    {
        if (playSound && controlsPage.activeSelf != controls) GameAudio.Click();
        audioPage.SetActive(!controls);
        controlsPage.SetActive(controls);
        audioUnderline.enabled = !controls;
        controlsUnderline.enabled = controls;
        var current = controls ? controlsTab : audioTab;
        var navigation = back.navigation;
        navigation.selectOnUp = controls ? controlsTab : musicVolume;
        back.navigation = navigation;
        current.Select();
    }

    private void CloseSettings()
    {
        PlayerPrefs.Save();
        settingsPanel.SetActive(false);
        returnFromSettings?.Invoke();
        returnFromSettings = null;
    }

    public void ShowDefeat()
    {
        pausePanel.SetActive(false);
        settingsPanel.SetActive(false);
        SetCursorForUI(true);
        kills.text = game.AliensKilled.ToString();
        int seconds = game.SurvivalSeconds;
        survival.text = $"{seconds / 60:00}:{seconds % 60:00}";
        Reveal(defeatFade);
        restart.Select();
    }

    private void Restart()
    {
        if (leaving) return;
        leaving = true;
        SetCursorForUI(false);
        Time.timeScale = 1f;
        var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }

    private void QuitToMenu()
    {
        if (leaving) return;
        leaving = true;
        SetCursorForUI(false);
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}
