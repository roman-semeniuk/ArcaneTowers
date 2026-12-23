using ArcaneTowers.Audio;
using ArcaneTowers.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ArcaneTowers.Combat
{
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float speed = 9f;
        [SerializeField] private GameObject hitVfxPrefab;
        [SerializeField] private bool tintByTeam;
        [SerializeField] private Color playerColor = new Color(0.3f, 0.92f, 1f, 1f);
        [SerializeField] private Color enemyColor = new Color(1f, 0.38f, 0.48f, 1f);
        [SerializeField] private float trailAlpha = 0.7f;

        private Health target;
        private float damage;
        private Vector2 lastKnownPos;
        private bool launched;

        public void Launch(Health targetHealth, float projectileDamage)
        {
            Vector2 fallbackPos = targetHealth != null
                ? (Vector2)targetHealth.transform.position
                : (Vector2)transform.position;
            Launch(targetHealth, projectileDamage, fallbackPos);
        }

        public void Launch(Health targetHealth, float projectileDamage, Vector2 fallbackPosition)
        {
            target = (targetHealth != null && targetHealth.IsAlive) ? targetHealth : null;
            damage = projectileDamage;
            lastKnownPos = target != null ? (Vector2)target.transform.position : fallbackPosition;
            launched = true;
        }

        public void ApplyTeamVisual(Team team)
        {
            if (!tintByTeam)
            {
                return;
            }

            Color teamColor = team == Team.Player ? playerColor : enemyColor;

            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = teamColor;
            }

            TrailRenderer trail = GetComponent<TrailRenderer>();
            if (trail != null)
            {
                Gradient gradient = new Gradient();
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(teamColor, 0f),
                        new GradientColorKey(teamColor, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(trailAlpha, 0f),
                        new GradientAlphaKey(0f, 1f)
                    });
                trail.colorGradient = gradient;
            }

            Light2D light2D = GetComponent<Light2D>();
            if (light2D != null)
            {
                light2D.color = teamColor;
            }
        }

        private void Update()
        {
            if (!launched)
            {
                return;
            }

            if (target != null && target.IsAlive)
            {
                lastKnownPos = target.transform.position;
            }

            Vector2 currentPos = transform.position;
            Vector2 direction = lastKnownPos - currentPos;

            if (direction.sqrMagnitude > 0.0001f)
            {
                transform.right = direction.normalized;
            }

            Vector2 nextPos = Vector2.MoveTowards(currentPos, lastKnownPos, speed * Time.deltaTime);
            transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);

            if (Vector2.Distance(nextPos, lastKnownPos) < 0.15f)
            {
                if (target != null && target.IsAlive)
                {
                    target.TakeDamage(damage);
                    AudioManager.Instance?.PlayProjectileHit();
                }

                if (hitVfxPrefab != null)
                {
                    Instantiate(hitVfxPrefab, lastKnownPos, Quaternion.identity);
                }

                Destroy(gameObject);
            }
        }
    }
}
