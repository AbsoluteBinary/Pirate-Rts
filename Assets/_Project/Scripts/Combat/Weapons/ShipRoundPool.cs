using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using _Project.Scripts.Combat.Weapons.Data;

namespace _Project.Scripts.Combat.Weapons
{
    public class ShipRoundPool : MonoBehaviour
    {
        public static ShipRoundPool Instance { get; private set; }

        private const int InitialSize = 16;
        private const int MaxSize = 128;

        private readonly Dictionary<AmmoVariant, ObjectPool<GameObject>> pools = new();
        private readonly Dictionary<GameObject, AmmoVariant> inUse = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public GameObject Get(AmmoVariant variant)
        {
            if (variant == null || variant.bulletPrefab == null)
                return null;

            if (!pools.ContainsKey(variant))
                Register(variant);

            GameObject round = pools[variant].Get();
            inUse[round] = variant;
            return round;
        }

        public void Return(GameObject round)
        {
            if (round == null)
                return;

            if (!inUse.TryGetValue(round, out AmmoVariant variant) || !pools.TryGetValue(variant, out ObjectPool<GameObject> pool))
            {
                round.SetActive(false);
                return;
            }

            inUse.Remove(round);
            pool.Release(round);
        }

        private void Register(AmmoVariant variant)
        {
            ObjectPool<GameObject> pool = new ObjectPool<GameObject>(
                createFunc: () => Create(variant),
                actionOnGet: round => round.SetActive(true),
                actionOnRelease: round => round.SetActive(false),
                actionOnDestroy: round => Destroy(round),
                collectionCheck: false,
                defaultCapacity: InitialSize,
                maxSize: MaxSize);

            pools.Add(variant, pool);

            List<GameObject> warmed = new List<GameObject>(InitialSize);
            for (int i = 0; i < InitialSize; i++)
                warmed.Add(pool.Get());

            for (int i = 0; i < warmed.Count; i++)
                pool.Release(warmed[i]);
        }

        private GameObject Create(AmmoVariant variant)
        {
            GameObject round = Instantiate(variant.bulletPrefab, transform);
            if (!round.TryGetComponent<ShipRound>(out _))
                round.AddComponent<ShipRound>();

            if (!round.TryGetComponent<ShipRoundHit>(out _))
                round.AddComponent<ShipRoundHit>();

            round.SetActive(false);
            return round;
        }
    }
}