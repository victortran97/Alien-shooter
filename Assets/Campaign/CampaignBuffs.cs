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

    public enum CampaignWeaponMod
    {
        None,
        SplitShot,
        PiercingRounds
    }

    public struct CampaignReward
    {
        public CampaignBuff Buff;
        public CampaignWeaponMod WeaponMod;
        public bool IsWeaponMod;

        public static CampaignReward ForBuff(CampaignBuff buff) =>
            new CampaignReward { Buff = buff, IsWeaponMod = false };

        public static CampaignReward ForWeaponMod(CampaignWeaponMod mod) =>
            new CampaignReward { WeaponMod = mod, IsWeaponMod = true };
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

        public static string Name(CampaignWeaponMod mod) =>
            mod == CampaignWeaponMod.SplitShot ? "Split Shot" : "Piercing Rounds";

        public static string Description(CampaignWeaponMod mod) =>
            mod == CampaignWeaponMod.SplitShot
                ? "Vector fires two projectiles in a narrow spread. Each deals 65% damage."
                : "SCAR projectiles pass through one additional enemy.";

        public static CampaignReward[] RollRewards(
            IList<CampaignBuff> owned,
            CampaignWeaponMod selectedMod,
            CampaignWeaponMod lastOfferedMod,
            PlayerHealth player)
        {
            int rewardCount = selectedMod == CampaignWeaponMod.None ? 2 : 3;
            CampaignBuff[] buffs = RollBuffChoices(owned, player, rewardCount);
            var rewards = new List<CampaignReward>(3);

            if (selectedMod == CampaignWeaponMod.None)
            {
                // Randomize the first offer, then avoid showing the same mod twice
                // in a row if the player keeps choosing a field buff instead.
                CampaignWeaponMod mod = lastOfferedMod == CampaignWeaponMod.None
                    ? (Random.Range(0, 2) == 0
                        ? CampaignWeaponMod.SplitShot
                        : CampaignWeaponMod.PiercingRounds)
                    : lastOfferedMod == CampaignWeaponMod.SplitShot
                        ? CampaignWeaponMod.PiercingRounds
                        : CampaignWeaponMod.SplitShot;
                rewards.Add(CampaignReward.ForWeaponMod(mod));
            }

            foreach (CampaignBuff buff in buffs)
                rewards.Add(CampaignReward.ForBuff(buff));

            // Randomize card position while keeping the weapon mod guaranteed.
            for (int i = 0; i < rewards.Count; i++)
            {
                int selected = Random.Range(i, rewards.Count);
                (rewards[i], rewards[selected]) = (rewards[selected], rewards[i]);
            }
            return rewards.ToArray();
        }

        static CampaignBuff[] RollBuffChoices(
            IList<CampaignBuff> owned,
            PlayerHealth player,
            int requestedCount)
        {
            var candidates = new List<CampaignBuff>();
            foreach (CampaignBuff buff in System.Enum.GetValues(typeof(CampaignBuff)))
            {
                if (Count(owned, buff) >= MaxStacks) continue;
                if (buff == CampaignBuff.ReinforcedArmor &&
                    (!player || player.CurrentArmor >= player.maxArmor)) continue;
                candidates.Add(buff);
            }

            int count = Mathf.Min(requestedCount, candidates.Count);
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
            IList<CampaignBuff> buffs,
            CampaignWeaponMod weaponMod)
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
                    switcher.GetWeapon(i)?.ApplyCampaignBonuses(
                        reload, magazine, damage, supplies, weaponMod);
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
