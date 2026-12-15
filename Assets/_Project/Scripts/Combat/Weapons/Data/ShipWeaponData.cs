using UnityEngine;

namespace _Project.Scripts.Combat.Weapons.Data
{
    [CreateAssetMenu(menuName = "Combat/Weapons/Ship Weapon Data", fileName = "New ShipWeaponData")]
    public class ShipWeaponData : ScriptableObject
    {
        public float fireRate;
        public float baseDamage;
        public float range;
        public float bulletSpeed;
        public float spread;
        public float rotationSpeed;
        public AmmoType acceptedAmmoType;
        public int magazineCapacity;
        public float reloadTime;
        public float erosionDamage;
        public bool canTargetWalls;
    }
}
