using System;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Combat
{
    public class Health : MonoBehaviour
    {
        public Team Team { get; private set; }
        public bool IsBuilding { get; private set; }
        public bool IsFlying { get; private set; }
        public UnitData UnitData { get; private set; }
        public float MaxHP { get; private set; }
        public float CurrentHP { get; private set; }
        public bool IsAlive { get; private set; }
        public Collider2D BodyCollider { get; private set; }

        public static event Action<Team, float> OnAnyBuildingDamaged;

        public event Action<float, float> OnHealthChanged;
        public event Action<Health> OnDied;

        private bool hasDied;

        private void OnEnable()
        {
            if (BodyCollider == null)
            {
                BodyCollider = GetComponent<Collider2D>();
            }

            BattleRegistry.Register(this);
        }

        private void OnDisable()
        {
            BattleRegistry.Unregister(this);
        }

        public void Initialize(Team team, float maxHp, bool isBuilding, bool isFlying)
        {
            Team = team;
            MaxHP = Mathf.Max(1f, maxHp);
            CurrentHP = MaxHP;
            IsBuilding = isBuilding;
            IsFlying = isFlying;
            IsAlive = true;
            hasDied = false;

            BattleRegistry.Register(this);
            OnHealthChanged?.Invoke(CurrentHP, MaxHP);
        }

        public void SetBodyCollider(Collider2D col)
        {
            BodyCollider = col;
        }

        public void SetUnitData(UnitData data)
        {
            UnitData = data;
        }

        public Vector2 GetFootPosition()
        {
            if (BodyCollider != null && BodyCollider.enabled)
            {
                return BodyCollider.transform.TransformPoint(BodyCollider.offset);
            }

            float fallbackOffset = IsBuilding ? -0.95f : (IsFlying ? 0f : -0.28f);
            return (Vector2)transform.position + new Vector2(0f, fallbackOffset);
        }

        public Vector2 GetClosestPoint(Vector2 fromWorldPos)
        {
            if (BodyCollider != null && BodyCollider.enabled)
            {
                return BodyCollider.ClosestPoint(fromWorldPos);
            }

            return transform.position;
        }

        public void TakeDamage(float amount)
        {
            if (!IsAlive || hasDied || amount <= 0f)
            {
                return;
            }

            float applied = Mathf.Min(CurrentHP, amount);
            CurrentHP = Mathf.Max(0f, CurrentHP - amount);
            OnHealthChanged?.Invoke(CurrentHP, MaxHP);

            if (IsBuilding && applied > 0f)
            {
                Team attackerTeam = Team == Team.Player ? Team.Enemy : Team.Player;
                OnAnyBuildingDamaged?.Invoke(attackerTeam, applied);
            }

            if (CurrentHP <= 0f)
            {
                Die();
            }
        }

        public void Heal(float amount)
        {
            if (!IsAlive || hasDied || amount <= 0f)
            {
                return;
            }

            CurrentHP = Mathf.Min(MaxHP, CurrentHP + amount);
            OnHealthChanged?.Invoke(CurrentHP, MaxHP);
        }

        private void Die()
        {
            if (hasDied)
            {
                return;
            }

            hasDied = true;
            IsAlive = false;
            BattleRegistry.Unregister(this);
            OnDied?.Invoke(this);
        }
    }
}
