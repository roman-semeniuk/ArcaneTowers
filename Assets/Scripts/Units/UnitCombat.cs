using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Units
{
    public class UnitCombat : MonoBehaviour
    {
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject meleeHitVfxPrefab;

        private UnitData data;
        private Team team;
        private UnitMovement movement;
        private Animator animator;
        private SpriteRenderer spriteRenderer;

        private Health currentTarget;
        private float scanTimer;
        private float attackCooldown;

        public void Initialize(
            UnitData unitData,
            Team unitTeam,
            UnitMovement unitMovement,
            Animator anim,
            SpriteRenderer sr)
        {
            data = unitData;
            team = unitTeam;
            movement = unitMovement;
            animator = anim;
            spriteRenderer = sr;
            currentTarget = null;
            scanTimer = 0f;
            attackCooldown = 0f;
        }

        private void Update()
        {
            if (data == null || movement == null)
            {
                return;
            }

            attackCooldown -= Time.deltaTime;
            scanTimer -= Time.deltaTime;

            if (currentTarget == null || !currentTarget.IsAlive || scanTimer <= 0f)
            {
                scanTimer = 0.15f;
                currentTarget = BattleRegistry.FindBestTarget(
                    transform.position,
                    team,
                    data.detectionRange,
                    data.canTargetGround,
                    data.canTargetAir,
                    data.canTargetBuildings);
            }

            if (currentTarget == null)
            {
                movement.MoveAlongLane();
                return;
            }

            float effectiveRange = currentTarget.IsBuilding ? data.attackRange + 0.6f : data.attackRange;
            float distance = Vector2.Distance(transform.position, currentTarget.transform.position);

            if (distance > effectiveRange)
            {
                movement.MoveTowardsPoint(currentTarget.transform.position);
                return;
            }

            movement.Stop();
            FaceTarget(currentTarget.transform.position.x);

            if (attackCooldown <= 0f)
            {
                PerformAttack(currentTarget);
                attackCooldown = data.attackInterval;
            }
        }

        private void PerformAttack(Health target)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetTrigger(AttackHash);
            }

            if (data.projectilePrefab != null)
            {
                Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
                Projectile proj = Instantiate(data.projectilePrefab, spawnPos, Quaternion.identity);
                proj.Launch(target, data.attackDamage);
            }
            else
            {
                target.TakeDamage(data.attackDamage);
                if (meleeHitVfxPrefab != null)
                {
                    Instantiate(meleeHitVfxPrefab, target.transform.position, Quaternion.identity);
                }
            }
        }

        private void FaceTarget(float targetX)
        {
            if (spriteRenderer == null)
            {
                return;
            }

            float deltaX = targetX - transform.position.x;
            if (Mathf.Abs(deltaX) > 0.05f)
            {
                spriteRenderer.flipX = deltaX < 0f;
            }
        }
    }
}
