using System;
using ArcaneTowers.Audio;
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
        [SerializeField] private ArenaWaypoints arenaWaypoints;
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
        [SerializeField] private Color unitRangeColor = new Color(1f, 0.85f, 0.1f, 0.52f);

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
        private bool visualsVisible = true;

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

            if (arenaWaypoints == null)
            {
                arenaWaypoints = FindAnyObjectByType<ArenaWaypoints>();
            }

            float riverY = arenaWaypoints != null ? arenaWaypoints.RiverY : -0.5f;
            float minY = arenaWaypoints != null ? arenaWaypoints.ArenaRect.yMin : -8.55f;
            float width = arenaWaypoints != null ? arenaWaypoints.ArenaRect.width : 11.5f;
            float bridgeX = arenaWaypoints != null ? arenaWaypoints.BridgeCenterX : 3.75f;
            float bridgeWidth = arenaWaypoints != null ? (arenaWaypoints.BridgeHalfWidth + 0.23f) * 2f : 1.9f;
            float pocketTop = arenaWaypoints != null ? arenaWaypoints.PlayerPocketMaxY : 3.7f;
            float halfWidth = width * 0.5f;

            float southTop = riverY - 0.45f;
            float southHeight = southTop - minY;
            float southCenterY = (minY + southTop) * 0.5f;

            playerZoneHighlight.transform.position = new Vector3(0f, southCenterY, 0f);
            playerZoneHighlight.transform.localScale = new Vector3(width, southHeight, 1f);

            leftBridgeBaseHighlight = CreateZonePiece(
                "LeftBridgeBaseHighlight",
                new Vector3(-bridgeX, riverY - 0.15f, 0f),
                new Vector3(bridgeWidth, 0.6f, 1f));

            rightBridgeBaseHighlight = CreateZonePiece(
                "RightBridgeBaseHighlight",
                new Vector3(bridgeX, riverY - 0.15f, 0f),
                new Vector3(bridgeWidth, 0.6f, 1f));

            float pocketBottom = riverY + 0.45f;
            float pocketHeight = pocketTop - pocketBottom;
            float pocketCenterY = (pocketBottom + pocketTop) * 0.5f;

            leftPocketHighlight = CreateZonePiece(
                "LeftPocketZoneHighlight",
                new Vector3(-halfWidth * 0.5f, pocketCenterY, 0f),
                new Vector3(halfWidth, pocketHeight, 1f));

            leftBridgePocketHighlight = CreateZonePiece(
                "LeftBridgePocketHighlight",
                new Vector3(-bridgeX, riverY + 0.3f, 0f),
                new Vector3(bridgeWidth, 0.3f, 1f));

            rightPocketHighlight = CreateZonePiece(
                "RightPocketZoneHighlight",
                new Vector3(halfWidth * 0.5f, pocketCenterY, 0f),
                new Vector3(halfWidth, pocketHeight, 1f));

            rightBridgePocketHighlight = CreateZonePiece(
                "RightBridgePocketHighlight",
                new Vector3(bridgeX, riverY + 0.3f, 0f),
                new Vector3(bridgeWidth, 0.3f, 1f));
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
                AudioManager.Instance?.PlayInvalidPlacement();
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
                AudioManager.Instance?.PlayInvalidPlacement();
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
                if (!battleSpawner.TryPlayCard(Team.Player, SelectedSlot, worldPos))
                {
                    AudioManager.Instance?.PlayInvalidPlacement();
                }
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
                else
                {
                    AudioManager.Instance?.PlayInvalidPlacement();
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
            visualsVisible = true;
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

                bool valid = !isOverUI && battleSpawner != null &&
                             battleSpawner.IsValidPlacement(Team.Player, CardType.Troop, worldPos);

                if (card.unitData != null && card.unitData.projectilePrefab != null)
                {
                    UpdateRadiusIndicator(worldPos, card.unitData.attackRange, valid ? unitRangeColor : invalidPlacementColor, !isOverUI);
                }
                else
                {
                    SetActiveSafe(spellRadiusIndicator, false);
                }

                if (unitGhostPreview != null)
                {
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

                bool valid = !isOverUI && battleSpawner != null &&
                             battleSpawner.IsValidPlacement(Team.Player, CardType.Spell, worldPos);
                Color validSpellColor = card.spellKind == SpellKind.HealAoE ? healSpellValidColor : spellValidColor;
                UpdateRadiusIndicator(worldPos, card.spellRadius, valid ? validSpellColor : invalidPlacementColor, !isOverUI);
            }
        }

        private void UpdateRadiusIndicator(Vector2 centerPos, float radius, Color color, bool visible)
        {
            if (spellRadiusIndicator == null)
            {
                return;
            }

            spellRadiusIndicator.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            spellRadiusIndicator.transform.position = new Vector3(centerPos.x, centerPos.y, 0f);
            float diameter = radius * 2f;
            float spriteUnitWidth = spellRadiusIndicator.sprite != null
                ? Mathf.Max(0.01f, spellRadiusIndicator.sprite.bounds.size.x)
                : 1f;
            float targetScale = diameter / spriteUnitWidth;
            spellRadiusIndicator.transform.localScale = new Vector3(targetScale, targetScale, 1f);
            spellRadiusIndicator.color = color;
        }

        private void HideVisuals()
        {
            if (!visualsVisible)
            {
                return;
            }

            visualsVisible = false;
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
