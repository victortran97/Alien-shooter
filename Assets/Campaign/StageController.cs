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
        public Texture2D rewardFrame;
        bool leaving, won;
        bool choosingBuff;
        readonly List<CampaignBuff> selectedBuffs = new();
        CampaignReward[] rewardChoices = System.Array.Empty<CampaignReward>();
        CampaignWeaponMod selectedWeaponMod;
        CampaignWeaponMod lastOfferedWeaponMod;
        GUIStyle panelTitleStyle, panelSubtitleStyle, categoryStyle;
        GUIStyle cardNameStyle, cardDescriptionStyle, installButtonStyle;
        GUIStyle stageNameStyle, stageCountStyle, stageCountLabelStyle;
        Texture2D buttonNormal, buttonHover, buttonActive;

        IEnumerator Start()
        {
            selectedBuffs.AddRange(PersistentGameManager.Restore(
                player, number, out selectedWeaponMod, out lastOfferedWeaponMod));
            yield return director.Run(player.transform);
            if (gate) gate.GetComponent<SpriteRenderer>().color = Color.green;
            else won = true;
        }

        public void Advance()
        {
            if (leaving || choosingBuff || !director.Cleared || player.IsDead || !gate) return;
            if (number < 6)
            {
                rewardChoices = CampaignBuffs.RollRewards(
                    selectedBuffs, selectedWeaponMod, lastOfferedWeaponMod, player);
                foreach (CampaignReward reward in rewardChoices)
                    if (reward.IsWeaponMod)
                        lastOfferedWeaponMod = reward.WeaponMod;
                if (rewardChoices.Length > 0)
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
            PersistentGameManager.Save(
                player, number + 1, selectedBuffs, selectedWeaponMod, lastOfferedWeaponMod);
            StageLoader.Load(number + 1);
        }

        void ChooseBuff(int index)
        {
            if (!choosingBuff || index < 0 || index >= rewardChoices.Length) return;
            CampaignReward chosen = rewardChoices[index];
            if (chosen.IsWeaponMod)
            {
                selectedWeaponMod = chosen.WeaponMod;
                lastOfferedWeaponMod = chosen.WeaponMod;
            }
            else
            {
                selectedBuffs.Add(chosen.Buff);
                CampaignBuffs.ApplySelection(player, chosen.Buff);
            }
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
            DrawStageHeader();
            if (won || !director.Cleared || !gate) return;
            Transform target = gate.transform;
            var p = view.WorldToScreenPoint(target.position);
            if (p.x > 0 && p.x < Screen.width && p.y > 0 && p.y < Screen.height) return;
            float x = Mathf.Clamp(p.x, 42, Screen.width - 42);
            float y = Mathf.Clamp(Screen.height - p.y, 72, Screen.height - 32);
            GUI.Box(new Rect(x - 34, y - 12, 68, 24), "EXIT");
        }

        void DrawStageHeader()
        {
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1440f, Screen.height / 900f), 0.72f, 1.15f);
            EnsureStageHeaderStyles(scale);

            float margin = 12f * scale;
            float width = Mathf.Min(500f * scale, Screen.width - margin * 2f);
            float height = 64f * scale;
            var panel = new Rect((Screen.width - width) * 0.5f, margin, width, height);
            DrawRect(panel, new Color32(7, 18, 25, 238));
            DrawRect(new Rect(panel.x, panel.y, panel.width, 2f * scale), new Color32(68, 208, 220, 255));
            DrawRect(new Rect(panel.x, panel.y, 3f * scale, panel.height), new Color32(68, 208, 220, 255));
            DrawRect(new Rect(panel.xMax - 1f, panel.y, 1f, panel.height), new Color32(50, 85, 96, 255));
            DrawRect(new Rect(panel.x, panel.yMax - 1f, panel.width, 1f), new Color32(50, 85, 96, 255));

            float countSectionWidth = width * 0.39f;
            float dividerX = panel.xMax - countSectionWidth;
            DrawRect(new Rect(dividerX, panel.y + 11f * scale, 1f,
                panel.height - 22f * scale), new Color32(54, 100, 110, 255));
            DrawRect(new Rect(dividerX + 1f, panel.yMax - 3f * scale,
                countSectionWidth - 2f, 2f * scale), new Color32(255, 207, 48, 255));

            GUI.Label(new Rect(panel.x + 18f * scale, panel.y + 7f * scale,
                dividerX - panel.x - 28f * scale, panel.height - 14f * scale),
                title.ToUpperInvariant(), stageNameStyle);

            float countX = dividerX + 12f * scale;
            float countWidth = 48f * scale;
            GUI.Label(new Rect(countX, panel.y + 5f * scale, countWidth,
                panel.height - 10f * scale), director.Remaining.ToString("00"), stageCountStyle);
            GUI.Label(new Rect(countX + countWidth + 4f * scale, panel.y + 8f * scale,
                panel.xMax - countX - countWidth - 12f * scale, panel.height - 16f * scale),
                "HOSTILES LEFT", stageCountLabelStyle);
        }

        void EnsureStageHeaderStyles(float scale)
        {
            if (stageNameStyle == null)
            {
                stageNameStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Bold,
                    new Color32(237, 247, 248, 255));
                stageCountStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Bold,
                    new Color32(255, 211, 62, 255));
                stageCountLabelStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Bold,
                    new Color32(95, 220, 226, 255));
            }
            stageNameStyle.fontSize = Mathf.RoundToInt(25f * scale);
            stageCountStyle.fontSize = Mathf.RoundToInt(31f * scale);
            stageCountLabelStyle.fontSize = Mathf.RoundToInt(13f * scale);
        }

        void DrawBuffChoice()
        {
            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 1440f, Screen.height / 900f), 0.72f, 1.15f);
            EnsureRewardStyles(scale);

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.015f, 0.035f, 0.045f, 0.86f));

            float panelWidth = Mathf.Min(Screen.width - 40f, 1120f * scale);
            float panelHeight = Mathf.Min(Screen.height - 32f, 620f * scale);
            var panel = new Rect(
                (Screen.width - panelWidth) * 0.5f,
                (Screen.height - panelHeight) * 0.5f,
                panelWidth,
                panelHeight);
            DrawRect(panel, new Color32(9, 22, 29, 250));
            DrawRect(new Rect(panel.x, panel.y, panel.width, 3f * scale), new Color32(80, 207, 218, 255));
            DrawRect(new Rect(panel.x, panel.y, 2f, panel.height), new Color32(65, 119, 131, 255));
            DrawRect(new Rect(panel.xMax - 2f, panel.y, 2f, panel.height), new Color32(65, 119, 131, 255));
            DrawRect(new Rect(panel.x, panel.yMax - 2f, panel.width, 2f), new Color32(65, 119, 131, 255));

            float pad = 30f * scale;
            GUI.Label(new Rect(panel.x + pad, panel.y + 24f * scale, panel.width - pad * 2f, 38f * scale),
                "FIELD REQUISITION", panelTitleStyle);
            GUI.Label(new Rect(panel.x + pad, panel.y + 66f * scale, panel.width - pad * 2f, 28f * scale),
                "EXIT ZONE REACHED  /  SELECT ONE UPGRADE", panelSubtitleStyle);
            DrawRect(new Rect(panel.x + pad, panel.y + 108f * scale, panel.width - pad * 2f, 1f),
                new Color32(54, 91, 101, 255));

            float gap = 18f * scale;
            float cardWidth = (panel.width - pad * 2f - gap * (rewardChoices.Length - 1)) / rewardChoices.Length;
            float cardHeight = Mathf.Min(430f * scale, panel.height - 170f * scale);
            float cardTop = panel.y + 130f * scale;
            float left = panel.x + pad;

            for (int i = 0; i < rewardChoices.Length; i++)
            {
                float x = left + i * (cardWidth + gap);
                var rect = new Rect(x, cardTop, cardWidth, cardHeight);
                CampaignReward reward = rewardChoices[i];
                bool isMod = reward.IsWeaponMod;
                Color accent = isMod
                    ? new Color32(246, 173, 73, 255)
                    : new Color32(76, 213, 220, 255);
                if (rewardFrame)
                    GUI.DrawTexture(rect, rewardFrame, ScaleMode.StretchToFill, true);
                else
                {
                    DrawRect(rect, new Color32(12, 31, 39, 255));
                    DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), accent);
                    DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), accent);
                }
                DrawRect(new Rect(rect.x + 14f * scale, rect.y + 15f * scale,
                    rect.width - 28f * scale, 2f * scale), accent);

                string category = reward.IsWeaponMod
                    ? $"WEAPON MOD · {(reward.WeaponMod == CampaignWeaponMod.SplitShot ? "VECTOR" : "SCAR")}"
                    : "FIELD BUFF";
                string name = reward.IsWeaponMod
                    ? CampaignBuffs.Name(reward.WeaponMod)
                    : CampaignBuffs.Name(reward.Buff);
                string description = reward.IsWeaponMod
                    ? CampaignBuffs.Description(reward.WeaponMod)
                    : CampaignBuffs.Description(reward.Buff);
                GUI.color = accent;
                GUI.Label(new Rect(x + 18f * scale, cardTop + 34f * scale,
                    cardWidth - 36f * scale, 24f * scale), category, categoryStyle);
                GUI.color = Color.white;
                GUI.Label(new Rect(x + 18f * scale, cardTop + 78f * scale,
                    cardWidth - 36f * scale, 72f * scale), name, cardNameStyle);
                DrawRect(new Rect(x + cardWidth * 0.22f, cardTop + 156f * scale,
                    cardWidth * 0.56f, 1f), new Color32(76, 111, 119, 255));
                GUI.Label(new Rect(x + 25f * scale, cardTop + 176f * scale,
                    cardWidth - 50f * scale, cardHeight - 260f * scale), description, cardDescriptionStyle);

                var buttonRect = new Rect(
                    x + 24f * scale,
                    cardTop + cardHeight - 64f * scale,
                    cardWidth - 48f * scale,
                    42f * scale);
                GUI.color = Color.white;
                if (GUI.Button(buttonRect, isMod ? "INSTALL MOD" : "SELECT BUFF", installButtonStyle))
                    ChooseBuff(i);
                GUI.color = Color.white;
            }

            GUI.Label(new Rect(panel.x + pad, panel.yMax - 36f * scale, panel.width - pad * 2f, 20f * scale),
                "UPGRADES PERSIST FOR THIS RUN", panelSubtitleStyle);
        }

        void EnsureRewardStyles(float scale)
        {
            if (panelTitleStyle == null)
            {
                panelTitleStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Bold, new Color32(231, 245, 246, 255));
                panelSubtitleStyle = MakeStyle(TextAnchor.MiddleLeft, FontStyle.Normal, new Color32(144, 178, 185, 255));
                categoryStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
                cardNameStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Bold, new Color32(239, 248, 248, 255));
                cardDescriptionStyle = MakeStyle(TextAnchor.MiddleCenter, FontStyle.Normal, new Color32(188, 211, 214, 255));
                installButtonStyle = new GUIStyle(GUI.skin.button)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    border = new RectOffset(8, 8, 8, 8),
                    normal = { textColor = new Color32(10, 29, 36, 255) },
                    hover = { textColor = new Color32(10, 29, 36, 255) },
                    active = { textColor = new Color32(10, 29, 36, 255) },
                    focused = { textColor = new Color32(10, 29, 36, 255) }
                };
                buttonNormal = SolidTexture(new Color32(92, 207, 213, 255));
                buttonHover = SolidTexture(new Color32(139, 232, 230, 255));
                buttonActive = SolidTexture(new Color32(61, 164, 174, 255));
                installButtonStyle.normal.background = buttonNormal;
                installButtonStyle.hover.background = buttonHover;
                installButtonStyle.active.background = buttonActive;
                installButtonStyle.focused.background = buttonHover;
            }

            panelTitleStyle.fontSize = Mathf.RoundToInt(27f * scale);
            panelSubtitleStyle.fontSize = Mathf.RoundToInt(14f * scale);
            categoryStyle.fontSize = Mathf.RoundToInt(13f * scale);
            cardNameStyle.fontSize = Mathf.RoundToInt(25f * scale);
            cardDescriptionStyle.fontSize = Mathf.RoundToInt(17f * scale);
            installButtonStyle.fontSize = Mathf.RoundToInt(15f * scale);
        }

        GUIStyle MakeStyle(TextAnchor alignment, FontStyle fontStyle, Color textColor)
        {
            return new GUIStyle(GUI.skin.label)
            {
                alignment = alignment,
                fontStyle = fontStyle,
                wordWrap = true,
                normal = { textColor = textColor }
            };
        }

        Texture2D SolidTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        void DrawRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void OnDestroy()
        {
            if (buttonNormal) Destroy(buttonNormal);
            if (buttonHover) Destroy(buttonHover);
            if (buttonActive) Destroy(buttonActive);
        }
    }
}
