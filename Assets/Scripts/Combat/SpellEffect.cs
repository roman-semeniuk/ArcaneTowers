using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Combat
{
    public class SpellEffect : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private bool scaleVisualToRadius = true;

        public void Cast(
            CardData spellCard,
            Team casterTeam,
            Vector2 targetPos,
            Action<float> onBuildingDamage = null)
        {
            if (spellCard == null)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = new Vector3(targetPos.x, targetPos.y, 0f);

            if (scaleVisualToRadius && visualRoot != null)
            {
                float diameter = spellCard.spellRadius * 2f;
                visualRoot.localScale = new Vector3(diameter, diameter, 1f);
            }

            if (spellCard.spellKind == SpellKind.DamageAoE)
            {
                StartCoroutine(ExecuteDamageRoutine(spellCard, casterTeam, targetPos, onBuildingDamage));
            }
            else
            {
                StartCoroutine(ExecuteHealRoutine(spellCard, casterTeam, targetPos));
            }
        }

        private IEnumerator ExecuteDamageRoutine(
            CardData spellCard,
            Team casterTeam,
            Vector2 targetPos,
            Action<float> onBuildingDamage)
        {
            yield return new WaitForSeconds(0.3f);

            Team enemyTeam = casterTeam == Team.Player ? Team.Enemy : Team.Player;
            List<Health> targets = BattleRegistry.GetTargetsInRadius(
                targetPos,
                spellCard.spellRadius,
                enemyTeam,
                true);

            float buildingDamage = 0f;
            foreach (Health target in targets)
            {
                if (target == null || !target.IsAlive)
                {
                    continue;
                }

                float hpBefore = target.CurrentHP;
                target.TakeDamage(spellCard.spellValue);

                if (target.IsBuilding)
                {
                    buildingDamage += Mathf.Min(hpBefore, spellCard.spellValue);
                }
            }

            if (buildingDamage > 0f)
            {
                onBuildingDamage?.Invoke(buildingDamage);
            }

            yield return new WaitForSeconds(0.35f);
            Destroy(gameObject);
        }

        private IEnumerator ExecuteHealRoutine(
            CardData spellCard,
            Team casterTeam,
            Vector2 targetPos)
        {
            const int pulseCount = 3;
            const float pulseInterval = 0.5f;
            float healPerPulse = spellCard.spellValue / pulseCount;

            for (int i = 0; i < pulseCount; i++)
            {
                List<Health> allies = BattleRegistry.GetTargetsInRadius(
                    targetPos,
                    spellCard.spellRadius,
                    casterTeam,
                    false);

                foreach (Health ally in allies)
                {
                    if (ally != null && ally.IsAlive)
                    {
                        ally.Heal(healPerPulse);
                    }
                }

                yield return new WaitForSeconds(pulseInterval);
            }

            Destroy(gameObject);
        }
    }
}
