using UnityEngine;

namespace _Project.Scripts.Persistence.TempSave
{
    /// <summary>
    /// Picks the prefab to spawn for a saved ship: the baked prefab (ShipBuildRecord.bakedPrefabPath)
    /// when it exists, otherwise the given fallback (normally hull.combatPrefab via blueprint.shipPrefab).
    /// Baked prefabs are loaded by asset path, so this only works in the Editor for now.
    /// </summary>
    public static class BakedShipPrefab
    {
        public static GameObject Resolve(string saveId, GameObject fallback)
        {
#if UNITY_EDITOR
            if (string.IsNullOrEmpty(saveId))
                return fallback;

            var store = new JsonShipSaveStore();
            if (!store.TryRead(out var data) || data?.ships == null)
                return fallback;

            // Prefer any record for this id that has a baked path (older saves may hold duplicates).
            foreach (var record in data.ships)
            {
                if (record == null || record.id != saveId || string.IsNullOrEmpty(record.bakedPrefabPath))
                    continue;

                var baked = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(record.bakedPrefabPath);
                if (baked != null)
                    return baked;
            }
#endif
            return fallback;
        }
    }
}
