using UnityEngine;

namespace _Project.Scripts.Combat.Weapons
{
    public class ShipRound : MonoBehaviour
    {
        private Vector3 velocity;
        private float life;
        private bool returned;

        public void Launch(Vector3 direction, float speed, float lifetime)
        {
            returned = false;
            velocity = direction.normalized * speed;
            life = lifetime;
        }

        private void Update()
        {
            transform.position += velocity * Time.deltaTime;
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