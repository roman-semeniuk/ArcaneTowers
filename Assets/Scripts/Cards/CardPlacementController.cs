using System;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ArcaneTowers.Cards
{
    public class CardPlacementController : MonoBehaviour
    {
        [SerializeField] private Camera mainCamera;
        [SerializeField] private BattleSpawner battleSpawner;
        [SerializeField] private EnergySystem playerEnergy;
        [SerializeField] private CardSystem playerCards;

        [Header("Placement Visuals")]
        [SerializeField] private SpriteRenderer playerZoneHighlight;
        [SerializeField] private SpriteRenderer spellRadiusIndicator;
        [SerializeField] private SpriteRenderer unitGhostPreview;
        [SerializeField] private Color validPlacementColor = new Color(0.2f, 0.8f, 1f, 0.4f);
        [SerializeField] private Color invalidPlacementColor = new Color(1f, 0.25f, 0.25f, 0.4f);
        [SerializeField] private Color spellValidColor = new Color(1f, 0.55f, 0.15f, 0.38f);
        [SerializeField] private Color healSpellValidColor = new Color(0.2f, 1f, 0.55f, 0.42f);

        public int SelectedSlot { get; private set; } = -1;
        public event Action<int> OnSlotSelectionChanged;

        private SpriteRenderer leftBridgeBaseHighlight;
        private SpriteRenderer rightBridgeBaseHighlight;
        private SpriteRenderer leftPocketHighlight;
        private SpriteRenderer leftBridgePocketHighlight;
        private SpriteRenderer rightPocketHighlight;
        private SpriteRenderer rightBridgePocketHighlight;
        private bool isDragging;
        private bool inputEnabled = true;

        private void Awake()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            SetupZoneHighlights();
            HideVisuals();
        }

        private void SetupZoneHighlights()
        {
            if (playerZoneHighlight == null)
            {
                return;
            }

            playerZoneHighlight.transform.position = new Vector3(0f, -4.325f, 0f);
            playerZoneHighlight.transform.localScale = new Vector3(11f, 7.75f, 1f);

            leftBridgeBaseHighlight = CreateZonePiece(
                "LeftBridgeBaseHighlight",
                new Vector3(-3.2f, -0.15f, 0f),
                new Vector3(1.8f, 0.6f, 1f));

            rightBridgeBaseHighlight = CreateZonePiece(
                "RightBridgeBaseHighlight",
                new Vector3(3.2f, -0.15f, 0f),
                new Vector3(1.8f, 0.6f, 1f));

            leftPocketHighlight = CreateZonePiece(
                "LeftPocketZoneHighlight",
                new Vector3(-2.75f, 2.325f, 0f),
                new Vector3(5.5f, 3.75f, 1f));

            leftBridgePocketHighlight = CreateZonePiece(
                "LeftBridgePocketHighlight",
                new Vector3(-3.2f, 0.3f, 0f),
                new Vector3(1.8f, 0.3f, 1f));

            rightPocketHighlight = CreateZonePiece(
                "RightPocketZoneHighlight",
                new Vector3(2.75f, 2.325f, 0f),
                new Vector3(5.5f, 3.75f, 1f));

            rightBridgePocketHighlight = CreateZonePiece(
                "RightBridgePocketHighlight",
                new Vector3(3.2f, 0.3f, 0f),
                new Vector3(1.8f, 0.3f, 1f));
        }

        private SpriteRenderer CreateZonePiece(string objName, Vector3 pos, Vector3 scale)
        {
            GameObject go = Instantiate(playerZoneHighlight.gameObject, playerZoneHighlight.transform.parent);
            go.name = objName;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.SetActive(false);
            return go.GetComponent<SpriteRenderer>();
        }

        public void SetInputEnabled(bool enabledState)
        {
            inputEnabled = enabledState;
            if (!inputEnabled)
            {
                CancelSelection();
            }
        }

        public void ToggleSelectSlot(int slotIndex)
        {
            if (!inputEnabled || playerCards == null || playerEnergy == null)
            {
                return;
            }

            if (SelectedSlot == slotIndex)
            {
                CancelSelection();
                return;
            }

            CardData card = playerCards.GetCardInSlot(slotIndex);
            if (card == null || !playerEnergy.CanAfford(card.energyCost))
            {
                return;
            }

            SelectedSlot = slotIndex;
            isDragging = false;
            OnSlotSelectionChanged?.Invoke(SelectedSlot);
        }

        public void BeginDragSlot(int slotIndex)
        {
            if (!inputEnabled || playerCards == null || playerEnergy == null)
            {
                return;
            }

            CardData card = playerCards.GetCardInSlot(slotIndex);
            if (card == null || !playerEnergy.CanAfford(card.energyCost))
            {
                return;
            }

            SelectedSlot = slotIndex;
            isDragging = true;
            OnSlotSelectionChanged?.Invoke(SelectedSlot);
        }

        public void UpdateDrag(Vector2 screenPos)
        {
            if (!isDragging || SelectedSlot < 0 || playerCards == null)
            {
                return;
            }

            CardData card = playerCards.GetCardInSlot(SelectedSlot);
            if (card == null)
            {
                CancelSelection();
                return;
            }

            bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            UpdatePlacementVisuals(card, ScreenToWorld(screenPos), isOverUI);
        }

        public void EndDrag(Vector2 screenPos)
        {
            if (!isDragging)
            {
                return;
            }

            isDragging = false;

            bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Vector2 worldPos = ScreenToWorld(screenPos);

            if (!isOverUI && battleSpawner != null && SelectedSlot >= 0)
            {
                battleSpawner.TryPlayCard(Team.Player, SelectedSlot, worldPos);
            }

            CancelSelection();
        }

        public void CancelSelection()
        {
            SelectedSlot = -1;
            isDragging = false;
            HideVisuals();
            OnSlotSelectionChanged?.Invoke(SelectedSlot);
        }

        private void Update()
        {
            if (!inputEnabled || SelectedSlot < 0 || playerCards == null)
            {
                HideVisuals();
                return;
            }

            CardData activeCard = playerCards.GetCardInSlot(SelectedSlot);
            if (activeCard == null)
            {
                CancelSelection();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                CancelSelection();
                return;
            }

            if (isDragging)
            {
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            Vector2 worldPos = ScreenToWorld(screenPos);
            bool isOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            UpdatePlacementVisuals(activeCard, worldPos, isOverUI);

            if (mouse.leftButton.wasPressedThisFrame && !isOverUI)
            {
                if (battleSpawner != null && battleSpawner.TryPlayCard(Team.Player, SelectedSlot, worldPos))
                {
                    CancelSelection();
                }
            }
        }

        private Vector2 ScreenToWorld(Vector2 screenPos)
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera == null)
            {
                return Vector2.zero;
            }

            Vector3 world = mainCamera.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 0f));
            return new Vector2(world.x, world.y);
        }

        private void UpdatePlacementVisuals(CardData card, Vector2 worldPos, bool isOverUI)
        {
            if (card.cardType == CardType.Troop)
            {
                bool leftOpen = BattleRegistry.IsSideTowerDestroyed(Team.Enemy, Lane.Left);
                bool rightOpen = BattleRegistry.IsSideTowerDestroyed(Team.Enemy, Lane.Right);

                SetActiveSafe(playerZoneHighlight, true);
                SetActiveSafe(leftBridgeBaseHighlight, true);
                SetActiveSafe(rightBridgeBaseHighlight, true);

                SetActiveSafe(leftPocketHighlight, leftOpen);
                SetActiveSafe(leftBridgePocketHighlight, leftOpen);
                SetActiveSafe(rightPocketHighlight, rightOpen);
                SetActiveSafe(rightBridgePocketHighlight, rightOpen);

                SetActiveSafe(spellRadiusIndicator, false);

                if (unitGhostPreview != null)
                {
                    bool valid = !isOverUI && battleSpawner != null &&
                                 battleSpawner.IsValidPlacement(Team.Player, CardType.Troop, worldPos);
                    unitGhostPreview.gameObject.SetActive(!isOverUI);
                    unitGhostPreview.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
                    unitGhostPreview.color = valid ? validPlacementColor : invalidPlacementColor;
                }
            }
            else
            {
                SetActiveSafe(playerZoneHighlight, false);
                SetActiveSafe(leftBridgeBaseHighlight, false);
                SetActiveSafe(rightBridgeBaseHighlight, false);
                SetActiveSafe(leftPocketHighlight, false);
                SetActiveSafe(leftBridgePocketHighlight, false);
                SetActiveSafe(rightPocketHighlight, false);
                SetActiveSafe(rightBridgePocketHighlight, false);
                SetActiveSafe(unitGhostPreview, false);

                if (spellRadiusIndicator != null)
                {
                    bool valid = !isOverUI && battleSpawner != null &&
                                 battleSpawner.IsValidPlacement(Team.Player, CardType.Spell, worldPos);
                    spellRadiusIndicator.gameObject.SetActive(!isOverUI);
                    spellRadiusIndicator.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
                    float diameter = card.spellRadius * 2f;
                    spellRadiusIndicator.transform.localScale = new Vector3(diameter, diameter, 1f);
                    Color validSpellColor = card.spellKind == SpellKind.HealAoE ? healSpellValidColor : spellValidColor;
                    spellRadiusIndicator.color = valid ? validSpellColor : invalidPlacementColor;
                }
            }
        }

        private void HideVisuals()
        {
            SetActiveSafe(playerZoneHighlight, false);
            SetActiveSafe(leftBridgeBaseHighlight, false);
            SetActiveSafe(rightBridgeBaseHighlight, false);
            SetActiveSafe(leftPocketHighlight, false);
            SetActiveSafe(leftBridgePocketHighlight, false);
            SetActiveSafe(rightPocketHighlight, false);
            SetActiveSafe(rightBridgePocketHighlight, false);
            SetActiveSafe(spellRadiusIndicator, false);
            SetActiveSafe(unitGhostPreview, false);
        }

        private static void SetActiveSafe(SpriteRenderer sr, bool active)
        {
            if (sr != null)
            {
                sr.gameObject.SetActive(active);
            }
        }
    }
}
