using System;
using System.Collections;
using System.Collections.Generic;
using ArcaneTowers.Audio;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using ArcaneTowers.Units;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ArcaneTowers.Combat
{
    public class SpellEffect : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private bool scaleVisualToRadius = true;
        [SerializeField] private Transform fallingProjectileVisual;
        [SerializeField] private GameObject impactVisualRoot;

        public const float DefaultBuildingDamageMultiplier = 0.23f;

        [Header("Fireball Polish (Optional)")]
        [SerializeField] private float buildingDamageMultiplier = DefaultBuildingDamageMultiplier;
        [SerializeField] private float fireballKnockbackSpeed = 4.5f;
        [SerializeField] private float fireballKnockbackDuration = 0.2f;
        [SerializeField] private float knockbackMaxUnitHP = 1000f;
        [SerializeField] private Transform impactShadow;
        [SerializeField] private Transform explosionVisual;
        [SerializeField] private Light2D impactLight;
        [SerializeField] private float dropDuration = 0.36f;
        [SerializeField] private Vector3 fallStartOffset = new Vector3(-1.4f, 5.4f, 0f);
        [SerializeField] private float impactDuration = 0.72f;
        [SerializeField] private float impactLightPeakIntensity = 2.6f;
        [SerializeField] private float impactLightFadeDuration = 0.45f;
        [SerializeField] private float explosionSizeMultiplier = 0.95f;

        [Header("Heal Polish (Optional)")]
        [SerializeField] private GameObject healUnitVfxPrefab;
        [SerializeField] private float healUnitVfxScale = 0.65f;
        [SerializeField] private float healUnitVfxDuration = 0.55f;
        [SerializeField] private float healLightPeakIntensity = 1.15f;

        private SpriteRenderer ringRenderer;
        private float ringBaseAlpha = 0.4f;
        private SpriteRenderer shadowRenderer;
        private float shadowBaseAlpha = 0.45f;

        private void Awake()
        {
            if (visualRoot != null)
            {
                ringRenderer = visualRoot.GetComponent<SpriteRenderer>();
                if (ringRenderer != null)
                {
                    ringBaseAlpha = ringRenderer.color.a;
                }
            }

            if (impactShadow != null)
            {
                shadowRenderer = impactShadow.GetComponent<SpriteRenderer>();
                if (shadowRenderer != null)
                {
                    shadowBaseAlpha = shadowRenderer.color.a;
                }
            }
        }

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
                float spriteUnitWidth = (ringRenderer != null && ringRenderer.sprite != null)
                    ? Mathf.Max(0.01f, ringRenderer.sprite.bounds.size.x)
                    : 1f;
                float targetScale = diameter / spriteUnitWidth;
                visualRoot.localScale = new Vector3(targetScale, targetScale, 1f);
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
            if (impactVisualRoot != null)
            {
                impactVisualRoot.SetActive(false);
            }

            if (impactLight != null)
            {
                impactLight.intensity = 0f;
            }

            if (explosionVisual != null)
            {
                float expDiameter = spellCard.spellRadius * 2f * explosionSizeMultiplier;
                SpriteRenderer expSr = explosionVisual.GetComponent<SpriteRenderer>();
                float baseSize = (expSr != null && expSr.sprite != null && expSr.sprite.bounds.size.x > 0.01f)
                    ? expSr.sprite.bounds.size.x
                    : 3f;
                float expScale = expDiameter / baseSize;
                explosionVisual.localScale = new Vector3(expScale, expScale, 1f);
            }

            AudioManager.Instance?.PlayFireballCast();

            float shadowMaxScale = spellCard.spellRadius * 0.72f;
            Vector3 shadowBaseScale = new Vector3(shadowMaxScale, shadowMaxScale * 0.45f, 1f);

            if (impactShadow != null)
            {
                impactShadow.gameObject.SetActive(true);
                impactShadow.localScale = shadowBaseScale * 0.25f;
                SetSpriteAlpha(shadowRenderer, 0f);
            }

            if (ringRenderer != null)
            {
                SetSpriteAlpha(ringRenderer, ringBaseAlpha * 0.35f);
            }

            if (fallingProjectileVisual != null)
            {
                fallingProjectileVisual.gameObject.SetActive(true);
                fallingProjectileVisual.localPosition = fallStartOffset;

                Vector2 flightDir = (-fallStartOffset).normalized;
                float tailAngle = Mathf.Atan2(-flightDir.y, -flightDir.x) * Mathf.Rad2Deg - 90f;
                fallingProjectileVisual.localRotation = Quaternion.Euler(0f, 0f, tailAngle);

                Vector3 startScale = fallingProjectileVisual.localScale * 0.85f;
                Vector3 endScale = fallingProjectileVisual.localScale * 1.15f;

                TrailRenderer trail = fallingProjectileVisual.GetComponent<TrailRenderer>();
                if (trail != null)
                {
                    trail.Clear();
                }

                float elapsed = 0f;
                while (elapsed < dropDuration)
                {
                    elapsed += Time.deltaTime;
                    float linearT = Mathf.Clamp01(elapsed / dropDuration);
                    float easedT = linearT * linearT;

                    fallingProjectileVisual.localPosition = Vector3.Lerp(fallStartOffset, Vector3.zero, easedT);
                    fallingProjectileVisual.localScale = Vector3.Lerp(startScale, endScale, easedT);

                    if (impactShadow != null)
                    {
                        impactShadow.localScale = Vector3.Lerp(shadowBaseScale * 0.25f, shadowBaseScale, easedT);
                        SetSpriteAlpha(shadowRenderer, Mathf.Lerp(0.08f, shadowBaseAlpha, easedT));
                    }

                    if (ringRenderer != null)
                    {
                        float pulse = 1f + Mathf.Sin(linearT * Mathf.PI) * 0.35f;
                        SetSpriteAlpha(ringRenderer, Mathf.Clamp01(ringBaseAlpha * (0.4f + 0.6f * linearT) * pulse));
                    }

                    yield return null;
                }

                fallingProjectileVisual.gameObject.SetActive(false);
            }
            else
            {
                yield return new WaitForSeconds(dropDuration);
            }

            if (impactShadow != null)
            {
                impactShadow.gameObject.SetActive(false);
            }

            if (impactVisualRoot != null)
            {
                impactVisualRoot.SetActive(true);
                foreach (ParticleSystem ps in impactVisualRoot.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Play();
                }
            }

            AudioManager.Instance?.PlayFireballBoom();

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
                float damage = target.IsBuilding ? spellCard.spellValue * buildingDamageMultiplier : spellCard.spellValue;
                target.TakeDamage(damage);

                if (target.IsBuilding)
                {
                    buildingDamage += Mathf.Min(hpBefore, damage);
                }
                else if (target.IsAlive && target.MaxHP < knockbackMaxUnitHP &&
                         target.TryGetComponent(out UnitMovement targetMovement))
                {
                    Vector2 pushDir = (Vector2)target.transform.position - targetPos;
                    if (pushDir.sqrMagnitude < 0.0001f)
                    {
                        pushDir = casterTeam == Team.Player ? Vector2.up : Vector2.down;
                    }
                    else
                    {
                        pushDir.Normalize();
                    }

                    targetMovement.ApplyKnockback(pushDir * fireballKnockbackSpeed, fireballKnockbackDuration);
                }
            }

            if (buildingDamage > 0f)
            {
                onBuildingDamage?.Invoke(buildingDamage);
            }

            float postElapsed = 0f;
            while (postElapsed < impactDuration)
            {
                postElapsed += Time.deltaTime;

                if (impactLight != null)
                {
                    float lightT = Mathf.Clamp01(postElapsed / Mathf.Max(0.01f, impactLightFadeDuration));
                    impactLight.intensity = Mathf.Lerp(impactLightPeakIntensity, 0f, lightT * lightT);
                }

                if (ringRenderer != null)
                {
                    float ringT = Mathf.Clamp01(postElapsed / 0.28f);
                    SetSpriteAlpha(ringRenderer, Mathf.Lerp(ringBaseAlpha, 0f, ringT));
                }

                yield return null;
            }

            Destroy(gameObject);
        }

        private IEnumerator ExecuteHealRoutine(
            CardData spellCard,
            Team casterTeam,
            Vector2 targetPos)
        {
            AudioManager.Instance?.PlayHealChime();

            if (impactVisualRoot != null)
            {
                impactVisualRoot.SetActive(true);
                foreach (ParticleSystem ps in impactVisualRoot.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.Play();
                }
            }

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
                        SpawnHealUnitVfx(ally.transform);
                    }
                }

                float elapsed = 0f;
                bool isLastPulse = i == pulseCount - 1;
                while (elapsed < pulseInterval)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / pulseInterval);

                    if (ringRenderer != null)
                    {
                        float alpha = isLastPulse
                            ? Mathf.Lerp(ringBaseAlpha, 0f, t)
                            : ringBaseAlpha * (1f + Mathf.Sin(t * Mathf.PI) * 0.3f);
                        SetSpriteAlpha(ringRenderer, Mathf.Clamp01(alpha));
                    }

                    if (impactLight != null)
                    {
                        float intensity = isLastPulse
                            ? Mathf.Lerp(healLightPeakIntensity, 0f, t)
                            : healLightPeakIntensity * (0.75f + Mathf.Sin(t * Mathf.PI) * 0.35f);
                        impactLight.intensity = intensity;
                    }

                    yield return null;
                }
            }

            Destroy(gameObject);
        }

        private void SpawnHealUnitVfx(Transform unitTransform)
        {
            if (healUnitVfxPrefab == null || unitTransform == null)
            {
                return;
            }

            GameObject vfx = Instantiate(healUnitVfxPrefab, unitTransform);
            vfx.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            vfx.transform.localScale = new Vector3(healUnitVfxScale, healUnitVfxScale, 1f);
            Destroy(vfx, healUnitVfxDuration);
        }

        private static void SetSpriteAlpha(SpriteRenderer sr, float alpha)
        {
            if (sr == null)
            {
                return;
            }

            Color c = sr.color;
            c.a = alpha;
            sr.color = c;
        }
    }
}
