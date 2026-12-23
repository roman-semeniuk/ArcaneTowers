using System;
using ArcaneTowers.Audio;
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
        [SerializeField] private Sprite playerSprite;
        [SerializeField] private Sprite enemySprite;
        [SerializeField] private Sprite destroyedSprite;
        [SerializeField] private GameObject destroyedVfxPrefab;
        [SerializeField] private WorldHealthBar healthBar;

        [Header("Arcane Crystal")]
        [SerializeField] private Transform crystalRoot;
        [SerializeField] private SpriteRenderer crystalRenderer;
        [SerializeField] private Sprite playerCrystalSprite;
        [SerializeField] private Sprite enemyCrystalSprite;

        [Header("Foundation Collider")]
        [SerializeField] private Vector2 fortressColliderOffset = Vector2.zero;
        [SerializeField] private Vector2 fortressColliderSize = new Vector2(3.85f, 1.52f);
        [SerializeField] private Vector2 towerColliderOffset = Vector2.zero;
        [SerializeField] private float towerColliderRadius = 0.68f;

        public Team Team => team;
        public Lane Lane => lane;
        public bool IsMainFortress => isMainFortress;
        public Health Health => health;
        public Collider2D FoundationCollider => foundationCollider;
        public bool IsDestroyed => health == null || !health.IsAlive;

        public event Action<Tower> OnTowerDestroyed;

        private Health health;
        private Health currentTarget;
        private Collider2D foundationCollider;
        private float attackTimer;
        private bool combatFrozen;
        private Vector3 crystalBaseLocalPos;
        private Vector3 crystalBaseScale = Vector3.one;
        private float crystalHoverPhase;
        private float crystalPulse;
        private bool crystalInitialized;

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

            EnsureFoundationPhysics();
            BattleRegistry.RegisterTower(this);
        }

        private void EnsureFoundationPhysics()
        {
            var rb = GetComponent<Rigidbody2D>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody2D>();
            }

            rb.bodyType = RigidbodyType2D.Static;
            rb.simulated = true;

            if (isMainFortress)
            {
                var oldCircle = GetComponent<CircleCollider2D>();
                if (oldCircle != null)
                {
                    Destroy(oldCircle);
                }

                var capsule = GetComponent<CapsuleCollider2D>();
                if (capsule == null)
                {
                    capsule = gameObject.AddComponent<CapsuleCollider2D>();
                }

                capsule.direction = CapsuleDirection2D.Horizontal;
                capsule.offset = fortressColliderOffset;
                capsule.size = fortressColliderSize;
                capsule.isTrigger = false;
                capsule.enabled = true;
                foundationCollider = capsule;
            }
            else
            {
                var oldCapsule = GetComponent<CapsuleCollider2D>();
                if (oldCapsule != null)
                {
                    Destroy(oldCapsule);
                }

                var circle = GetComponent<CircleCollider2D>();
                if (circle == null)
                {
                    circle = gameObject.AddComponent<CircleCollider2D>();
                }

                circle.offset = towerColliderOffset;
                circle.radius = towerColliderRadius;
                circle.isTrigger = false;
                circle.enabled = true;
                foundationCollider = circle;
            }

            if (health != null)
            {
                health.SetBodyCollider(foundationCollider);
            }
        }

        private void Start()
        {
            ApplyAliveVisual();
            UpdateDepthSorting();
            health.Initialize(team, maxHealth, true, false);
            health.OnDied += HandleDied;
        }

        private void ApplyAliveVisual()
        {
            if (spriteRenderer != null)
            {
                Sprite teamSprite = team == Team.Player ? playerSprite : enemySprite;
                if (teamSprite != null)
                {
                    spriteRenderer.sprite = teamSprite;
                    spriteRenderer.color = Color.white;
                }
            }

            if (crystalRoot != null)
            {
                crystalRoot.gameObject.SetActive(true);
                if (!crystalInitialized)
                {
                    crystalBaseLocalPos = crystalRoot.localPosition;
                    crystalBaseScale = crystalRoot.localScale;
                    crystalInitialized = true;
                }

                crystalHoverPhase = transform.position.x * 1.9f + transform.position.y * 2.3f;
            }

            if (crystalRenderer != null)
            {
                Sprite cSprite = team == Team.Player ? playerCrystalSprite : enemyCrystalSprite;
                if (cSprite != null)
                {
                    crystalRenderer.sprite = cSprite;
                    crystalRenderer.color = Color.white;
                }
            }
        }

        private void UpdateDepthSorting()
        {
            Vector2 localOffset = isMainFortress ? fortressColliderOffset : towerColliderOffset;
            float footWorldY = transform.TransformPoint(localOffset).y;

            int baseOrder = Mathf.RoundToInt(-footWorldY * 100f);

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingLayerName = "Buildings";
                spriteRenderer.sortingOrder = baseOrder;
            }

            if (crystalRenderer != null)
            {
                crystalRenderer.sortingLayerName = "Buildings";
                crystalRenderer.sortingOrder = baseOrder + 2;
            }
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

        public void SetCombatFrozen(bool frozen)
        {
            combatFrozen = frozen;
            if (frozen)
            {
                currentTarget = null;
            }
        }

        private void Update()
        {
            if (health == null || !health.IsAlive)
            {
                return;
            }

            AnimateCrystal();

            if (combatFrozen)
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

            return Vector2.Distance(transform.position, target.GetClosestPoint(transform.position)) <= attackRange;
        }

        private void AnimateCrystal()
        {
            if (crystalRoot == null || !crystalInitialized)
            {
                return;
            }

            float hoverY = Mathf.Sin(Time.time * 3.4f + crystalHoverPhase) * 0.08f;
            crystalRoot.localPosition = crystalBaseLocalPos + new Vector3(0f, hoverY, 0f);

            if (crystalPulse > 0f)
            {
                crystalPulse = Mathf.MoveTowards(crystalPulse, 0f, Time.deltaTime * 5.5f);
            }

            crystalRoot.localScale = crystalBaseScale * (1f + crystalPulse * 0.28f);
        }

        private void Shoot(Health target)
        {
            if (projectilePrefab == null)
            {
                return;
            }

            crystalPulse = 1f;
            Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
            Projectile proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
            proj.ApplyTeamVisual(team);
            proj.Launch(target, attackDamage);
            AudioManager.Instance?.PlayMagicShoot();
        }

        private void HandleDied(Health _)
        {
            AudioManager.Instance?.PlayTowerDestroy();

            if (destroyedVfxPrefab != null)
            {
                GameObject vfx = Instantiate(destroyedVfxPrefab, transform.position, Quaternion.identity);
                if (isMainFortress)
                {
                    vfx.transform.localScale = Vector3.one * 1.6f;
                }
            }

            if (spriteRenderer != null)
            {
                if (destroyedSprite != null)
                {
                    spriteRenderer.sprite = destroyedSprite;
                    spriteRenderer.color = Color.white;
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

            if (crystalRoot != null)
            {
                crystalRoot.gameObject.SetActive(false);
            }

            if (foundationCollider != null)
            {
                foundationCollider.enabled = false;
            }

            enabled = false;
            OnTowerDestroyed?.Invoke(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = team == Team.Player ? new Color(0.2f, 0.6f, 1f, 0.6f) : new Color(1f, 0.3f, 0.3f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, attackRange);

            Gizmos.color = new Color(0.2f, 1f, 0.45f, 0.85f);
            float sx = Mathf.Abs(transform.lossyScale.x);
            float sy = Mathf.Abs(transform.lossyScale.y);
            if (isMainFortress)
            {
                Vector3 c = transform.TransformPoint(fortressColliderOffset);
                Gizmos.DrawWireCube(c, new Vector3(fortressColliderSize.x * sx, fortressColliderSize.y * sy, 0.05f));
            }
            else
            {
                Vector3 c = transform.TransformPoint(towerColliderOffset);
                Gizmos.DrawWireSphere(c, towerColliderRadius * Mathf.Max(sx, sy));
            }
        }
    }
}
