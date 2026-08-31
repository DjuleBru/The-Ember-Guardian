using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Tent : Structure
{
    public static Tent Instance;
    private int healAmountPerOrb = 1;
    [SerializeField] private int maxLevel;
    [SerializeField] private FastTravelTP fastTravelTP;

    protected override void Awake() {
        base.Awake();
        Instance = this;

        fastTravelTP.gameObject.SetActive(false);
        FastTravelTP.OnAnyFastTravelTPBuilt += FastTravelTP_OnAnyFastTravelTPBuilt;
    }

    protected override void Start() {
        base.Start();
        healAmountPerOrb = StructureStats.Instance.GetTentHealAmountPerSmallOrb();

        if (Player.Instance.GetHP() != PlayerStats.Instance.GetMaxHP()) {
            ActivateStructurePrimaryFunctionInteraction(true);
        }
        else {
            ActivateStructurePrimaryFunctionInteraction(false);
        }

        Player.Instance.OnPlayerDamaged += Player_OnPlayerDamaged;
        Player.Instance.OnPlayerHealed += Player_OnPlayerHealed;
    }


    private void Player_OnPlayerHealed(object sender, Player.OnPlayerChangedHealthEventArgs e) {
        RefreshPlayerStructurePrimaryInteraction();
    }

    protected void Player_OnPlayerDamaged(object sender, EventArgs e) {
        ActivateStructurePrimaryFunctionInteraction(true);
    }

    protected override void TriggerStructurePrimaryFunction() {
        base.TriggerStructurePrimaryFunction();
        Player.Instance.HealPlayer(healAmountPerOrb);

        if (GetHasCurrenciesToPay() && playerInteracting && Player.Instance.GetHP() < PlayerStats.Instance.GetMaxHP()) {
            payCurrencyUI.SetPlayerInteractingContinuous(.2f); // Continue l'interaction
        } else {

            Debug.Log("Player stopped healing : GetHasCurrenciesToPay() " + GetHasCurrenciesToPay() + " playerInteracting " + playerInteracting + " Player.Instance.GetHP() < PlayerStats.Instance.GetMaxHP() " + (Player.Instance.GetHP() < PlayerStats.Instance.GetMaxHP()));
            payCurrencyUI.SetPlayerInteracting(false);
        }
    }

    protected void RefreshPlayerStructurePrimaryInteraction() {
        if(Player.Instance.GetHP() == PlayerStats.Instance.GetMaxHP()) {
            ActivateStructurePrimaryFunctionInteraction(false);
            payCurrencyUI.SetPlayerInteracting(false);
        } else {
            ActivateStructurePrimaryFunctionInteraction(true);
        }
    }

    protected override void RefreshStructureUpgradeInteraction() {
        string saveString = structureSO.structureType.ToString() + (structureLevel+1);
        bool upgradeUnlocked = MetaProgressionManager.Instance.GetMerchantItemBought(saveString);

        if (DebugManager.Instance.GetAllStructureUpgradesUnlocked()) {
            upgradeUnlocked = true;
        }


        if (SceneLoader.Instance.GetSceneType() == SceneLoader.SceneType.Level && LevelManager.Instance.IsHordeMode()) {
            upgradeUnlocked = GetNextStructureUpgradeInteractionUnlocked_HordeMode();
        }

        if (!upgradeUnlocked) {
            SetStructureUpgradableUnlocked(false);
        }
        else {
            SetStructureUpgradableUnlocked(true);
        }
    }

    public FastTravelTP GetTentFastTravelTP() {
        return fastTravelTP;
    }

    private void FastTravelTP_OnAnyFastTravelTPBuilt(object sender, EventArgs e) {
        fastTravelTP.gameObject.SetActive(true);
    }
    protected override void PayOrbsUI_OnOrbPaymentSuccess(object sender, EventArgs e) {
        if (currentStructureInteractionType == StructureInteractionType.primaryFunction) {
            TriggerStructurePrimaryFunction();
            return;
        }

        if (currentStructureInteractionType == StructureInteractionType.secondaryFunction) {
            TriggerStructureSecondaryFunction();
            return;
        }

        if (currentStructureInteractionType == StructureInteractionType.upgrade) {
            UpgradeStructure();
            return;
        }

        //payCurrencyUI.SetPlayerInteracting(false);
        //payCurrencyUI.StopWorkerInteraction();
        //isBeingRefilledByEngineer = false;
    }

    public override void SetStructureBuiltOnLoad(bool setBuiltOnLoad = false) {
        this.setBuiltOnLoad = setBuiltOnLoad;

        if (Player.Instance.GetHP() != PlayerStats.Instance.GetMaxHP()) {
            ActivateStructurePrimaryFunctionInteraction(true);
        }
    }

    private void OnDestroy() {
        FastTravelTP.OnAnyFastTravelTPBuilt -= FastTravelTP_OnAnyFastTravelTPBuilt;
    }

}
