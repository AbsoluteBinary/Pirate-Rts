using UnityEngine;

namespace _Project.Scripts.Combat
{
    public enum ShipSide
    {
        Friend,
        Foe
    }
    
    public enum PriorityTargetType
    {
        
        Turret,
        Ship,
        ResourceStorage,
        Factory,
        GeneralBuilding,
        Wall
        //None
    }
    
    

    public class ShipID : MonoBehaviour
    {
        [SerializeField] private ShipSide side = ShipSide.Foe;
        [SerializeField] private PriorityTargetType priorityTargetType = PriorityTargetType.Turret;

        // The side this ship is on. Read only so other scripts can check it without changing it.
        // side is the private field that holds the value (Friend or Foe).
        // Side is the public name other scripts use to read it.
        public ShipSide Side => side;
        // The priority target type this ship is. Read only so other scripts can check it without changing it.
        public PriorityTargetType PriorityTargetType => priorityTargetType;
        
        
        public bool IsFriend => side == ShipSide.Friend;
        public bool IsFoe => side == ShipSide.Foe;
    }
}