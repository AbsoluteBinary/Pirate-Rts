using _Project.Scripts.Combat.Turrets;
using DG.Tweening;
using UnityEngine;
using _Project.Scripts.Combat.Weapons.Data;

namespace _Project.Scripts.Combat.Weapons
{
    public class TurretMount : MonoBehaviour
    {
        [Header("Weapon")]
        [SerializeField] private TurretWeaponData weapon;
        [SerializeField] private AmmoWallet wallet;
        [SerializeField] private AmmoVariant loadedVariant;

        [Header("Aim")]
        [SerializeField] private Transform barrelPivot;
        [SerializeField] private Transform muzzle;
        [SerializeField] private float alignDegrees = 3f;
        [SerializeField] private float aimHold = 0.4f;
        [SerializeField] private float targetInterval = 0.25f;

        [Header("Recoil")]
        [SerializeField] private Transform recoilPiece;
        [SerializeField] private float recoilDistance = 0.2f;
        [SerializeField] private float recoilReturn = 0.25f;
        [SerializeField] private Vector3 recoilAxis = new Vector3(0f, 0f, -1f);

        private ShipID self;
        private Transform target;
        private Transform heldTarget;
        private int magazine;
        private float reloadRemaining;
        private bool reloading;
        private float nextSearchTime;
        private float nextFireTime;
        private float heldSince = -1f;
        private float nextBlockLogTime;
        private Vector3 recoilRest;
        private bool recoilRestCaptured;
        private Tween recoilTween;

        public TurretWeaponData Weapon => weapon;
        public int Magazine => magazine;
        public bool IsReloading => reloading;
        public bool CanFire => weapon != null && !reloading && magazine > 0;

        private void OnEnable()
        {
            self = GetComponent<ShipID>();
            if (self == null)
                self = GetComponentInParent<ShipID>();

            if (wallet == null)
                wallet = GetComponent<AmmoWallet>();
            if (wallet == null)
                wallet = GetComponentInParent<AmmoWallet>();

            if (magazine <= 0)
                BeginReload();
        }

        private void OnDisable()
        {
            reloading = false;
            reloadRemaining = 0f;
            recoilTween?.Kill();
        }

        private void Update()
        {
            if (reloading)
            {
                reloadRemaining -= Time.deltaTime;
                if (reloadRemaining <= 0f)
                    FinishReload();
            }
            else if (magazine <= 0)
            {
                BeginReload();
            }

            if (weapon == null || barrelPivot == null)
                return;

            if (Time.time >= nextSearchTime)
            {
                target = FindTarget();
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

        private Transform FindTarget()
        {
            if (self == null || weapon == null)
                return null;

            ShipSide wanted = self.IsFriend ? ShipSide.Foe : ShipSide.Friend;
            Vector3 origin = transform.position;
            float rangeSq = weapon.range * weapon.range;
            Collider[] hits = Physics.OverlapSphere(origin, weapon.range, ~0, QueryTriggerInteraction.Collide);

            Transform best = null;
            float bestSq = rangeSq;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null || hit.transform.IsChildOf(transform.root))
                    continue;

                Health health = hit.GetComponentInParent<Health>();
                if (health == null || health.IsDead)
                    continue;

                ShipID other = health.GetComponent<ShipID>();
                if (other == null)
                    other = health.GetComponentInParent<ShipID>();
                if (other == null || other.Side != wanted)
                    continue;

                float sq = (health.transform.position - origin).sqrMagnitude;
                if (sq > bestSq)
                    continue;

                bestSq = sq;
                best = health.transform;
            }

            return best;
        }

        private void Aim()
        {
            Vector3 toTarget = target.position - barrelPivot.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.001f)
                return;

            Quaternion want = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
            float step = weapon.rotationSpeed * Time.deltaTime;
            barrelPivot.rotation = Quaternion.RotateTowards(barrelPivot.rotation, want, step);
        }

        private void TryFire()
        {
            string block = BlockReason();
            if (block != null)
            {
                if (Time.time >= nextBlockLogTime)
                {
                    Debug.Log($"[TurretMount] {name} holding fire: {block}", this);
                    nextBlockLogTime = Time.time + 1f;
                }
                return;
            }

            if (Time.time < nextFireTime)
                return;

            if (!TryConsumeRound())
                return;

            Vector3 forward = barrelPivot.forward;
            forward.y = 0f;
            float spread = weapon.spread;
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

            float amount = weapon.baseDamage * loadedVariant.damageMultiplier;
            float erosion = weapon.erosionDamage + loadedVariant.erosionDamage;
            hit.Arm(self, amount, erosion);

            round.Launch(shot * Vector3.forward, weapon.bulletSpeed, 6f);
            PlayRecoil();
            nextFireTime = Time.time + weapon.fireRate;
            Debug.Log($"[TurretMount] {name} fired at {target.name}.", this);
        }

        private string BlockReason()
        {
            if (weapon == null)
                return "no weapon data";

            if (!CanFire)
                return $"magazine {magazine}, reloading {reloading}. Wallet may be empty.";

            if (loadedVariant == null)
                return "loadedVariant is empty";

            if (loadedVariant.bulletPrefab == null)
                return "AmmoVariant has no bullet prefab";

            if (muzzle == null)
                return "muzzle (Tip) is not assigned";

            if (loadedVariant.baseType != weapon.acceptedAmmoType)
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

        private bool TryConsumeRound()
        {
            if (!CanFire)
                return false;

            magazine--;
            if (magazine <= 0)
                BeginReload();
            return true;
        }

        private void BeginReload()
        {
            if (reloading || weapon == null || weapon.acceptedAmmoType == null)
                return;

            if (wallet == null || !wallet.Has(weapon.acceptedAmmoType, 1))
                return;

            reloading = true;
            reloadRemaining = weapon.reloadTime;
            if (reloadRemaining <= 0f)
                FinishReload();
        }

        private void FinishReload()
        {
            reloading = false;
            reloadRemaining = 0f;

            if (weapon == null || wallet == null || weapon.acceptedAmmoType == null)
                return;

            int take = Mathf.Min(weapon.magazineCapacity, wallet.GetCount(weapon.acceptedAmmoType));
            if (take <= 0)
                return;

            if (!wallet.Consume(weapon.acceptedAmmoType, take))
                return;

            magazine = take;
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
    }
}