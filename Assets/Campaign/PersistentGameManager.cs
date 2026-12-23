using UnityEngine;
using System.Collections.Generic;

namespace AlienCampaign
{
    public class PersistentGameManager : MonoBehaviour
    {
        const int PostMapThreeReserveAmmo = 200;
        int health, armor, destination;
        CampaignBuff[] buffs;

        public static void Save(PlayerHealth player, int next, IList<CampaignBuff> selectedBuffs)
        {
            var bridge = new GameObject("Campaign transfer").AddComponent<PersistentGameManager>();
            DontDestroyOnLoad(bridge.gameObject);
            bridge.health = player.CurrentHealth;
            bridge.armor = player.CurrentArmor;
            bridge.destination = next;
            bridge.buffs = selectedBuffs != null
                ? new List<CampaignBuff>(selectedBuffs).ToArray()
                : System.Array.Empty<CampaignBuff>();
        }

        public static CampaignBuff[] Restore(PlayerHealth player, int stage)
        {
            var bridge = FindAnyObjectByType<PersistentGameManager>();
            CampaignBuff[] selectedBuffs = System.Array.Empty<CampaignBuff>();
            if (bridge)
            {
                if (bridge.destination == stage)
                {
                    player.currentHealth = bridge.health;
                    player.currentArmor = bridge.armor;
                    selectedBuffs = bridge.buffs ?? System.Array.Empty<CampaignBuff>();
                    player.healthUI.UpdateHealth(player.CurrentHealth);
                    player.armorUI.UpdateArmor(player.CurrentArmor);
                }
                Destroy(bridge.gameObject);
            }

            if (stage >= 4)
            {
                var switcher = player.GetComponentInChildren<WeaponSwitcher>(true);
                if (switcher)
                    for (int i = 0; i < switcher.WeaponCount; i++)
                        switcher.GetWeapon(i)?.SetReserveAmmo(PostMapThreeReserveAmmo);
            }

            var weapons = player.GetComponentInChildren<WeaponSwitcher>(true);
            var controller = player.GetComponent<PlayerController>();
            CampaignBuffs.ApplyCampaignStats(player, weapons, controller, selectedBuffs);
            return selectedBuffs;
        }
    }
}
