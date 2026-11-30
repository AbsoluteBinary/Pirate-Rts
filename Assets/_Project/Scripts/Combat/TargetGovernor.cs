using System;
using System.Collections.Generic;
using _Project.Scripts.Fleet;
using _Project.Scripts.Fleet.Targets;
using UnityEngine;

namespace _Project.Scripts.Combat
{
    public enum BuildingCategory
    {
        A,
        B,
        C
    }

    public class TargetGovernor : MonoBehaviour
    {
        private const float WallsHealth = 200f;
        private const float WallsRepair = 600f;
        private const float TurretHealth = 800f;
        private const float TurretRepair = 900f;
        private const float StoreHealth = 600f;
        private const float StoreRepair = 720f;

        [SerializeField] private CombatTargetContext context;
        [SerializeField] private List<Health> walls = new();
        [SerializeField] private List<Health> turrets = new();
        [SerializeField] private List<Health> stores = new();

        private bool _applying;
        private bool _battleEnded;
        private bool _damagedWalls;
        private bool _damagedTurrets;
        private bool _damagedStores;

        public event Action BattleEnded;

        private void Awake()
        {
            if (context == null)
                context = FindAnyObjectByType<CombatTargetContext>();
        }

        private void OnEnable()
        {
            TargetHold hold = CurrentHold();
            _applying = true;
            ApplyList(walls, WallsHealth, RepairLeft(hold, BuildingCategory.A));
            ApplyList(turrets, TurretHealth, RepairLeft(hold, BuildingCategory.B));
            ApplyList(stores, StoreHealth, RepairLeft(hold, BuildingCategory.C));
            _applying = false;

            Listen(walls, OnWallDamaged, OnWallDied, true);
            Listen(turrets, OnTurretDamaged, OnTurretDied, true);
            Listen(stores, OnStoreDamaged, OnStoreDied, true);
        }

        private void OnDisable()
        {
            Listen(walls, OnWallDamaged, OnWallDied, false);
            Listen(turrets, OnTurretDamaged, OnTurretDied, false);
            Listen(stores, OnStoreDamaged, OnStoreDied, false);
            HandOff();
        }

        private void ApplyList(List<Health> list, float maxHealth, float repairLeft)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null)
                    continue;

                if (repairLeft > 0f)
                    health.Apply(maxHealth, 0f);
                else
                    health.Apply(maxHealth, maxHealth);
            }
        }

        private void Listen(List<Health> list, UnityEngine.Events.UnityAction<float> damaged, UnityEngine.Events.UnityAction died, bool add)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null)
                    continue;

                if (add)
                {
                    health.OnHealthChanged.AddListener(damaged);
                    health.OnDeath.AddListener(died);
                }
                else
                {
                    health.OnHealthChanged.RemoveListener(damaged);
                    health.OnDeath.RemoveListener(died);
                }
            }
        }

        private void OnWallDamaged(float current) => Mark(BuildingCategory.A, current, WallsHealth);
        private void OnTurretDamaged(float current) => Mark(BuildingCategory.B, current, TurretHealth);
        private void OnStoreDamaged(float current) => Mark(BuildingCategory.C, current, StoreHealth);

        private void OnWallDied() => Died();
        private void OnTurretDied() => Died();
        private void OnStoreDied() => Died();

        private void Mark(BuildingCategory category, float current, float maxHealth)
        {
            if (_applying || current >= maxHealth)
                return;

            if (category == BuildingCategory.A)
                _damagedWalls = true;
            else if (category == BuildingCategory.B)
                _damagedTurrets = true;
            else
                _damagedStores = true;

            if (FleetGovernor.Instance != null && !string.IsNullOrEmpty(PendingBattle.TargetId))
                FleetGovernor.Instance.NoteHoldDamaged(PendingBattle.TargetId);
        }

        private void Died()
        {
            if (_applying || _battleEnded || !AllDead())
                return;

            _battleEnded = true;
            BattleEnded?.Invoke();
            Debug.Log("[TargetGovernor] Battle ended. All buildings destroyed.", this);
        }

        private bool AllDead()
        {
            int count = 0;
            if (!ListDead(walls, ref count))
                return false;
            if (!ListDead(turrets, ref count))
                return false;
            if (!ListDead(stores, ref count))
                return false;
            return count > 0;
        }

        private static bool ListDead(List<Health> list, ref int count)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null)
                    continue;

                count++;
                if (!health.IsDead)
                    return false;
            }

            return true;
        }

        private void HandOff()
        {
            if (FleetGovernor.Instance == null || string.IsNullOrEmpty(PendingBattle.TargetId))
                return;

            string id = PendingBattle.TargetId;
            CurrentHold();

            if (_damagedWalls)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.A, WallsRepair);
            if (_damagedTurrets)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.B, TurretRepair);
            if (_damagedStores)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.C, StoreRepair);
        }

        private TargetHold CurrentHold()
        {
            if (FleetGovernor.Instance == null || context == null || context.Definition == null)
                return null;

            return FleetGovernor.Instance.GetHold(context.Definition);
        }

        private static float RepairLeft(TargetHold hold, BuildingCategory category)
        {
            if (hold == null)
                return 0f;

            if (category == BuildingCategory.A)
                return hold.repairRemainingA;
            if (category == BuildingCategory.B)
                return hold.repairRemainingB;
            return hold.repairRemainingC;
        }
    }
}