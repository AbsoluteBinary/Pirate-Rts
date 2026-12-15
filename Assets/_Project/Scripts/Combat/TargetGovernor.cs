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

        private bool _hasSnapshot;
        private float _wallTime;
        private float _turretTime;
        private float _storeTime;
        private string _targetId;
        private List<string> _destroyedIds = new List<string>();
        private readonly List<GameObject> _hiddenDestroyed = new List<GameObject>();
        private float _repairB;

        public event Action BattleEnded;

        private void Awake()
        {
            if (context == null)
                context = FindAnyObjectByType<CombatTargetContext>();
        }

        private void OnEnable()
        {
            TargetHold hold = CurrentHold();
            _hasSnapshot = false;
            _targetId = PendingBattle.TargetId;
            _applying = true;
            ApplyList(walls, WallsHealth, RepairLeft(hold, BuildingCategory.A));
            ApplyList(turrets, TurretHealth, RepairLeft(hold, BuildingCategory.B));
            ApplyList(stores, StoreHealth, RepairLeft(hold, BuildingCategory.C));
            _applying = false;

            HideDestroyed();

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

        // Counts down the saved turret repair (B). When it runs out, the buildings that were
        // switched off on load come back on, at the full health ApplyList gave them. Never writes the file.
        private void Update()
        {
            if (_hiddenDestroyed.Count == 0 || _repairB <= 0f)
                return;

            _repairB -= Time.deltaTime;
            if (_repairB > 0f)
                return;

            _repairB = 0f;
            for (int i = 0; i < _hiddenDestroyed.Count; i++)
            {
                if (_hiddenDestroyed[i] != null)
                    _hiddenDestroyed[i].SetActive(true);
            }

            _hiddenDestroyed.Clear();
        }

        private void HideDestroyed()
        {
            _hiddenDestroyed.Clear();
            _repairB = 0f;

            string id = !string.IsNullOrEmpty(PendingBattle.TargetId) ? PendingBattle.TargetId : _targetId;
            if (!TargetStatusFile.TryGet(id, out float a, out float b, out float c, out List<string> destroyed))
                return;

            if (b > 0f)
            {
                HideFrom(walls, destroyed);
                HideFrom(turrets, destroyed);
                HideFrom(stores, destroyed);
                _repairB = b;
            }

            Debug.Log($"[TargetGovernor] hiding {_hiddenDestroyed.Count} destroyed");
        }

        private void HideFrom(List<Health> list, List<string> destroyed)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null || !destroyed.Contains(StableId(health.transform)))
                    continue;

                health.gameObject.SetActive(false);
                _hiddenDestroyed.Add(health.gameObject);
            }
        }

        private List<string> CollectDestroyed()
        {
            var ids = new List<string>();
            AddDestroyed(walls, ids);
            AddDestroyed(turrets, ids);
            AddDestroyed(stores, ids);

            // Still switched off from an earlier visit: keep them in the saved list.
            for (int i = 0; i < _hiddenDestroyed.Count; i++)
            {
                GameObject go = _hiddenDestroyed[i];
                if (go == null || go.activeSelf)
                    continue;

                string hiddenId = StableId(go.transform);
                if (!ids.Contains(hiddenId))
                    ids.Add(hiddenId);
            }

            return ids;
        }

        private static void AddDestroyed(List<Health> list, List<string> ids)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null)
                    continue;

                // CurrentHealth catches the killing blow, which fires OnHealthChanged before IsDead is set.
                if (health.IsDead || health.CurrentHealth <= 0f)
                    ids.Add(StableId(health.transform));
            }
        }

        // Scene path with sibling indexes, e.g. "Combat Layout[0]/Turrets[2]/Turret[1]".
        // Names alone repeat (three "Turret" objects), so the index keeps each id unique.
        private static string StableId(Transform t)
        {
            var parts = new List<string>();
            for (Transform current = t; current != null; current = current.parent)
                parts.Insert(0, $"{current.name}[{current.GetSiblingIndex()}]");
            return string.Join("/", parts);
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
            if (_applying)
                return;

            Snapshot();

            if (current >= maxHealth)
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
            Snapshot();
            HandOff();
            BattleEnded?.Invoke();
            Debug.Log("[TargetGovernor] Battle ended. Repair started from remaining health.", this);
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
            // PendingBattle.TargetId is cleared by the map scene before the combat scene unloads,
            // so fall back to the id captured while the battle was live.
            string id = !string.IsNullOrEmpty(PendingBattle.TargetId) ? PendingBattle.TargetId : _targetId;

            // Use the times captured while the buildings were alive. At scene unload the
            // Health objects can already be destroyed, so only read the lists if nothing was captured.
            if (!_hasSnapshot)
                Snapshot();

            float wallTime = _wallTime;
            float turretTime = _turretTime;
            float storeTime = _storeTime;

            Debug.Log($"[HandOff] id='{id}' A={wallTime:0.0} B={turretTime:0.0} C={storeTime:0.0}");

            if (FleetGovernor.Instance == null || string.IsNullOrEmpty(id))
            {
                Debug.LogWarning($"[HandOff] Skipped. governor={FleetGovernor.Instance != null} pendingId='{PendingBattle.TargetId}' cachedId='{_targetId}'");
                return;
            }

            if (wallTime > 0f)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.A, wallTime);
            if (turretTime > 0f)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.B, turretTime);
            if (storeTime > 0f)
                FleetGovernor.Instance.BeginCategoryRepair(id, BuildingCategory.C, storeTime);
            
            TargetStatusFile.Write(id, wallTime, turretTime, storeTime, _destroyedIds);
        }

        private void Snapshot()
        {
            if (!string.IsNullOrEmpty(PendingBattle.TargetId))
                _targetId = PendingBattle.TargetId;

            CurrentHold();
            _wallTime = RepairFor(walls, WallsHealth, WallsRepair);
            _turretTime = RepairFor(turrets, TurretHealth, TurretRepair);
            _storeTime = RepairFor(stores, StoreHealth, StoreRepair);
            _destroyedIds = CollectDestroyed();
            _hasSnapshot = true;
        }

        private float RepairFor(List<Health> list, float maxEach, float fullDuration)
        {
            float max = 0f;
            float current = 0f;

            for (int i = 0; i < list.Count; i++)
            {
                Health health = list[i];
                if (health == null)
                    continue;

                max += maxEach;
                current += Mathf.Clamp(health.CurrentHealth, 0f, maxEach);
            }

            if (max <= 0f || current >= max)
                return 0f;

            return fullDuration * (1f - current / max);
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