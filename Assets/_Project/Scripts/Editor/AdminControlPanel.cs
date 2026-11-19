#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using _Project.Scripts.Fleet;
using _Project.Scripts.Harbour.Data.HUDData;
using _Project.Scripts.Harbour.ShipBuilder;
using _Project.Scripts.Harbour.ShipBuilder.Data;
using _Project.Scripts.Persistence.TempSave;
using UnityEditor;
using UnityEngine;

namespace _Project.Scripts.Editor
{
    /// <summary>
    /// Editor-only admin tools: wipe the temp save files and refresh inventories / open dock panels.
    /// Uses the stores' own public FilePath + Write so the JSON format matches exactly.
    /// </summary>
    public class AdminControlPanel : EditorWindow
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private bool _alsoClearActiveFleets = true;
        private Vector2 _scroll;

        [MenuItem("Tools/Admin Control Panel")]
        public static void Open()
        {
            var window = GetWindow<AdminControlPanel>("Admin Control Panel");
            window.minSize = new Vector2(380, 320);
            window.Show();
        }

        private void OnGUI()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.LabelField("Admin Control Panel", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            EditorGUILayout.LabelField("Save folder", EditorStyles.miniBoldLabel);
            EditorGUILayout.SelectableLabel(Application.persistentDataPath, EditorStyles.textField,
                GUILayout.Height(EditorGUIUtility.singleLineHeight));
            if (GUILayout.Button("Open Save Folder"))
                EditorUtility.RevealInFinder(Application.persistentDataPath);

            EditorGUILayout.Space(6);
            DrawFileInfo("Ships", new JsonShipSaveStore().FilePath);
            DrawFileInfo("Fleets", new JsonFleetSaveStore().FilePath);
            DrawFileInfo("Active Fleets", new JsonActiveFleetSaveStore().FilePath);

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(
                Application.isPlaying
                    ? "Play Mode: inventories and open dock panels are refreshed live."
                    : "Edit Mode: only the files are changed. Runtime inventories fill on Play.",
                MessageType.Info);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

            if (GUILayout.Button("Clear All Ships", GUILayout.Height(30)))
                ClearAllShips();

            EditorGUILayout.Space(4);
            if (GUILayout.Button("Clear All Fleets", GUILayout.Height(30)))
                ClearAllFleets();
            _alsoClearActiveFleets = EditorGUILayout.ToggleLeft(
                "Also clear launched fleets (ActiveFleets.json)", _alsoClearActiveFleets);

            EditorGUILayout.Space(4);
            if (GUILayout.Button("Refresh UI", GUILayout.Height(30)))
                RefreshUI();

            EditorGUILayout.EndScrollView();
        }

        private static void DrawFileInfo(string label, string path)
        {
            string info = File.Exists(path)
                ? $"{Path.GetFileName(path)}  —  {new FileInfo(path).Length:N0} bytes"
                : $"{Path.GetFileName(path)}  —  (missing)";
            EditorGUILayout.LabelField(label, info);
        }

        // ---------------------------------------------------------------- Ships

        private void ClearAllShips()
        {
            var store = new JsonShipSaveStore();
            if (!EditorUtility.DisplayDialog("Clear All Ships",
                    $"Overwrite {Path.GetFileName(store.FilePath)} with an empty ship list?\n\n{store.FilePath}\n\nThis cannot be undone.",
                    "Clear Ships", "Cancel"))
                return;

            store.Write(new ShipInventorySaveData());

            // Runtime list only (ships is filled from save in Play Mode); no SetDirty, nothing persists to the asset.
            foreach (var yard in FindAssets<BuiltShipInventory>())
                yard.ClearRuntime();

            Debug.Log($"<color=orange>[Admin] Cleared all ships → {store.FilePath}</color>");
            RefreshUI();
        }

        // ---------------------------------------------------------------- Fleets

