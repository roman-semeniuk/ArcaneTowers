using System;
using System.Collections.Generic;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Cards
{
    public class CardSystem : MonoBehaviour
    {
        [SerializeField] private List<CardData> deckConfig = new List<CardData>();

        private readonly CardData[] hand = new CardData[4];
        private readonly Queue<CardData> queue = new Queue<CardData>(2);

        public event Action OnHandChanged;

        private void Start()
        {
            if (hand[0] == null && deckConfig.Count >= 4)
            {
                InitializeDeck();
            }
        }

        public void InitializeDeck()
        {
            queue.Clear();
            for (int i = 0; i < hand.Length; i++)
            {
                hand[i] = null;
            }

            if (deckConfig.Count == 0)
            {
                OnHandChanged?.Invoke();
                return;
            }

            var shuffled = new List<CardData>(deckConfig);
            for (int i = shuffled.Count - 1; i > 0; i--)
            {
                int randomIndex = UnityEngine.Random.Range(0, i + 1);
                CardData temp = shuffled[i];
                shuffled[i] = shuffled[randomIndex];
                shuffled[randomIndex] = temp;
            }

            for (int i = 0; i < shuffled.Count; i++)
            {
                if (i < hand.Length)
                {
                    hand[i] = shuffled[i];
                }
                else
                {
                    queue.Enqueue(shuffled[i]);
                }
            }

            OnHandChanged?.Invoke();
        }

        public CardData GetCardInSlot(int index)
        {
            if (index < 0 || index >= hand.Length)
            {
                return null;
            }

            return hand[index];
        }

        public CardData PeekNextCard()
        {
            return queue.Count > 0 ? queue.Peek() : null;
        }

        public void CycleCard(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= hand.Length || hand[slotIndex] == null)
            {
                return;
            }

            CardData playedCard = hand[slotIndex];
            if (queue.Count > 0)
            {
                hand[slotIndex] = queue.Dequeue();
                queue.Enqueue(playedCard);
            }

            OnHandChanged?.Invoke();
        }
    }
}
