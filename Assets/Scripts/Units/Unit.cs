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

        private Health health;
        private UnitMovement movement;
        private UnitCombat combat;
        private float hoverBaseY;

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
                animator = GetComponentInChildren<Animator>();
            }

            if (healthBar == null)
            {
                healthBar = GetComponentInChildren<WorldHealthBar>();
            }

            if (visualRoot != null)
            {
                hoverBaseY = visualRoot.localPosition.y;
            }
        }

        public void Initialize(UnitData data, Team team, Lane lane, Transform[] waypoints)
        {
            if (data == null)
            {
                return;
            }

            health.Initialize(team, data.maxHealth, false, data.isFlying);
            health.OnDied += HandleDied;

            if (healthBar != null)
            {
                healthBar.Bind(health);
            }

            if (spriteRenderer != null && tintByTeam)
            {
                spriteRenderer.color = team == Team.Player ? playerTint : enemyTint;
            }

            movement.Initialize(team, lane, waypoints, data.moveSpeed, animator, spriteRenderer);
            combat.Initialize(data, team, movement, animator, spriteRenderer);
        }

        private void Update()
        {
            if (useHoverAnimation && visualRoot != null)
            {
                Vector3 pos = visualRoot.localPosition;
                pos.y = hoverBaseY + Mathf.Sin(Time.time * 5f) * 0.12f;
                visualRoot.localPosition = pos;
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.OnDied -= HandleDied;
            }
        }

        private void HandleDied(Health _)
        {
            Destroy(gameObject);
        }
    }
}
