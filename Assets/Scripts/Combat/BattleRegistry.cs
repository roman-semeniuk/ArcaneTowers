using System.Collections.Generic;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.Combat
{
    public static class BattleRegistry
    {
        private static readonly List<Health> allActive = new List<Health>();
        private static readonly List<Tower> allTowers = new List<Tower>();

        public static void Register(Health health)
        {
            if (health != null && !allActive.Contains(health))
            {
                allActive.Add(health);
            }
        }

        public static void Unregister(Health health)
        {
            if (health != null)
            {
                allActive.Remove(health);
            }
        }

        public static void RegisterTower(Tower tower)
        {
            if (tower != null && !allTowers.Contains(tower))
            {
                allTowers.Add(tower);
            }
        }

        public static void UnregisterTower(Tower tower)
        {
            if (tower != null)
            {
                allTowers.Remove(tower);
            }
        }

        public static void Clear()
        {
            allActive.Clear();
            allTowers.Clear();
        }

        public static List<Health> GetAllActive()
        {
            return new List<Health>(allActive);
        }

        public static List<Tower> GetAllTowers()
        {
            return new List<Tower>(allTowers);
        }

        public static bool IsSideTowerDestroyed(Team towerTeam, Lane lane)
        {
            for (int i = 0; i < allTowers.Count; i++)
            {
                Tower tower = allTowers[i];
                if (tower != null && !tower.IsMainFortress && tower.Team == towerTeam && tower.Lane == lane)
                {
                    return tower.IsDestroyed;
                }
            }

            return false;
        }

        public static Health FindBestTarget(
            Vector2 from,
            Team attackerTeam,
            float range,
            bool canGround,
            bool canAir,
            bool canBuildings)
        {
            Health bestTarget = null;
            float bestDistance = float.MaxValue;

            for (int i = allActive.Count - 1; i >= 0; i--)
            {
                Health target = allActive[i];
                if (target == null || !target.IsAlive)
                {
                    continue;
                }

                if (target.Team == attackerTeam)
                {
                    continue;
                }

                if (!CanTarget(target, canGround, canAir, canBuildings))
                {
                    continue;
                }

                float distance = Vector2.Distance(from, target.GetClosestPoint(from));
                if (distance <= range && distance < bestDistance)
                {
                    bestDistance = distance;
                    bestTarget = target;
                }
            }

            return bestTarget;
        }

        public static List<Health> GetTargetsInRadius(
            Vector2 center,
            float radius,
            Team targetTeam,
            bool includeBuildings)
        {
            var targets = new List<Health>();

            for (int i = allActive.Count - 1; i >= 0; i--)
            {
                Health target = allActive[i];
                if (target == null || !target.IsAlive)
                {
                    continue;
                }

                if (target.Team != targetTeam)
                {
                    continue;
                }

                if (!includeBuildings && target.IsBuilding)
                {
                    continue;
                }

                if (Vector2.Distance(center, target.GetClosestPoint(center)) <= radius)
                {
                    targets.Add(target);
                }
            }

            return targets;
        }

        private static bool CanTarget(Health target, bool canGround, bool canAir, bool canBuildings)
        {
            if (target.IsBuilding)
            {
                return canBuildings;
            }

            if (target.IsFlying)
            {
                return canAir;
            }

            return canGround;
        }
    }
}
