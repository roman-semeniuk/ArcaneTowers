using System;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.Combat
{
    public class Health : MonoBehaviour
    {
        public Team Team { get; private set; }
        public bool IsBuilding { get; private set; }
        public bool IsFlying { get; private set; }
        public float MaxHP { get; private set; }
        public float CurrentHP { get; private set; }
        public bool IsAlive { get; private set; }

        public event Action<float, float> OnHealthChanged;
        public event Action<Health> OnDied;

        private bool hasDied;

        private void OnEnable()
        {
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

        public void TakeDamage(float amount)
        {
            if (!IsAlive || hasDied || amount <= 0f)
            {
                return;
            }

            CurrentHP = Mathf.Max(0f, CurrentHP - amount);
            OnHealthChanged?.Invoke(CurrentHP, MaxHP);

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
