using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SkillItem : MerchantItem {

    public enum SkillType {
        passiveMoveSpeedBuff,
        passiveRunMaxTimeBuff,
        passiveRunAccelerationFactorBuff,
        passiveChanceToDoubleXPDrop,
        passiveShieldGenerator,
        passiveHealthRegen,
        passiveMaxHPIncrease,
        passiveAmmoGenerator,
        activeMoveSpeedBuff,
        activeTeleportation,
        activeShootSpeedBuff,

        activeMagmaShotBullet,
        activeDarkFlame,
        activeHealOnKills,
        activeDarkSword,
        activeWorkerAttackSpeedBuff,
        activePlantMine,
        activeFeedFireOnKills,
        activeReaper,

        passiveDmgIncreaseInLight,
        passiveDmgIncreaseNotInLight,
        passiveShootOnReload,
        passiveMeleeAttackMagmaShot,
        passiveLastBulletDealsTwiceDamage,
        passiveDashFireTrail,

        refreshShop,
    }

    public SkillSO skillSO { get; private set; }
    public SkillType skillType { get; private set; }
    public int maxLevel;
    public string effectDescription;

    public override void Initialize(ScriptableObject data) {
        SkillSO SkillDataSO = data as SkillSO;
        if (SkillDataSO != null) {
            skillSO = SkillDataSO;

            itemName = skillSO.SkillName;
            itemStatChanges = skillSO.StatChanges;
            itemType = skillSO.itemType;
            skillType = skillSO.skillType;
            icon = skillSO.Icon;

            if (skillSO.passiveSkillEffect != null) {
                maxLevel = skillSO.passiveSkillEffect.valuesByLevel.Count;
            }
            if (skillSO.activeSkillEffect != null) {
                maxLevel = skillSO.activeSkillEffect.valuesByLevel.Count;
            }

            int currentLevel = PlayerSkills.Instance.GetCurrentSkillLevel(this);
            if (skillSO.itemType == MerchantItemType.PassiveSkill) {
                price = skillSO.passiveSkillEffect.GetPriceAtLevel(currentLevel+1);
            }
            else {
                price = skillSO.activeSkillEffect.GetPriceAtLevel(currentLevel+1);
            }

            if (skillSO.itemType == MerchantItemType.RefreshShopItems) {
                price = skillSO.activeSkillEffect.GetPriceAtLevel(1);
                maxLevel = skillSO.activeSkillEffect.valuesByLevel.Count;
            }

            currencyTypeToPay = skillSO.currencyTypeToPay;

            buyingLocksPurchasesUntilRefresh = true;
        }
    }

    public bool UpgradeSkill() {
        if (currentLevel < maxLevel) {
            currentLevel++;
            UpdateEffectDescription();
            return true;
        }
        return false;
    }

    private void UpdateEffectDescription() {
        // Logique pour mettre à jour la description en fonction du niveau
        effectDescription = $"Level {currentLevel}: Improved Effect!";
    }

    public override void Purchase() {
        base.Purchase();

        SkillItem skillItemCopy = new SkillItem {
            currentLevel = currentLevel,
        };

        skillItemCopy.Initialize(skillSO);

        if (itemType == MerchantItemType.ActiveSkill) {
            PlayerSkills.Instance.AddActiveSkill(skillItemCopy);
        }

        if (itemType == MerchantItemType.PassiveSkill) {
            PlayerSkills.Instance.AddPassiveSkill(skillItemCopy);
        }
    }

    public SkillSO GetSkillSO() {
        return skillSO;
    }
}
