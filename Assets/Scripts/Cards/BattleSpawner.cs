using System;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using ArcaneTowers.Units;
using UnityEngine;

namespace ArcaneTowers.Cards
{
    public class BattleSpawner : MonoBehaviour
    {
        [SerializeField] private ArenaWaypoints arenaWaypoints;
        [SerializeField] private Transform spawnedEntitiesParent;
        [SerializeField] private EnergySystem playerEnergy;
        [SerializeField] private CardSystem playerCards;
        [SerializeField] private EnergySystem enemyEnergy;
        [SerializeField] private CardSystem enemyCards;
        [SerializeField] private GameObject spawnVfxPrefab;
        [SerializeField] private Vector2 spawnVfxOffset = new Vector2(0f, -0.22f);

        public event Action<CardData, Team> OnCardPlayed;
        public event Action<Team, float> OnBuildingDamaged;

        public bool IsValidPlacement(Team team, CardType type, Vector2 worldPos)
        {
            if (arenaWaypoints == null)
            {
                return false;
            }

            if (!arenaWaypoints.ArenaRect.Contains(worldPos))
            {
                return false;
            }

            if (type == CardType.Spell)
            {
                return true;
            }

            float riverY = arenaWaypoints.RiverY;
            bool onBridge = Mathf.Abs(Mathf.Abs(worldPos.x) - 3.75f) <= 0.95f;
            bool inRiverWater = Mathf.Abs(worldPos.y - riverY) < 0.45f && !onBridge;

            if (inRiverWater)
            {
                return false;
            }

            Lane lane = arenaWaypoints.GetLaneForPosition(worldPos);

            if (team == Team.Player)
            {
                if (worldPos.y <= riverY + 0.15f)
                {
                    return true;
                }

                bool pocketOpen = BattleRegistry.IsSideTowerDestroyed(Team.Enemy, lane);
                return pocketOpen && worldPos.y <= 3.7f;
            }

            if (worldPos.y >= riverY - 0.15f)
            {
                return true;
            }

            bool enemyPocketOpen = BattleRegistry.IsSideTowerDestroyed(Team.Player, lane);
            return enemyPocketOpen && worldPos.y >= -4.7f;
        }

        public bool TryPlayCard(Team team, int slotIndex, Vector2 worldPos)
        {
            EnergySystem energy = team == Team.Player ? playerEnergy : enemyEnergy;
            CardSystem cards = team == Team.Player ? playerCards : enemyCards;

            if (energy == null || cards == null)
            {
                return false;
            }

            CardData card = cards.GetCardInSlot(slotIndex);
            if (card == null)
            {
                return false;
            }

            if (!IsValidPlacement(team, card.cardType, worldPos))
            {
                return false;
            }

            if (!energy.TrySpend(card.energyCost))
            {
                return false;
            }

            cards.CycleCard(slotIndex);

            Transform parent = spawnedEntitiesParent != null ? spawnedEntitiesParent : transform;

            if (card.cardType == CardType.Troop)
            {
                if (card.unitData != null && card.unitData.unitPrefab != null)
                {
                    Lane lane = arenaWaypoints.GetLaneForPosition(worldPos);
                    Transform[] waypoints = arenaWaypoints.GetWaypoints(team, lane, card.unitData.isFlying);
                    GameObject unitObj = Instantiate(card.unitData.unitPrefab, worldPos, Quaternion.identity, parent);
                    if (spawnVfxPrefab != null)
                    {
                        Vector3 vfxPos = new Vector3(worldPos.x + spawnVfxOffset.x, worldPos.y + spawnVfxOffset.y, 0f);
                        Instantiate(spawnVfxPrefab, vfxPos, Quaternion.identity, parent);
                    }
                    if (unitObj.TryGetComponent(out Unit unit))
                    {
                        unit.Initialize(card.unitData, team, lane, waypoints);
                    }
                }
            }
            else if (card.spellPrefab != null)
            {
                SpellEffect spell = Instantiate(card.spellPrefab, worldPos, Quaternion.identity, parent);
                spell.Cast(card, team, worldPos, damage => OnBuildingDamaged?.Invoke(team, damage));
            }

            OnCardPlayed?.Invoke(card, team);
            return true;
        }
    }
}
