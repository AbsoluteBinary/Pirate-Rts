using System.Collections.Generic;
using _Project.Scripts.Combat;
using _Project.Scripts.Combat.Ship;
using _Project.Scripts.Harbour.ShipBuilder.Data;
using _Project.Scripts.Persistence.TempSave;
using _Project.Scripts.PlayerShip_Movement.Combat;
using UnityEngine;

namespace _Project.Scripts.Fleet
{
    public class FleetManager : MonoBehaviour
    {
        public static FleetManager Instance { get; private set; }
        

        [Header("Spawn Settings")]
        public Transform fleetSpawnPoint;

        [Header("Runtime Ships")]
        public List<PlayerCombatMovementController> activeShips = new List<PlayerCombatMovementController>();
        public PlayerCombatMovementController flagship;

        [Header("Move")]
        public bool formationMove = true;

        public readonly List<PlayerCombatMovementController> selectedShips = new List<PlayerCombatMovementController>();

        // === NEW: Event for HUD refresh ===
        public event System.Action OnFleetChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            flagship = null;
            LogPendingFleet();
            SpawnFleetFromData();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
        
        private void AssignFlagshipFromFile()
        {
            ActiveFleets.Load();
            ActiveFleetRecord fleet = null;
            if (ActiveFleets.Current?.fleets != null)
            {
                foreach (var candidate in ActiveFleets.Current.fleets)
                {
                    if (candidate != null && candidate.sceneName == ActiveFleets.CombatScene)
                        fleet = candidate;
                }
            }

            if (fleet == null || string.IsNullOrEmpty(fleet.flagshipShipId))
            {
                Debug.LogWarning("[Fleet] No flagship id on the active fleet file.");
                return;
            }

            foreach (var ship in activeShips)
            {
                if (ship == null) continue;
                var combat = ship.GetComponent<CombatShip>();
                if (combat?.Blueprint == null || combat.Blueprint.saveId != fleet.flagshipShipId)
                    continue;

                flagship = ship;
                ship.enabled = true;
                Debug.Log($"<color=lime>[Fleet] Flagship from file '{combat.Blueprint.shipName}'</color>");
                return;
            }

            Debug.LogWarning("[Fleet] Flagship id was on file, but that ship was not spawned.");
        }
        
        
        private void LogPendingFleet()
        {
            Debug.Log($"<color=cyan>[Fleet] Pending flagship slot {PendingLaunch.FlagShipIndex}</color>");
            
            if (PendingBattle.Active)
                Debug.Log($"<color=orange>[Battle] Engaging {PendingBattle.TargetId}</color>");

            for (int i = 0; i < PendingLaunch.Size; i++)
            {
                var ship = PendingLaunch.Ships[i];
                string name = ship != null ? ship.shipName : "(empty)";
                string mark = i == PendingLaunch.FlagShipIndex ? "  FLAG" : "";
                Debug.Log($"[Fleet] Slot {i}: {name}{mark}");
            }
        }

        // Trigger this whenever fleet changes
        private void NotifyFleetChanged()
        {
            OnFleetChanged?.Invoke();
        }

        public void RegisterShip(PlayerCombatMovementController ship, bool isFlagship = false)
        {
            if (ship == null) return;
            activeShips.Add(ship);

            if (isFlagship)
                flagship = ship;

            NotifyFleetChanged();
        }
    
        public void SpawnFleetFromData()
        {
            if (fleetSpawnPoint == null)
            {
                var spawnObj = GameObject.Find("Fleet Spawn Point");
                if (spawnObj != null) fleetSpawnPoint = spawnObj.transform;
            }

            if (fleetSpawnPoint == null)
            {
                Debug.LogWarning("[Fleet] No spawn point on FleetManager.");
                return;
            }

            foreach (var ship in activeShips)
                if (ship != null) Destroy(ship.gameObject);
            activeShips.Clear();

            bool launched = PendingLaunch.Ships[PendingLaunch.FlagShipIndex] != null;
            if (launched)
            {
                for (int i = 0; i < PendingLaunch.Size; i++)
                    SpawnOne(PendingLaunch.Ships[i], i, i == PendingLaunch.FlagShipIndex, PendingLaunch.FlagShipIndex);
                SelectAll();
                return;
            }
        }

        private void SpawnOne(ShipBlueprint bp, int index, bool isFlagship, int flagshipIndex)
        {
            if (bp == null) return;

            // Baked prefab (hull + weapons) when the save has one; otherwise the hull combatPrefab.
            var prefab = BakedShipPrefab.Resolve(bp.saveId, bp.shipPrefab);

            if (prefab == null)
            {
                Debug.LogWarning($"[Fleet] '{bp.shipName}' has no combat prefab. Assign it on the hull.");
                return;
            }

            // Ships face -X, so "behind" the flagship is +X. Flagship sits exactly on the spawn point.
            Vector3 spawnPos = fleetSpawnPoint.position + FormationOffset(index, flagshipIndex, PendingLaunch.Size);
            Quaternion spawnRot = Quaternion.LookRotation(Vector3.left);

            GameObject shipObj = Instantiate(prefab, spawnPos, spawnRot);
            shipObj.name = bp.shipName;
            shipObj.SetActive(true);

            var combatShip = GetOrAdd<CombatShip>(shipObj);
            var movement = GetOrAdd<PlayerCombatMovementController>(shipObj);
            var health = GetOrAdd<Health>(shipObj);
            var shipVFX = GetOrAdd<ShipVFX>(shipObj);

            combatShip.Initialize(bp);

            shipObj.SetActive(true);
            movement.Claim(shipObj.transform);
            health.enabled = true;
            shipVFX.enabled = true;

            var body = GetOrAdd<Rigidbody>(shipObj);
            body.isKinematic = true;
            body.useGravity = false;

            var hitBox = GetOrAdd<Collider, BoxCollider>(shipObj);
            hitBox.enabled = true;
            hitBox.isTrigger = true;

            FleetGovernor.Instance?.ApplyHealth(health, bp);
            FleetGovernor.Instance?.AttachCombatBody(movement, isFlagship);
            RegisterShip(movement, isFlagship);

            Debug.Log($"[FleetManager] Spawned {bp.shipName} | prefab={prefab.name} | flagship={isFlagship} | VFX={shipVFX != null}");
        }

