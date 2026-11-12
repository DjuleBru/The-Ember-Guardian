using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GeneralEditionButtons : ButtonUI {
    public enum ButtonType {
        RevertChanges,
        RemoveAllStructures,
        ResetToDefault,
        SaveLayout,
        Undo,
        Slot1,
        Slot2,
        Slot3,
        Copy,
        Paste,
    }

    [SerializeField] private ButtonType buttonType;
    [SerializeField] private TextMeshProUGUI buttonFunctionText;
    [SerializeField] private Image buttonIcon;
    [SerializeField] private Color disabledButtonIconColor;
    [SerializeField] private Color selectedSlotButtonIconColor;
    private Button button;

    private void Awake() {
        button = GetComponent<Button>();
        button.onClick.AddListener(() => {
            TriggerButtonFunction();
        });
    }

    protected override void Start() {
        base.Start();

        var localizedResult = LocalizationManager.Instance.GetLocalized(buttonType.ToString());
        buttonFunctionText.text = localizedResult.text;
        if (localizedResult.font != null) {
            buttonFunctionText.font = localizedResult.font;
        }

        CampEditManager.Instance.OnAnyChangeMade += CampEditManager_OnAnyChangeMade;
        CampEditManager.Instance.OnLayoutResetToDefault += CampEditManager_OnLayoutResetToDefault;
        CampEditManager.Instance.OnLayoutSaved += CampEditManager_OnLayoutSaved;
        CampEditManager.Instance.OnUndoAvailabilityChanged += CampEditManager_OnUndoAvailabilityChanged;
        CampEditManager.Instance.OnActiveSlotChanged += CampEditManager_OnActiveSlotChanged;
        CampEditManager.Instance.OnLayoutCopied += CampEditManager_OnLayoutCopied;

        RefreshButtonState();
    }
    protected override void ButtonUI_OnAnyButtonSelected(object sender, EventArgs e) {
        if (!GameInput.Instance.IsUsingGamepad()) return;
        ButtonUI buttonUI = sender as ButtonUI;

        if (this == buttonUI) {
            buttonSelected = true;
        }

        if (this != buttonUI && buttonSelected) {
            buttonSelected = false;
        }
    }
    private void CampEditManager_OnLayoutSaved(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    private void CampEditManager_OnLayoutResetToDefault(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    private void CampEditManager_OnAnyChangeMade(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    private void CampEditManager_OnUndoAvailabilityChanged(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    private void CampEditManager_OnActiveSlotChanged(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    private void CampEditManager_OnLayoutCopied(object sender, System.EventArgs e) {
        RefreshButtonState();
    }

    // RevertChanges, SaveLayout, RemoveAllStructures and Copy are always enabled
    private void RefreshButtonState() {
        CampEditManager campEditManager = CampEditManager.Instance;

        if (buttonType == ButtonType.ResetToDefault) {
            SetButtonEnabled(campEditManager.GetCampLayoutCustomized());
        }

        if (buttonType == ButtonType.Undo) {
            SetButtonEnabled(campEditManager.GetUndoAvailable());
        }

        // Active slot button is disabled
        if (buttonType == ButtonType.Slot1) {
            SetButtonEnabled(campEditManager.GetActiveSlotIndex() != 0);
        }

        if (buttonType == ButtonType.Slot2) {
            SetButtonEnabled(campEditManager.GetActiveSlotIndex() != 1);
        }

        if (buttonType == ButtonType.Slot3) {
            SetButtonEnabled(campEditManager.GetActiveSlotIndex() != 2);
        }

        if (buttonType == ButtonType.Paste) {
            SetButtonEnabled(campEditManager.GetHasCopiedLayout());
        }
    }

    private void SetButtonEnabled(bool enabled) {
        bool wasSelected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;


        if (buttonType == ButtonType.Slot1 || buttonType == ButtonType.Slot2 || buttonType == ButtonType.Slot3) {
            if (!enabled) {
                buttonIcon.color = selectedSlotButtonIconColor;
                button.interactable = true;
                return;
            }
        }

        // interactable instead of enabled: a disabled Button component no longer receives
        // gamepad Move events, so the navigation would get stuck on it
        button.interactable = enabled;

        if (enabled) {
            buttonIcon.color = Color.white;
        }
        else {
            buttonIcon.color = disabledButtonIconColor;
        }


        // Gamepad: if the selected button gets disabled (ex. last Undo, clicked slot), move the selection to a neighbour
        if (!enabled && wasSelected && GameInput.Instance.IsUsingGamepad()) {
            Selectable neighbour = button.FindSelectableOnRight();
            if (neighbour == null) {
                neighbour = button.FindSelectableOnLeft();
            }
            if (neighbour == null) {
                neighbour = button.FindSelectableOnDown();
            }
            if (neighbour == null) {
                neighbour = button.FindSelectableOnUp();
            }

            if (neighbour != null) {
                neighbour.Select();
            }
            else {
                Debug.LogWarning("GeneralEditionButtons: no neighbour to select after disabling " + buttonType);
            }
        }
    }

    private void TriggerButtonFunction() {
        if (buttonType == ButtonType.RevertChanges) {
            CampEditManager.Instance.LoadCampLayout();
            CampEditManager.Instance.InitializeCampLayout();
        }

        if (buttonType == ButtonType.RemoveAllStructures) {
            CampEditManager.Instance.RemoveAllStructure(true, true);
        }

        if (buttonType == ButtonType.ResetToDefault) {
            CampEditManager.Instance.ResetToDefault();
        }

        if (buttonType == ButtonType.SaveLayout) {
            CampEditManager.Instance.SaveCampLayout();
        }

        if (buttonType == ButtonType.Undo) {
            CampEditManager.Instance.Undo();
        }

        if (buttonType == ButtonType.Slot1) {
            CampEditManager.Instance.ActivateSlot(0);
        }

        if (buttonType == ButtonType.Slot2) {
            CampEditManager.Instance.ActivateSlot(1);
        }

        if (buttonType == ButtonType.Slot3) {
            CampEditManager.Instance.ActivateSlot(2);
        }

        if (buttonType == ButtonType.Copy) {
            CampEditManager.Instance.CopyLayout();
        }

        if (buttonType == ButtonType.Paste) {
            CampEditManager.Instance.PasteLayout();
        }
    }
}