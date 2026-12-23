using ArcaneTowers.Cards;
using ArcaneTowers.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ArcaneTowers.UI
{
    public class CardSlotUI : MonoBehaviour,
        IPointerClickHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [SerializeField] private int slotIndex;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private GameObject insufficientEnergyOverlay;
        [SerializeField] private GameObject selectedHighlight;
        [SerializeField] private CardPlacementController placementController;

        private CardData currentCard;
        private bool canAfford;
        private bool isDragging;

        public void Setup(int index, CardPlacementController controller)
        {
            slotIndex = index;
            placementController = controller;
        }

        public void SetCard(CardData card, bool affordable, bool selected)
        {
            currentCard = card;
            canAfford = affordable;

            if (iconImage != null)
            {
                bool hasIcon = card != null && card.icon != null;
                iconImage.enabled = hasIcon;
                iconImage.sprite = hasIcon ? card.icon : null;
                if (hasIcon)
                {
                    iconImage.color = Color.white;
                }
            }

            if (nameText != null)
            {
                nameText.text = card != null ? card.cardName : string.Empty;
            }

            if (costText != null)
            {
                costText.text = card != null ? card.energyCost.ToString() : string.Empty;
            }

            SetAffordable(affordable);
            SetSelected(selected);
        }

        public void SetAffordable(bool affordable)
        {
            canAfford = affordable;
            if (insufficientEnergyOverlay != null)
            {
                insufficientEnergyOverlay.SetActive(currentCard != null && !affordable);
            }
        }

        public void SetSelected(bool selected)
        {
            if (selectedHighlight != null)
            {
                selectedHighlight.SetActive(selected);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || isDragging || currentCard == null)
            {
                return;
            }

            if (placementController != null)
            {
                placementController.ToggleSelectSlot(slotIndex);
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || currentCard == null || !canAfford)
            {
                return;
            }

            isDragging = true;
            if (placementController != null)
            {
                placementController.BeginDragSlot(slotIndex);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || placementController == null)
            {
                return;
            }

            placementController.UpdateDrag(eventData.position);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!isDragging)
            {
                return;
            }

            isDragging = false;
            if (placementController != null)
            {
                placementController.EndDrag(eventData.position);
            }
        }
    }
}
