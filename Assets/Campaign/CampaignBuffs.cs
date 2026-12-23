using System.Collections.Generic;
using UnityEngine;

namespace AlienCampaign
{
    public enum CampaignBuff
    {
        RapidReload,
        ExtendedMagazine,
        HighCaliberRounds,
        LightweightBoots,
        QuickRecovery,
        ReinforcedArmor,
        ExtraSupplies,
        Vitality
    }

    public static class CampaignBuffs
    {
        const int MaxStacks = 3;

        static readonly string[] Names =
        {
            "Rapid Reload",
            "Extended Magazine",
            "High-Caliber Rounds",
            "Lightweight Boots",
            "Quick Recovery",
            "Reinforced Armor",
            "Extra Supplies",
            "Vitality"
        };

        static readonly string[] Descriptions =
        {
            "Reload 15% faster.",
            "Increase magazine capacity by 20%.",
            "Deal 10% more weapon damage.",
            "Move 10% faster.",
            "Reduce dash cooldown by 15%.",
            "Gain up to 25 armor when selected.",
            "Start each stage with one extra magazine for each weapon.",
            "Increase maximum health by 15."
        };

        public static string Name(CampaignBuff buff) => Names[(int)buff];
        public static string Description(CampaignBuff buff) => Descriptions[(int)buff];

        public static CampaignBuff[] RollChoices(IList<CampaignBuff> owned, PlayerHealth player)
        {
            var candidates = new List<CampaignBuff>();
            foreach (CampaignBuff buff in System.Enum.GetValues(typeof(CampaignBuff)))
            {
                if (Count(owned, buff) >= MaxStacks) continue;
                if (buff == CampaignBuff.ReinforcedArmor &&
                    (!player || player.CurrentArmor >= player.maxArmor)) continue;
                candidates.Add(buff);
            }

            int count = Mathf.Min(3, candidates.Count);
            var choices = new CampaignBuff[count];
            for (int i = 0; i < count; i++)
            {
                int selected = Random.Range(i, candidates.Count);
                (candidates[i], candidates[selected]) = (candidates[selected], candidates[i]);
                choices[i] = candidates[i];
            }
            return choices;
        }

        public static void ApplyCampaignStats(
            PlayerHealth player,
            WeaponSwitcher switcher,
            PlayerController controller,
            IList<CampaignBuff> buffs)
        {
            int reload = Count(buffs, CampaignBuff.RapidReload);
            int magazine = Count(buffs, CampaignBuff.ExtendedMagazine);
            int damage = Count(buffs, CampaignBuff.HighCaliberRounds);
            int speed = Count(buffs, CampaignBuff.LightweightBoots);
            int dash = Count(buffs, CampaignBuff.QuickRecovery);
            int supplies = Count(buffs, CampaignBuff.ExtraSupplies);
            int vitality = Count(buffs, CampaignBuff.Vitality);

            if (player) player.ApplyMaxHealthBonus(vitality * 15);
            if (controller) controller.ApplyCampaignBonuses(speed, dash);

            if (switcher)
                for (int i = 0; i < switcher.WeaponCount; i++)
                    switcher.GetWeapon(i)?.ApplyCampaignBonuses(reload, magazine, damage, supplies);
        }

        public static void ApplySelection(PlayerHealth player, CampaignBuff buff)
        {
            if (buff == CampaignBuff.ReinforcedArmor && player)
                player.RestoreArmor(25);
        }

        public static int Count(IList<CampaignBuff> buffs, CampaignBuff target)
        {
            if (buffs == null) return 0;
            int count = 0;
            for (int i = 0; i < buffs.Count; i++)
                if (buffs[i] == target) count++;
            return count;
        }
    }
}
