using System.Collections.Generic;
using ArcaneTowers.Cards;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.AI
{
    public class AIController : MonoBehaviour
    {
        [SerializeField] private EnergySystem aiEnergy;
        [SerializeField] private CardSystem aiCards;
        [SerializeField] private BattleSpawner battleSpawner;
        [SerializeField] private ArenaWaypoints arenaWaypoints;

        private AIDifficulty difficulty = AIDifficulty.Easy;
        private bool isRunning;
        private float thinkTimer;

        public AIDifficulty Difficulty => difficulty;

        public void StartAI(AIDifficulty selectedDifficulty)
        {
            difficulty = selectedDifficulty;
            isRunning = true;
            thinkTimer = 1.5f;
        }

        public void StopAI()
        {
            isRunning = false;
        }

        private void Update()
        {
            if (!isRunning || aiEnergy == null || aiCards == null || battleSpawner == null)
            {
                return;
            }

            thinkTimer -= Time.deltaTime;
            if (thinkTimer > 0f)
            {
                return;
            }

            if (difficulty == AIDifficulty.Easy)
            {
                thinkTimer = Random.Range(2.5f, 3.5f);
                ExecuteEasyMove();
            }
            else
            {
                thinkTimer = 1.2f;
                ExecuteSmartMove();
            }
        }

        private void ExecuteEasyMove()
        {
            List<int> affordableSlots = GetAffordableSlots();
            if (affordableSlots.Count == 0)
            {
                return;
            }

            int chosenSlot = affordableSlots[Random.Range(0, affordableSlots.Count)];
            CardData card = aiCards.GetCardInSlot(chosenSlot);
            if (card == null)
            {
                return;
            }

            Vector2 pos = GetEasyTargetPosition(card);
            battleSpawner.TryPlayCard(Team.Enemy, chosenSlot, pos);
        }

        private Vector2 GetEasyTargetPosition(CardData card)
        {
            if (card.cardType == CardType.Troop)
            {
                float laneX = Random.value < 0.5f ? -3.2f : 3.2f;
                float spawnY = Random.Range(2.0f, 4.2f);
                return new Vector2(laneX, spawnY);
            }

            if (card.spellKind == SpellKind.DamageAoE)
            {
                List<Health> playerTargets = GetActiveByTeam(Team.Player, true);
                if (playerTargets.Count > 0)
                {
                    Health pick = playerTargets[Random.Range(0, playerTargets.Count)];
                    return pick.transform.position;
                }

                return new Vector2(Random.value < 0.5f ? -3.2f : 3.2f, -4.8f);
            }

            List<Health> allyTroops = GetActiveByTeam(Team.Enemy, false);
            if (allyTroops.Count > 0)
            {
                Health pick = allyTroops[Random.Range(0, allyTroops.Count)];
                return pick.transform.position;
            }

            return new Vector2(0f, 3.0f);
        }

        private void ExecuteSmartMove()
        {
            List<int> affordableSlots = GetAffordableSlots();
            if (affordableSlots.Count == 0)
            {
                return;
            }

            List<Health> playerUnits = GetActiveByTeam(Team.Player, false);
            List<Health> aiUnits = GetActiveByTeam(Team.Enemy, false);

            bool leftThreat = false;
            bool rightThreat = false;
            bool airThreatLeft = false;
            bool airThreatRight = false;

            foreach (Health enemy in playerUnits)
            {
                if (enemy.transform.position.y > 0f)
                {
                    if (enemy.transform.position.x < 0f)
                    {
                        leftThreat = true;
                        if (enemy.IsFlying) airThreatLeft = true;
                    }
                    else
                    {
                        rightThreat = true;
                        if (enemy.IsFlying) airThreatRight = true;
                    }
                }
            }

            bool hasGolemInHand = HasCardInHand("Golem");
            bool anyThreat = leftThreat || rightThreat;
            if (!anyThreat && hasGolemInHand && aiEnergy.CurrentEnergy >= 3f && aiEnergy.CurrentEnergy < 5f)
            {
                return;
            }

            int bestSlot = -1;
            Vector2 bestPos = Vector2.zero;
            float bestScore = 15f;

            foreach (int slot in affordableSlots)
            {
                CardData card = aiCards.GetCardInSlot(slot);
                if (card == null)
                {
                    continue;
                }

                if (card.cardType == CardType.Troop && card.unitData != null)
                {
                    EvaluateLaneForTroop(slot, card, Lane.Left, leftThreat, airThreatLeft, aiUnits, ref bestSlot, ref bestPos, ref bestScore);
                    EvaluateLaneForTroop(slot, card, Lane.Right, rightThreat, airThreatRight, aiUnits, ref bestSlot, ref bestPos, ref bestScore);
                }
                else if (card.cardType == CardType.Spell)
                {
                    if (card.spellKind == SpellKind.DamageAoE)
                    {
                        List<Health> enemyTargets = GetActiveByTeam(Team.Player, true);
                        foreach (Health target in enemyTargets)
                        {
                            List<Health> cluster = BattleRegistry.GetTargetsInRadius(target.transform.position, card.spellRadius, Team.Player, true);
                            float score = cluster.Count * 22f;
                            if (target.IsFlying) score += 20f;
                            if (cluster.Count < 2 && target.IsBuilding && target.CurrentHP > card.spellValue) score -= 25f;

                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestSlot = slot;
                                bestPos = target.transform.position;
                            }
                        }
                    }
                    else
                    {
                        foreach (Health ally in aiUnits)
                        {
                            if (ally.CurrentHP >= ally.MaxHP * 0.75f)
                            {
                                continue;
                            }

                            List<Health> cluster = BattleRegistry.GetTargetsInRadius(ally.transform.position, card.spellRadius, Team.Enemy, false);
                            float score = cluster.Count * 20f + (ally.MaxHP > 1000f ? 25f : 0f);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestSlot = slot;
                                bestPos = ally.transform.position;
                            }
                        }
                    }
                }
            }

            if (bestSlot >= 0)
            {
                battleSpawner.TryPlayCard(Team.Enemy, bestSlot, bestPos);
            }
        }

        private void EvaluateLaneForTroop(
            int slot,
            CardData card,
            Lane lane,
            bool laneThreat,
            bool airThreat,
            List<Health> aiUnits,
            ref int bestSlot,
            ref Vector2 bestPos,
            ref float bestScore)
        {
            float laneX = lane == Lane.Left ? -3.2f : 3.2f;
            float score = 20f;

            if (laneThreat)
            {
                score += 45f;
                if (airThreat)
                {
                    score += card.unitData.canTargetAir ? 40f : -35f;
                }
            }

            if (!card.unitData.canTargetGround && !card.unitData.canTargetAir)
            {
                score += laneThreat ? -20f : 25f;
            }

            foreach (Health ally in aiUnits)
            {
                bool sameLane = (lane == Lane.Left && ally.transform.position.x < 0f) ||
                                (lane == Lane.Right && ally.transform.position.x >= 0f);
                if (sameLane && ally.MaxHP > 1000f && card.unitData.canTargetAir)
                {
                    score += 20f;
                }
            }

            Tower targetTower = GetWeakestPlayerTowerOnLane(lane);
            if (targetTower != null && !targetTower.IsDestroyed && targetTower.Health.CurrentHP < 700f)
            {
                score += 20f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestSlot = slot;
                bestPos = new Vector2(laneX, laneThreat ? 3.8f : 2.2f);
            }
        }

        private Tower GetWeakestPlayerTowerOnLane(Lane lane)
        {
            List<Tower> towers = BattleRegistry.GetAllTowers();
            foreach (Tower tower in towers)
            {
                if (tower != null && tower.Team == Team.Player && !tower.IsMainFortress && tower.Lane == lane)
                {
                    return tower;
                }
            }

            return null;
        }

        private bool HasCardInHand(string partialName)
        {
            for (int i = 0; i < 4; i++)
            {
                CardData card = aiCards.GetCardInSlot(i);
                if (card != null && card.cardName.Contains(partialName))
                {
                    return true;
                }
            }

            return false;
        }

        private List<int> GetAffordableSlots()
        {
            var result = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                CardData card = aiCards.GetCardInSlot(i);
                if (card != null && aiEnergy.CanAfford(card.energyCost))
                {
                    result.Add(i);
                }
            }

            return result;
        }

        private List<Health> GetActiveByTeam(Team team, bool includeBuildings)
        {
            List<Health> all = BattleRegistry.GetAllActive();
            var result = new List<Health>();
            foreach (Health item in all)
            {
                if (item != null && item.IsAlive && item.Team == team)
                {
                    if (!includeBuildings && item.IsBuilding)
                    {
                        continue;
                    }

                    result.Add(item);
                }
            }

            return result;
        }
    }
}
