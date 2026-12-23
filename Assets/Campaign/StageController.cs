using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlienCampaign
{
    [DefaultExecutionOrder(100)]
    public class StageController : MonoBehaviour
    {
        public int number;
        public string title;
        public PlayerHealth player;
        public StageExit gate;
        public EnemyWaveDirector director;
        public Camera view;
        bool leaving, won;
        bool choosingBuff;
        readonly List<CampaignBuff> selectedBuffs = new();
        CampaignBuff[] buffChoices = System.Array.Empty<CampaignBuff>();

        IEnumerator Start()
        {
            selectedBuffs.AddRange(PersistentGameManager.Restore(player, number));
            yield return director.Run(player.transform);
            if (gate) gate.GetComponent<SpriteRenderer>().color = Color.green;
            else won = true;
        }

        public void Advance()
        {
            if (leaving || choosingBuff || !director.Cleared || player.IsDead || !gate) return;
            if (number < 6)
            {
                buffChoices = CampaignBuffs.RollChoices(selectedBuffs, player);
                if (buffChoices.Length > 0)
                {
                    choosingBuff = true;
                    Time.timeScale = 0f;
                    player.GetComponent<PlayerController>()?.SetCursorForUI(true);
                    return;
                }
            }

            LoadNextStage();
        }

        void LoadNextStage()
        {
            leaving = true;
            player.GetComponent<PlayerController>()?.SetCursorForUI(false);
            Time.timeScale = 1f;
            PersistentGameManager.Save(player, number + 1, selectedBuffs);
            StageLoader.Load(number + 1);
        }

        void ChooseBuff(int index)
        {
            if (!choosingBuff || index < 0 || index >= buffChoices.Length) return;
            CampaignBuff chosen = buffChoices[index];
            selectedBuffs.Add(chosen);
            CampaignBuffs.ApplySelection(player, chosen);
            choosingBuff = false;
            LoadNextStage();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (leaving || keyboard == null || Time.timeScale == 0f) return;
            if (keyboard.f5Key.wasPressedThisFrame ||
                (won && keyboard.enterKey.wasPressedThisFrame))
            {
                leaving = true;
                StageLoader.Load(won ? 1 : number);
            }
        }

        void OnGUI()
        {
            if (leaving || !director) return;
            if (choosingBuff)
            {
                DrawBuffChoice();
                return;
            }
            if (Time.timeScale == 0f || player.IsDead) return;
            string status = won ? "CORE SECURED   /   Enter to replay" :
                director.Cleared ? "CLEAR   /   Reach the green gate" :
                $"WAVE {director.Wave}    ·    {director.Remaining} LEFT";
            GUI.Box(new Rect(Screen.width / 2f - 145, 8, 290, 43), $"{number:00}   {title}\n{status}");
            if (won || player.IsDead) return;
            Transform target = director.Cleared && gate ? gate.transform : director.Target;
            if (!target) return;
            var p = view.WorldToScreenPoint(target.position);
            bool lastTarget = director.Remaining == 1;
            if (!lastTarget && p.x > 0 && p.x < Screen.width && p.y > 0 && p.y < Screen.height) return;
            float x = Mathf.Clamp(p.x, 42, Screen.width - 42);
            float y = Mathf.Clamp(Screen.height - p.y, 72, Screen.height - 32);
            string label = director.Cleared ? "EXIT" :
                director.HasLiveEnemies ? (lastTarget ? "LAST HOSTILE" : "HOSTILE") : "SPAWN";
            float width = lastTarget ? 100 : 68;
            GUI.Box(new Rect(x - width / 2f, y - 12, width, 24), label);
        }

        void DrawBuffChoice()
        {
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float cardWidth = Mathf.Min(250f, (Screen.width - 80f) / buffChoices.Length);
            float cardHeight = 178f;
            float gap = 16f;
            float totalWidth = cardWidth * buffChoices.Length + gap * (buffChoices.Length - 1);
            float left = (Screen.width - totalWidth) * 0.5f;
            float top = (Screen.height - cardHeight) * 0.5f;

            GUI.Label(new Rect(0, top - 74f, Screen.width, 32f),
                "EXIT ZONE REACHED — SELECT ONE BUFF", CenteredStyle(22, FontStyle.Bold));
            GUI.Label(new Rect(0, top - 40f, Screen.width, 24f),
                "Your choice lasts for the rest of this run.", CenteredStyle(14, FontStyle.Normal));

            for (int i = 0; i < buffChoices.Length; i++)
            {
                float x = left + i * (cardWidth + gap);
                var rect = new Rect(x, top, cardWidth, cardHeight);
                GUI.Box(rect, GUIContent.none);
                GUI.Label(new Rect(x + 12f, top + 20f, cardWidth - 24f, 42f),
                    CampaignBuffs.Name(buffChoices[i]), CenteredStyle(18, FontStyle.Bold));
                GUI.Label(new Rect(x + 18f, top + 67f, cardWidth - 36f, 62f),
                    CampaignBuffs.Description(buffChoices[i]), CenteredStyle(14, FontStyle.Normal));
                if (GUI.Button(new Rect(x + 22f, top + cardHeight - 47f, cardWidth - 44f, 32f), "SELECT"))
                    ChooseBuff(i);
            }
        }

        static GUIStyle CenteredStyle(int size, FontStyle fontStyle)
        {
            return new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = size,
                fontStyle = fontStyle,
                wordWrap = true,
                normal = { textColor = Color.white }
            };
        }
    }
}
