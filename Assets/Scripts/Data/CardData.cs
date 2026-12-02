using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.Data
{
    [CreateAssetMenu(fileName = "NewCardData", menuName = "ArcaneTowers/Card Data")]
    public class CardData : ScriptableObject
    {
        [Header("General")]
        public string cardName;
        public Sprite icon;
        public int energyCost = 3;
        public CardType cardType = CardType.Troop;

        [Header("Troop Settings")]
        public UnitData unitData;

        [Header("Spell Settings")]
        public SpellKind spellKind = SpellKind.DamageAoE;
        public float spellValue = 220f;
        public float spellRadius = 2.2f;
        public SpellEffect spellPrefab;
    }
}
