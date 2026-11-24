using UnityEngine;
using _Project.Scripts.Combat.Weapons.Data;

namespace _Project.Scripts.Combat.Weapons
{
    public class WeaponAim : MonoBehaviour
    {
        [SerializeField] private Transform barrelPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private AmmoVariant loadedVariant;
        [SerializeField] private float alignDegrees = 8f;
        [SerializeField] private float targetInterval = 0.25f;

        private WeaponMount mount;
        private ITargetingProvider targeting;
        private Transform target;
        private float nextSearchTime;
        private float nextFireTime;

        private void OnEnable()
        {
            mount = GetComponentInParent<WeaponMount>();
            targeting = GetComponent<ITargetingProvider>();
            if (targeting == null)
                targeting = GetComponentInParent<ITargetingProvider>();
        }

        private void Update()
        {
            if (mount == null || mount.Weapon == null || barrelPivot == null || targeting == null)
                return;

            if (Time.time >= nextSearchTime)
            {
                target = targeting.GetTarget(mount);
                nextSearchTime = Time.time + targetInterval;
            }

            if (target == null)
                return;

            Aim();
            TryFire();
        }

        private void Aim()
        {
            Vector3 toTarget = target.position - barrelPivot.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.001f)
                return;

            Quaternion want = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            float step = mount.Weapon.rotationSpeed * Time.deltaTime;
            barrelPivot.rotation = Quaternion.RotateTowards(barrelPivot.rotation, want, step);
        }

        private void TryFire()
        {
            if (Time.time < nextFireTime || !mount.CanFire)
                return;

            if (loadedVariant == null || loadedVariant.bulletPrefab == null || muzzle == null)
                return;

            if (loadedVariant.baseType != mount.Weapon.acceptedAmmoType)
                return;

            Vector3 forward = barrelPivot.forward;
            forward.y = 0f;
            Vector3 toTarget = target.position - barrelPivot.position;
            toTarget.y = 0f;
            if (forward.sqrMagnitude < 0.001f || toTarget.sqrMagnitude < 0.001f)
                return;

            if (Vector3.Angle(forward, toTarget) > alignDegrees)
                return;

            if (!mount.TryConsumeRound())
                return;

            float spread = mount.Weapon.spread;
            Quaternion shot = Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * Quaternion.LookRotation(forward.normalized, Vector3.up);

            GameObject roundObject = ShipRoundPool.Instance != null
                ? ShipRoundPool.Instance.Get(loadedVariant)
                : Instantiate(loadedVariant.bulletPrefab);

            if (roundObject == null)
                return;

            roundObject.transform.SetPositionAndRotation(muzzle.position, shot);

            ShipRound round = roundObject.GetComponent<ShipRound>();
            if (round == null)
                round = roundObject.AddComponent<ShipRound>();

            ShipRoundHit hit = roundObject.GetComponent<ShipRoundHit>();
            if (hit == null)
                hit = roundObject.AddComponent<ShipRoundHit>();

            float amount = mount.Weapon.baseDamage * loadedVariant.damageMultiplier;
            float erosion = mount.Weapon.erosionDamage + loadedVariant.erosionDamage;
            hit.Arm(mount.GetComponentInParent<ShipID>(), amount, erosion);

            round.Launch(shot * Vector3.forward, mount.Weapon.bulletSpeed, 6f);
            nextFireTime = Time.time + mount.Weapon.fireRate;
        }
    }
}