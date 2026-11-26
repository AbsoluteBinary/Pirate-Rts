using UnityEngine;

namespace _Project.Scripts.Combat.Weapons
{
    public class ShipRound : MonoBehaviour
    {
        [SerializeField] private float radius = 0.15f;

        private Vector3 velocity;
        private float life;
        private bool returned;
        private ShipRoundHit hit;

        private void Awake()
        {
            hit = GetComponent<ShipRoundHit>();
        }

        public void Launch(Vector3 direction, float speed, float lifetime)
        {
            returned = false;
            velocity = direction.normalized * speed;
            life = lifetime;
        }

        private void Update()
        {
            Vector3 previous = transform.position;
            Vector3 next = previous + velocity * Time.deltaTime;
            Vector3 delta = next - previous;
            float distance = delta.magnitude;

            if (distance > 0f)
            {
                if (hit == null)
                    hit = GetComponent<ShipRoundHit>();

                if (Physics.SphereCast(previous, radius, delta / distance, out RaycastHit rayHit, distance, ~0, QueryTriggerInteraction.Collide))
                {
                    if (hit != null && hit.TryHit(rayHit.collider))
                        return;
                }
            }

            transform.position = next;
            life -= Time.deltaTime;
            if (life <= 0f)
                ReturnToPool();
        }

        public void ReturnToPool()
        {
            if (returned)
                return;

            returned = true;
            velocity = Vector3.zero;

            if (ShipRoundPool.Instance != null)
                ShipRoundPool.Instance.Return(gameObject);
            else
                Destroy(gameObject);
        }
    }
}