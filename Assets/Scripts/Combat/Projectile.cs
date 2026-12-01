using UnityEngine;

namespace ArcaneTowers.Combat
{
    public class Projectile : MonoBehaviour
    {
        [SerializeField] private float speed = 9f;
        [SerializeField] private GameObject hitVfxPrefab;

        private Health target;
        private float damage;
        private Vector2 lastKnownPos;
        private bool launched;

        public void Launch(Health targetHealth, float projectileDamage)
        {
            target = targetHealth;
            damage = projectileDamage;
            lastKnownPos = target != null ? (Vector2)target.transform.position : (Vector2)transform.position;
            launched = true;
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
