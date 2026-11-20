using System.Collections.Generic;
using UnityEngine;

namespace _Project.Scripts.Combat.Weapons.Data
{
    [CreateAssetMenu(menuName = "Combat/Weapons/Ammo Type", fileName = "New AmmoType")]
    public class AmmoType : ScriptableObject
    {
        public string displayName;
        public List<AmmoVariant> variants = new List<AmmoVariant>();
    }
}
