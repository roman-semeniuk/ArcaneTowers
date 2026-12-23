using System;
using UnityEngine;

namespace ArcaneTowers.Cards
{
    public class EnergySystem : MonoBehaviour
    {
        [SerializeField] private float maxEnergy = 10f;
        [SerializeField] private float startEnergy = 5f;
        [SerializeField] private float normalRate = 0.429f;
        [SerializeField] private float doubleRate = 0.857f;

        public float CurrentEnergy { get; private set; }
        public float MaxEnergy => maxEnergy;
        public bool IsDoubleRate { get; private set; }

        public event Action<float, float> OnEnergyChanged;

        private bool isRegenerating = true;

        private void Awake()
        {
            CurrentEnergy = startEnergy;
        }

        private void Start()
        {
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
        }

        private void Update()
        {
            if (!isRegenerating || CurrentEnergy >= maxEnergy)
            {
                return;
            }

            float rate = IsDoubleRate ? doubleRate : normalRate;
            CurrentEnergy = Mathf.Min(maxEnergy, CurrentEnergy + rate * Time.deltaTime);
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
        }

        public void ResetSystem()
        {
            CurrentEnergy = startEnergy;
            IsDoubleRate = false;
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
        }

        public void SetRegenerating(bool active)
        {
            isRegenerating = active;
        }

        public void SetDoubleRate(bool enabled)
        {
            IsDoubleRate = enabled;
        }

        public bool CanAfford(int cost)
        {
            return CurrentEnergy >= cost;
        }

        public bool TrySpend(int cost)
        {
            if (!CanAfford(cost))
            {
                return false;
            }

            CurrentEnergy = Mathf.Max(0f, CurrentEnergy - cost);
            OnEnergyChanged?.Invoke(CurrentEnergy, maxEnergy);
            return true;
        }
    }
}
