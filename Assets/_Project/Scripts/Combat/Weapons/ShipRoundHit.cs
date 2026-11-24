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

        private void OnTriggerEnter(Collider other)
        {
            if (spent || other == null || owner == null)
                return;

            if (other.transform.IsChildOf(owner.transform.root))
                return;

            Health health = other.GetComponentInParent<Health>();
            if (health == null)
                return;

            ShipID otherId = health.GetComponent<ShipID>();
            if (otherId == null)
                otherId = health.GetComponentInParent<ShipID>();
            if (otherId == null || otherId.Side == owner.Side)
                return;

            spent = true;
            health.TakeDamage(damage);

            ShipRound round = GetComponent<ShipRound>();
            if (round != null)
                round.ReturnToPool();
        }
    }
}