using _Project.Scripts.Combat.Data;
using UnityEngine;

namespace _Project.Scripts.Combat.Weapons.Data
{
    [CreateAssetMenu(menuName = "Combat/Weapons/Ammo Variant", fileName = "New AmmoVariant")]
    public class AmmoVariant : ScriptableObject
    {
        public string displayName;
        public AmmoType baseType;
        public float damageMultiplier = 1f;
        public float erosionDamage;
        public float penetration;
        public GameObject bulletPrefab;
        public VFXProfile vfxProfile;
    }
}
