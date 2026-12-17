using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HubChest : MonoBehaviour
{
    public static HubChest Instance;

    private bool lockChestOpening;
    private bool playerInTriggerArea;
    private bool chestOpen;
    private bool chestOpening;
    private bool hubChestInteractionTooltipShowing;
    private bool hubChestInteractionTooltipShown;

    private PayCurrencyUI payCurrencyUI;
    private PlayerCurrencies.CurrencyType currentGemType;
    private List<PlayerCurrencies.CurrencyType> allGemTypesList = new List<PlayerCurrencies.CurrencyType>();
    private int gemTypeIndex;
    private float dropGemsStartTime;
    [SerializeField] private float dropGemsStartSpeedMultiplier = 0.3f;
    [SerializeField] private float dropGemsMaxSpeedMultiplier = 1.7f;
    [SerializeField] private float dropGemsAccelerationDuration = 3f;

    public event EventHandler OnChestOpened;
    public event EventHandler OnChestClosed;
    public event EventHandler OnChestSetCanOpen;

    [SerializeField] protected PayCurrencyTemplateWorldUI payGemTemplate;
    protected List<PayCurrencyTemplateWorldUI> payCurrencyTemplates = new List<PayCurrencyTemplateWorldUI>();

    private Coroutine openingChestCoroutine;

    private void Awake() {
        Instance = this;
        payCurrencyUI = GetComponent<PayCurrencyUI>();

        hubChestInteractionTooltipShown = ES3.Load("hubChestInteractionTooltipShown", false);
    }

    private void Start() {
        UICurrencyManager.PlayerInventoryUI.OnCurrencyCollected += PlayerInventoryUI_OnCurrencyCollected;
        payCurrencyUI.OnCurrencyPaymentSuccess += PayCurrencyUI_OnCurrencyPaymentSuccess;
        GameInput.Instance.OnPlayerInteractPerformed += GameInput_OnPlayerInteractPerformed;
        GameInput.Instance.OnPlayerInteractCanceled += GameInput_OnPlayerInteractCanceled;

        payGemTemplate.SetCurrencyTypeToPay(PlayerCurrencies.CurrencyType.greenGem);
        payCurrencyTemplates.Add(payGemTemplate);
        payCurrencyUI.SetOrbTemplateUIList(payCurrencyTemplates);

        allGemTypesList.Add(PlayerCurrencies.CurrencyType.greenGem);
        allGemTypesList.Add(PlayerCurrencies.CurrencyType.redGem);
        allGemTypesList.Add(PlayerCurrencies.CurrencyType.cyanGem);
        allGemTypesList.Add(PlayerCurrencies.CurrencyType.blueGem);
        allGemTypesList.Add(PlayerCurrencies.CurrencyType.yellowGem);
        allGemTypesList.Add(PlayerCurrencies.CurrencyType.purpleGem);
        currentGemType = allGemTypesList[0];
    }

    private void PlayerInventoryUI_OnCurrencyCollected(object sender, UICurrencyManager.OnCurrencyDroppedEventArgs e) {
        if (!playerInTriggerArea) return;
        if (e.currencyUIDropped.GetCurrencyType() == PlayerCurrencies.CurrencyType.ember) return;
        if (chestOpen) return;
        if (chestOpening) return;
        OpenChest();
    }

    private void PayCurrencyUI_OnCurrencyPaymentSuccess(object sender, EventArgs e) {
        UICurrencyManager.HubInventoryUI.AddCurrencyAmount(currentGemType, 1);

        if (!PayNextGem()) {
            CloseChest(); // Ferme le coffre si plus de gemmes
        }
        else {
            RefreshDropGemsSpeed();
            payCurrencyUI.SetPlayerInteractingContinuous(0f); // Continue l'interaction
        }
    }

    protected void GameInput_OnPlayerInteractCanceled(object sender, EventArgs e) {
        if (!playerInTriggerArea) return;
        if (!chestOpen) return;

        payCurrencyUI.SetPlayerInteracting(false);
        payCurrencyUI.ResetCurrencyPayment();
    }

    private void GameInput_OnPlayerInteractPerformed(object sender, EventArgs e) {
        if (!playerInTriggerArea) return;

        dropGemsStartTime = Time.time;
        payGemTemplate.SetPayCurrencySpeedMultiplier(dropGemsStartSpeedMultiplier);

        PayNextGem();
        payCurrencyUI.SetPlayerInteracting(true);
    }

    private void RefreshDropGemsSpeed() {
        float accelerationProgress = Mathf.Clamp01((Time.time - dropGemsStartTime) / dropGemsAccelerationDuration);
        float speedMultiplier = Mathf.Lerp(dropGemsStartSpeedMultiplier, dropGemsMaxSpeedMultiplier, accelerationProgress);
        payGemTemplate.SetPayCurrencySpeedMultiplier(speedMultiplier);
    }

    private bool PayNextGem() {
        // Tant qu'il reste des gemmes, on continue à en retirer
        for (int i = 0; i < allGemTypesList.Count; i++) {
            PlayerCurrencies.CurrencyType gemType = allGemTypesList[i];

            // Vérifie si le joueur a au moins une gemme de ce type
            if (UICurrencyManager.PlayerInventoryUI.GetCurrenciesInBagOfType(gemType).Count > 0) {
                currentGemType = gemType;
                payGemTemplate.SetCurrencyTypeToPay(currentGemType);
                return true; // Continue à payer
            }
        }

        return false; // Plus aucune gemme à payer, on arrête
    }

    private bool HasGemsToPay() {
        // Tant qu'il reste des gemmes, on continue à en retirer
        for (int i = 0; i < allGemTypesList.Count; i++) {
            PlayerCurrencies.CurrencyType gemType = allGemTypesList[i];

            // Vérifie si le joueur a au moins une gemme de ce type
            if (UICurrencyManager.PlayerInventoryUI.GetCurrenciesInBagOfType(gemType).Count > 0) {
                return true; // Continue à payer
            }
        }

        return false; // Plus aucune gemme à payer, on arrête
    }

    private void OnTriggerEnter2D(Collider2D collision) {
        if (lockChestOpening) return;
        if (collision.GetComponent<Player>() == null) return;
        playerInTriggerArea = true;
        if (!HasGemsToPay()) return;

        OpenChest();
    }

    private void ShowInteractionTooltip() {
        PlayerTooltipManager.Instance.GetTooltipLeft().ShowTooltipInstruction(LocalizationManager.Instance.GetLocalizedText("menu_hold"), LocalizationManager.Instance.GetLocalizedText("tooltip_dropGems"), InputControlIcons.Control.Interact, 999);
        hubChestInteractionTooltipShowing = true;
    }

    private void HideInteractionTooltip() {
        PlayerTooltipManager.Instance.GetTooltipLeft().HideTooltip();
        hubChestInteractionTooltipShowing = false;
    }


    private void OnTriggerExit2D(Collider2D collision) {
        if (lockChestOpening) return;
        if (collision.GetComponent<Player>() == null) return;
        playerInTriggerArea = false;
        if (!chestOpen && !chestOpening) return;

        CloseChest();
    }

    private void OpenChest() {
        openingChestCoroutine = StartCoroutine(OpenChestCoroutine());
    }

    private IEnumerator OpenChestCoroutine() {
        OnChestOpened?.Invoke(this, EventArgs.Empty);
        chestOpening = true;

        yield return new WaitForSeconds(3f);

        chestOpen = true;
        chestOpening = false;
        Player.Instance.SetInOtherInteractableObjectTriggerArea(true);

        if(!hubChestInteractionTooltipShowing && !hubChestInteractionTooltipShown) {
            ShowInteractionTooltip();
        }

    }

    private void CloseChest() {
        if(openingChestCoroutine != null) {
            StopCoroutine(openingChestCoroutine);
        }

        chestOpen = false;
        gemTypeIndex = 0;
        currentGemType = allGemTypesList[0];
        OnChestClosed?.Invoke(this, EventArgs.Empty);
        Player.Instance.SetInOtherInteractableObjectTriggerArea(false);

        if (hubChestInteractionTooltipShowing && !hubChestInteractionTooltipShown) {
            HideInteractionTooltip();
        }
    }

    public void SetCanOpenChest(bool canOpenChest) {
        this.lockChestOpening = !canOpenChest;
        if(canOpenChest) {
            OnChestSetCanOpen?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool GetCanOpenChest() {
        return !lockChestOpening;
    }

    public bool GetPlayerInTriggerArea() {
        return playerInTriggerArea;
    }

    public void SetInteractionTooltipShown() {
        hubChestInteractionTooltipShown = true;

        HideInteractionTooltip();
        ES3.Save("hubChestInteractionTooltipShown", true);
    }

    private void OnDestroy() {
        payCurrencyUI.OnCurrencyPaymentSuccess -= PayCurrencyUI_OnCurrencyPaymentSuccess;
        GameInput.Instance.OnPlayerInteractPerformed -= GameInput_OnPlayerInteractPerformed;
        GameInput.Instance.OnPlayerInteractCanceled -= GameInput_OnPlayerInteractCanceled;
    }

}
