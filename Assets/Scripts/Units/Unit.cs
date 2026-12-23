using ArcaneTowers.Audio;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using ArcaneTowers.UI;
using UnityEngine;

namespace ArcaneTowers.Units
{
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(UnitMovement))]
    [RequireComponent(typeof(UnitCombat))]
    public class Unit : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private WorldHealthBar healthBar;
        [SerializeField] private bool useHoverAnimation;
        [SerializeField] private bool tintByTeam = true;
        [SerializeField] private Color playerTint = new Color(0.25f, 0.65f, 1f, 1f);
        [SerializeField] private Color enemyTint = new Color(0.95f, 0.3f, 0.3f, 1f);

        [Header("Team Visuals")]
        [SerializeField] private Sprite playerSprite;
        [SerializeField] private Sprite enemySprite;
        [SerializeField] private RuntimeAnimatorController playerAnimator;
        [SerializeField] private RuntimeAnimatorController enemyAnimator;

        [Header("Foot Physics")]
        [SerializeField] private Vector2 footColliderOffset = new Vector2(0f, -0.28f);
        [SerializeField] private string flyingLayerName = "FlyingUnits";
        [SerializeField] private float flyingBodyRadius = 0.34f;

        private static PhysicsMaterial2D sharedZeroFrictionMat;

        private int buildingsLayerId;
        private int flyingUnitsLayerId;
        private Health health;
        private UnitMovement movement;
        private UnitCombat combat;
        private Rigidbody2D bodyRb;
        private CircleCollider2D footCollider;
        private SpriteRenderer propellerRenderer;
        private ParticleSystem thrusterParticles;
        private float hoverBaseY;
        private bool isFlyingUnit;
        private bool registeredAsDrone;

        private void Awake()
        {
            health = GetComponent<Health>();
            movement = GetComponent<UnitMovement>();
            combat = GetComponent<UnitCombat>();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = visualRoot != null
                    ? visualRoot.GetComponent<Animator>()
                    : GetComponent<Animator>();
            }

            if (visualRoot != null)
            {
                Transform propellerTr = visualRoot.Find("Propeller");
                if (propellerTr != null)
                {
                    propellerRenderer = propellerTr.GetComponent<SpriteRenderer>();
                }

                Transform thrusterTr = visualRoot.Find("ArcaneThruster");
                if (thrusterTr != null)
                {
                    thrusterParticles = thrusterTr.GetComponent<ParticleSystem>();
                }
            }

            if (healthBar == null)
            {
                healthBar = GetComponentInChildren<WorldHealthBar>();
            }

            if (visualRoot != null)
            {
                hoverBaseY = visualRoot.localPosition.y;
            }

            buildingsLayerId = SortingLayer.NameToID("Buildings");
            flyingUnitsLayerId = SortingLayer.NameToID("FlyingUnits");
        }

        public void Initialize(UnitData data, Team team, Lane lane, Transform[] waypoints, ArenaWaypoints waypointsSource = null)
        {
            if (data == null)
            {
                return;
            }

            isFlyingUnit = data.isFlying;
            if (isFlyingUnit && !registeredAsDrone)
            {
                registeredAsDrone = true;
                AudioManager.Instance?.RegisterDrone();
            }
            ConfigureUnitPhysics(data);

            health.SetUnitData(data);
            health.Initialize(team, data.maxHealth, false, data.isFlying);
            health.OnDied += HandleDied;

            if (healthBar != null)
            {
                healthBar.Bind(health);
            }

            ApplyTeamVisuals(team);
            ApplySortingLayer();
            UpdateDepthSorting();

            movement.Initialize(team, lane, waypoints, data.moveSpeed, animator, spriteRenderer, bodyRb, footCollider, data.isFlying, waypointsSource);
            combat.Initialize(data, team, movement, animator, spriteRenderer, health);
        }

        private void ConfigureUnitPhysics(UnitData data)
        {
            if (sharedZeroFrictionMat == null)
            {
                sharedZeroFrictionMat = new PhysicsMaterial2D("UnitZeroFriction")
                {
                    friction = 0f,
                    bounciness = 0f
                };
            }

            if (data.isFlying)
            {
                int flyingLayer = LayerMask.NameToLayer(flyingLayerName);
                if (flyingLayer < 0)
                {
                    Debug.LogWarning($"[Unit] Physics Layer '{flyingLayerName}' не знайдено. Створіть його в Project Settings -> Tags and Layers, щоб Дрони не накладалися один на одного.");
                    if (footCollider != null) footCollider.enabled = false;
                    if (bodyRb != null) bodyRb.simulated = false;
                    health.SetBodyCollider(null);
                    return;
                }

                gameObject.layer = flyingLayer;
            }

            bodyRb = GetComponent<Rigidbody2D>();
            if (bodyRb == null)
            {
                bodyRb = gameObject.AddComponent<Rigidbody2D>();
            }

            bodyRb.bodyType = RigidbodyType2D.Dynamic;
            bodyRb.gravityScale = 0f;
            bodyRb.constraints = RigidbodyConstraints2D.FreezeRotation;
            bodyRb.interpolation = RigidbodyInterpolation2D.Interpolate;
            bodyRb.collisionDetectionMode = CollisionDetectionMode2D.Discrete;
            bodyRb.linearDamping = 12f;
            bodyRb.angularDamping = 0f;
            bodyRb.mass = data.isFlying ? 1f : Mathf.Max(0.1f, data.bodyMass);
            bodyRb.sharedMaterial = sharedZeroFrictionMat;
            bodyRb.simulated = true;

            footCollider = GetComponent<CircleCollider2D>();
            if (footCollider == null)
            {
                footCollider = gameObject.AddComponent<CircleCollider2D>();
            }

            if (data.isFlying)
            {
                footCollider.offset = Vector2.zero;
                footCollider.radius = data.bodyRadius > 0.05f ? data.bodyRadius : flyingBodyRadius;
            }
            else
            {
                footCollider.offset = footColliderOffset;
                footCollider.radius = data.GetEffectiveBodyRadius();
            }

            footCollider.sharedMaterial = sharedZeroFrictionMat;
            footCollider.isTrigger = false;
            footCollider.enabled = true;

            health.SetBodyCollider(footCollider);
        }

        private void ApplyTeamVisuals(Team team)
        {
            RuntimeAnimatorController targetAnim = team == Team.Player ? playerAnimator : enemyAnimator;
            Sprite targetSprite = team == Team.Player ? playerSprite : enemySprite;

            if (animator != null && targetAnim != null)
            {
                animator.runtimeAnimatorController = targetAnim;
            }

            if (spriteRenderer != null && targetSprite != null)
            {
                spriteRenderer.sprite = targetSprite;
            }

            if (spriteRenderer != null)
            {
                if (targetAnim != null || targetSprite != null || !tintByTeam)
                {
                    spriteRenderer.color = Color.white;
                }
                else
                {
                    spriteRenderer.color = team == Team.Player ? playerTint : enemyTint;
                }
            }

            if (thrusterParticles != null)
            {
                ParticleSystem.MainModule main = thrusterParticles.main;
                Color thrusterColor = team == Team.Player
                    ? new Color(0.45f, 0.92f, 1f, 0.75f)
                    : new Color(1f, 0.42f, 0.52f, 0.75f);
                main.startColor = new ParticleSystem.MinMaxGradient(thrusterColor);
            }
        }

        private void Update()
        {
            if (useHoverAnimation && visualRoot != null)
            {
                Vector3 pos = visualRoot.localPosition;
                pos.y = hoverBaseY + Mathf.Sin(Time.time * 5f) * 0.12f;
                visualRoot.localPosition = pos;
            }

            UpdateDepthSorting();
        }

        private void ApplySortingLayer()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (isFlyingUnit)
            {
                spriteRenderer.sortingLayerID = flyingUnitsLayerId;
                if (propellerRenderer != null)
                {
                    propellerRenderer.sortingLayerID = flyingUnitsLayerId;
                }
            }
            else
            {
                spriteRenderer.sortingLayerID = buildingsLayerId;
            }
        }

        private void UpdateDepthSorting()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (isFlyingUnit)
            {
                int droneOrder = Mathf.RoundToInt(-transform.position.y * 100f);
                spriteRenderer.sortingOrder = droneOrder;

                if (propellerRenderer != null)
                {
                    propellerRenderer.sortingOrder = droneOrder + 1;
                }
            }
            else
            {
                Vector2 offset = footCollider != null ? footCollider.offset : footColliderOffset;
                float footWorldY = transform.TransformPoint(offset).y;
                spriteRenderer.sortingOrder = Mathf.RoundToInt(-footWorldY * 100f);
            }
        }

        private void OnDestroy()
        {
            if (registeredAsDrone)
            {
                registeredAsDrone = false;
                AudioManager.Instance?.UnregisterDrone();
            }

            if (health != null)
            {
                health.OnDied -= HandleDied;
            }
        }

        private void HandleDied(Health _)
        {
            AudioManager.Instance?.PlayUnitDeath();
            Destroy(gameObject);
        }
    }
}
