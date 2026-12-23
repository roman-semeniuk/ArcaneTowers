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

        private const float FireballDropDuration = 0.36f;
        private const float BridgeApproachY = -1.5f;
        private const float OwnHalfThreatY = 0.4f;
        private const float AntiClumpRadius = 1.65f;
        private const float TowerAvoidRadius = 1.45f;
        private const float TankHpThreshold = 1200f;
        private const float MeleeHpThreshold = 600f;

        private struct LaneState
        {
            public bool HasAnyEnemy;
            public bool HasNearOrActiveThreat;
            public bool HasActiveDefenseThreat;
            public bool HasFarPush;
            public int EnemyCount;
            public int AirCount;
            public int TankCount;
            public int MeleeCount;
            public int SupportCount;
            public float TotalEnemyHp;
            public float NearOrActiveEnemyHp;
            public float ActiveEnemyHp;
            public float FrontEnemyY;
            public Vector2 FrontEnemyPos;
            public bool HasSupportBehindTank;
            public Vector2 SupportPos;

            public int AllyCount;
            public int AllyDefenderCount;
            public float AllyDefenderEffectiveHp;
            public Health AllyTank;
            public Health AllyLead;
            public bool HasCounterPush;
        }

        private AIDifficulty difficulty = AIDifficulty.Easy;
        private bool isRunning;
        private float thinkTimer;
        private Lane lastAttackLane = Lane.Left;

        public AIDifficulty Difficulty => difficulty;

        public void StartAI(AIDifficulty selectedDifficulty)
        {
            difficulty = selectedDifficulty;
            isRunning = true;
            thinkTimer = 1.1f;
            lastAttackLane = Random.value < 0.5f ? Lane.Left : Lane.Right;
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
                thinkTimer = Random.Range(1.8f, 2.7f);
                ExecuteEasyMove();
            }
            else
            {
                float nextThink = ExecuteSmartMove();
                thinkTimer = nextThink;
            }
        }

        private void ExecuteEasyMove()
        {
            List<int> affordableSlots = GetAffordableSlots();
            if (affordableSlots.Count == 0)
            {
                return;
            }

            List<Health> allyTroops = GetActiveByTeam(Team.Enemy, false);
            bool hasInjuredAlly = HasInjuredUnit(allyTroops, 0.9f);

            var usableSlots = new List<int>();
            foreach (int slot in affordableSlots)
            {
                CardData candidate = aiCards.GetCardInSlot(slot);
                if (candidate == null)
                {
                    continue;
                }

                if (candidate.cardType == CardType.Spell &&
                    candidate.spellKind == SpellKind.HealAoE &&
                    !hasInjuredAlly)
                {
                    continue;
                }

                usableSlots.Add(slot);
            }

            if (usableSlots.Count == 0)
            {
                return;
            }

            int chosenSlot = usableSlots[Random.Range(0, usableSlots.Count)];
            CardData card = aiCards.GetCardInSlot(chosenSlot);
            if (card == null)
            {
                return;
            }

            Vector2 pos = GetEasyTargetPosition(card, allyTroops);
            battleSpawner.TryPlayCard(Team.Enemy, chosenSlot, pos);
        }

        private Vector2 GetEasyTargetPosition(CardData card, List<Health> allyTroops)
        {
            float bridgeX = GetBridgeCenterX();

            if (card.cardType == CardType.Troop)
            {
                float laneX = Random.value < 0.5f ? -bridgeX : bridgeX;
                float spawnY = Random.Range(2.0f, 4.2f);
                return ClampToArena(new Vector2(laneX, spawnY));
            }

            if (card.spellKind == SpellKind.DamageAoE)
            {
                List<Health> playerTroops = GetActiveByTeam(Team.Player, false);
                if (playerTroops.Count > 0)
                {
                    return playerTroops[Random.Range(0, playerTroops.Count)].transform.position;
                }

                List<Health> playerTargets = GetActiveByTeam(Team.Player, true);
                if (playerTargets.Count > 0)
                {
                    return playerTargets[Random.Range(0, playerTargets.Count)].transform.position;
                }

                return new Vector2(Random.value < 0.5f ? -bridgeX : bridgeX, -5.25f);
            }

            var injuredAllies = new List<Health>();
            foreach (Health ally in allyTroops)
            {
                if (ally.CurrentHP < ally.MaxHP * 0.9f)
                {
                    injuredAllies.Add(ally);
                }
            }

            if (injuredAllies.Count > 0)
            {
                return injuredAllies[Random.Range(0, injuredAllies.Count)].transform.position;
            }

            return new Vector2(0f, 3.0f);
        }

        private float ExecuteSmartMove()
        {
            bool isDouble = aiEnergy.IsDoubleRate;
            List<int> affordableSlots = GetAffordableSlots();
            if (affordableSlots.Count == 0)
            {
                return isDouble ? 0.35f : 0.45f;
            }

            List<Health> playerUnits = GetActiveByTeam(Team.Player, false);
            List<Health> aiUnits = GetActiveByTeam(Team.Enemy, false);

            LaneState left = AnalyzeLane(Lane.Left, playerUnits, aiUnits);
            LaneState right = AnalyzeLane(Lane.Right, playerUnits, aiUnits);

            bool anyActiveOrNear = left.HasNearOrActiveThreat || right.HasNearOrActiveThreat;
            bool anyFarPush = left.HasFarPush || right.HasFarPush;
            bool anyCounterPush = left.HasCounterPush || right.HasCounterPush;

            int bestSlot = -1;
            Vector2 bestPos = Vector2.zero;
            float bestScore = float.MinValue;
            bool bestIsSpell = false;
            bool bestIsDefense = false;

            foreach (int slot in affordableSlots)
            {
                CardData card = aiCards.GetCardInSlot(slot);
                if (card != null && card.cardType == CardType.Spell && card.spellKind == SpellKind.DamageAoE)
                {
                    EvaluateDamageSpell(slot, card, playerUnits, left, right, ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell);
                }
            }

            if (bestScore >= 200f && bestSlot >= 0)
            {
                if (battleSpawner.TryPlayCard(Team.Enemy, bestSlot, bestPos))
                {
                    return 0.6f;
                }
            }

            bool mustPlay = aiEnergy.CurrentEnergy >= 8.5f;
            float minEnergyForProactive = isDouble ? 5.5f : 7.0f;

            if (!mustPlay && !anyActiveOrNear && !anyFarPush && !anyCounterPush &&
                aiEnergy.CurrentEnergy < minEnergyForProactive)
            {
                return isDouble ? 0.4f : 0.55f;
            }

            float playThreshold;
            if (mustPlay)
            {
                playThreshold = -1000f;
            }
            else if (anyActiveOrNear)
            {
                playThreshold = 15f;
            }
            else if (anyFarPush || anyCounterPush)
            {
                playThreshold = 20f;
            }
            else
            {
                playThreshold = 12f;
            }

            float spellBestScore = bestScore;
            int spellBestSlot = bestSlot;
            Vector2 spellBestPos = bestPos;

            bestSlot = -1;
            bestPos = Vector2.zero;
            bestScore = playThreshold;
            bestIsSpell = false;
            bestIsDefense = false;

            if (spellBestSlot >= 0 && spellBestScore > bestScore)
            {
                bestScore = spellBestScore;
                bestSlot = spellBestSlot;
                bestPos = spellBestPos;
                bestIsSpell = true;
                bestIsDefense = true;
            }

            foreach (int slot in affordableSlots)
            {
                CardData card = aiCards.GetCardInSlot(slot);
                if (card == null)
                {
                    continue;
                }

                if (card.cardType == CardType.Troop && card.unitData != null)
                {
                    EvaluateLaneForTroop(
                        slot, card, Lane.Left, left, right, aiUnits, mustPlay,
                        ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell, ref bestIsDefense);
                    EvaluateLaneForTroop(
                        slot, card, Lane.Right, right, left, aiUnits, mustPlay,
                        ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell, ref bestIsDefense);
                }
                else if (card.cardType == CardType.Spell && card.spellKind == SpellKind.HealAoE)
                {
                    EvaluateHealSpell(slot, card, aiUnits, ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell);
                }
            }

            if (bestSlot >= 0)
            {
                bool played = battleSpawner.TryPlayCard(Team.Enemy, bestSlot, bestPos);
                if (!played)
                {
                    float fallbackX = bestPos.x < 0f ? -GetBridgeCenterX() : GetBridgeCenterX();
                    Vector2 fallback = FindSpreadPosition(new Vector2(fallbackX, 3.6f), fallbackX, aiUnits);
                    played = battleSpawner.TryPlayCard(Team.Enemy, bestSlot, fallback);
                }

                if (played)
                {
                    if (!bestIsDefense)
                    {
                        lastAttackLane = bestPos.x < 0f ? Lane.Left : Lane.Right;
                    }

                    if (bestIsSpell)
                    {
                        return isDouble ? 0.55f : 0.7f;
                    }

                    if (bestIsDefense)
                    {
                        return isDouble ? 0.65f : 0.9f;
                    }

                    return isDouble ? 0.75f : 1.05f;
                }
            }

            if (anyActiveOrNear)
            {
                return isDouble ? 0.4f : 0.55f;
            }

            return isDouble ? 0.55f : 0.75f;
        }

        private LaneState AnalyzeLane(Lane lane, List<Health> playerUnits, List<Health> aiUnits)
        {
            var state = new LaneState
            {
                FrontEnemyY = float.MinValue
            };

            float tankY = float.MinValue;
            float supportY = float.MaxValue;

            foreach (Health enemy in playerUnits)
            {
                if (enemy == null || !enemy.IsAlive)
                {
                    continue;
                }

                Vector2 pos = enemy.transform.position;
                bool sameLane = IsOnLane(pos.x, lane);
                if (!sameLane)
                {
                    continue;
                }

                state.HasAnyEnemy = true;
                state.EnemyCount++;
                state.TotalEnemyHp += enemy.CurrentHP;

                if (pos.y >= BridgeApproachY)
                {
                    state.HasNearOrActiveThreat = true;
                    state.NearOrActiveEnemyHp += enemy.CurrentHP;
                }
                else
                {
                    state.HasFarPush = true;
                }

                if (pos.y >= OwnHalfThreatY)
                {
                    state.HasActiveDefenseThreat = true;
                    state.ActiveEnemyHp += enemy.CurrentHP;
                }

                if (enemy.IsFlying)
                {
                    state.AirCount++;
                    state.SupportCount++;
                    if (pos.y < supportY)
                    {
                        supportY = pos.y;
                        state.SupportPos = pos;
                    }
                }
                else if (enemy.MaxHP >= TankHpThreshold)
                {
                    state.TankCount++;
                    if (pos.y > tankY)
                    {
                        tankY = pos.y;
                    }
                }
                else if (enemy.MaxHP >= MeleeHpThreshold)
                {
                    state.MeleeCount++;
                }
                else
                {
                    state.SupportCount++;
                    if (pos.y < supportY)
                    {
                        supportY = pos.y;
                        state.SupportPos = pos;
                    }
                }

                if (pos.y > state.FrontEnemyY)
                {
                    state.FrontEnemyY = pos.y;
                    state.FrontEnemyPos = pos;
                }
            }

            if (state.TankCount > 0 && state.SupportCount > 0 && supportY <= tankY + 0.5f)
            {
                state.HasSupportBehindTank = true;
            }

            float leadY = float.MaxValue;
            foreach (Health ally in aiUnits)
            {
                if (ally == null || !ally.IsAlive)
                {
                    continue;
                }

                Vector2 pos = ally.transform.position;
                if (!IsOnLane(pos.x, lane))
                {
                    continue;
                }

                state.AllyCount++;

                if (ally.MaxHP >= TankHpThreshold)
                {
                    state.AllyTank = ally;
                }
                else
                {
                    state.AllyDefenderCount++;
                    state.AllyDefenderEffectiveHp += ally.CurrentHP * (ally.IsFlying ? 1.25f : 1.0f);
                }

                if (pos.y < leadY)
                {
                    leadY = pos.y;
                    state.AllyLead = ally;
                }
            }

            if (!state.HasNearOrActiveThreat && state.AllyCount > 0)
            {
                state.HasCounterPush = true;
            }

            return state;
        }

        private void EvaluateDamageSpell(
            int slot,
            CardData card,
            List<Health> playerUnits,
            LaneState left,
            LaneState right,
            ref int bestSlot,
            ref Vector2 bestPos,
            ref float bestScore,
            ref bool bestIsSpell)
        {
            float buildingDmg = card.spellValue * SpellEffect.DefaultBuildingDamageMultiplier;

            List<Tower> allTowers = BattleRegistry.GetAllTowers();
            foreach (Tower tower in allTowers)
            {
                if (tower == null || tower.IsDestroyed || tower.Team != Team.Player ||
                    tower.Health == null || !tower.Health.IsAlive)
                {
                    continue;
                }

                if (tower.Health.CurrentHP <= buildingDmg)
                {
                    float lethalScore = tower.IsMainFortress ? 300f : 250f;
                    if (lethalScore > bestScore)
                    {
                        bestScore = lethalScore;
                        bestSlot = slot;
                        bestPos = tower.transform.position;
                        bestIsSpell = true;
                    }
                }
            }

            List<Health> enemyTargets = GetActiveByTeam(Team.Player, true);
            foreach (Health target in enemyTargets)
            {
                Vector2 aimPos = PredictSpellTargetPos(target);
                ScoreFireballCandidate(slot, card, buildingDmg, aimPos, left, right, ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell);
            }

            for (int i = 0; i < playerUnits.Count; i++)
            {
                for (int j = i + 1; j < playerUnits.Count; j++)
                {
                    Vector2 p1 = PredictSpellTargetPos(playerUnits[i]);
                    Vector2 p2 = PredictSpellTargetPos(playerUnits[j]);
                    if (Vector2.Distance(p1, p2) > card.spellRadius * 1.9f)
                    {
                        continue;
                    }

                    Vector2 mid = (p1 + p2) * 0.5f;
                    ScoreFireballCandidate(slot, card, buildingDmg, mid, left, right, ref bestSlot, ref bestPos, ref bestScore, ref bestIsSpell);
                }
            }
        }

        private void ScoreFireballCandidate(
            int slot,
            CardData card,
            float buildingDmg,
            Vector2 aimPos,
            LaneState left,
            LaneState right,
            ref int bestSlot,
            ref Vector2 bestPos,
            ref float bestScore,
            ref bool bestIsSpell)
        {
            List<Health> cluster = BattleRegistry.GetTargetsInRadius(aimPos, card.spellRadius, Team.Player, true);
            if (cluster.Count == 0)
            {
                return;
            }

            int unitsHit = 0;
            int kills = 0;
            int flyingHit = 0;
            int supportHit = 0;
            bool towerHit = false;
            float effectiveDamage = 0f;

            foreach (Health hit in cluster)
            {
                if (hit == null || !hit.IsAlive)
                {
                    continue;
                }

                if (hit.IsBuilding)
                {
                    towerHit = true;
                    effectiveDamage += Mathf.Min(hit.CurrentHP, buildingDmg);
                }
                else
                {
                    unitsHit++;
                    effectiveDamage += Mathf.Min(hit.CurrentHP, card.spellValue);

                    if (hit.CurrentHP <= card.spellValue)
                    {
                        kills++;
                    }

                    if (hit.IsFlying)
                    {
                        flyingHit++;
                    }

                    if (hit.MaxHP < MeleeHpThreshold)
                    {
                        supportHit++;
                    }
                }
            }

            if (unitsHit == 0 && towerHit)
            {
                return;
            }

            float score = unitsHit * 22f + kills * 30f + flyingHit * 26f + supportHit * 18f;
            score += effectiveDamage * 0.045f;

            if (unitsHit >= 1 && towerHit)
            {
                score += 32f;
            }

            LaneState targetLane = aimPos.x < 0f ? left : right;
            if (targetLane.HasSupportBehindTank && supportHit >= 1)
            {
                score += 30f;
            }

            if (unitsHit == 1 && flyingHit == 0 && !towerHit && kills == 0)
            {
                score -= 28f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestSlot = slot;
                bestPos = aimPos;
                bestIsSpell = true;
            }
        }

        private void EvaluateHealSpell(
            int slot,
            CardData card,
            List<Health> aiUnits,
            ref int bestSlot,
            ref Vector2 bestPos,
            ref float bestScore,
            ref bool bestIsSpell)
        {
            foreach (Health ally in aiUnits)
            {
                if (ally == null || !ally.IsAlive || ally.CurrentHP >= ally.MaxHP * 0.85f)
                {
                    continue;
                }

                List<Health> nearbyEnemies = BattleRegistry.GetTargetsInRadius(ally.transform.position, 3.6f, Team.Player, true);
                if (nearbyEnemies.Count == 0)
                {
                    continue;
                }

                List<Health> cluster = BattleRegistry.GetTargetsInRadius(ally.transform.position, card.spellRadius, Team.Enemy, false);
                int injuredCount = 0;
                float restoreValue = 0f;
                bool includesTank = false;

                foreach (Health c in cluster)
                {
                    if (c == null || !c.IsAlive || c.CurrentHP >= c.MaxHP * 0.9f)
                    {
                        continue;
                    }

                    injuredCount++;
                    restoreValue += Mathf.Min(c.MaxHP - c.CurrentHP, card.spellValue) * 0.08f;
                    if (c.MaxHP >= TankHpThreshold)
                    {
                        includesTank = true;
                    }
                }

                if (injuredCount == 0)
                {
                    continue;
                }

                float score = injuredCount * 18f + restoreValue + (includesTank ? 24f : 0f);
                if (injuredCount < 2 && !includesTank)
                {
                    score -= 18f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestSlot = slot;
                    bestPos = ally.transform.position;
                    bestIsSpell = true;
                }
            }
        }

        private void EvaluateLaneForTroop(
            int slot,
            CardData card,
            Lane lane,
            LaneState laneState,
            LaneState otherLane,
            List<Health> aiUnits,
            bool mustPlay,
            ref int bestSlot,
            ref Vector2 bestPos,
            ref float bestScore,
            ref bool bestIsSpell,
            ref bool bestIsDefense)
        {
            UnitData unit = card.unitData;
            float laneX = lane == Lane.Left ? -GetBridgeCenterX() : GetBridgeCenterX();
            bool isBuildingOnly = !unit.canTargetGround && !unit.canTargetAir;
            bool isRangedOrFlying = unit.isFlying || unit.attackRange >= 1.5f;
            bool pocketOpen = BattleRegistry.IsSideTowerDestroyed(Team.Player, lane);

            float score = 20f;
            bool isDefenseMove = false;

            if (laneState.HasNearOrActiveThreat)
            {
                bool alreadyWellDefended =
                    laneState.AllyDefenderEffectiveHp >= laneState.NearOrActiveEnemyHp * 0.72f &&
                    (laneState.AirCount == 0 || HasAllyAntiAirOnLane(lane, aiUnits));

                if (isBuildingOnly)
                {
                    score -= 90f;
                }
                else
                {
                    isDefenseMove = true;
                    float urgency = laneState.HasActiveDefenseThreat ? 1.25f : 1.0f;
                    float threatScale = Mathf.Clamp(laneState.NearOrActiveEnemyHp / 700f, 0.6f, 2.8f);

                    if (alreadyWellDefended && !mustPlay)
                    {
                        score -= 15f;
                    }
                    else
                    {
                        score += (34f + 16f * threatScale) * urgency;
                    }

                    if (laneState.AirCount > 0)
                    {
                        score += unit.canTargetAir ? 48f : -48f;
                    }

                    if (laneState.MeleeCount > 0 && unit.isFlying)
                    {
                        score += 36f;
                    }

                    if (laneState.TankCount > 0 && unit.canTargetGround && unit.attackDamage >= 90f)
                    {
                        score += 32f;
                    }

                    if (laneState.HasSupportBehindTank && unit.canTargetGround && !isBuildingOnly)
                    {
                        score += 24f;
                    }

                    if (laneState.NearOrActiveEnemyHp <= 450f && card.energyCost <= 3)
                    {
                        score += 12f;
                    }
                }
            }
            else if (otherLane.HasFarPush && !otherLane.HasNearOrActiveThreat)
            {
                if (!isBuildingOnly && unit.isFlying)
                {
                    score += 42f;
                }
                else if (isBuildingOnly)
                {
                    score += 34f;
                }
                else if (card.energyCost <= 3)
                {
                    score += 30f;
                }
                else
                {
                    score += 20f;
                }
            }
            else if (laneState.HasFarPush)
            {
                if (isBuildingOnly)
                {
                    score += 10f;
                }
                else if (unit.canTargetAir && isRangedOrFlying)
                {
                    score += 32f;
                }
                else
                {
                    score += 14f;
                }
            }
            else
            {
                if (laneState.HasCounterPush)
                {
                    if (isBuildingOnly && laneState.AllyTank == null)
                    {
                        score += 42f;
                    }
                    else if (!isBuildingOnly && laneState.AllyTank != null)
                    {
                        score += unit.canTargetAir ? 44f : 18f;
                    }
                    else if (!isBuildingOnly && isRangedOrFlying)
                    {
                        score += 26f;
                    }
                }
                else
                {
                    if (isBuildingOnly)
                    {
                        score += 38f;
                    }
                    else if (unit.isFlying)
                    {
                        score += 24f;
                    }
                    else if (isRangedOrFlying)
                    {
                        score += 22f;
                    }
                    else
                    {
                        score += 16f;
                    }
                }

                if (lane != lastAttackLane)
                {
                    score += 8f;
                }
            }

            if (!isDefenseMove)
            {
                if (pocketOpen)
                {
                    score += 18f;
                }

                Tower targetTower = GetWeakestPlayerTowerOnLane(lane);
                if (targetTower != null && !targetTower.IsDestroyed && targetTower.Health != null)
                {
                    if (targetTower.Health.CurrentHP < 500f)
                    {
                        score += 32f;
                    }
                    else if (targetTower.Health.CurrentHP < 1000f)
                    {
                        score += 14f;
                    }
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestSlot = slot;
                bestIsSpell = false;
                bestIsDefense = isDefenseMove;
                bestPos = ChooseTroopPosition(lane, laneX, laneState, otherLane, isBuildingOnly, isRangedOrFlying, pocketOpen, aiUnits);
            }
        }

        private Vector2 ChooseTroopPosition(
            Lane lane,
            float laneX,
            LaneState laneState,
            LaneState otherLane,
            bool isBuildingOnly,
            bool isRangedOrFlying,
            bool pocketOpen,
            List<Health> aiUnits)
        {
            float innerX = lane == Lane.Left ? -2.2f : 2.2f;
            float outerX = lane == Lane.Left ? -4.7f : 4.7f;
            float spawnX = laneX;
            float spawnY;

            if (laneState.HasNearOrActiveThreat)
            {
                if (laneState.HasSupportBehindTank && !isBuildingOnly && !isRangedOrFlying)
                {
                    spawnX = laneX + (lane == Lane.Left ? 0.9f : -0.9f);
                    spawnY = Mathf.Clamp(laneState.SupportPos.y + 0.9f, 0.8f, 3.6f);
                }
                else if (isRangedOrFlying)
                {
                    spawnX = Random.value < 0.65f ? innerX : outerX;
                    spawnY = Mathf.Clamp(laneState.FrontEnemyY + 2.4f, 3.4f, 5.4f);
                }
                else
                {
                    spawnX = laneX + (lane == Lane.Left ? 0.75f : -0.75f);
                    spawnY = Mathf.Clamp(laneState.FrontEnemyY + 1.1f, 1.4f, 4.1f);
                }
            }
            else if (otherLane.HasFarPush && !otherLane.HasNearOrActiveThreat)
            {
                spawnX = laneX;
                spawnY = pocketOpen ? -2.2f : (isBuildingOnly ? 1.8f : 1.5f);
            }
            else if (laneState.HasFarPush)
            {
                spawnX = isRangedOrFlying ? innerX : laneX;
                spawnY = 5.3f;
            }
            else if (pocketOpen)
            {
                spawnX = isRangedOrFlying ? innerX : laneX;
                spawnY = isRangedOrFlying ? -1.8f : -2.4f;
            }
            else if (isBuildingOnly)
            {
                if (laneState.HasCounterPush && laneState.AllyLead != null)
                {
                    spawnY = Mathf.Clamp(laneState.AllyLead.transform.position.y - 0.8f, 1.2f, 5.2f);
                }
                else
                {
                    spawnY = 5.8f;
                }
            }
            else if (laneState.AllyTank != null)
            {
                spawnX = isRangedOrFlying ? (Random.value < 0.5f ? innerX : laneX) : laneX;
                spawnY = Mathf.Clamp(laneState.AllyTank.transform.position.y + 1.4f, 1.8f, 6.0f);
            }
            else if (laneState.HasCounterPush && laneState.AllyLead != null)
            {
                spawnX = isRangedOrFlying ? innerX : laneX;
                spawnY = Mathf.Clamp(laneState.AllyLead.transform.position.y + 1.2f, 1.6f, 5.6f);
            }
            else
            {
                spawnX = isRangedOrFlying ? innerX : laneX;
                spawnY = isRangedOrFlying ? 4.8f : 2.2f;
            }

            Vector2 desired = ClampToArena(new Vector2(spawnX, spawnY));
            return FindSpreadPosition(desired, laneX, aiUnits);
        }

        private Vector2 FindSpreadPosition(Vector2 desired, float laneX, List<Health> aiUnits)
        {
            float sideSign = laneX < 0f ? 1f : -1f;
            Vector2[] candidates =
            {
                desired,
                desired + new Vector2(sideSign * 1.15f, 0f),
                desired + new Vector2(-sideSign * 1.05f, 0.25f),
                desired + new Vector2(sideSign * 0.8f, 1.0f),
                desired + new Vector2(-sideSign * 0.8f, -0.75f),
                new Vector2(laneX + sideSign * 1.55f, Mathf.Max(2.6f, desired.y + 0.6f))
            };

            Vector2 bestPos = desired;
            float bestClearance = float.MinValue;

            foreach (Vector2 raw in candidates)
            {
                Vector2 candidate = ClampToArena(raw);
                if (!battleSpawner.IsValidPlacement(Team.Enemy, CardType.Troop, candidate))
                {
                    continue;
                }

                float minAllyDist = 10f;
                foreach (Health ally in aiUnits)
                {
                    if (ally == null || !ally.IsAlive)
                    {
                        continue;
                    }

                    float d = Vector2.Distance(candidate, ally.transform.position);
                    if (d < minAllyDist)
                    {
                        minAllyDist = d;
                    }
                }

                float towerPenalty = 0f;
                List<Tower> towers = BattleRegistry.GetAllTowers();
                foreach (Tower tower in towers)
                {
                    if (tower == null || tower.IsDestroyed || tower.Team != Team.Enemy)
                    {
                        continue;
                    }

                    float td = Vector2.Distance(candidate, tower.transform.position);
                    if (td < TowerAvoidRadius)
                    {
                        towerPenalty += (TowerAvoidRadius - td) * 2.0f;
                    }
                }

                float clearance = Mathf.Min(minAllyDist, AntiClumpRadius + 0.8f) - towerPenalty;
                clearance -= Vector2.Distance(candidate, desired) * 0.15f;

                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    bestPos = candidate;
                }
            }

            return bestPos;
        }

        private bool HasAllyAntiAirOnLane(Lane lane, List<Health> aiUnits)
        {
            foreach (Health ally in aiUnits)
            {
                if (ally == null || !ally.IsAlive || !IsOnLane(ally.transform.position.x, lane))
                {
                    continue;
                }

                if (ally.IsFlying || (ally.MaxHP > 200f && ally.MaxHP < MeleeHpThreshold))
                {
                    return true;
                }
            }

            return false;
        }

        private Vector2 PredictSpellTargetPos(Health target)
        {
            Vector2 pos = target.transform.position;
            if (target.IsBuilding)
            {
                return pos;
            }

            float speed = 0.96f;
            if (target.IsFlying)
            {
                speed = 1.44f;
            }
            else if (target.MaxHP >= TankHpThreshold)
            {
                speed = 0.72f;
            }

            return ClampToArena(pos + Vector2.up * (speed * FireballDropDuration * 0.75f));
        }

        private bool IsOnLane(float worldX, Lane lane)
        {
            return (lane == Lane.Left && worldX < 0f) || (lane == Lane.Right && worldX >= 0f);
        }

        private bool HasInjuredUnit(List<Health> units, float hpRatioThreshold)
        {
            foreach (Health u in units)
            {
                if (u != null && u.IsAlive && u.CurrentHP < u.MaxHP * hpRatioThreshold)
                {
                    return true;
                }
            }

            return false;
        }

        private float GetBridgeCenterX()
        {
            return arenaWaypoints != null ? arenaWaypoints.BridgeCenterX : 3.75f;
        }

        private Vector2 ClampToArena(Vector2 pos)
        {
            if (arenaWaypoints == null)
            {
                return pos;
            }

            Rect rect = arenaWaypoints.ArenaRect;
            float clampedX = Mathf.Clamp(pos.x, rect.xMin + 0.5f, rect.xMax - 0.5f);
            float clampedY = Mathf.Clamp(pos.y, rect.yMin + 0.5f, rect.yMax - 0.5f);
            return new Vector2(clampedX, clampedY);
        }

        private Tower GetWeakestPlayerTowerOnLane(Lane lane)
        {
            List<Tower> towers = BattleRegistry.GetAllTowers();
            Tower mainFortress = null;

            foreach (Tower tower in towers)
            {
                if (tower == null || tower.IsDestroyed || tower.Team != Team.Player)
                {
                    continue;
                }

                if (tower.IsMainFortress)
                {
                    mainFortress = tower;
                }
                else if (tower.Lane == lane)
                {
                    return tower;
                }
            }

            return mainFortress;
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
