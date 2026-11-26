using UnityEngine;

namespace _Project.Scripts.Combat.Weapons
{
    public class ShipRoundHit : MonoBehaviour
    {
        private ShipID owner;
        private float damage;
        private bool spent;

        public float Erosion { get; private set; }

        public void Arm(ShipID firedBy, float damageAmount, float erosionAmount)
        {
            owner = firedBy;
            damage = damageAmount;
            Erosion = erosionAmount;
            spent = false;
        }

        public bool TryHit(Collider other)
        {
            if (spent || other == null || owner == null)
                return false;

            if (other.transform.IsChildOf(owner.transform.root))
                return false;

            Health health = other.GetComponentInParent<Health>();
            if (health == null)
                return false;

            ShipID otherId = health.GetComponent<ShipID>();
            if (otherId == null)
                otherId = health.GetComponentInParent<ShipID>();
            if (otherId == null || otherId.Side == owner.Side)
                return false;

            spent = true;
            health.TakeDamage(damage);

            ShipRound round = GetComponent<ShipRound>();
            if (round != null)
                round.ReturnToPool();

            return true;
        }

        private void OnTriggerEnter(Collider other)
        {
            TryHit(other);
        }
    }
}