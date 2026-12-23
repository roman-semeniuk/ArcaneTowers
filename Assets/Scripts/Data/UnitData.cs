using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.Data
{
    [CreateAssetMenu(fileName = "NewUnitData", menuName = "ArcaneTowers/Unit Data")]
    public class UnitData : ScriptableObject
    {
        [Header("General")]
        public string unitName;
        public UnitRole role = UnitRole.Melee;
        public float maxHealth = 480f;
        public float moveSpeed = 2.2f;
        public float bodyRadius;
        public float bodyMass = 1f;
        public bool knockbackImmune;

        public float GetEffectiveBodyRadius()
        {
            if (bodyRadius > 0.05f)
            {
                return bodyRadius;
            }

            return role == UnitRole.Tank ? 0.36f : 0.24f;
        }

        [Header("Combat")]
        public float attackDamage = 75f;
        public float attackInterval = 1.1f;
        public float attackRange = 0.9f;
        public float detectionRange = 3.8f;
        public bool isFlying;

        [Header("Allowed Targets")]
        public bool canTargetGround = true;
        public bool canTargetAir;
        public bool canTargetBuildings = true;

        [Header("Prefabs")]
        public GameObject unitPrefab;
        public Projectile projectilePrefab;
    }
}
