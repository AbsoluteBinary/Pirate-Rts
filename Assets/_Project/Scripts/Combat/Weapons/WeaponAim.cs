using UnityEngine;
using _Project.Scripts.Combat.Weapons.Data;
using DG.Tweening;

namespace _Project.Scripts.Combat.Weapons
{
    public class WeaponAim : MonoBehaviour
    {
        [SerializeField] private Transform barrelPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private AmmoVariant loadedVariant;
        [SerializeField] private float targetInterval = 0.25f;
        [SerializeField] private float alignDegrees = 3f;
        [SerializeField] private float aimHold = 0.4f;

        private Transform heldTarget;
        private float heldSince = -1f;
        private float nextBlockLogTime;

        private WeaponMount mount;
        private ITargetingProvider targeting;
        private Transform target;
        private float nextSearchTime;
        private float nextFireTime;
        
        [Header("Recoil")]
        [SerializeField] private Transform recoilPiece;
        [SerializeField] private float recoilDistance = 0.2f;
        [SerializeField] private float recoilReturn = 0.25f;
        [SerializeField] private Vector3 recoilAxis = new Vector3(0f, 0f, -1f);

        private Vector3 recoilRest;
        private bool recoilRestCaptured;
        private Tween recoilTween;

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
            
            if (target != null)
            {
                Health health = target.GetComponent<Health>();
                if (health == null)
                    health = target.GetComponentInParent<Health>();

                if (health == null || health.IsDead || !target.gameObject.activeInHierarchy)
                    target = null;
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
            if (target == null)
                return;

            string block = BlockReason();
            if (block != null)
            {
                if (Time.time >= nextBlockLogTime)
                {
                    Debug.Log($"[WeaponAim] {name} holding fire: {block}", this);
                    nextBlockLogTime = Time.time + 1f;
                }
                return;
            }

            if (Time.time < nextFireTime)
                return;

            if (!mount.TryConsumeRound())
                return;

            Vector3 forward = barrelPivot.forward;
            forward.y = 0f;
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
            PlayRecoil();
            nextFireTime = Time.time + mount.Weapon.fireRate;
            //Debug.Log($"[WeaponAim] {name} fired at {target.name}.", this);
        }

        private string BlockReason()
        {
            if (mount == null || mount.Weapon == null)
                return "no WeaponMount on a parent";

            if (!mount.CanFire)
                return $"magazine {mount.Magazine}, reloading {mount.IsReloading}. Wallet may be empty.";

            if (loadedVariant == null)
                return "loadedVariant is empty";

            if (loadedVariant.bulletPrefab == null)
                return "AmmoVariant has no bullet prefab";

            if (muzzle == null)
                return "muzzle (Tip) is not assigned";

            if (loadedVariant.baseType != mount.Weapon.acceptedAmmoType)
                return "variant type does not match the weapon's accepted ammo";

            if (barrelPivot == null)
                return "barrel pivot is not assigned";

            if (target != heldTarget)
            {
                heldTarget = target;
                heldSince = -1f;
            }

            Vector3 forward = barrelPivot.forward;
            forward.y = 0f;
            Vector3 toTarget = target.position - barrelPivot.position;
            toTarget.y = 0f;
            if (forward.sqrMagnitude < 0.001f || toTarget.sqrMagnitude < 0.001f)
                return "aim direction is zero";

            float angle = Vector3.Angle(forward, toTarget);
            if (angle > alignDegrees)
            {
                heldSince = -1f;
                return $"barrel is {angle:0} degrees off, needs {alignDegrees:0}";
            }

            if (heldSince < 0f)
                heldSince = Time.time;

            float remaining = aimHold - (Time.time - heldSince);
            if (remaining > 0f)
                return $"on target, firing in {remaining:0.00}s";

            return null;
        }
        
        private void PlayRecoil()
        {
            if (recoilPiece == null)
                return;

            if (!recoilRestCaptured)
            {
                recoilRest = recoilPiece.localPosition;
                recoilRestCaptured = true;
            }

            recoilTween?.Kill();
            recoilPiece.localPosition = recoilRest;

            Vector3 kicked = recoilRest + recoilAxis.normalized * recoilDistance;
            recoilTween = recoilPiece
                .DOLocalMove(kicked, recoilReturn * 0.35f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    recoilTween = recoilPiece.DOLocalMove(recoilRest, recoilReturn).SetEase(Ease.OutQuad);
                });
        }

        private void OnDisable()
        {
            recoilTween?.Kill();
        }

        private void OnDrawGizmos()
        {
            WeaponMount source = mount != null ? mount : GetComponentInParent<WeaponMount>();
            if (source == null || source.Weapon == null)
                return;

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(source.transform.position, source.Weapon.range);

            if (target == null)
                return;

            Gizmos.color = Color.red;
            Vector3 from = muzzle != null ? muzzle.position : transform.position;
            Gizmos.DrawLine(from, target.position);
        }
    }
}