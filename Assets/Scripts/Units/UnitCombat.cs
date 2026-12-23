using ArcaneTowers.Audio;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Units
{
    public class UnitCombat : MonoBehaviour
    {
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int AttackDirHash = Animator.StringToHash("AttackDir");
        private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");

        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject meleeHitVfxPrefab;
        [SerializeField] private bool useMagicShootSfx;
        [SerializeField] private bool useAttackAnimationEvent;
        [SerializeField] private float deployTime = 1.0f;

        private UnitData data;
        private Team team;
        private UnitMovement movement;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private Health selfHealth;

        private Health currentTarget;
        private bool isLockedOnTarget;
        private float scanTimer;
        private float attackCooldown;
        private float deployTimer;
        private bool hasAttackDirParameter;
        private bool hasAttackSpeedParameter;
        private float attackClipLength;
        private bool pendingAttack;
        private Health pendingTarget;
        private Vector2 pendingTargetPos;

        public void Initialize(
            UnitData unitData,
            Team unitTeam,
            UnitMovement unitMovement,
            Animator anim,
            SpriteRenderer sr,
            Health ownHealth = null)
        {
            data = unitData;
            team = unitTeam;
            movement = unitMovement;
            animator = anim;
            spriteRenderer = sr;
            selfHealth = ownHealth != null ? ownHealth : GetComponent<Health>();
            currentTarget = null;
            isLockedOnTarget = false;
            scanTimer = 0f;
            attackCooldown = 0f;
            deployTimer = Mathf.Max(0f, deployTime);
            pendingAttack = false;
            pendingTarget = null;
            pendingTargetPos = Vector2.zero;
            hasAttackDirParameter = HasAnimatorParameter(animator, AttackDirHash);
            hasAttackSpeedParameter = HasAnimatorParameter(animator, AttackSpeedHash);
            attackClipLength = FindAttackClipLength(animator);
        }

        private void Update()
        {
            if (data == null || movement == null)
            {
                return;
            }

            if (deployTimer > 0f)
            {
                deployTimer = Mathf.Max(0f, deployTimer - Time.deltaTime);
                movement.Stop();
                return;
            }

            if (movement.IsKnockedBack)
            {
                return;
            }

            attackCooldown -= Time.deltaTime;
            scanTimer -= Time.deltaTime;

            if (pendingAttack && pendingTarget != null && pendingTarget.IsAlive)
            {
                pendingTargetPos = pendingTarget.transform.position;
            }

            ValidateLockedTarget();

            Vector2 myOrigin = GetCombatOrigin();

            if (!isLockedOnTarget && (currentTarget == null || scanTimer <= 0f))
            {
                scanTimer = 0.15f;
                currentTarget = BattleRegistry.FindBestTarget(
                    myOrigin,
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

            Vector2 targetSurfacePoint = currentTarget.GetClosestPoint(myOrigin);
            float effectiveRange = GetEffectiveAttackRange();
            float distance = Vector2.Distance(myOrigin, targetSurfacePoint);

            if (!isLockedOnTarget && distance > effectiveRange)
            {
                movement.MoveTowardsPoint(targetSurfacePoint);
                return;
            }

            isLockedOnTarget = true;
            movement.Stop();
            FaceTarget(currentTarget.transform.position.x);

            if (attackCooldown <= 0f)
            {
                PerformAttack(currentTarget, targetSurfacePoint);
                attackCooldown = data.attackInterval;
            }
        }

        private void ValidateLockedTarget()
        {
            if (currentTarget == null || !currentTarget.IsAlive)
            {
                currentTarget = null;
                isLockedOnTarget = false;
                return;
            }

            if (!isLockedOnTarget)
            {
                return;
            }

            Vector2 myOrigin = GetCombatOrigin();
            Vector2 targetSurfacePoint = currentTarget.GetClosestPoint(myOrigin);
            float lockBreakRange = GetEffectiveAttackRange() + 0.3f;
            if (Vector2.Distance(myOrigin, targetSurfacePoint) > lockBreakRange)
            {
                isLockedOnTarget = false;
                currentTarget = null;
            }
        }

        private Vector2 GetCombatOrigin()
        {
            if (data != null && !data.isFlying && selfHealth != null)
            {
                return selfHealth.GetFootPosition();
            }

            return transform.position;
        }

        private float GetEffectiveAttackRange()
        {
            if (data.projectilePrefab != null)
            {
                return data.attackRange;
            }

            float myRadius = data.GetEffectiveBodyRadius();
            return Mathf.Max(myRadius + 0.28f, data.attackRange * 0.65f);
        }

        private void PerformAttack(Health target, Vector2 targetSurfacePoint)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                if (hasAttackDirParameter)
                {
                    int attackDir = GetAttackDirectionIndex(targetSurfacePoint - GetCombatOrigin());
                    animator.SetInteger(AttackDirHash, attackDir);
                    if (spriteRenderer != null && (attackDir == 0 || attackDir == 4))
                    {
                        spriteRenderer.flipX = false;
                    }
                }

                if (hasAttackSpeedParameter && attackClipLength > 0f && data.attackInterval > 0f)
                {
                    float speed = Mathf.Max(1f, attackClipLength / Mathf.Max(0.05f, data.attackInterval * 0.95f));
                    animator.SetFloat(AttackSpeedHash, speed);
                }

                animator.SetTrigger(AttackHash);
            }

            if (data.projectilePrefab != null)
            {
                if (useAttackAnimationEvent && animator != null && animator.runtimeAnimatorController != null)
                {
                    pendingAttack = true;
                    pendingTarget = target;
                    pendingTargetPos = target.transform.position;
                }
                else
                {
                    SpawnProjectile(target, target.transform.position);
                }
            }
            else
            {
                target.TakeDamage(data.attackDamage);
                AudioManager.Instance?.PlaySwordHit();
                if (meleeHitVfxPrefab != null)
                {
                    Vector2 hitPos = Vector2.Lerp(transform.position, targetSurfacePoint, 0.78f);
                    Instantiate(meleeHitVfxPrefab, new Vector3(hitPos.x, hitPos.y, 0f), Quaternion.identity);
                }
            }
        }

        public void OnAttackReleaseEvent()
        {
            if (!pendingAttack || data == null || data.projectilePrefab == null)
            {
                return;
            }

            pendingAttack = false;
            Health targetToHit = (pendingTarget != null && pendingTarget.IsAlive) ? pendingTarget : null;
            Vector2 fallbackPos = targetToHit != null ? (Vector2)targetToHit.transform.position : pendingTargetPos;
            pendingTarget = null;

            SpawnProjectile(targetToHit, fallbackPos);
        }

        private void SpawnProjectile(Health target, Vector2 fallbackPosition)
        {
            Vector3 spawnPos = GetProjectileSpawnPosition();
            Projectile proj = Instantiate(data.projectilePrefab, spawnPos, Quaternion.identity);
            proj.ApplyTeamVisual(team);
            proj.Launch(target, data.attackDamage, fallbackPosition);

            if (useMagicShootSfx)
            {
                AudioManager.Instance?.PlayMagicShoot();
            }
            else
            {
                AudioManager.Instance?.PlayBowShoot();
            }
        }

        private Vector3 GetProjectileSpawnPosition()
        {
            if (firePoint == null)
            {
                return transform.position;
            }

            Vector3 localPos = firePoint.localPosition;
            if (spriteRenderer != null && spriteRenderer.flipX)
            {
                localPos.x = -Mathf.Abs(localPos.x);
            }
            else
            {
                localPos.x = Mathf.Abs(localPos.x);
            }

            return firePoint.parent != null
                ? firePoint.parent.TransformPoint(localPos)
                : firePoint.position;
        }

        private void FaceTarget(float targetX)
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (hasAttackDirParameter && currentTarget != null)
            {
                Vector2 dir = currentTarget.GetClosestPoint(GetCombatOrigin()) - GetCombatOrigin();
                int attackDir = GetAttackDirectionIndex(dir);
                if (attackDir == 0 || attackDir == 4)
                {
                    spriteRenderer.flipX = false;
                    return;
                }
            }

            float deltaX = targetX - transform.position.x;
            if (Mathf.Abs(deltaX) > 0.05f)
            {
                spriteRenderer.flipX = deltaX < 0f;
            }
        }

        private static int GetAttackDirectionIndex(Vector2 dir)
        {
            float angle = Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
            if (angle >= 60f) return 0;
            if (angle >= 25f) return 1;
            if (angle > -25f) return 2;
            if (angle > -60f) return 3;
            return 4;
        }

        private static bool HasAnimatorParameter(Animator anim, int hash)
        {
            if (anim == null || anim.runtimeAnimatorController == null)
            {
                return false;
            }

            foreach (AnimatorControllerParameter param in anim.parameters)
            {
                if (param.nameHash == hash)
                {
                    return true;
                }
            }

            return false;
        }

        private static float FindAttackClipLength(Animator anim)
        {
            if (anim == null || anim.runtimeAnimatorController == null)
            {
                return 0f;
            }

            foreach (AnimationClip clip in anim.runtimeAnimatorController.animationClips)
            {
                if (clip != null && clip.name.Contains("Attack"))
                {
                    return clip.length;
                }
            }

            return 0f;
        }
    }
}
