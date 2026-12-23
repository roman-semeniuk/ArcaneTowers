using UnityEngine;

namespace ArcaneTowers.Units
{
    public class UnitAnimationRelay : MonoBehaviour
    {
        [SerializeField] private UnitCombat unitCombat;

        private void Awake()
        {
            if (unitCombat == null)
            {
                unitCombat = GetComponentInParent<UnitCombat>();
            }
        }

        public void OnAttackRelease()
        {
            unitCombat?.OnAttackReleaseEvent();
        }
    }
}
