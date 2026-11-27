using UnityEngine;

namespace _Project.Scripts.Combat.Turrets
{
    public class BulletDamage : MonoBehaviour
    {
        [SerializeField] private float damage = 25f;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null)
                return;

            Health health = other.GetComponentInParent<Health>();
            if (health == null || health.IsDead)
                return;

            health.TakeDamage(damage);
            gameObject.SetActive(false);
        }
    }
}