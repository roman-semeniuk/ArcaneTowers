using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.UI
{
    public class WorldHealthBar : MonoBehaviour
    {
        [SerializeField] private Health targetHealth;
        [SerializeField] private SpriteRenderer backgroundRenderer;
        [SerializeField] private SpriteRenderer fillRenderer;
        [SerializeField] private Color playerColor = new Color(0.2f, 0.65f, 1f, 1f);
        [SerializeField] private Color enemyColor = new Color(0.95f, 0.25f, 0.25f, 1f);
        [SerializeField] private bool hideWhenFull;

        private float initialScaleX = 1f;
        private float initialPosX;
        private bool initializedTransform;

        private void Awake()
        {
            if (targetHealth == null)
            {
                targetHealth = GetComponentInParent<Health>();
            }

            CacheFillTransform();
        }

        private void OnEnable()
        {
            if (targetHealth != null)
            {
                targetHealth.OnHealthChanged += HandleHealthChanged;
                if (targetHealth.MaxHP > 0f)
                {
                    HandleHealthChanged(targetHealth.CurrentHP, targetHealth.MaxHP);
                }
            }
        }

        private void OnDisable()
        {
            if (targetHealth != null)
            {
                targetHealth.OnHealthChanged -= HandleHealthChanged;
            }
        }

        public void Bind(Health health)
        {
            if (targetHealth != null)
            {
                targetHealth.OnHealthChanged -= HandleHealthChanged;
            }

            targetHealth = health;
            CacheFillTransform();

            if (isActiveAndEnabled && targetHealth != null)
            {
                targetHealth.OnHealthChanged += HandleHealthChanged;
                if (targetHealth.MaxHP > 0f)
                {
                    HandleHealthChanged(targetHealth.CurrentHP, targetHealth.MaxHP);
                }
            }
        }

        private void CacheFillTransform()
        {
            if (initializedTransform || fillRenderer == null)
            {
                return;
            }

            initialScaleX = fillRenderer.transform.localScale.x;
            initialPosX = fillRenderer.transform.localPosition.x;
            initializedTransform = true;
        }

        private void HandleHealthChanged(float currentHp, float maxHp)
        {
            CacheFillTransform();

            if (fillRenderer == null || maxHp <= 0f)
            {
                return;
            }

            float ratio = Mathf.Clamp01(currentHp / maxHp);

            if (hideWhenFull)
            {
                bool show = ratio < 0.999f && ratio > 0f;
                fillRenderer.enabled = show;
                if (backgroundRenderer != null)
                {
                    backgroundRenderer.enabled = show;
                }
                if (!show)
                {
                    return;
                }
            }

            Vector3 scale = fillRenderer.transform.localScale;
            scale.x = initialScaleX * ratio;
            fillRenderer.transform.localScale = scale;

            Vector3 pos = fillRenderer.transform.localPosition;
            pos.x = initialPosX - (initialScaleX - scale.x) * 0.5f;
            fillRenderer.transform.localPosition = pos;

            if (targetHealth != null)
            {
                fillRenderer.color = targetHealth.Team == Team.Player ? playerColor : enemyColor;
            }
        }
    }
}
