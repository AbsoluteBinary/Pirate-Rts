using _Project.Scripts.Combat.Weapons.Data;
using UnityEngine;

namespace _Project.Scripts.Combat.Turrets
{
    [CreateAssetMenu(menuName = "Combat/Weapons/Turret Weapon Data", fileName = "New TurretWeaponData")]
    public class TurretWeaponData : ScriptableObject
    {
        public string displayName;
        public float fireRate = 2f;
        public float baseDamage = 35f;
        public float erosionDamage;
        public float range = 45f;
        public float bulletSpeed = 40f;
        public float spread;
        public float rotationSpeed = 40f;
        public AmmoType acceptedAmmoType;
        public int magazineCapacity = 12;
        public float reloadTime = 3f;
    }
}