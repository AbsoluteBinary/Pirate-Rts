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

            // Opposite side only. A friend looks for a foe, a foe looks for a friend.
            // This stops ships on the same side from targeting each other.
            ShipSide wanted = self.IsFriend ? ShipSide.Foe : ShipSide.Friend;
            Vector3 origin = mount.transform.position;
            float range = mount.Weapon.range;
            float rangeSq = range * range;

            Collider[] hits = Physics.OverlapSphere(origin, range, ~0, QueryTriggerInteraction.Collide);

            Transform best = null;
            int bestPriority = int.MaxValue;
            float bestSq = rangeSq;

            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null)
                    continue;

                if (hit.transform.IsChildOf(mount.transform.root))
                    continue;

                Health health = hit.GetComponentInParent<Health>();
                if (health == null || health.IsDead)
                    continue;

                ShipID other = health.GetComponent<ShipID>();
                if (other == null)
                    other = health.GetComponentInParent<ShipID>();
                if (other == null || other.Side != wanted)
                    continue;

                if (!mount.Weapon.canTargetWalls && other.PriorityTargetType == PriorityTargetType.Wall)
                    continue;

                // First in the enum is the highest priority. A smaller value wins.
                int priority = (int)other.PriorityTargetType;
                float sq = (health.transform.position - origin).sqrMagnitude;
                if (sq > rangeSq)
                    continue;

                bool betterPriority = priority < bestPriority;
                bool sameAndNearer = priority == bestPriority && sq < bestSq;
                if (!betterPriority && !sameAndNearer)
                    continue;

                bestPriority = priority;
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