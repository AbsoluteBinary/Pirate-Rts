using UnityEngine;
using _Project.Scripts.Combat.Weapons.Data;

namespace _Project.Scripts.Combat.Weapons
{
    public class WeaponMount : MonoBehaviour
    {
        [SerializeField] private ShipWeaponData weapon;
        [SerializeField] private AmmoWallet wallet;

        private int magazine;
        private float reloadRemaining;
        private bool reloading;

        public ShipWeaponData Weapon => weapon;
        public int Magazine => magazine;
        public bool IsReloading => reloading;
        public bool CanFire => weapon != null && !reloading && magazine > 0;

        private void OnEnable()
        {
            if (wallet == null)
                wallet = GetComponentInParent<AmmoWallet>();

            if (magazine <= 0)
                BeginReload();
        }

        private void OnDisable()
        {
            reloading = false;
            reloadRemaining = 0f;
        }

        private void Update()
        {
            if (!reloading)
            {
                if (magazine <= 0)
                    BeginReload();
                return;
            }

            reloadRemaining -= Time.deltaTime;
            if (reloadRemaining > 0f)
                return;

            FinishReload();
        }

        public bool TryConsumeRound()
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

            if (wallet == null)
                wallet = GetComponentInParent<AmmoWallet>();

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
    }
}