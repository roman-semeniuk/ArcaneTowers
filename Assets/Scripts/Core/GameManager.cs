using System;
using System.Collections.Generic;
using ArcaneTowers.AI;
using ArcaneTowers.Cards;
using ArcaneTowers.Combat;
using ArcaneTowers.Data;
using ArcaneTowers.Units;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers.Core
{
    public class GameManager : MonoBehaviour
    {
        [SerializeField] private float matchDuration = 180f;
        [SerializeField] private float lastMinuteThreshold = 60f;
        [SerializeField] private EnergySystem playerEnergy;
        [SerializeField] private CardSystem playerCards;
        [SerializeField] private EnergySystem enemyEnergy;
        [SerializeField] private CardSystem enemyCards;
        [SerializeField] private BattleSpawner battleSpawner;
        [SerializeField] private CardPlacementController placementController;
        [SerializeField] private AIController aiController;
        [SerializeField] private List<Tower> allTowers = new List<Tower>();

        public MatchState State { get; private set; } = MatchState.WaitingToStart;
        public float RemainingTime { get; private set; }
        public bool IsLastMinute { get; private set; }
        public MatchStats Stats { get; } = new MatchStats();

        public event Action<MatchState> OnMatchStateChanged;
        public event Action<float> OnTimerUpdated;
        public event Action OnLastMinuteStarted;
        public event Action<MatchResult> OnMatchEnded;

        private void Awake()
        {
            if (allTowers.Count == 0)
            {
                allTowers.AddRange(FindObjectsByType<Tower>());
            }
        }

        private void OnEnable()
        {
            foreach (Tower tower in allTowers)
            {
                if (tower != null)
                {
                    tower.OnTowerDestroyed += HandleTowerDestroyed;
                }
            }

            if (battleSpawner != null)
            {
                battleSpawner.OnCardPlayed += HandleCardPlayed;
            }

            Health.OnAnyBuildingDamaged += HandleBuildingDamaged;
        }

        private void OnDisable()
        {
            foreach (Tower tower in allTowers)
            {
                if (tower != null)
                {
                    tower.OnTowerDestroyed -= HandleTowerDestroyed;
                }
            }

            if (battleSpawner != null)
            {
                battleSpawner.OnCardPlayed -= HandleCardPlayed;
            }

            Health.OnAnyBuildingDamaged -= HandleBuildingDamaged;
        }

        private void Start()
        {
            RemainingTime = matchDuration;
            State = MatchState.WaitingToStart;

            if (playerEnergy != null) playerEnergy.SetRegenerating(false);
            if (enemyEnergy != null) enemyEnergy.SetRegenerating(false);
            if (placementController != null) placementController.SetInputEnabled(false);

            OnTimerUpdated?.Invoke(RemainingTime);
            OnMatchStateChanged?.Invoke(State);
        }

        public void StartMatch(AIDifficulty difficulty)
        {
            Stats.Reset();
            RemainingTime = matchDuration;
            IsLastMinute = false;

            if (playerEnergy != null)
            {
                playerEnergy.ResetSystem();
                playerEnergy.SetRegenerating(true);
            }

            if (enemyEnergy != null)
            {
                enemyEnergy.ResetSystem();
                enemyEnergy.SetRegenerating(true);
            }

            if (playerCards != null) playerCards.InitializeDeck();
            if (enemyCards != null) enemyCards.InitializeDeck();
            if (placementController != null) placementController.SetInputEnabled(true);
            if (aiController != null) aiController.StartAI(difficulty);

            State = MatchState.Playing;
            OnMatchStateChanged?.Invoke(State);
            OnTimerUpdated?.Invoke(RemainingTime);
        }

        public void RestartGame()
        {
            BattleRegistry.Clear();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public float GetTeamTotalHP(Team team)
        {
            float total = 0f;
            foreach (Tower tower in allTowers)
            {
                if (tower != null && tower.Team == team && !tower.IsDestroyed && tower.Health != null)
                {
                    total += tower.Health.CurrentHP;
                }
            }

            return total;
        }

        private void Update()
        {
            if (State != MatchState.Playing)
            {
                return;
            }

            RemainingTime = Mathf.Max(0f, RemainingTime - Time.deltaTime);
            OnTimerUpdated?.Invoke(RemainingTime);

            if (!IsLastMinute && RemainingTime <= lastMinuteThreshold)
            {
                IsLastMinute = true;
                if (playerEnergy != null) playerEnergy.SetDoubleRate(true);
                if (enemyEnergy != null) enemyEnergy.SetDoubleRate(true);
                OnLastMinuteStarted?.Invoke();
            }

            if (RemainingTime <= 0f)
            {
                FinishMatchByTimer();
            }
        }

        private void HandleCardPlayed(CardData card, Team team)
        {
            if (card != null)
            {
                Stats.RecordCardPlayed(team, card.energyCost);
            }
        }

        private void HandleBuildingDamaged(Team attackerTeam, float damage)
        {
            Stats.RecordBuildingDamage(attackerTeam, damage);
        }

        private void HandleTowerDestroyed(Tower destroyedTower)
        {
            if (destroyedTower == null)
            {
                return;
            }

            Stats.RecordTowerDestroyed(destroyedTower.Team);

            if (State != MatchState.Playing)
            {
                return;
            }

            if (destroyedTower.IsMainFortress)
            {
                MatchResult result = destroyedTower.Team == Team.Enemy ? MatchResult.Victory : MatchResult.Defeat;
                EndMatch(result);
            }
        }

        private void FinishMatchByTimer()
        {
            if (Stats.PlayerTowersDestroyed > Stats.EnemyTowersDestroyed)
            {
                EndMatch(MatchResult.Victory);
                return;
            }

            if (Stats.PlayerTowersDestroyed < Stats.EnemyTowersDestroyed)
            {
                EndMatch(MatchResult.Defeat);
                return;
            }

            float playerHp = GetTeamTotalHP(Team.Player);
            float enemyHp = GetTeamTotalHP(Team.Enemy);

            if (playerHp > enemyHp)
            {
                EndMatch(MatchResult.Victory);
            }
            else if (playerHp < enemyHp)
            {
                EndMatch(MatchResult.Defeat);
            }
            else
            {
                EndMatch(MatchResult.Draw);
            }
        }

        private void EndMatch(MatchResult result)
        {
            State = MatchState.Finished;

            if (playerEnergy != null) playerEnergy.SetRegenerating(false);
            if (enemyEnergy != null) enemyEnergy.SetRegenerating(false);
            if (placementController != null) placementController.SetInputEnabled(false);
            if (aiController != null) aiController.StopAI();

            FreezeActiveEntities();

            OnMatchStateChanged?.Invoke(State);
            OnMatchEnded?.Invoke(result);
        }

        private void FreezeActiveEntities()
        {
            foreach (UnitCombat combat in FindObjectsByType<UnitCombat>())
            {
                if (combat != null)
                {
                    combat.enabled = false;
                }
            }

            foreach (UnitMovement movement in FindObjectsByType<UnitMovement>())
            {
                if (movement != null)
                {
                    movement.Stop();
                    movement.enabled = false;
                }
            }

            foreach (Tower tower in allTowers)
            {
                if (tower != null)
                {
                    tower.SetCombatFrozen(true);
                }
            }

            foreach (Projectile projectile in FindObjectsByType<Projectile>())
            {
                if (projectile != null)
                {
                    Destroy(projectile.gameObject);
                }
            }

            foreach (SpellEffect spell in FindObjectsByType<SpellEffect>())
            {
                if (spell != null)
                {
                    spell.StopAllCoroutines();
                }
            }
        }
    }
}