        // Inverted V behind the flagship. Forward is -X, behind is +X, sides are +/-Z.
        private Vector3 FormationOffset(int slot, int flagshipIndex, int count)
        {
            if (slot == flagshipIndex) return Vector3.zero;

            const float spacing = 2f;

            // Wing index = place among the non-flagship slots, in ascending slot order.
            int wing = 0;
            for (int i = 0; i < slot; i++)
                if (i != flagshipIndex) wing++;

            switch (count)
            {
                case 2:
                    if (wing == 0) return new Vector3(spacing, 0f, spacing);
                    break;
                case 3:
                    if (wing == 0) return new Vector3(spacing, 0f, -spacing);
                    if (wing == 1) return new Vector3(spacing, 0f, spacing);
                    break;
                case 4:
                    if (wing == 0) return new Vector3(spacing, 0f, -spacing);
                    if (wing == 1) return new Vector3(spacing, 0f, spacing);
                    if (wing == 2) return new Vector3(spacing * 2f, 0f, spacing);
                    break;
                case 5:
                    if (wing == 0) return new Vector3(spacing, 0f, -spacing);
                    if (wing == 1) return new Vector3(spacing, 0f, spacing);
                    if (wing == 2) return new Vector3(spacing * 2f, 0f, -spacing * 2f);
                    if (wing == 3) return new Vector3(spacing * 2f, 0f, spacing * 2f);
                    break;
            }

            return Vector3.zero;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent(out T found) ? found : go.AddComponent<T>();
        }

        private static T GetOrAdd<T, TAdd>(GameObject go) where T : Component where TAdd : T
        {
            return go.TryGetComponent(out T found) ? found : go.AddComponent<TAdd>();
        }

        public void MoveFleetToLocation(Vector3 worldPosition)
        {
            if (FleetGovernor.Instance != null)
            {
                FleetGovernor.Instance.OrderMove(worldPosition);
                return;
            }
        }

        public void SelectSingle(PlayerCombatMovementController ship)
        {
            selectedShips.Clear();
            if (ship != null) selectedShips.Add(ship);
            NotifyFleetChanged();
        }

        public void SelectOnly(PlayerCombatMovementController ship)
        {
            selectedShips.Clear();
            if (ship != null) selectedShips.Add(ship);
            NotifyFleetChanged();
        }

        public void AddToSelection(PlayerCombatMovementController ship)
        {
            if (ship != null && !selectedShips.Contains(ship))
                selectedShips.Add(ship);
            NotifyFleetChanged();
        }

        public void SelectAll()
        {
            selectedShips.Clear();
            selectedShips.AddRange(activeShips);
            NotifyFleetChanged();
        }

        public bool IsSelected(PlayerCombatMovementController ship)
        {
            return ship != null && selectedShips.Contains(ship);
        }

        // Lead goes to the point; the other selected ships take the inverted V behind it,
        // turned so "behind" is opposite the move direction.
        public void MoveSelected(Vector3 worldPosition)
        {
            // Lead: the flagship if it is selected, else the first selected ship.
            PlayerCombatMovementController lead = null;
            if (IsLive(flagship) && selectedShips.Contains(flagship))
                lead = flagship;
            else
            {
                foreach (var ship in selectedShips)
                {
                    if (!IsLive(ship)) continue;
                    lead = ship;
                    break;
                }
            }

            if (lead == null)
                return;

            // Stack move: every live selected ship goes to the same point.
            if (!formationMove)
            {
                foreach (var ship in selectedShips)
                {
                    if (!IsLive(ship)) continue;
                    ship.enabled = true;
                    ship.MoveToLocation(worldPosition);
                }
                return;
            }

            Vector3 direction = worldPosition - lead.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
            {
                direction = lead.transform.forward;
                direction.y = 0f;
            }
            if (direction.sqrMagnitude < 0.0001f)
                direction = Vector3.left;
            direction.Normalize();

            // Wing ships: every selected live ship except the lead, in activeShips order.
            var wings = new List<PlayerCombatMovementController>();
            foreach (var ship in activeShips)
            {
                if (ship == lead || !IsLive(ship) || !selectedShips.Contains(ship))
                    continue;
                wings.Add(ship);
            }

            lead.enabled = true;
            lead.MoveToLocation(worldPosition);

            int count = wings.Count + 1;
            for (int w = 0; w < wings.Count; w++)
            {
                // Slot w + 1 with flagshipIndex 0 gives wing index w in FormationOffset.
                Vector3 offset = FormationOffset(w + 1, 0, count);
                Vector3 target = worldPosition + RotateFormationOffset(offset, direction);

                wings[w].enabled = true;
                wings[w].MoveToLocation(target);
            }
        }

        // FormationOffset is built for facing -X (+X behind, +Z side). Turn it to face 'direction'.
        private static Vector3 RotateFormationOffset(Vector3 offset, Vector3 direction)
        {
            Vector3 behind = -direction;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            return behind * offset.x + side * offset.z;
        }

        private static bool IsLive(PlayerCombatMovementController ship)
        {
            return ship != null && ship.gameObject.activeInHierarchy;
        }
    }
}