using UnityEngine;
using _Project.Scripts.Combat;

namespace _Project.Scripts.Combat.Weapons
{
    public interface ITargetingProvider
    {
        Transform GetTarget(WeaponMount mount);
    }

    public class NearestOppositeTargeting : MonoBehaviour, ITargetingProvider
    {
        public Transform GetTarget(WeaponMount mount)
        {
            if (mount == null || mount.Weapon == null)
                return null;

            ShipID self = mount.GetComponentInParent<ShipID>();
            if (self == null)
                return null;

            ShipSide wanted = self.IsFriend ? ShipSide.Foe : ShipSide.Friend;
            Vector3 origin = mount.transform.position;
            float range = mount.Weapon.range;
            float rangeSq = range * range;

            Collider[] hits = Physics.OverlapSphere(origin, range, ~0, QueryTriggerInteraction.Collide);

            Transform best = null;
            float bestSq = rangeSq;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null)
                    continue;

                if (hit.transform.IsChildOf(mount.transform.root))
                    continue;

                Health health = hit.GetComponentInParent<Health>();
                if (health == null)
                    continue;
                if (health.IsDead)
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
        
        [ContextMenu("Debug Find Target")]
        private void DebugFindTarget()
        {
            WeaponMount mount = GetComponent<WeaponMount>();
            if (mount == null)
                mount = GetComponentInParent<WeaponMount>();

            Transform target = GetTarget(mount);
            if (target == null)
                Debug.Log("[Targeting] No opposite ship in range.", this);
            else
                Debug.Log($"[Targeting] Target is '{target.name}'.", this);
        }
    }
}