using System;
using UnityEngine;

namespace ArcaneTowers.Core
{
    [Serializable]
    public class MatchStats
    {
        public int PlayerCardsPlayed { get; private set; }
        public int EnemyCardsPlayed { get; private set; }
        public int PlayerEnergySpent { get; private set; }
        public int EnemyEnergySpent { get; private set; }
        public int PlayerTowersDestroyed { get; private set; }
        public int EnemyTowersDestroyed { get; private set; }
        public float PlayerBuildingDamage { get; private set; }
        public float EnemyBuildingDamage { get; private set; }

        public void Reset()
        {
            PlayerCardsPlayed = 0;
            EnemyCardsPlayed = 0;
            PlayerEnergySpent = 0;
            EnemyEnergySpent = 0;
            PlayerTowersDestroyed = 0;
            EnemyTowersDestroyed = 0;
            PlayerBuildingDamage = 0f;
            EnemyBuildingDamage = 0f;
        }

        public void RecordCardPlayed(Team team, int cost)
        {
            if (team == Team.Player)
            {
                PlayerCardsPlayed++;
                PlayerEnergySpent += cost;
            }
            else
            {
                EnemyCardsPlayed++;
                EnemyEnergySpent += cost;
            }
        }

        public void RecordTowerDestroyed(Team destroyedTowerTeam)
        {
            if (destroyedTowerTeam == Team.Enemy)
            {
                PlayerTowersDestroyed++;
            }
            else
            {
                EnemyTowersDestroyed++;
            }
        }

        public void RecordBuildingDamage(Team attackerTeam, float damage)
        {
            if (damage <= 0f)
            {
                return;
            }

            if (attackerTeam == Team.Player)
            {
                PlayerBuildingDamage += damage;
            }
            else
            {
                EnemyBuildingDamage += damage;
            }
        }
    }
}