        private void ClearAllFleets()
        {
            var store = new JsonFleetSaveStore();
            var activeStore = new JsonActiveFleetSaveStore();
            string msg = $"Overwrite {Path.GetFileName(store.FilePath)} with an empty fleet list?\n\n{store.FilePath}";
            if (_alsoClearActiveFleets)
                msg += $"\n\nAlso clears launched fleets:\n{activeStore.FilePath}";
            msg += "\n\nThis cannot be undone.";

            if (!EditorUtility.DisplayDialog("Clear All Fleets", msg, "Clear Fleets", "Cancel"))
                return;

            store.Write(new FleetInventorySaveData());

            // Runtime list only; no SetDirty.
            foreach (var inventory in FindAssets<FleetInventory>())
                inventory.ClearRuntime();

            if (_alsoClearActiveFleets)
            {
                activeStore.Write(new ActiveFleetSaveData());
                ActiveFleets.Load(); // reload static state (fires ActiveFleets.Changed)
            }

            Debug.Log($"<color=orange>[Admin] Cleared all fleets → {store.FilePath}" +
                      (_alsoClearActiveFleets ? $" + {activeStore.FilePath}" : "") + "</color>");
            RefreshUI();
        }

        // ---------------------------------------------------------------- Refresh

        private void RefreshUI()
        {
            AssetDatabase.Refresh();

            if (!Application.isPlaying)
            {
                Debug.Log("<color=cyan>[Admin] Refresh (Edit Mode): files re-read on next Play.</color>");
                Repaint();
                return;
            }

            // Re-hydrate inventories from the (possibly empty) save files.
            var yards = FindAssets<BuiltShipInventory>();
            foreach (var yard in yards)
                yard.EnsureHydrated();

            var yardForFleets = yards.Count > 0 ? yards[0] : null;
            foreach (var inventory in FindAssets<FleetInventory>())
                inventory.EnsureHydrated(yardForFleets);

            ActiveFleets.Load();

            // Live dock panels (private refresh methods, called by name).
            var docks = Object.FindObjectsByType<DockHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var dock in docks)
                RefreshDock(dock);

            // Ship builder: close the saved-blueprint list overlay so it rebuilds from the new save next time.
            var builders = Object.FindObjectsByType<ShipBuilderHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var builder in builders)
                Invoke(builder, "CloseBlueprintListPanel");

            Debug.Log($"<color=cyan>[Admin] Refreshed UI | yards={yards.Count} docks={docks.Length} builders={builders.Length}</color>");
            Repaint();
        }

        private static void RefreshDock(DockHUD dock)
        {
            if (dock == null) return;

            // Close My Ships so it is rebuilt from the refreshed yard when reopened.
            Invoke(dock, "CloseMyShipsPanel");

            // If a dock slot still holds a ship that is no longer in the yard, empty the slots (UI only, no save).
            if (DockHasStaleSlots(dock))
                Invoke(dock, "ClearFleet");

            Invoke(dock, "RefreshFleetStorageList");
            Invoke(dock, "RefreshAllSlotButtons");
            Invoke(dock, "RefreshAllSlotHealthBars");
            Invoke(dock, "RefreshFlagshipHealth");
            Invoke(dock, "RefreshShipStatusLabels");
        }

        private static bool DockHasStaleSlots(DockHUD dock)
        {
            var slots = typeof(DockHUD).GetField("_slotShips", Private)?.GetValue(dock) as ShipBlueprint[];
            var yard = typeof(DockHUD).GetField("builtShipInventory", Private)?.GetValue(dock) as BuiltShipInventory;
            if (slots == null) return false;

            foreach (var slotShip in slots)
            {
                if (slotShip == null) continue;
                if (yard == null) return true;

                bool found = false;
                foreach (var ship in yard.ships)
                {
                    if (ship != null && ship.saveId == slotShip.saveId)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found) return true;
            }

            return false;
        }

        private static void Invoke(Object target, string methodName)
        {
            var method = target.GetType().GetMethod(methodName, Private, null, System.Type.EmptyTypes, null);
            if (method == null)
            {
                Debug.LogWarning($"[Admin] {target.GetType().Name}.{methodName}() not found; skipped.");
                return;
            }

            try
            {
                method.Invoke(target, null);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogWarning($"[Admin] {target.GetType().Name}.{methodName}() threw: {e.InnerException?.Message}");
            }
        }

        private static List<T> FindAssets<T>() where T : ScriptableObject
        {
            var list = new List<T>();
            foreach (var guid in AssetDatabase.FindAssets($"t:{typeof(T).Name}"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) list.Add(asset);
            }
            return list;
        }
    }
}
#endif
