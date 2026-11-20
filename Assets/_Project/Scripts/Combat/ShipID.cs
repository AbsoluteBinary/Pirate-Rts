using UnityEngine;

namespace _Project.Scripts.Combat
{
    public enum ShipSide
    {
        Friend,
        Foe
    }

    public class ShipID : MonoBehaviour
    {
        [SerializeField] private ShipSide side = ShipSide.Foe;

        public ShipSide Side => side;

        public bool IsFriend => side == ShipSide.Friend;
        public bool IsFoe => side == ShipSide.Foe;
    }
}