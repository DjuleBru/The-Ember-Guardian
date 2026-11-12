using Mono.CSharp;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CampEditManager : MonoBehaviour {
    public static CampEditManager Instance;
    public class StructurePlacementData {
        public int positionIndex;
        public StructureSO.StructureType structureType;

        public StructurePlacementData(int index, StructureSO.StructureType structureType) {
            this.positionIndex = index;
            this.structureType = structureType;
        }
    }

    public enum CampEditMode {
        None,
        MovingStructure,
        AddingStructure
    }
    private CampEditMode currentMode = CampEditMode.None;

    [SerializeField] private ScrollRectEventSenders scrollRectEvents;
    [SerializeField] private AutoScrollRect autoScrollRect;
    [SerializeField] private Canvas canvas;
    [SerializeField] private Transform structureBlueprintPrefab;
    [SerializeField] private Transform structureBlueprintsParent;
    [SerializeField] private int tentBlueprintInitialCell;
    [SerializeField] private StructureBlueprint tentBlueprint;
    [SerializeField] private Dictionary<int, StructureBlueprint> placedStructureBlueprints = new Dictionary<int, StructureBlueprint>();
    [SerializeField] private GameObject initialStructureBlueprintsParentGO;

    [SerializeField] private List<ButtonUI> botRowButtons;
    [SerializeField] private Button undoButton;
    [SerializeField] private Button copyButton;

    List<StructurePlacementData> savedLayout = new List<StructurePlacementData>();
    private List<StructureSO.StructureType> structureTypesUnlockedThisSession = new List<StructureSO.StructureType>();
    private CampGrid campGrid;

    private Vector2 mouseOffsetLocal;
    private Vector3 movingStructureInitialPosition;
    private Vector2Int previousOccupiedCell;
    private StructureBlueprint blueprintBeingMoved;
    private StructureBlueprint blueprintBeingHovered;
    private StructureBlueprint blueprintBeingAdded;
    private bool cancellingMovement;
    private bool dragging;
    private bool blueprintHasMoved;
    private bool hordeMode;

    private bool playerJustPressedSelect;
    private float draggingTimer;
    private float draggingStartTime = .15f;

    // Save keys / slots / undo / copy-paste
    // layoutSaveKey ("campLayout" or "campLayout_HordeMode") always mirrors the active slot,
    // because other scripts read it directly.
    private string layoutSaveKey;
    private int activeSlotIndex;
    private List<List<StructurePlacementData>> undoStack = new List<List<StructurePlacementData>>();
    private List<StructurePlacementData> copiedLayout;

    // Scene positions of the initial blueprints, cached before any move.
    // Needed by ResetToDefaultCoroutine: a moved initial blueprint keeps its moved position otherwise.
    private Dictionary<StructureBlueprint, Vector2> initialBlueprintsDefaultPositions = new Dictionary<StructureBlueprint, Vector2>();

    public event EventHandler OnAnyChangeMade;
    public event EventHandler OnLayoutSaved;
    public event EventHandler OnLayoutResetToDefault;
    public event EventHandler OnAllStructuresRemoved;
    public event EventHandler OnStructureRemovedAnySituation;
    public event EventHandler OnStructureRemovedIndividually;
    public event EventHandler OnStructureAdded;

    public event EventHandler OnStructurePickedUp;
    public event EventHandler OnStructureDroppedMoving;

    public event EventHandler OnUndoAvailabilityChanged;

    public event EventHandler OnActiveSlotChanged;
    public event EventHandler OnLayoutCopied;
    public event EventHandler OnLayoutPasted;
    public event EventHandler OnUndoPressed;

    void Awake() {
        Instance = this;
        campGrid = GetComponent<CampGrid>();
        hordeMode = SceneLoader.Instance.GetSceneType() == SceneLoader.SceneType.MainMenu;

        if (hordeMode) {
            layoutSaveKey = "campLayout_HordeMode";
        }
        else {
            layoutSaveKey = "campLayout";
        }

        foreach (StructureBlueprint blueprint in initialStructureBlueprintsParentGO.GetComponentsInChildren<StructureBlueprint>(true)) {
            initialBlueprintsDefaultPositions[blueprint] = blueprint.GetComponent<RectTransform>().anchoredPosition;
        }

        HubMerchantItem.OnAnyHubMerchantItemBought += HubMerchantItem_OnAnyHubMerchantItemBought;
        HubMerchantItem.OnAnyHubMerchantItemArchitectTableUnlocks += HubMerchantItem_OnAnyHubMerchantItemArchitectTableUnlocks;

        LoadCampLayout();
    }

    private void Start() {
        GameInput.Instance.OnEditCampDeselect += GameInput_OnEditCampDeselect;
        GameInput.Instance.OnEditCampSelect += GameInput_OnEditCampSelect;
        GameInput.Instance.OnEditCampSelectReleased += GameInput_OnEditCampSelectReleased;
        HubMerchant.OnPlayerStoppedInteractingWithAnyHubMerchant += HubMerchant_OnPlayerStoppedInteractingWithAnyHubMerchant;

        scrollRectEvents.OnDragEnded += ScrollRectEvents_OnDragEnded;
        scrollRectEvents.OnDragStarted += ScrollRectEvents_OnDragStarted;

        UpdateBotRowButtonsNavigation();

        // Check if no structure was saved
        if (savedLayout.Count == 0) return;

        InitializeCampLayout(false);
    }

    void Update() {
        if (playerJustPressedSelect) {
            draggingTimer += Time.deltaTime;
            if (draggingTimer >= draggingStartTime) {
                playerJustPressedSelect = false;
            }
        }

        if (currentMode != CampEditMode.MovingStructure || blueprintBeingMoved == null) return;
        if (dragging) return;
        if (cancellingMovement) return;
        if (GameInput.Instance.IsUsingGamepad()) return;

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            blueprintBeingMoved.transform.parent as RectTransform,
            Input.mousePosition, canvas.worldCamera, out Vector2 localMousePos);

        Vector2 localPointWithOffset = localMousePos - mouseOffsetLocal;
        Vector2Int hoveredCell = campGrid.WorldToCell(localPointWithOffset.x);

        if (hoveredCell == blueprintBeingMoved.currentCell) return;
        // Vérifie si on peut s’y déplacer

        // Empecher mouvement sur une structure existante
        if (!campGrid.CanPlaceAt(hoveredCell.x, blueprintBeingMoved.widthInCells, blueprintBeingMoved)) {
            //campGrid.SetUnvalidPositionCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells);
            //campGrid.SetUnvalidPositionCells(hoveredCell.x, blueprintBeingMoved.widthInCells);
            return;
        }

        blueprintHasMoved = true;

        // Libère ancienne position
        campGrid.SetOccupiedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, false);
        campGrid.SetSelectedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, false);

        // Snap à la nouvelle position
        float snappedX = campGrid.CellToWorld(hoveredCell.x);
        var rt = blueprintBeingMoved.GetComponent<RectTransform>();
        rt.anchoredPosition = new Vector2(snappedX, rt.anchoredPosition.y);

        // Met à jour la nouvelle cellule
        blueprintBeingMoved.currentCell = hoveredCell;

        // Réoccupe la nouvelle position
        campGrid.SetOccupiedCells(hoveredCell.x, blueprintBeingMoved.widthInCells, true, blueprintBeingMoved);
        campGrid.SetSelectedCells(hoveredCell.x, blueprintBeingMoved.widthInCells, true);

    }

    public void StartMoving(StructureBlueprint structure, bool useMouseOffset = true) {
        if (currentMode == CampEditMode.MovingStructure) return;
        SetMode(CampEditMode.MovingStructure);

        structure.SetMoving(true);
        blueprintBeingMoved = structure;
        movingStructureInitialPosition = blueprintBeingMoved.GetComponent<RectTransform>().anchoredPosition;
        blueprintHasMoved = false;
        previousOccupiedCell = blueprintBeingMoved.currentCell;

        // Calcule la position de la souris dans le repère local du parent
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            blueprintBeingMoved.transform.parent as RectTransform,
            Input.mousePosition, canvas.worldCamera, out Vector2 localMouse);

        // Calcule l’offset local entre la souris et le coin pivot de la structure
        RectTransform rt = blueprintBeingMoved.GetComponent<RectTransform>();
        Vector2 localPosition = rt.anchoredPosition + new Vector2Int((int)CampGrid.Instance.GetCellSize() / 2, 0);
        mouseOffsetLocal = localMouse - (localPosition);

        if (!useMouseOffset) {
            mouseOffsetLocal = Vector2.zero;
        }

        campGrid.SetSelectedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, true);
        OnStructurePickedUp?.Invoke(this, EventArgs.Empty);
    }

    private void CancelPlacement() {
        cancellingMovement = true;
        blueprintBeingMoved.SetMoving(false);
        campGrid.SetOccupiedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, false);

        blueprintBeingMoved.GetComponent<RectTransform>().anchoredPosition = movingStructureInitialPosition;

        campGrid.SetSelectedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, false);
        campGrid.SetOccupiedCells(previousOccupiedCell.x, blueprintBeingMoved.widthInCells, true, blueprintBeingMoved);
        blueprintBeingMoved.SetOccupiedCells();

        SetMode(CampEditMode.None);

        blueprintBeingMoved.isBeingMoved = false;
        blueprintBeingMoved = null;
        cancellingMovement = false;
    }

    private void StopMoving() {
        SetMode(CampEditMode.None);

        blueprintBeingMoved.SetMoving(false);
        int newCell = blueprintBeingMoved.currentCell.x;

        int oldKey = placedStructureBlueprints.FirstOrDefault(kvp => kvp.Value == blueprintBeingMoved).Key;
        placedStructureBlueprints.Remove(oldKey);
        placedStructureBlueprints[newCell] = blueprintBeingMoved;

        campGrid.SetOccupiedCells(newCell, blueprintBeingMoved.widthInCells, true, blueprintBeingMoved);
        campGrid.SetSelectedCells(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, false);
        StartCoroutine(SetHoveredCellsAfterFrame(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, true));
        blueprintBeingMoved.isBeingMoved = false;
        blueprintBeingMoved = null;

        OnAnyChangeMade?.Invoke(this, EventArgs.Empty);
        OnStructureDroppedMoving?.Invoke(this, EventArgs.Empty);

        // Dropped on its original cell = no real change, nothing to save / undo
        if (newCell != previousOccupiedCell.x) {
            CommitLayoutChange();
        }
    }

    private IEnumerator SetHoveredCellsAfterFrame(int startCell, int widthInCells, bool hovered) {
        yield return new WaitForEndOfFrame();
        campGrid.SetHoveredCells(startCell, widthInCells, hovered);
    }

    public void HoverGridCell(Vector2Int gridPos) {
        campGrid.ClearAllHovered();
        GridVisualUnit hoveredUnit = campGrid.GetGridVisualAt(gridPos);
        blueprintBeingAdded = null;

        if (hoveredUnit == null) return;

        var structure = hoveredUnit.GetOccupyingStructure();

        if (structure != null) {
            foreach (var pos in structure.GetOccupiedCells()) {
                var unit = campGrid.GetGridVisualAt(pos);
                if (unit != null) unit.SetHovered(true);
            }
        }
        else {
            hoveredUnit.SetHovered(true);
        }

    }

    public void RegisterStructure(StructureBlueprint structure) {
        int cellX = structure.currentCell.x;
        placedStructureBlueprints[cellX] = structure;

        foreach (var cell in structure.GetOccupiedCells()) {
            if (campGrid.gridVisuals.TryGetValue(cell, out var unit)) {
                unit.SetOccupyingStructure(structure);
            }
        }


        if (hordeMode) {
            ArchitectTable.Instance.RemoveFromBudget(structure.GetLinkedStructureSO().hordeModeGemBudget);
        }

    }

    public void RemoveStructure(StructureBlueprint structureBlueprint, bool removeAllStructures = false) {
        int cellX = structureBlueprint.currentCell.x;
        if (placedStructureBlueprints.ContainsKey(cellX)) {
            placedStructureBlueprints.Remove(cellX);
        }

        campGrid.SetOccupiedCells(structureBlueprint.currentCell.x, structureBlueprint.widthInCells, false);
        campGrid.SetSelectedCells(structureBlueprint.currentCell.x, structureBlueprint.widthInCells, false);

        if (!removeAllStructures) {
            // Dont call when all structures are removed simultaneously
            OnStructureRemovedIndividually?.Invoke(this, EventArgs.Empty);
        }

        OnStructureRemovedAnySituation?.Invoke(this, EventArgs.Empty);
        OnAnyChangeMade?.Invoke(this, EventArgs.Empty);

        if (structureBlueprint.GetIsInitialBlueprint()) {
            structureBlueprint.gameObject.SetActive(false);
        }
        else {
            Destroy(structureBlueprint.gameObject);
        }


        if (hordeMode) {
            ArchitectTable.Instance.AddToBudget(structureBlueprint.GetLinkedStructureSO().hordeModeGemBudget);
        }

        // Remove-all commits once at the end (if requested), not per structure
        if (!removeAllStructures) {
            CommitLayoutChange();
        }
    }

    public void AddStructure(StructureSO structureSO) {
        SetMode(CampEditMode.AddingStructure);

        if (blueprintBeingAdded != null) {
            blueprintBeingAdded.SetHovered(false);
            campGrid.SetHoveredCells(blueprintBeingAdded.currentCell.x, blueprintBeingAdded.widthInCells, false);
        }

        StructureBlueprint structureBlueprint = Instantiate(structureBlueprintPrefab, structureBlueprintsParent).GetComponent<StructureBlueprint>();
        structureBlueprint.SetStructureSO(structureSO);
        structureBlueprint.SetHovered(true);
        blueprintBeingAdded = structureBlueprint;

        int startCell = campGrid.FindFirstAvailablePosition(structureBlueprint.widthInCells, structureBlueprint);
        float snappedX = campGrid.CellToWorld(startCell);
        var rt = structureBlueprint.GetComponent<RectTransform>();
        rt.anchoredPosition = new Vector2(snappedX, rt.anchoredPosition.y);

        campGrid.SetOccupiedCells(startCell, structureBlueprint.widthInCells, true, structureBlueprint);
        campGrid.SetHoveredCells(startCell, structureBlueprint.widthInCells, true);

        RegisterStructure(structureBlueprint);

        autoScrollRect.CenterOn(structureBlueprint.GetComponent<RectTransform>());

        OnStructureAdded?.Invoke(this, EventArgs.Empty);
        OnAnyChangeMade?.Invoke(this, EventArgs.Empty);

        CommitLayoutChange();
    }

    public void UnhoverAll() {
        campGrid.ClearAllHovered();
    }

    public void SetBlueprintHovered(StructureBlueprint blueprint) {
        this.blueprintBeingHovered = blueprint;
    }

    private void HubMerchantItem_OnAnyHubMerchantItemBought(object sender, EventArgs e) {
        HubMerchantItem merchantItem = sender as HubMerchantItem;

        HubMerchantItem_GemMerchantItem gemMerchantItem = merchantItem as HubMerchantItem_GemMerchantItem;

        if (gemMerchantItem != null) {
            structureTypesUnlockedThisSession.Add(gemMerchantItem.GetStructureType());
        }

        HubMerchantItem_WatcherMerchantItem watcherMerchantItem = merchantItem as HubMerchantItem_WatcherMerchantItem;
        if (watcherMerchantItem != null) {
            if (!structureTypesUnlockedThisSession.Contains(watcherMerchantItem.GetStructureType())) {
                structureTypesUnlockedThisSession.Add(watcherMerchantItem.GetStructureType());
            }
        }
    }

    private void HubMerchantItem_OnAnyHubMerchantItemArchitectTableUnlocks(object sender, EventArgs e) {
        HubMerchantItem merchantItem = sender as HubMerchantItem;

        HubMerchantItem_WatcherMerchantItem watcherMerchantItem = merchantItem as HubMerchantItem_WatcherMerchantItem;
        if (watcherMerchantItem != null) {
            if (!structureTypesUnlockedThisSession.Contains(watcherMerchantItem.GetStructureType())) {
                structureTypesUnlockedThisSession.Add(watcherMerchantItem.GetStructureType());
            }

        }
    }

    private void GameInput_OnEditCampSelectReleased(object sender, System.EventArgs e) {
        // Drop bluprint logic

        if (!GetMovingBlueprint()) return;
        if (playerJustPressedSelect) return;
        if (dragging) return;

        if (campGrid.CanPlaceAt(blueprintBeingMoved.currentCell.x, blueprintBeingMoved.widthInCells, blueprintBeingMoved)) {
            StopMoving();
            return;
        }

    }

    private void HubMerchant_OnPlayerStoppedInteractingWithAnyHubMerchant(object sender, EventArgs e) {
        HubMerchant merchant = sender as HubMerchant;
        if (merchant.GetHubMerchantType() != HubMerchant.HubMerchantType.ArchitectTable) return;

        if (GetMovingBlueprint()) {
            CancelPlacement();
        }
    }

    private void GameInput_OnEditCampSelect(object sender, System.EventArgs e) {
        // Pickup blueprint logic
        if (SceneLoader.Instance.GetSceneType() == SceneLoader.SceneType.HUB && !ArchitectTable.Instance.GetArchitectTableHubMerchant().GetPlayerInteractingWithMerchant()) return;
        if (GetMovingBlueprint()) return;
        if (blueprintBeingAdded != null) return;


        GridVisualUnit hoveredCell = campGrid.GetFirstHoveredCellWithStructure();

        if (hoveredCell == null) return;
        StructureBlueprint structure = hoveredCell.GetOccupyingStructure();

        if (!structure.GetLinkedStructureSO().structurePositionMovable) return;
        StartMoving(structure);

        playerJustPressedSelect = true;
        draggingTimer = 0;
    }

    private void GameInput_OnEditCampDeselect(object sender, System.EventArgs e) {
        if (GetMovingBlueprint()) {
            CancelPlacement();
        }
        else {
            if (blueprintBeingAdded != null) return;
            GridVisualUnit hoveredCell = campGrid.GetFirstHoveredCellWithStructure();
            if (hoveredCell == null) return;
            StructureBlueprint structure = hoveredCell.GetOccupyingStructure();

            if (!structure.GetLinkedStructureSO().structurePositionRemovable) return;
            RemoveStructure(structure);
        }

    }

    private void ScrollRectEvents_OnDragStarted(object sender, EventArgs e) {
        dragging = true;
        //if (currentMode == CampEditMode.MovingStructure && !blueprintHasMoved) {
        //    StopMoving();
        //}
    }

    private void ScrollRectEvents_OnDragEnded(object sender, EventArgs e) {
        dragging = false;
    }

    public void SetMode(CampEditMode mode) {
        currentMode = mode;
    }

    public void TryRemoveBlueprintFromCamp(StructureSO structureSO) {
        StructureBlueprint structureBlueprintToRemove = null;

        foreach (var kvp in placedStructureBlueprints) {
            StructureBlueprint blueprint = kvp.Value;

            if (structureSO == blueprint.GetLinkedStructureSO()) {
                structureBlueprintToRemove = blueprint;
            }
        }

        if (structureBlueprintToRemove != null) {
            RemoveStructure(structureBlueprintToRemove);
            OnAnyChangeMade?.Invoke(this, EventArgs.Empty);
        }
    }

    // commitChange = true only for the player action (button). Internal rebuilds (InitializeCampLayout,
    // ResetToDefaultCoroutine) must not commit.
    public void RemoveAllStructure(bool triggerSFX = true, bool commitChange = false) {
        List<StructureBlueprint> structureBlueprintsToRemove = new List<StructureBlueprint>();

        foreach (var kvp in placedStructureBlueprints) {
            StructureBlueprint blueprint = kvp.Value;

            if (blueprint.GetLinkedStructureSO().structurePositionRemovable) {
                structureBlueprintsToRemove.Add(blueprint);
            }
        }

        foreach (StructureBlueprint blueprintToRemove in structureBlueprintsToRemove) {
            RemoveStructure(blueprintToRemove, true);
        }

        //RemoveStructure(tentBlueprint, false);

        OnAnyChangeMade?.Invoke(this, EventArgs.Empty);

        if (triggerSFX) {
            OnAllStructuresRemoved?.Invoke(this, EventArgs.Empty);
        }

        if (commitChange) {
            CommitLayoutChange();
        }

    }

    public void ResetToDefault() {
        StartCoroutine(ResetToDefaultCoroutine(true));
    }

    // fromPlayerAction = false when used to display a "default" layout (empty saved layout)
    // after an undo / slot change / paste: no SFX, no commit.
    public IEnumerator ResetToDefaultCoroutine(bool fromPlayerAction = true) {
        if (fromPlayerAction) {
            RemoveAllStructure();
        }
        else {
            RemoveAllStructure(false);
        }

        yield return new WaitForEndOfFrame();

        StructureBlueprint[] structureBlueprints = initialStructureBlueprintsParentGO.GetComponentsInChildren<StructureBlueprint>(true);

        if (fromPlayerAction) {
            undoStack.Add(savedLayout);
        }
        savedLayout = new List<StructurePlacementData>();

        PlaceBlueprintOnGrid(tentBlueprint, tentBlueprintInitialCell);

        foreach (StructureBlueprint blueprint in structureBlueprints) {
            if (blueprint.GetBlueprintLocked()) continue;
            blueprint.gameObject.SetActive(true);

            // Restore the scene position before recomputing the cells
            RectTransform blueprintRectTransform = blueprint.GetComponent<RectTransform>();
            blueprintRectTransform.anchoredPosition = initialBlueprintsDefaultPositions[blueprint];

            blueprint.SetOccupiedCells();
            PlaceBlueprintOnGrid(blueprint, blueprint.currentCell.x);
        }

        if (fromPlayerAction) {
            // Empty saved layout = default layout
            WriteSavedLayout();
            UpdateBotRowButtonsNavigation();
            OnUndoAvailabilityChanged?.Invoke(this, EventArgs.Empty);
        }

        OnAnyChangeMade?.Invoke(this, EventArgs.Empty);
        OnLayoutResetToDefault?.Invoke(this, EventArgs.Empty);

    }

    public void SaveCampLayout() {
        List<StructurePlacementData> layoutToSave = new List<StructurePlacementData>();

        foreach (var pair in placedStructureBlueprints) {
            StructureSO so = pair.Value.GetLinkedStructureSO();
            StructureSO.StructureType type = pair.Value.GetLinkedStructureSO().structureType;

            if (!so.structurePositionMovable) {
                continue; // Skip les structures non déplaçables
            }
            layoutToSave.Add(new StructurePlacementData(pair.Key, type));
        }

        savedLayout = layoutToSave;
        WriteSavedLayout();

        OnLayoutSaved?.Invoke(this, EventArgs.Empty);
    }

    // Writes savedLayout to the legacy key (read by other scripts) and to the active slot key
    private void WriteSavedLayout() {
        ES3.Save(layoutSaveKey, savedLayout);
        ES3.Save(layoutSaveKey + "_Slot" + activeSlotIndex, savedLayout);
    }

    // Called after every player change: pushes the previous state on the undo stack, then autosaves
    private void CommitLayoutChange() {
        undoStack.Add(savedLayout);
        SaveCampLayout();
        UpdateBotRowButtonsNavigation();
        OnUndoAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void LoadCampLayout() {
        //Debug.Log("LoadCampLayout " + hordeMode);
        // The legacy key always mirrors the active slot
        savedLayout = ES3.Load(layoutSaveKey, new List<StructurePlacementData>());
        activeSlotIndex = ES3.Load(layoutSaveKey + "_ActiveSlot", 0);

        //Debug.Log("LoadCampLayout " + savedLayout.Count);
    }

    // Rebuilds the camp from savedLayout. Empty layout = default layout.
    private void ApplySavedLayout() {
        if (savedLayout.Count == 0) {
            StartCoroutine(ResetToDefaultCoroutine(false));
        }
        else {
            InitializeCampLayout(false);
        }
    }

    public void Undo() {
        // Ignore while a blueprint is carried (it would be destroyed by the rebuild)
        if (GetMovingBlueprint()) return;

        if (undoStack.Count == 0) {
            Debug.LogError("CampEditManager.Undo called with an empty undo stack");
            return;
        }

        int lastIndex = undoStack.Count - 1;
        savedLayout = undoStack[lastIndex];
        undoStack.RemoveAt(lastIndex);

        WriteSavedLayout();
        ApplySavedLayout();

        OnUndoPressed?.Invoke(this, EventArgs.Empty);
        UpdateBotRowButtonsNavigation();
        OnUndoAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    // slotIndex is 0-based (Slot1 = 0)
    public void ActivateSlot(int slotIndex) {
        // Ignore while a blueprint is carried (it would be destroyed by the rebuild)
        if (GetMovingBlueprint()) return;
        if (slotIndex == activeSlotIndex) return;

        // Persist the slot we leave under its own key.
        // Also migrates saves made before slots existed into slot 0.
        ES3.Save(layoutSaveKey + "_Slot" + activeSlotIndex, savedLayout);

        activeSlotIndex = slotIndex;
        ES3.Save(layoutSaveKey + "_ActiveSlot", activeSlotIndex);

        // A slot never saved is empty = default layout
        savedLayout = ES3.Load(layoutSaveKey + "_Slot" + activeSlotIndex, new List<StructurePlacementData>());
        WriteSavedLayout();

        // Undo history is per slot
        undoStack.Clear();

        ApplySavedLayout();

        OnActiveSlotChanged?.Invoke(this, EventArgs.Empty);
        UpdateBotRowButtonsNavigation();
        OnUndoAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CopyLayout() {
        copiedLayout = new List<StructurePlacementData>(savedLayout);
        OnLayoutCopied?.Invoke(this, EventArgs.Empty);
    }

    public void PasteLayout() {
        // Ignore while a blueprint is carried (it would be destroyed by the rebuild)
        if (GetMovingBlueprint()) return;

        if (copiedLayout == null) {
            Debug.LogError("CampEditManager.PasteLayout called with no copied layout");
            return;
        }

        undoStack.Add(savedLayout);
        savedLayout = new List<StructurePlacementData>(copiedLayout);

        WriteSavedLayout();
        ApplySavedLayout();

        OnLayoutPasted?.Invoke(this, EventArgs.Empty);
        UpdateBotRowButtonsNavigation();
        OnUndoAvailabilityChanged?.Invoke(this, EventArgs.Empty);
    }

    // Bot row buttons go down to Undo when it is available, otherwise to Copy.
    // Explicit navigation does not skip non-interactable targets, hence this manual switch.
    private void UpdateBotRowButtonsNavigation() {
        Selectable selectOnDown;
        if (GetUndoAvailable()) {
            selectOnDown = undoButton;
        }
        else {
            selectOnDown = copyButton;
        }

        foreach (ButtonUI buttonUI in botRowButtons) {
            Button button = buttonUI.GetComponent<Button>();
            Navigation navigation = button.navigation;
            navigation.selectOnDown = selectOnDown;
            button.navigation = navigation;
        }
    }

    public bool GetCampLayoutCustomized() {
        return savedLayout.Count > 0;
    }

    public void InitializeCampLayout(bool triggerSFX = true) {
        RemoveAllStructure(triggerSFX);

        foreach (var data in savedLayout) {

            StructureSO structureSO = StructuresManager.Instance.GetStructureSO(data.structureType);

            if (!structureSO.structurePositionMovable || !structureSO.structurePositionRemovable) {

                if (structureSO.structureType == StructureSO.StructureType.tent) {
                    int tentStartCell = data.positionIndex;
                    tentBlueprint.gameObject.SetActive(true);
                    PlaceBlueprintOnGrid(tentBlueprint, tentStartCell);
                }

                continue; // Skip les structures non déplaçables
            }

            if (structureSO.structureLocationPrefab == null) continue;

            StructureBlueprint structureBlueprint = Instantiate(structureBlueprintPrefab, structureBlueprintsParent).GetComponent<StructureBlueprint>();
            structureBlueprint.SetStructureSO(structureSO);

            int startCell = data.positionIndex;
            PlaceBlueprintOnGrid(structureBlueprint, startCell);
        }
    }

    private void PlaceBlueprintOnGrid(StructureBlueprint structureBlueprint, int startCell) {
        float snappedX = campGrid.CellToWorld(startCell);
        var rt = structureBlueprint.GetComponent<RectTransform>();
        rt.anchoredPosition = new Vector2(snappedX, rt.anchoredPosition.y);
        campGrid.SetOccupiedCells(startCell, structureBlueprint.widthInCells, true, structureBlueprint);

        RegisterStructure(structureBlueprint);
    }

    public bool GetStructureTypeUnlockedThisSession(StructureSO.StructureType structureType) {
        return structureTypesUnlockedThisSession.Contains(structureType);
    }

    public StructureBlueprint GetBlueprintBeingMoved() => blueprintBeingMoved;
    public bool GetMovingBlueprint() => currentMode == CampEditMode.MovingStructure && blueprintBeingMoved != null;
    public StructureBlueprint GetBlueprintHovered() {
        return blueprintBeingHovered;
    }

    public int GetPlacedStructureBlueprintAmountOfType(StructureSO structureSO) {
        int amount = 0;

        foreach (StructureBlueprint blueprint in placedStructureBlueprints.Values) {
            if (blueprint.GetLinkedStructureSO().structureType == structureSO.structureType) {
                amount++;
            }
        }

        return amount;
    }

    public StructureBlueprint GetStructureBlueprintBeingAdded() {
        return blueprintBeingAdded;
    }

    public bool GetUndoAvailable() {
        return undoStack.Count > 0;
    }

    public int GetActiveSlotIndex() {
        return activeSlotIndex;
    }

    public bool GetHasCopiedLayout() {
        return copiedLayout != null;
    }

    private void OnDestroy() {
        HubMerchantItem.OnAnyHubMerchantItemBought -= HubMerchantItem_OnAnyHubMerchantItemBought;
        HubMerchantItem.OnAnyHubMerchantItemArchitectTableUnlocks -= HubMerchantItem_OnAnyHubMerchantItemArchitectTableUnlocks;
        HubMerchant.OnPlayerStoppedInteractingWithAnyHubMerchant -= HubMerchant_OnPlayerStoppedInteractingWithAnyHubMerchant;
    }

}