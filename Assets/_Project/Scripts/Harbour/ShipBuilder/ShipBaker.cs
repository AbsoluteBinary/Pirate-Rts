#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using _Project.Scripts.Harbour.ShipBuilder;
using _Project.Scripts.Harbour.Modules;

namespace _Project.Scripts.Editor
{
#if UNITY_EDITOR
    public static class ShipBaker
    {
        private const string BuiltFolder = "Assets/_Project/Ships/Built/Player";

        public static string Bake(ShipLoadout loadout, string shipName, string saveId)
        {
            if (loadout?.hull == null || loadout.hull.combatPrefab == null)
            {
                Debug.LogError("[ShipBaker] Missing hull or combatPrefab.");
                return null;
            }

            var hull = loadout.hull;
            var hullInstance = (GameObject)PrefabUtility.InstantiatePrefab(hull.combatPrefab);
            hullInstance.name = shipName;

            int attached = 0;
            foreach (var eq in loadout.equippedSlots)
            {
                if (eq?.module == null) continue;

                if (eq.module is not WeaponData weapon)
                    continue; // armour/engine/component: no visual yet

                if (weapon.weaponPrefab == null)
                {
                    Debug.LogWarning($"[ShipBaker] '{weapon.name}' has no weaponPrefab assigned (slot {eq.slotId}).");
                    continue;
                }

                int hardpointIndex = WeaponSlotIndex(hull, eq.slotId);
                if (hardpointIndex < 0)
                {
                    Debug.LogWarning($"[ShipBaker] Slot {eq.slotId} is not a weapon slot on {hull.hullName}.");
                    continue;
                }

                var hardpoint = FindHardpoint(hullInstance.transform, hardpointIndex);
                if (hardpoint == null)
                {
                    Debug.LogWarning($"[ShipBaker] Hardpoint Weapon_HardPoint_{hardpointIndex} not found on {hull.combatPrefab.name} (slot {eq.slotId}).");
                    continue;
                }

                for (int c = hardpoint.childCount - 1; c >= 0; c--)
                    Object.DestroyImmediate(hardpoint.GetChild(c).gameObject);

                var weaponInstance = (GameObject)PrefabUtility.InstantiatePrefab(weapon.weaponPrefab);
                weaponInstance.transform.SetParent(hardpoint, false);
                weaponInstance.transform.localPosition = Vector3.zero;
                weaponInstance.transform.localRotation = Quaternion.identity;
                weaponInstance.name = $"Weapon_{hardpointIndex}_{weapon.name}";
                attached++;
            }

            if (!Directory.Exists(BuiltFolder))
                Directory.CreateDirectory(BuiltFolder);

            string path = $"{BuiltFolder}/{shipName}_{saveId}.prefab";

            string sourcePath = AssetDatabase.GetAssetPath(hull.combatPrefab).Replace('\\', '/');
            string outputPath = path.Replace('\\', '/');
            if (outputPath == sourcePath || !outputPath.StartsWith(BuiltFolder + "/"))
            {
                Debug.LogError($"[ShipBaker] Refusing to save '{outputPath}'. Output must be under {BuiltFolder}/ and must not be the source hull '{sourcePath}'.");
                Object.DestroyImmediate(hullInstance);
                return null;
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(hullInstance, path);

            Object.DestroyImmediate(hullInstance);

            if (saved == null)
            {
                Debug.LogError($"[ShipBaker] SaveAsPrefabAsset failed for '{shipName}' → {path}");
                return null;
            }

            Debug.Log($"[ShipBaker] Baked '{shipName}' → {path} | weapons attached={attached}");
            return path;
        }

        // 0-based position of slotId among the hull's Weapon slots, in moduleSlots order.
        private static int WeaponSlotIndex(HullData hull, string slotId)
        {
            if (hull?.moduleSlots == null) return -1;
            int i = 0;
            foreach (var s in hull.moduleSlots)
            {
                if (s == null || s.acceptedType != ModuleType.Weapon) continue;
                if (s.slotId == slotId) return i;
                i++;
            }
            return -1;
        }

        private static Transform FindHardpoint(Transform root, int index)
        {
            string name = $"Weapon_HardPoint_{index}";
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }
    }
    #endif
}
#endif