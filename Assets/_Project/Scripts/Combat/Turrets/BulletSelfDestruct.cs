using UnityEngine;

namespace _Project.Scripts.Combat.Turrets
{
    public class BulletSelfDestruct : MonoBehaviour
    {
        [SerializeField] private float lifetime = 6f;
        private float remaining;

        private void OnEnable()
        {
            remaining = lifetime;
        }

        public void Initialize(float seconds)
        {
            remaining = seconds;
        }

        private void Update()
        {
            remaining -= Time.deltaTime;
            if (remaining > 0f)
                return;

            gameObject.SetActive(false);
        }
    }
}