using System;
using ArcaneTowers.Core;
using ArcaneTowers.UI;
using UnityEngine;

namespace ArcaneTowers.Combat
{
    [RequireComponent(typeof(Health))]
    public class Tower : MonoBehaviour
    {
        [SerializeField] private Team team;
        [SerializeField] private Lane lane;
        [SerializeField] private bool isMainFortress;
        [SerializeField] private float maxHealth = 1500f;
        [SerializeField] private float attackDamage = 35f;
        [SerializeField] private float attackInterval = 0.9f;
        [SerializeField] private float attackRange = 5f;
        [SerializeField] private Transform firePoint;
        [SerializeField] private Projectile projectilePrefab;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite destroyedSprite;
        [SerializeField] private GameObject destroyedVfxPrefab;
        [SerializeField] private WorldHealthBar healthBar;

        public Team Team => team;
        public Lane Lane => lane;
        public bool IsMainFortress => isMainFortress;
        public Health Health => health;
        public bool IsDestroyed => health == null || !health.IsAlive;

        public event Action<Tower> OnTowerDestroyed;

        private Health health;
        private Health currentTarget;
        private float attackTimer;

        private void Awake()
        {
            health = GetComponent<Health>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (healthBar == null)
            {
                healthBar = GetComponentInChildren<WorldHealthBar>();
            }

            BattleRegistry.RegisterTower(this);
        }

        private void Start()
        {
            health.Initialize(team, maxHealth, true, false);
            health.OnDied += HandleDied;
        }

        private void OnDestroy()
        {
            BattleRegistry.UnregisterTower(this);

            if (health != null)
            {
                health.OnDied -= HandleDied;
            }
        }

        public void Configure(
            Team towerTeam,
            Lane towerLane,
            bool mainFortress,
            float hp,
            float damage,
            float interval,
            float range)
        {
            team = towerTeam;
            lane = towerLane;
            isMainFortress = mainFortress;
            maxHealth = hp;
            attackDamage = damage;
            attackInterval = interval;
            attackRange = range;
        }

        private void Update()
        {
            if (health == null || !health.IsAlive)
            {
                return;
            }

            attackTimer -= Time.deltaTime;

            if (!IsValidLockedTarget(currentTarget))
            {
                currentTarget = BattleRegistry.FindBestTarget(
                    transform.position,
                    team,
                    attackRange,
                    true,
                    true,
                    false);
            }

            if (currentTarget != null && attackTimer <= 0f)
            {
                Shoot(currentTarget);
                attackTimer = attackInterval;
            }
        }

        private bool IsValidLockedTarget(Health target)
        {
            if (target == null || !target.IsAlive)
            {
                return false;
            }

            return Vector2.Distance(transform.position, target.transform.position) <= attackRange;
        }

        private void Shoot(Health target)
        {
            if (projectilePrefab == null)
            {
                return;
            }

            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
            Projectile proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            proj.Launch(target, attackDamage);
        }

        private void HandleDied(Health _)
        {
            if (destroyedVfxPrefab != null)
            {
                Instantiate(destroyedVfxPrefab, transform.position, Quaternion.identity);
            }

            if (spriteRenderer != null)
            {
                if (destroyedSprite != null)
                {
                    spriteRenderer.sprite = destroyedSprite;
                }
                else
                {
                    spriteRenderer.color = new Color(0.35f, 0.35f, 0.35f, 0.7f);
                }
            }

            if (healthBar != null)
            {
                healthBar.gameObject.SetActive(false);
            }

            enabled = false;
            OnTowerDestroyed?.Invoke(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = team == Team.Player ? new Color(0.2f, 0.6f, 1f, 0.6f) : new Color(1f, 0.3f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
