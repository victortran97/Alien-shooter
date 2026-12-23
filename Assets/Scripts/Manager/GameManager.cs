
using System.Collections;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public bool IsGameOver { get; private set; }
    public bool ShowGameOver { get; private set; }
    public int AliensKilled { get; private set; }
    public int SurvivalSeconds { get; private set; }
    private MenuOverlay menu;

    private void Start()
    {
        if (Instance == this) menu = MenuOverlay.Create(this);
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void RecordKill()
    {
        if (!IsGameOver) AliensKilled++;
    }

    public void GameOver() => GameOver(null, null);

    public void GameOver(Transform visual, RuntimeAnimatorController deathController)
    {
        if (IsGameOver)
            return;

        IsGameOver = true;
        SurvivalSeconds = Mathf.FloorToInt(Time.timeSinceLevelLoad);

        Time.timeScale = 0f;
        StartCoroutine(ShowDefeat(visual, deathController));
    }

    private IEnumerator ShowDefeat(Transform visual, RuntimeAnimatorController controller)
    {
        if (visual != null && controller != null)
        {
            if (!visual.TryGetComponent(out Animator animator))
                animator = visual.gameObject.AddComponent<Animator>();
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.runtimeAnimatorController = controller;
            animator.Update(0f);
            yield return new WaitForSecondsRealtime(animator.GetCurrentAnimatorStateInfo(0).length + 0.5f);
        }

        ShowGameOver = true;
        menu.ShowDefeat();
    }
}
