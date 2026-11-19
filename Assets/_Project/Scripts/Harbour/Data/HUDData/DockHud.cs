using System;
using System.Collections.Generic;
using _Project.Scripts.Fleet;
using _Project.Scripts.Harbour.Economy;
using _Project.Scripts.Harbour.ShipBuilder.Data;
using _Project.Scripts.Persistence.TempSave;
using _Project.Scripts.SceneManagement;
using _Project.Scripts.UI.IMGUI;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UIElements;

namespace _Project.Scripts.Harbour.Data.HUDData
{
    public class DockHUD : MonoBehaviour
    {
        [SerializeField] private int worldSceneGroupIndex = 1;
        [SerializeField] private FleetInventory fleetInventory;
        
        private TextField _fleetNameField;
        private const string FleetNameHint = "Name this fleet";
        
        private const int FleetSize = 5;
        private const int FlagShipIndex = 2;
        
        [Header("Wallet")]
        [SerializeField] private ResourceWalletHolder walletHolder;

        [Header("Slot Visuals (assign later)")]
        [SerializeField] private Sprite hexSlotSprite;

        [Header("Repair (assign later)")]
        [SerializeField] private Sprite coinSprite;

        [SerializeField] private BuiltShipInventory builtShipInventory;
        private readonly ShipBlueprint[] _slotShips = new ShipBlueprint[FleetSize];
        public event Action OnCloseRequested;

        private VisualElement _root;
        private VisualElement _dockRoot;
        private VisualElement _dockPanel;
        private VisualElement _recallPopup;
        private VisualElement _noticePopup;
        private VisualElement _fleetStoragePanel;
        private Tween _fleetTween;
        private float _fleetShown;
        private bool _fleetsOpen;
        private VisualElement _shipsOverlay;
        private int _pendingDockSlot = -1;
        private int _highlightedShipIndex = -1;
        private Label _inspectHealthValue;
        private Label _inspectShipName;
        private Label _inspectWeight;
        private Label _inspectFuel;
        private Label _inspectCargo;
        
        private readonly List<VisualElement> _shipListRows = new();
        private readonly List<Label> _shipStatusLabels = new();
        private static readonly Color OccupiedColor = new Color(0.85f, 0.55f, 0.25f);
        private static readonly Color AvailableColor = new Color(0.45f, 0.75f, 0.45f);

        
        
        private readonly string[] _placeholderShipNames =
        {
            "Gun Boat Alpha",
            "Skirmisher Tide",
            "HammerHead Vale"
        };
        private readonly bool[] _slotOccupied = new bool[FleetSize];
        private readonly VisualElement[] _slotFrames = new VisualElement[FleetSize];
        private readonly Button[] _slotButtons = new Button[FleetSize];
        private readonly VisualElement[] _slotHealthTracks = new VisualElement[FleetSize];
        private readonly VisualElement[] _slotHealthFills = new VisualElement[FleetSize];
        private readonly HashSet<int> _selectedSlots = new();
        private readonly List<int> _repairTargets = new();
        private Label _ironCostLabel;
        private static readonly Color SlotBorderColor = new Color(0.4f, 0.8f, 1f, 0.9f);
        private Label _selectedHealthLabel;
        private Label _selectedHealthValue;
        private Label _selectedShipName;
        private Label _selectedWeight;
        private Label _selectedFuel;
        private Label _selectedCargo;
        private Label _repairTimerLabel;
        private float _repairSecondsRemaining;
        private bool _repairReady;
        private bool _repairRunning;

        private static readonly string[] MaterialNames =
        {
            "Oil", "Iron", "Steel",
            "Energy", "Aluminium", "Lumber",
            "Alloy", "Cloth", "Uranium"
        };

        public bool IsOpen => _dockRoot != null && _dockRoot.parent != null;

        
        
        private void RefreshWalletNumbers(VisualElement root, string labelPrefix)
        {
            if (root == null || walletHolder?.Wallet == null) return;

            string[] ids =
            {
                "Oil", "Iron", "Steel",
                "Energy", "Aluminium", "Lumber",
                "Alloy", "Cloth", "Uranium"
            };

            foreach (var id in ids)
            {
                var lab = root.Q<Label>($"{labelPrefix}{id}");
                if (lab != null)
                    lab.text = walletHolder.Wallet.Get(id).ToString();
            }
        }
        
        private void OnEnable()
        {
            if (builtShipInventory != null)
                builtShipInventory.EnsureHydrated();
            if (fleetInventory != null)
                fleetInventory.EnsureHydrated(builtShipInventory);
        }

        private void OnDisable()
        {
            if (fleetInventory != null)
                fleetInventory.ClearRuntime();
        }

        public void OpenDock(VisualElement root)
        {
            if (root == null)
            {
                Debug.LogError("DockHUD.OpenDock: root is null.");
                return;
            }

            _root = root;
            CloseDock();

            _dockRoot = new VisualElement { name = "DockRoot" };
            _dockRoot.style.position = Position.Absolute;
            _dockRoot.style.top = 0;
            _dockRoot.style.left = 0;
            _dockRoot.style.right = 240;
            _dockRoot.style.bottom = 12;
            _dockRoot.style.justifyContent = Justify.Center;
            _dockRoot.style.alignItems = Align.Center;
            _dockRoot.RegisterCallback<GeometryChangedEvent>(OnDockRootResized);

            _dockPanel = new VisualElement { name = "DockPanel" };
            _dockPanel.style.flexDirection = FlexDirection.Row;
            _dockPanel.style.alignItems = Align.Stretch;
            _dockPanel.style.flexShrink = 0;
            _dockPanel.style.paddingTop = 12;
            _dockPanel.style.paddingBottom = 12;
            _dockPanel.style.paddingLeft = 16;
            _dockPanel.style.paddingRight = 16;
            _dockPanel.style.position = Position.Relative;
            _dockPanel.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));

            var main = CreateMainFrame();
            main.style.flexGrow = 0;
            main.style.flexShrink = 0;
            main.style.width = 900;
            main.style.marginBottom = 0;
            main.style.marginLeft = 0;
            main.style.marginRight = 8;
            _dockPanel.Add(main);
            
            _fleetStoragePanel = CreateFleetStoragePanel();
            _dockPanel.Add(_fleetStoragePanel);
            _fleetsOpen = false;
            _fleetShown = 0f;
            ApplyFleetStorage(0f);
            RefreshFleetStorageList();

            _dockRoot.Add(_dockPanel);
            _root.Add(_dockRoot);
            
            
            RefreshAllSlotButtons();

            _dockPanel.schedule.Execute(FitDockToScreen);
        }

        public void CloseDock()
        {
            CloseMyShipsPanel();
            if (_dockRoot == null) return;
            _dockRoot.UnregisterCallback<GeometryChangedEvent>(OnDockRootResized);
            _fleetTween?.Kill();
            _fleetTween = null;
            _fleetsOpen = false;
            _fleetShown = 0f;
            _dockRoot.RemoveFromHierarchy();
            _dockRoot = null;
            _dockPanel = null;
        }
        
        private void OpenMyShipsPanel()
        {
            if (_dockRoot == null) return;
            

            CloseMyShipsPanel();
            _highlightedShipIndex = -1;
            _shipListRows.Clear();
            _shipStatusLabels.Clear();
            
            // if (builtShipInventory != null && builtShipInventory.ships.Count > 0)
            //     HighlightShip(0);

            _shipsOverlay = new VisualElement { name = "MyShipsOverlay" };
            _shipsOverlay.style.position = Position.Absolute;
            _shipsOverlay.style.top = 0;
            _shipsOverlay.style.left = 0;
            _shipsOverlay.style.right = 0;
            _shipsOverlay.style.bottom = 0;
            _shipsOverlay.pickingMode = PickingMode.Position;

            var dimmer = new VisualElement { name = "MyShipsDimmer" };
            dimmer.style.position = Position.Absolute;
            dimmer.style.top = 0;
            dimmer.style.left = 0;
            dimmer.style.right = 0;
            dimmer.style.bottom = 0;
            dimmer.style.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
            dimmer.pickingMode = PickingMode.Position;
            _shipsOverlay.Add(dimmer);

            var card = new VisualElement { name = "MyShipsPanel" };
            card.style.position = Position.Absolute;
            card.style.left = Length.Percent(12f);
            card.style.right = Length.Percent(12f);
            card.style.top = Length.Percent(8f);
            card.style.bottom = Length.Percent(8f);
            card.style.backgroundColor = new Color(0.06f, 0.10f, 0.22f, 0.98f);
            card.style.borderTopWidth = 2;
            card.style.borderRightWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderTopColor = new Color(0.4f, 0.7f, 1f);
            card.style.borderRightColor = new Color(0.4f, 0.7f, 1f);
            card.style.borderBottomColor = new Color(0.4f, 0.7f, 1f);
            card.style.borderLeftColor = new Color(0.4f, 0.7f, 1f);
            card.style.borderTopLeftRadius = 10;
            card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10;
            card.style.borderBottomRightRadius = 10;
            card.style.paddingTop = 12;
            card.style.paddingBottom = 16;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.flexDirection = FlexDirection.Column;
            card.pickingMode = PickingMode.Position;

            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 12;

            var title = new Label("My Ships");
            title.style.fontSize = 22;
            title.style.color = Color.cyan;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.Add(title);

            var closeBtn = new Button { text = "✕" };
            closeBtn.style.width = 36;
            closeBtn.style.height = 36;
            closeBtn.style.fontSize = 18;
            closeBtn.style.color = Color.white;
            closeBtn.style.backgroundColor = new Color(0.7f, 0.15f, 0.15f);
            closeBtn.style.borderTopLeftRadius = 18;
            closeBtn.style.borderTopRightRadius = 18;
            closeBtn.style.borderBottomLeftRadius = 18;
            closeBtn.style.borderBottomRightRadius = 18;
            closeBtn.clicked += CloseMyShipsPanel;
            header.Add(closeBtn);
            card.Add(header);

            var body = new VisualElement { name = "MyShipsBody" };
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.minHeight = 280;
            body.Add(CreateMyShipsList());
            body.Add(CreateMyShipsInspectPane());
            card.Add(body);

            var actions = new VisualElement { name = "MyShipsActions" };
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.justifyContent = Justify.FlexEnd;
            actions.style.marginTop = 14;

            var cancelBtn = new Button { text = "Cancel" };
            StyleMyShipsActionButton(cancelBtn, new Color(0.18f, 0.22f, 0.38f));
            cancelBtn.clicked += CloseMyShipsPanel;
            actions.Add(cancelBtn);

            var confirmBtn = new Button { text = "Confirm" };
            StyleMyShipsActionButton(confirmBtn, new Color(0.12f, 0.42f, 0.38f));
            confirmBtn.style.marginLeft = 10;
            confirmBtn.clicked += ConfirmHighlightedShip;
            actions.Add(confirmBtn);

            card.Add(actions);
            _shipsOverlay.Add(card);
            _dockRoot.Add(_shipsOverlay);

            if (_placeholderShipNames.Length > 0)
                HighlightShip(0);
        }

        private VisualElement CreateMyShipsList()
        {
            var list = new VisualElement { name = "MyShipsList" };
            list.style.width = Length.Percent(55f);
            list.style.flexDirection = FlexDirection.Column;
            list.style.overflow = Overflow.Hidden;
            list.style.flexShrink = 0;
            list.style.marginRight = 12;
            list.style.paddingTop = 8;
            list.style.paddingBottom = 8;
            list.style.paddingLeft = 8;
            list.style.paddingRight = 8;
            list.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            list.style.borderTopWidth = 1;
            list.style.borderRightWidth = 1;
            list.style.borderBottomWidth = 1;
            list.style.borderLeftWidth = 1;
            list.style.borderTopColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            list.style.borderRightColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            list.style.borderBottomColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            list.style.borderLeftColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            list.style.borderTopLeftRadius = 8;
            list.style.borderTopRightRadius = 8;
            list.style.borderBottomLeftRadius = 8;
            list.style.borderBottomRightRadius = 8;

            var listTitle = new Label("Built Ships");
            listTitle.style.fontSize = 14;
            listTitle.style.color = new Color(0.7f, 0.85f, 1f);
            listTitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            listTitle.style.marginBottom = 8;
            list.Add(listTitle);

            if (builtShipInventory == null || builtShipInventory.ships.Count == 0)
            {
                var empty = new Label("No ships built");
                empty.style.color = Color.white;
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                empty.style.marginTop = 20;
                list.Add(empty);
                return list;
            }

            var grid = new ScrollView(ScrollViewMode.Vertical) { name = "MyShipsGrid" };
            grid.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            grid.verticalScrollerVisibility = ScrollerVisibility.Auto;
            grid.style.flexGrow = 1;
            grid.style.flexShrink = 1;
            grid.style.minHeight = 0;
            grid.contentContainer.style.flexDirection = FlexDirection.Row;
            grid.contentContainer.style.flexWrap = Wrap.Wrap;
            grid.contentContainer.style.alignItems = Align.FlexStart;
            grid.contentContainer.RegisterCallback<GeometryChangedEvent>(evt =>
            {
                if (Mathf.Approximately(evt.newRect.width, evt.oldRect.width)) return;
                ApplyMyShipsGridColumns(evt.newRect.width);
            });
            list.Add(grid);

            for (int i = 0; i < builtShipInventory.ships.Count; i++)
            {
                int captured = i;
                var ship = builtShipInventory.ships[i];

                var row = new Button { name = "ShipCell" };
                row.style.width = Length.Percent(48f);
                row.style.height = 150;
                row.style.marginLeft = Length.Percent(1f);
                row.style.marginRight = Length.Percent(1f);
                row.style.marginTop = 0;
                row.style.marginBottom = 8;
                row.style.paddingTop = 6;
                row.style.paddingBottom = 6;
                row.style.paddingLeft = 6;
                row.style.paddingRight = 6;
                row.style.flexDirection = FlexDirection.Column;
                row.style.alignItems = Align.Center;
                row.style.justifyContent = Justify.FlexStart;
                row.style.backgroundColor = new Color(0.14f, 0.18f, 0.34f);
                row.style.borderTopLeftRadius = 6;
                row.style.borderTopRightRadius = 6;
                row.style.borderBottomLeftRadius = 6;
                row.style.borderBottomRightRadius = 6;
                row.clicked += () => HighlightShip(captured);

                var hex = new VisualElement();
                hex.style.width = 56;
                hex.style.height = 56;
                hex.style.marginBottom = 4;
                hex.style.flexShrink = 0;
                hex.style.alignItems = Align.Center;
                hex.style.justifyContent = Justify.Center;
                hex.pickingMode = PickingMode.Ignore;
                ApplyHexSprite(hex);

                var portrait = ship != null && ship.storageImage != null
                    ? ship.storageImage
                    : ship?.hull?.hullImage;
                if (portrait != null)
                {
                    var img = new VisualElement();
                    img.style.width = 36;
                    img.style.height = 36;
                    img.style.backgroundImage = new StyleBackground(portrait);
                    img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                    img.pickingMode = PickingMode.Ignore;
                    hex.Add(img);
                }

                row.Add(hex);

                var nameLabel = new Label(ship != null ? ship.shipName : "Unknown");
                nameLabel.style.fontSize = 14;
                nameLabel.style.color = Color.white;
                nameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                nameLabel.style.overflow = Overflow.Hidden;
                nameLabel.style.textOverflow = TextOverflow.Ellipsis;
                nameLabel.style.whiteSpace = WhiteSpace.NoWrap;
                nameLabel.style.maxWidth = Length.Percent(100f);
                nameLabel.pickingMode = PickingMode.Ignore;
                row.Add(nameLabel);

                var hullLabel = new Label(ship?.hull != null ? ship.hull.hullName : "");
                hullLabel.style.fontSize = 11;
                hullLabel.style.color = new Color(0.7f, 0.8f, 0.95f);
                hullLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                hullLabel.pickingMode = PickingMode.Ignore;
                row.Add(hullLabel);

                float cellCurrent = ship != null ? ship.totalHealth : 0f;
                float cellMax = cellCurrent;
                if (ship != null && ShipHealthFile.TryGet(ship.saveId, out float cellSavedCurrent, out float cellSavedMax))
                {
                    cellCurrent = cellSavedCurrent;
                    cellMax = cellSavedMax;
                }
                var infoLabel = new Label(ship != null
                    ? $"HP {cellCurrent:0}/{cellMax:0}  •  {ship.totalWeight:0} t"
                    : "");
                infoLabel.style.fontSize = 11;
                infoLabel.style.color = new Color(0.7f, 0.8f, 0.95f);
                infoLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                infoLabel.pickingMode = PickingMode.Ignore;
                row.Add(infoLabel);

                var statusLabel = new Label { name = "ShipStatus" };
                statusLabel.style.fontSize = 12;
                statusLabel.style.marginTop = 2;
                statusLabel.style.flexShrink = 0;
                statusLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                statusLabel.pickingMode = PickingMode.Ignore;
                row.Add(statusLabel);

                grid.Add(row);
                _shipListRows.Add(row);
                _shipStatusLabels.Add(statusLabel);
            }

            RefreshShipStatusLabels();
            return list;
        }

        // 3 columns when the grid is wide enough for ~150 px cells, otherwise 2.
        private void ApplyMyShipsGridColumns(float gridWidth)
        {
            float cellWidth = gridWidth >= 450f ? 31.33f : 48f;
            foreach (var cell in _shipListRows)
            {
                if (cell == null) continue;
                cell.style.width = Length.Percent(cellWidth);
            }
        }

        // Occupied = in a current dock slot or in any saved fleet. Label only; rows are never removed.
        private bool IsShipOccupied(ShipBlueprint ship)
        {
            if (ship == null) return false;

            for (int i = 0; i < _slotShips.Length; i++)
            {
                var slotShip = _slotShips[i];
                if (slotShip == null) continue;
                if (slotShip == ship ||
                    (!string.IsNullOrEmpty(ship.saveId) && slotShip.saveId == ship.saveId))
                    return true;
            }

            if (fleetInventory == null || string.IsNullOrEmpty(ship.saveId))
                return false;

            foreach (var fleet in fleetInventory.fleets)
            {
                if (fleet == null || fleet.ships == null) continue;
                foreach (var fleetShip in fleet.ships)
                {
                    if (fleetShip != null && fleetShip.saveId == ship.saveId)
                        return true;
                }
            }

            return false;
        }

        private void RefreshShipStatusLabels()
        {
            if (builtShipInventory == null) return;

            for (int i = 0; i < _shipStatusLabels.Count; i++)
            {
                var label = _shipStatusLabels[i];
                if (label == null) continue;

                var ship = i < builtShipInventory.ships.Count ? builtShipInventory.ships[i] : null;
                bool occupied = IsShipOccupied(ship);
                label.text = occupied ? "Occupied" : "Available";
                label.style.color = occupied ? OccupiedColor : AvailableColor;
            }
        }

        private VisualElement CreateMyShipsInspectPane()
        {
            var pane = new VisualElement { name = "MyShipsInspect" };
            pane.style.flexGrow = 1;
            pane.style.alignItems = Align.Center;
            pane.style.justifyContent = Justify.FlexStart;
            pane.style.paddingTop = 16;
            pane.style.paddingBottom = 16;
            pane.style.paddingLeft = 16;
            pane.style.paddingRight = 16;
            pane.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            pane.style.borderTopWidth = 2;
            pane.style.borderRightWidth = 2;
            pane.style.borderBottomWidth = 2;
            pane.style.borderLeftWidth = 2;
            pane.style.borderTopColor = new Color(0.4f, 0.7f, 1f);
            pane.style.borderRightColor = new Color(0.4f, 0.7f, 1f);
            pane.style.borderBottomColor = new Color(0.4f, 0.7f, 1f);
            pane.style.borderLeftColor = new Color(0.4f, 0.7f, 1f);
            pane.style.borderTopLeftRadius = 8;
            pane.style.borderTopRightRadius = 8;
            pane.style.borderBottomLeftRadius = 8;
            pane.style.borderBottomRightRadius = 8;

            var healthHeader = new Label("Health");
            healthHeader.style.fontSize = 13;
            healthHeader.style.color = new Color(0.7f, 0.85f, 1f);
            healthHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            healthHeader.style.marginBottom = 4;
            pane.Add(healthHeader);

            _inspectHealthValue = new Label("3000 / 5000");
            _inspectHealthValue.style.fontSize = 20;
            _inspectHealthValue.style.color = Color.white;
            _inspectHealthValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inspectHealthValue.style.unityTextAlign = TextAnchor.MiddleCenter;
            _inspectHealthValue.style.marginBottom = 14;
            pane.Add(_inspectHealthValue);

            _inspectShipName = new Label("No Ship Selected");
            _inspectShipName.style.fontSize = 18;
            _inspectShipName.style.color = Color.cyan;
            _inspectShipName.style.unityFontStyleAndWeight = FontStyle.Bold;
            _inspectShipName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _inspectShipName.style.marginBottom = 12;
            pane.Add(_inspectShipName);

            _inspectWeight = AddInspectLine(pane, "Weight", "0 t");
            _inspectFuel = AddInspectLine(pane, "Fuel", "0");
            _inspectCargo = AddInspectLine(pane, "Cargo Hold", "0 / 0");

            return pane;
        }

        private static Label AddInspectLine(VisualElement parent, string title, string value)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginBottom = 6;

            var label = new Label($"{title}:  {value}");
            label.style.fontSize = 14;
            label.style.color = Color.white;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(label);
            parent.Add(row);
            return label;
        }

        private static void StyleMyShipsActionButton(Button btn, Color bg)
        {
            btn.style.minWidth = 120;
            btn.style.height = 40;
            btn.style.fontSize = 15;
            btn.style.color = Color.white;
            btn.style.backgroundColor = bg;
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
        }

        private void HighlightShip(int index)
        {
            if (builtShipInventory?.ships == null) return;
            if (index < 0 || index >= builtShipInventory.ships.Count) return;
            if (_inspectShipName == null || _inspectHealthValue == null) return;

            var ship = builtShipInventory.ships[index];
            if (ship == null) return;

            _highlightedShipIndex = index;

            for (int i = 0; i < _shipListRows.Count; i++)
                _shipListRows[i].style.backgroundColor = i == index
                    ? new Color(0.20f, 0.38f, 0.62f)
                    : new Color(0.14f, 0.18f, 0.34f);

            _inspectShipName.text = ship.shipName;
            float inspectCurrent = ship.totalHealth;
            float inspectMax = ship.totalHealth;
            if (ShipHealthFile.TryGet(ship.saveId, out float savedCurrent, out float savedMax))
            {
                inspectCurrent = savedCurrent;
                inspectMax = savedMax;
            }
            _inspectHealthValue.text = $"{inspectCurrent:0} / {inspectMax:0}";
            if (_inspectWeight != null) _inspectWeight.text = $"Weight:  {ship.totalWeight:0} t";
            if (_inspectFuel != null) _inspectFuel.text = "Fuel:  0";
            if (_inspectCargo != null) _inspectCargo.text = "Cargo Hold:  0 / 0";
        }

        private void ConfirmHighlightedShip()
        {
            if (_highlightedShipIndex < 0 || _pendingDockSlot < 0)
            {
                Debug.Log("My Ships: nothing to confirm.");
                return;
            }

            if (builtShipInventory == null ||
                _highlightedShipIndex >= builtShipInventory.ships.Count)
                return;

            var ship = builtShipInventory.ships[_highlightedShipIndex];
            if (ship == null) return;

            int slot = _pendingDockSlot;

            // One built ship can only sit in one slot. Re-picking it for its own slot is fine.
            for (int i = 0; i < _slotShips.Length; i++)
            {
                if (i == slot || _slotShips[i] == null)
                    continue;
                if (_slotShips[i] == ship ||
                    (!string.IsNullOrEmpty(ship.saveId) && _slotShips[i].saveId == ship.saveId))
                {
                    Debug.LogWarning($"[Fleet] '{ship.shipName}' is already in a slot.");
                    return;
                }
            }

            _slotOccupied[slot] = true;
            _slotShips[slot] = ship;
            RefreshSlotButton(slot);
            ApplyDockSlotPortrait(slot);

            Debug.Log($"My Ships: '{ship.shipName}' -> Dock slot {slot}");
            RefreshSlotHealthBar(slot);
            RefreshShipStatusLabels();
            CloseMyShipsPanel();
            RefreshFlagshipHealth();
        }
        
        private void ApplyDockSlotPortrait(int index)
        {
            var frame = _slotFrames[index];
            if (frame == null) return;

            const string childName = "SlotPortrait";
            var portrait = frame.Q(childName);
            if (portrait == null)
            {
                portrait = new VisualElement { name = childName };
                portrait.style.position = Position.Absolute;
                portrait.style.left = Length.Percent(18);
                portrait.style.right = Length.Percent(18);
                portrait.style.top = Length.Percent(18);
                portrait.style.bottom = Length.Percent(18);
                portrait.pickingMode = PickingMode.Ignore;
                frame.Add(portrait);
            }

            var ship = _slotShips[index];
            var sprite = ship != null
                ? (ship.storageImage != null ? ship.storageImage : ship.hull?.hullImage)
                : null;

            if (_slotOccupied[index] && sprite != null)
            {
                portrait.style.backgroundImage = new StyleBackground(sprite);
                portrait.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                portrait.style.display = DisplayStyle.Flex;
            }
            else
            {
                portrait.style.backgroundImage = StyleKeyword.None;
                portrait.style.display = DisplayStyle.None;
            }
        }

        private void CloseMyShipsPanel()
        {
            if (_shipsOverlay == null) return;
            _shipsOverlay.RemoveFromHierarchy();
            _shipsOverlay = null;
            _pendingDockSlot = -1;
        }

        private void OnDockRootResized(GeometryChangedEvent evt)
        {
            if (Mathf.Approximately(evt.newRect.width, evt.oldRect.width) &&
                Mathf.Approximately(evt.newRect.height, evt.oldRect.height))
                return;

            FitDockToScreen();
        }

        private void FitDockToScreen()
        {
            if (_dockRoot == null || _dockPanel == null) return;

            var host = _dockRoot.contentRect;
            var content = _dockPanel.layout;
            if (host.width < 8f || host.height < 8f) return;
            if (content.width < 8f || content.height < 8f) return;

            float scale = Mathf.Min(
                (host.width * 0.88f) / content.width,
                (host.height * 0.88f) / content.height);

            scale = Mathf.Clamp(scale, 0.4f, 1f);
            _dockPanel.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void RequestClose()
        {
            CloseDock();
            OnCloseRequested?.Invoke();
        }
        
        private static void StyleTextField(TextField field)
        {
            field.style.color = Color.white;
            field.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 1f);

            field.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                var input = field.Q<VisualElement>(className: "unity-base-text-field__input");
                if (input == null)
                    input = field.Q<VisualElement>(className: "unity-text-input");
                if (input == null) return;

                input.style.height = Length.Percent(100);
                input.style.marginTop = 0;
                input.style.marginBottom = 0;
                input.style.paddingTop = 6;
                input.style.paddingBottom = 6;
                input.style.paddingLeft = 6;
                input.style.paddingRight = 6;

                input.style.color = Color.white;
                input.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 1f);
                input.style.unityFontStyleAndWeight = FontStyle.Bold;
            });
        }

        private VisualElement CreateOuterFrame(string name, Length height)
        {
            var frame = new VisualElement { name = name };
            frame.style.height = height;
            frame.style.flexShrink = 0;
            frame.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            frame.style.borderTopWidth = 1;
            frame.style.borderRightWidth = 1;
            frame.style.borderBottomWidth = 1;
            frame.style.borderLeftWidth = 1;
            frame.style.borderTopColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderRightColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderBottomColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderLeftColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderTopLeftRadius = 8;
            frame.style.borderTopRightRadius = 8;
            frame.style.borderBottomLeftRadius = 8;
            frame.style.borderBottomRightRadius = 8;
            frame.style.marginBottom = 8;
            return frame;
        }
        
        private const int StorageSlotCount = 12;

        private VisualElement CreateSideFrame(string name)
        {
            var frame = new VisualElement { name = name };
            frame.style.width = 330;
            frame.style.flexShrink = 0;
            frame.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            frame.style.borderTopWidth = 1;
            frame.style.borderRightWidth = 1;
            frame.style.borderBottomWidth = 1;
            frame.style.borderLeftWidth = 1;
            frame.style.borderTopColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderRightColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderBottomColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderLeftColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            frame.style.borderTopLeftRadius = 8;
            frame.style.borderTopRightRadius = 8;
            frame.style.borderBottomLeftRadius = 8;
            frame.style.borderBottomRightRadius = 8;
            frame.style.marginRight = 8;
            return frame;
        }

        private VisualElement CreateFleetStoragePanel()
        {
            var panel = new VisualElement { name = "FleetStoragePanel" };
            panel.style.width = 330;
            panel.style.flexShrink = 0;
            panel.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            panel.style.borderTopWidth = 1;
            panel.style.borderRightWidth = 1;
            panel.style.borderBottomWidth = 1;
            panel.style.borderLeftWidth = 1;
            panel.style.borderTopColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            panel.style.borderRightColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            panel.style.borderBottomColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            panel.style.borderLeftColor = new Color(0.4f, 0.7f, 1f, 0.45f);
            panel.style.borderTopLeftRadius = 8;
            panel.style.borderTopRightRadius = 8;
            panel.style.borderBottomLeftRadius = 8;
            panel.style.borderBottomRightRadius = 8;
            panel.style.paddingTop = 10;
            panel.style.paddingBottom = 10;
            panel.style.paddingLeft = 10;
            panel.style.paddingRight = 10;
            panel.style.flexDirection = FlexDirection.Column;

            var header = new Label("Fleet Storage");
            header.style.width = Length.Percent(100f);
            header.style.fontSize = 16;
            header.style.color = Color.cyan;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.unityTextAlign = TextAnchor.MiddleCenter;
            header.style.alignSelf = Align.Center;
            header.style.marginBottom = 10;
            panel.Add(header);

            var grid = new VisualElement { name = "FleetStorageGrid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.flexGrow = 1;

            for (int i = 0; i < StorageSlotCount; i++)
                grid.Add(CreateStorageSlot(i));

            panel.Add(grid);
            return panel;
        }

        private VisualElement CreateStorageSlot(int index)
        {
            var col = new VisualElement { name = $"StorageSlot_{index}" };
            col.style.alignItems = Align.Center;
            col.style.width = Length.Percent(31f);
            col.style.marginBottom = 10;
            col.style.marginLeft = 4;
            col.style.marginRight = 4;
            

            var frame = new VisualElement { name = $"StorageFrame_{index}" };
            frame.style.width = 72;
            frame.style.height = 72;
            frame.style.backgroundColor = new Color(0.12f, 0.16f, 0.30f, 0.95f);
            frame.style.borderTopWidth = 2;
            frame.style.borderRightWidth = 2;
            frame.style.borderBottomWidth = 2;
            frame.style.borderLeftWidth = 2;
            frame.style.borderTopColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderRightColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderBottomColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderLeftColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            col.Add(frame);

            var nameLabel = new Label { name = $"StorageName_{index}", text = "" };
            nameLabel.style.width = 100;
            nameLabel.style.marginTop = 6;
            nameLabel.style.fontSize = 15;
            nameLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            nameLabel.style.whiteSpace = WhiteSpace.Normal;
            nameLabel.style.color = Color.white;
            col.Add(nameLabel);

            var status = new Label { name = $"StorageStatus_{index}", text = "" };
            status.style.width = 88;
            status.style.marginTop = 2;
            status.style.fontSize = 13;
            status.style.color = new Color(0.7f, 0.85f, 0.95f);
            status.style.unityTextAlign = TextAnchor.MiddleCenter;
            col.Add(status);
            int slot = index;
            frame.RegisterCallback<ClickEvent>(_ => LoadStoredFleet(slot));

            col.style.position = Position.Relative;

            int captured = index;
            col.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (evt.button != (int)MouseButton.RightMouse)
                    return;

                evt.StopPropagation();
                ShowRecallPopup(captured, col);
            });

            return col;
        }

        private void ShowRecallPopup(int index, VisualElement slot)
        {
            HideRecallPopup();

            if (fleetInventory == null || _dockPanel == null || _fleetStoragePanel == null)
                return;
            if (index < 0 || index >= fleetInventory.fleets.Count)
                return;

            var fleet = fleetInventory.fleets[index];
            if (fleet == null || string.IsNullOrEmpty(fleet.fleetName))
                return;

            var popup = new VisualElement { name = "RecallPopup" };
            popup.style.position = Position.Absolute;
            popup.style.width = 148;
            popup.style.paddingTop = 6;
            popup.style.paddingBottom = 6;
            popup.style.paddingLeft = 6;
            popup.style.paddingRight = 6;
            popup.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 0.98f);
            popup.style.borderTopWidth = 1;
            popup.style.borderRightWidth = 1;
            popup.style.borderBottomWidth = 1;
            popup.style.borderLeftWidth = 1;
            popup.style.borderTopColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderRightColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderBottomColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderLeftColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderTopLeftRadius = 6;
            popup.style.borderTopRightRadius = 6;
            popup.style.borderBottomLeftRadius = 6;
            popup.style.borderBottomRightRadius = 6;

            bool away = FleetNameIsAway(fleet.fleetName);
            var recall = new Button { text = "Recall Fleet" };
            recall.style.height = 32;
            recall.style.fontSize = 13;
            recall.style.color = Color.white;
            recall.style.backgroundColor = new Color(0.15f, 0.34f, 0.30f);
            recall.style.borderTopLeftRadius = 6;
            recall.style.borderTopRightRadius = 6;
            recall.style.borderBottomLeftRadius = 6;
            recall.style.borderBottomRightRadius = 6;
            recall.SetEnabled(away);
            recall.clicked += () =>
            {
                ActiveFleets.Recall(fleet.fleetName);
                HideRecallPopup();
                RefreshFleetStorageList();
                Debug.Log($"<color=lime>[Dock] Recalled '{fleet.fleetName}'</color>");
            };

            popup.Add(recall);

            const float popupWidth = 148f;
            const float popupHeight = 44f;

            Vector2 slotInDock = slot.ChangeCoordinatesTo(_dockPanel, Vector2.zero);
            Vector2 storageInDock = _fleetStoragePanel.ChangeCoordinatesTo(_dockPanel, Vector2.zero);

            float x = storageInDock.x - popupWidth - 10f;
            float y = slotInDock.y;
            float maxY = _dockPanel.resolvedStyle.height - popupHeight - 8f;
            if (maxY > 8f)
                y = Mathf.Clamp(y, 8f, maxY);

            popup.style.left = x;
            popup.style.top = y;

            var catcher = new VisualElement { name = "RecallCatcher" };
            catcher.style.position = Position.Absolute;
            catcher.style.left = 0;
            catcher.style.top = 0;
            catcher.style.right = 0;
            catcher.style.bottom = 0;
            catcher.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (popup.worldBound.Contains(evt.position))
                    return;

                HideRecallPopup();
                evt.StopPropagation();
            });

            catcher.Add(popup);
            _dockPanel.Add(catcher);
            catcher.BringToFront();
            _recallPopup = catcher;
        }

        private void HideRecallPopup()
        {
            if (_recallPopup == null)
                return;

            _recallPopup.RemoveFromHierarchy();
            _recallPopup = null;
        }

        private VisualElement CreateMainFrame()
        {
            var main = new VisualElement { name = "DockMainFrame" };
            main.style.flexGrow = 1;
            main.style.flexShrink = 0;
            main.style.backgroundColor = new Color(0.06f, 0.10f, 0.22f, 0.96f);
            main.style.borderTopWidth = 2;
            main.style.borderRightWidth = 2;
            main.style.borderBottomWidth = 2;
            main.style.borderLeftWidth = 2;
            main.style.borderTopColor = new Color(0.4f, 0.7f, 1f);
            main.style.borderRightColor = new Color(0.4f, 0.7f, 1f);
            main.style.borderBottomColor = new Color(0.4f, 0.7f, 1f);
            main.style.borderLeftColor = new Color(0.4f, 0.7f, 1f);
            main.style.borderTopLeftRadius = 10;
            main.style.borderTopRightRadius = 10;
            main.style.borderBottomLeftRadius = 10;
            main.style.borderBottomRightRadius = 10;
            main.style.paddingTop = 12;
            main.style.paddingBottom = 16;
            main.style.paddingLeft = 16;
            main.style.paddingRight = 16;
            main.style.flexDirection = FlexDirection.Column;
            main.style.justifyContent = Justify.FlexStart;
            main.style.marginBottom = 8;

            var headerRow = new VisualElement();
            headerRow.style.flexDirection = FlexDirection.Row;
            headerRow.style.justifyContent = Justify.SpaceBetween;
            headerRow.style.alignItems = Align.Center;
            headerRow.style.marginBottom = 8;

            var title = new Label("Dock");
            title.style.fontSize = 22;
            title.style.color = Color.cyan;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            headerRow.Add(title);

            var closeBtn = new Button { text = "✕" };
            closeBtn.style.width = 36;
            closeBtn.style.height = 36;
            closeBtn.style.fontSize = 18;
            closeBtn.style.color = Color.white;
            closeBtn.style.backgroundColor = new Color(0.7f, 0.15f, 0.15f);
            closeBtn.style.borderTopLeftRadius = 18;
            closeBtn.style.borderTopRightRadius = 18;
            closeBtn.style.borderBottomLeftRadius = 18;
            closeBtn.style.borderBottomRightRadius = 18;
            closeBtn.clicked += RequestClose;
            headerRow.Add(closeBtn);
            main.Add(headerRow);
            

            main.Add(CreateLaunchButton());
            main.Add(CreateFleetNameField());
            main.Add(CreateSaveFleetRow());
            main.Add(CreateFleetToolsRow());
            main.Add(CreateFleetRow());
            main.Add(CreateCostsBlock());
            main.Add(CreateRepairBlock());
            main.Add(CreateSelectedShipInfoPanel());
            return main;
        }
        private VisualElement CreateLaunchButton()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.height = 48;
            row.style.marginTop = 4;
            row.style.marginBottom = 6;

            var launch = new Button { text = "Launch Fleet" };
            launch.style.flexGrow = 1;
            launch.style.height = 48;
            launch.style.marginRight = 6;
            launch.style.fontSize = 16;
            launch.style.unityFontStyleAndWeight = FontStyle.Bold;
            launch.style.color = Color.white;
            launch.style.backgroundColor = new Color(0.18f, 0.42f, 0.22f);
            launch.style.borderTopLeftRadius = 8;
            launch.style.borderTopRightRadius = 8;
            launch.style.borderBottomLeftRadius = 8;
            launch.style.borderBottomRightRadius = 8;
            launch.clicked += LaunchFleet;

            var stay = new Button { text = "Launch & Stay" };
            stay.style.flexGrow = 1;
            stay.style.height = 48;
            stay.style.marginLeft = 6;
            stay.style.fontSize = 16;
            stay.style.unityFontStyleAndWeight = FontStyle.Bold;
            stay.style.color = Color.white;
            stay.style.backgroundColor = new Color(0.15f, 0.34f, 0.30f);
            stay.style.borderTopLeftRadius = 8;
            stay.style.borderTopRightRadius = 8;
            stay.style.borderBottomLeftRadius = 8;
            stay.style.borderBottomRightRadius = 8;
            stay.clicked += LaunchFleetAndStay;

            row.Add(launch);
            row.Add(stay);
            return row;
        }
        
        private VisualElement CreateFleetNameField()
        {
            _fleetNameField = new TextField { value = FleetNameHint };
            _fleetNameField.style.height = 48;
            _fleetNameField.style.minHeight = 48;
            _fleetNameField.style.fontSize = 16;
            _fleetNameField.style.color = Color.white;
            _fleetNameField.style.marginTop = 0;
            _fleetNameField.style.marginBottom = 12;
            _fleetNameField.style.paddingLeft = 8;
            _fleetNameField.style.paddingRight = 8;
            _fleetNameField.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            _fleetNameField.style.borderTopWidth = 2;
            _fleetNameField.style.borderRightWidth = 2;
            _fleetNameField.style.borderBottomWidth = 2;
            _fleetNameField.style.borderLeftWidth = 2;
            _fleetNameField.style.borderTopColor = new Color(0.25f, 0.35f, 0.55f);
            _fleetNameField.style.borderRightColor = new Color(0.25f, 0.35f, 0.55f);
            _fleetNameField.style.borderBottomColor = new Color(0.25f, 0.35f, 0.55f);
            _fleetNameField.style.borderLeftColor = new Color(0.25f, 0.35f, 0.55f);
            _fleetNameField.style.borderTopLeftRadius = 6;
            _fleetNameField.style.borderTopRightRadius = 6;
            _fleetNameField.style.borderBottomLeftRadius = 6;
            _fleetNameField.style.borderBottomRightRadius = 6;

            _fleetNameField.RegisterCallback<FocusInEvent>(_ =>
            {
                if (_fleetNameField.value == FleetNameHint)
                    _fleetNameField.value = "";
            });
            StyleTextField(_fleetNameField);

            return _fleetNameField;
        }
        
        private VisualElement CreateFleetToolsRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.height = 40;
            row.style.marginBottom = 12;

            var construct = new Button { text = "Construct a Fleet" };
            construct.style.flexGrow = 1;
            construct.style.height = 40;
            construct.style.marginRight = 6;
            construct.style.fontSize = 15;
            construct.style.color = Color.white;
            construct.style.backgroundColor = new Color(0.18f, 0.22f, 0.38f);
            construct.style.borderTopLeftRadius = 8;
            construct.style.borderTopRightRadius = 8;
            construct.style.borderBottomLeftRadius = 8;
            construct.style.borderBottomRightRadius = 8;
            construct.clicked += ConstructFleet;

            var clear = new Button { text = "Clear Fleet" };
            clear.style.flexGrow = 1;
            clear.style.height = 40;
            clear.style.marginLeft = 6;
            clear.style.fontSize = 15;
            clear.style.color = Color.white;
            clear.style.backgroundColor = new Color(0.28f, 0.22f, 0.22f);
            clear.style.borderTopLeftRadius = 8;
            clear.style.borderTopRightRadius = 8;
            clear.style.borderBottomLeftRadius = 8;
            clear.style.borderBottomRightRadius = 8;
            clear.clicked += ClearFleet;

            row.Add(construct);
            row.Add(clear);
            return row;
        }

        private void ConstructFleet()
        {
            if (_fleetStoragePanel == null || !_fleetsOpen)
                return;

            ToggleFleets();
        }

        private void ClearFleet()
        {
            if (_fleetNameField != null)
                _fleetNameField.value = FleetNameHint;

            for (int i = 0; i < FleetSize; i++)
            {
                _slotShips[i] = null;
                _slotOccupied[i] = false;
                ApplyDockSlotPortrait(i);
                RefreshSlotButton(i);
            }

            HideRecallPopup();
            RefreshFlagshipHealth();
            RefreshAllSlotHealthBars();
            RefreshShipStatusLabels();
        }

        private VisualElement CreateSaveFleetRow()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.height = 40;
            row.style.marginBottom = 12;

            var save = new Button { text = "Save Fleet" };
            save.style.flexGrow = 1;
            save.style.height = 40;
            save.style.marginRight = 6;
            save.style.fontSize = 16;
            save.style.color = Color.white;
            save.style.backgroundColor = new Color(0.18f, 0.22f, 0.38f);
            save.style.borderTopLeftRadius = 8;
            save.style.borderTopRightRadius = 8;
            save.style.borderBottomLeftRadius = 8;
            save.style.borderBottomRightRadius = 8;
            save.clicked += () => TrySaveFleet();

            var fleets = new Button { text = "Fleets" };
            fleets.style.flexGrow = 1;
            fleets.style.height = 40;
            fleets.style.marginLeft = 6;
            fleets.style.fontSize = 16;
            fleets.style.color = Color.white;
            fleets.style.backgroundColor = new Color(0.15f, 0.34f, 0.30f);
            fleets.style.borderTopLeftRadius = 8;
            fleets.style.borderTopRightRadius = 8;
            fleets.style.borderBottomLeftRadius = 8;
            fleets.style.borderBottomRightRadius = 8;
            fleets.clicked += ToggleFleets;

            row.Add(save);
            row.Add(fleets);
            return row;
        }

        private void ToggleFleets()
        {
            if (_fleetStoragePanel == null)
                return;

            _fleetTween?.Kill();
            _fleetsOpen = !_fleetsOpen;
            float target = _fleetsOpen ? 1f : 0f;

            _fleetTween = DOTween.To(() => _fleetShown, value =>
            {
                _fleetShown = value;
                ApplyFleetStorage(value);
            }, target, 0.35f).SetEase(Ease.OutCubic);
        }

        private void ApplyFleetStorage(float shown)
        {
            const float mainWidth = 900f;
            const float storageWidth = 330f;
            const float gap = 16f;

            if (_fleetStoragePanel == null || _dockPanel == null)
                return;

            _dockPanel.style.width = mainWidth + (storageWidth + gap) * shown;

            var main = _dockPanel.Q("DockMainFrame");
            if (main != null)
            {
                main.style.width = mainWidth;
                main.style.flexGrow = 0;
                main.style.flexShrink = 0;
            }

            float centre = (mainWidth - storageWidth) * 0.5f;
            float rest = mainWidth + gap;

            _fleetStoragePanel.style.position = Position.Absolute;
            _fleetStoragePanel.style.left = Mathf.Lerp(centre, rest, shown);
            _fleetStoragePanel.style.top = 0;
            _fleetStoragePanel.style.bottom = 0;
            _fleetStoragePanel.style.width = storageWidth;
            _fleetStoragePanel.style.marginLeft = 0;
            _fleetStoragePanel.style.translate = new Translate(0, 0);
            _fleetStoragePanel.style.opacity = shown;
            _fleetStoragePanel.pickingMode = shown > 0.92f ? PickingMode.Position : PickingMode.Ignore;
            // Closed, the panel sits over the centre slots. pickingMode on the parent does not stop
            // its children (header, storage slots) taking clicks, so hide the whole subtree when closed.
            _fleetStoragePanel.style.visibility = shown > 0f ? Visibility.Visible : Visibility.Hidden;
        }

        private bool TrySaveFleet()
        {
            string fleetName = _fleetNameField != null ? _fleetNameField.value.Trim() : "";
            if (string.IsNullOrEmpty(fleetName) || fleetName == FleetNameHint)
            {
                Debug.LogWarning("[Fleet] Name the fleet first.");
                return false;
            }

            if (_slotShips[FlagShipIndex] == null)
            {
                Debug.LogWarning("[Fleet] Put a ship in the Flag Ship slot first.");
                return false;
            }

            var store = new JsonFleetSaveStore();
            var data = store.TryRead(out var existing) && existing != null
                ? existing
                : new FleetInventorySaveData();

            FleetRecord record = null;
            foreach (var saved in data.fleets)
            {
                if (saved.fleetName == fleetName)
                {
                    record = saved;
                    break;
                }
            }

            if (record == null)
            {
                record = new FleetRecord
                {
                    id = System.Guid.NewGuid().ToString("N"),
                    fleetName = fleetName
                };
                data.fleets.Add(record);
            }

            record.flagIndex = FlagShipIndex;
            record.shipIds.Clear();
            for (int i = 0; i < FleetSize; i++)
                record.shipIds.Add(_slotShips[i] != null ? _slotShips[i].saveId : "");

            store.Write(data);

            fleetInventory?.EnsureHydrated(builtShipInventory);
            RefreshFleetStorageList();
            RefreshShipStatusLabels();
            Debug.Log($"<color=lime>[Fleet] Saved '{fleetName}' | count={fleetInventory?.fleets.Count ?? 0}</color>");
            return true;
        }

        private void ShowDockNotice(string message)
        {
            HideDockNotice();
            if (_dockPanel == null)
                return;

            var popup = new VisualElement { name = "DockNotice" };
            popup.style.position = Position.Absolute;
            popup.style.left = Length.Percent(50);
            popup.style.top = Length.Percent(38);
            popup.style.translate = new Translate(Length.Percent(-50), 0);
            popup.style.width = 340;
            popup.style.paddingTop = 16;
            popup.style.paddingBottom = 14;
            popup.style.paddingLeft = 16;
            popup.style.paddingRight = 16;
            popup.style.backgroundColor = new Color(0.08f, 0.12f, 0.22f, 0.98f);
            popup.style.borderTopWidth = 1;
            popup.style.borderRightWidth = 1;
            popup.style.borderBottomWidth = 1;
            popup.style.borderLeftWidth = 1;
            popup.style.borderTopColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderRightColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderBottomColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderLeftColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            popup.style.borderTopLeftRadius = 8;
            popup.style.borderTopRightRadius = 8;
            popup.style.borderBottomLeftRadius = 8;
            popup.style.borderBottomRightRadius = 8;

            var label = new Label(message);
            label.style.color = Color.white;
            label.style.fontSize = 16;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.marginBottom = 12;
            popup.Add(label);

            var ok = new Button { text = "OK" };
            ok.style.height = 36;
            ok.style.fontSize = 15;
            ok.style.color = Color.white;
            ok.style.backgroundColor = new Color(0.15f, 0.34f, 0.30f);
            ok.style.borderTopLeftRadius = 6;
            ok.style.borderTopRightRadius = 6;
            ok.style.borderBottomLeftRadius = 6;
            ok.style.borderBottomRightRadius = 6;
            ok.clicked += HideDockNotice;
            popup.Add(ok);

            var catcher = new VisualElement { name = "NoticeCatcher" };
            catcher.style.position = Position.Absolute;
            catcher.style.left = 0;
            catcher.style.top = 0;
            catcher.style.right = 0;
            catcher.style.bottom = 0;
            catcher.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (popup.worldBound.Contains(evt.position))
                    return;

                HideDockNotice();
                evt.StopPropagation();
            });

            catcher.Add(popup);
            _dockPanel.Add(catcher);
            catcher.BringToFront();
            _noticePopup = catcher;
        }

        private void HideDockNotice()
        {
            if (_noticePopup == null)
                return;

            _noticePopup.RemoveFromHierarchy();
            _noticePopup = null;
        }

        private bool PrepareLaunch()
        {
            string fleetName = _fleetNameField != null ? _fleetNameField.value.Trim() : "";
            if (string.IsNullOrEmpty(fleetName) || fleetName == FleetNameHint)
            {
                ShowDockNotice("Name the fleet before launching.");
                return false;
            }

            bool anyShip = false;
            for (int i = 0; i < FleetSize; i++)
            {
                if (_slotShips[i] != null)
                {
                    anyShip = true;
                    break;
                }
            }

            if (!anyShip)
            {
                ShowDockNotice("Assign a ship, or choose a fleet from storage.");
                return false;
            }

            if (_slotShips[FlagShipIndex] == null)
            {
                ShowDockNotice("Put a ship in the Flag Ship slot.");
                return false;
            }

            if (FleetIsAway())
            {
                ShowDockNotice("That fleet is already at sea.");
                return false;
            }

            if (!TrySaveFleet())
                return false;

            PendingLaunch.Capture(_slotShips, FlagShipIndex, fleetName);
            FleetGovernor.Instance?.TakeLaunch(
                PendingLaunch.FleetName,
                PendingLaunch.Ships,
                PendingLaunch.FlagShipIndex);
            ActiveFleets.Launch(fleetName, _slotShips, ActiveFleets.FreeRoamScene);
            return true;
        }

        private void LaunchFleet()
        {
            if (!PrepareLaunch())
                return;

            CloseDock();
            GetComponent<HarbourHUD>()?.HideAllUI();

            if (IMGUILoadingOverlay.Instance != null)
                IMGUILoadingOverlay.Instance.TriggerLoadingScreen();

            if (SceneLoader.Instance != null)
                _ = SceneLoader.Instance.BeginSceneTransition(worldSceneGroupIndex);
            else
                Debug.LogError("[Dock] SceneLoader missing.");
        }

        private void LaunchFleetAndStay()
        {
            if (!PrepareLaunch())
                return;

            RefreshFleetStorageList();
            RefreshAllSlotButtons();
            ShowDockNotice("Fleet sent to sea. You are still in the Dock.");
        }
        
        private Color FleetTextColor(FleetBlueprint fleet)
        {
            bool away = FleetNameIsAway(fleet.fleetName);
            int ships = 0;
            int dead = 0;
            bool hurt = false;

            if (fleet.ships != null)
            {
                foreach (var ship in fleet.ships)
                {
                    if (ship == null)
                        continue;

                    float current = ship.currentHealth;
                    float max = ship.totalHealth > 0f ? ship.totalHealth : 100f;
                    if (!string.IsNullOrEmpty(ship.saveId)
                        && ShipHealthFile.TryGet(ship.saveId, out float savedCurrent, out float savedMax))
                    {
                        current = savedCurrent;
                        max = savedMax;
                    }

                    ships++;
                    if (current <= 0f)
                        dead++;
                    else if (current < max)
                        hurt = true;
                }
            }

            if (ships > 0 && dead == ships)
                return new Color(0.95f, 0.28f, 0.24f);
            if (hurt || dead > 0)
                return new Color(1f, 0.55f, 0.12f);
            if (away)
                return Color.cyan;
            return Color.white;
        }

        private void RefreshFleetStorageList()
        {
            if (_dockPanel == null) return;

            int count = fleetInventory != null ? fleetInventory.fleets.Count : 0;

            for (int i = 0; i < StorageSlotCount; i++)
            {
                var fleet = i < count ? fleetInventory.fleets[i] : null;
                var frame = _dockPanel.Q<VisualElement>($"StorageFrame_{i}");

                var nameLabel = _dockPanel.Q<Label>($"StorageName_{i}");
                var status = _dockPanel.Q<Label>($"StorageStatus_{i}");
                Color tone = fleet != null ? FleetTextColor(fleet) : Color.white;

                if (nameLabel != null)
                {
                    nameLabel.text = fleet != null ? fleet.fleetName : "";
                    nameLabel.style.color = tone;
                    nameLabel.style.fontSize = 15;
                }

                if (status != null)
                {
                    bool away = fleet != null && FleetNameIsAway(fleet.fleetName);
                    status.text = fleet == null ? "" : away ? "At sea" : "In dock";
                    status.style.color = tone;
                    status.style.fontSize = 13;
                }

                if (frame == null) continue;

                var flag = fleet != null && fleet.flagIndex >= 0 && fleet.flagIndex < fleet.ships.Length
                    ? fleet.ships[fleet.flagIndex]
                    : null;
                var sprite = flag != null
                    ? (flag.storageImage != null ? flag.storageImage : flag.hull?.hullImage)
                    : null;

                frame.style.backgroundImage = sprite != null
                    ? new StyleBackground(sprite)
                    : new StyleBackground(StyleKeyword.None);
                frame.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
        }

        private void LoadStoredFleet(int index)
        {
            if (fleetInventory == null || index < 0 || index >= fleetInventory.fleets.Count)
                return;

            var fleet = fleetInventory.fleets[index];

            if (FleetNameIsAway(fleet.fleetName))
            {
                Debug.Log($"[Dock] '{fleet.fleetName}' is at sea.");
                return;
            }

            if (_fleetNameField != null)
                _fleetNameField.value = fleet.fleetName;

            for (int i = 0; i < FleetSize; i++)
            {
                var ship = fleet.ships != null && i < fleet.ships.Length ? fleet.ships[i] : null;
                _slotShips[i] = ship;
                _slotOccupied[i] = ship != null;
                RefreshSlotButton(i);
                ApplyDockSlotPortrait(i);
            }

            Debug.Log($"<color=lime>[Fleet] Loaded '{fleet.fleetName}'</color>");
            RefreshFlagshipHealth();
            RefreshAllSlotHealthBars();
            RefreshShipStatusLabels();
        }
        
        private VisualElement CreateSelectedShipInfoPanel()
        {
            var frame = new VisualElement { name = "SelectedShipInfoFrame" };
            frame.style.flexGrow = 1;
            frame.style.flexShrink = 0;
            frame.style.minHeight = 140;
            frame.style.marginTop = 16;
            frame.style.alignItems = Align.Center;
            frame.style.justifyContent = Justify.FlexStart;
            frame.style.paddingTop = 16;
            frame.style.paddingBottom = 16;
            frame.style.paddingLeft = 20;
            frame.style.paddingRight = 20;
            frame.style.backgroundColor = new Color(0.05f, 0.08f, 0.18f, 0.92f);
            frame.style.borderTopWidth = 2;
            frame.style.borderRightWidth = 2;
            frame.style.borderBottomWidth = 2;
            frame.style.borderLeftWidth = 2;
            frame.style.borderTopColor = new Color(0.4f, 0.7f, 1f);
            frame.style.borderRightColor = new Color(0.4f, 0.7f, 1f);
            frame.style.borderBottomColor = new Color(0.4f, 0.7f, 1f);
            frame.style.borderLeftColor = new Color(0.4f, 0.7f, 1f);
            frame.style.borderTopLeftRadius = 8;
            frame.style.borderTopRightRadius = 8;
            frame.style.borderBottomLeftRadius = 8;
            frame.style.borderBottomRightRadius = 8;

            _selectedHealthLabel = new Label("Health");
            _selectedHealthLabel.style.fontSize = 13;
            _selectedHealthLabel.style.color = new Color(0.7f, 0.85f, 1f);
            _selectedHealthLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _selectedHealthLabel.style.marginBottom = 4;
            frame.Add(_selectedHealthLabel);

            _selectedHealthValue = new Label("3000 / 5000");
            _selectedHealthValue.style.fontSize = 20;
            _selectedHealthValue.style.color = Color.white;
            _selectedHealthValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            _selectedHealthValue.style.unityTextAlign = TextAnchor.MiddleCenter;
            _selectedHealthValue.style.marginBottom = 14;
            frame.Add(_selectedHealthValue);

            _selectedShipName = new Label("No Ship Selected");
            _selectedShipName.style.fontSize = 18;
            _selectedShipName.style.color = Color.cyan;
            _selectedShipName.style.unityFontStyleAndWeight = FontStyle.Bold;
            _selectedShipName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _selectedShipName.style.marginBottom = 12;
            frame.Add(_selectedShipName);

            _selectedWeight = AddInfoLine(frame, "Weight", "0 t");
            _selectedFuel = AddInfoLine(frame, "Fuel", "0");
            _selectedCargo = AddInfoLine(frame, "Cargo Hold", "0 / 0");

            RefreshFlagshipHealth();
            return frame;
        }

        private void RefreshFlagshipHealth()
        {
            var ship = _slotShips[FlagShipIndex];

            if (_selectedShipName != null)
                _selectedShipName.text = ship != null ? ship.shipName : "No Ship Selected";

            if (ship == null)
            {
                if (_selectedHealthValue != null)
                    _selectedHealthValue.text = "— / —";
                if (_selectedWeight != null)
                    _selectedWeight.text = "Weight:  0 t";
                if (_selectedFuel != null)
                    _selectedFuel.text = "Fuel:  0";
                if (_selectedCargo != null)
                    _selectedCargo.text = "Cargo Hold:  0 / 0";
                RefreshRepairSelection();
                return;
            }

            float max = ship.totalHealth > 0f ? ship.totalHealth : 100f;
            float current = max;

            var store = new JsonShipSaveStore();
            if (store.TryRead(out var data) && data?.ships != null)
            {
                foreach (var record in data.ships)
                {
                    if (record.id != ship.saveId)
                        continue;

                    if (record.maxHealth > 0f)
                        max = record.maxHealth;
                    current = record.currentHealth;
                    break;
                }
            }

            if (_selectedHealthValue != null)
                _selectedHealthValue.text = $"{current:0} / {max:0}";
            if (_selectedWeight != null)
                _selectedWeight.text = $"Weight:  {ship.totalWeight:0} t";
            if (_selectedFuel != null)
                _selectedFuel.text = "Fuel:  0";
            if (_selectedCargo != null)
                _selectedCargo.text = "Cargo Hold:  0 / 0";
            RefreshRepairSelection();
        }

        private void UpdateRepairTimer(float current, float max)
        {
            if (current >= max)
            {
                _repairReady = false;
                _repairRunning = false;
                return;
            }

            _repairRunning = false;
            _repairReady = true;
            _repairSecondsRemaining = ((max - current) / 100f) * 5f;
            SetRepairTimerText(_repairSecondsRemaining);
        }

        private void BeginRepairs()
        {
            if (_repairRunning || !_repairReady || _repairSecondsRemaining <= 0f)
                return;

            _repairTargets.Clear();
            _repairTargets.AddRange(SelectedOccupiedSlots());
            if (_repairTargets.Count == 0)
                return;

            _repairRunning = true;
        }

        private void RepairInstantly()
        {
            var slots = SelectedOccupiedSlots();
            if (slots.Count == 0)
                return;

            _repairRunning = false;
            _repairTargets.Clear();
            RepairSlotsToFull(slots);
            RefreshFlagshipHealth();
        }

        private void Update()
        {
            if (!_repairRunning)
                return;

            _repairSecondsRemaining -= Time.deltaTime;
            if (_repairSecondsRemaining > 0f)
            {
                SetRepairTimerText(_repairSecondsRemaining);
                return;
            }

            _repairSecondsRemaining = 0f;
            _repairRunning = false;
            SetRepairTimerText(0f);
            CompleteRepair();
        }

        private void CompleteRepair()
        {
            var slots = new List<int>(_repairTargets);
            _repairTargets.Clear();
            if (slots.Count == 0)
                return;

            RepairSlotsToFull(slots);
            _repairReady = false;
            RefreshFlagshipHealth();
        }

        // Writes currentHealth = maxHealth for each slot's ShipBuildRecord, then refreshes that slot's bar.
        private void RepairSlotsToFull(List<int> slots)
        {
            var store = new JsonShipSaveStore();
            if (!store.TryRead(out var data) || data?.ships == null)
                return;

            bool changed = false;
            foreach (int slot in slots)
            {
                var ship = slot >= 0 && slot < FleetSize && _slotOccupied[slot] ? _slotShips[slot] : null;
                if (ship == null || string.IsNullOrEmpty(ship.saveId))
                    continue;

                foreach (var record in data.ships)
                {
                    if (record.id != ship.saveId)
                        continue;

                    float max = record.maxHealth > 0f
                        ? record.maxHealth
                        : (ship.totalHealth > 0f ? ship.totalHealth : 100f);
                    record.maxHealth = max;
                    record.currentHealth = max;
                    changed = true;
                    break;
                }
            }

            if (changed)
                store.Write(data);

            foreach (int slot in slots)
                RefreshSlotHealthBar(slot);
        }

        // ---- Slot selection for repair ----

        private void ToggleSlotSelection(int index)
        {
            if (index < 0 || index >= FleetSize) return;

            if (!_selectedSlots.Remove(index))
                _selectedSlots.Add(index);

            ApplySlotSelectionVisual(index);
            RefreshRepairSelection();
        }

        private void SelectFleetSlots()
        {
            for (int i = 0; i < FleetSize; i++)
            {
                if (_slotOccupied[i] && _slotShips[i] != null)
                    _selectedSlots.Add(i);
                ApplySlotSelectionVisual(i);
            }

            RefreshRepairSelection();
        }

        private void ApplySlotSelectionVisual(int index)
        {
            var frame = _slotFrames[index];
            if (frame == null) return;

            bool selected = _selectedSlots.Contains(index);
            Color c = selected ? Color.cyan : SlotBorderColor;
            float w = selected ? 3f : 2f;
            frame.style.borderTopColor = c;
            frame.style.borderRightColor = c;
            frame.style.borderBottomColor = c;
            frame.style.borderLeftColor = c;
            frame.style.borderTopWidth = w;
            frame.style.borderRightWidth = w;
            frame.style.borderBottomWidth = w;
            frame.style.borderLeftWidth = w;
        }

        private List<int> SelectedOccupiedSlots()
        {
            var result = new List<int>();
            for (int i = 0; i < FleetSize; i++)
            {
                if (_selectedSlots.Contains(i) && _slotOccupied[i] && _slotShips[i] != null)
                    result.Add(i);
            }
            return result;
        }

        private float MissingHealth(int slot)
        {
            var ship = _slotOccupied[slot] ? _slotShips[slot] : null;
            if (ship == null) return 0f;

            float max = ship.totalHealth > 0f ? ship.totalHealth : 100f;
            float current = max;
            if (!string.IsNullOrEmpty(ship.saveId)
                && ShipHealthFile.TryGet(ship.saveId, out float savedCurrent, out float savedMax))
            {
                max = savedMax;
                current = savedCurrent;
            }

            return Mathf.Max(0f, max - current);
        }

        // Display only: Iron = 10 per 10 missing health, rounded up per ship. Timer = 5 s per 100 missing.
        private void RefreshRepairSelection()
        {
            int iron = 0;
            float missingTotal = 0f;
            foreach (int slot in SelectedOccupiedSlots())
            {
                float missing = MissingHealth(slot);
                missingTotal += missing;
                iron += Mathf.CeilToInt(missing / 10f) * 10;
            }

            if (_ironCostLabel != null)
                _ironCostLabel.text = iron.ToString();

            if (_repairRunning)
                return;

            if (missingTotal > 0f)
            {
                UpdateRepairTimer(0f, missingTotal);
            }
            else
            {
                _repairReady = false;
                _repairSecondsRemaining = 0f;
                SetRepairTimerText(0f);
            }
        }

        private void SetRepairTimerText(float seconds)
        {
            if (_repairTimerLabel == null)
                return;

            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            _repairTimerLabel.text = $"{total / 60:00}:{total % 60:00}";
        }

        private static Label AddInfoLine(VisualElement parent, string title, string value)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginBottom = 6;

            var label = new Label($"{title}:  {value}");
            label.name = $"Info_{title}";
            label.style.fontSize = 14;
            label.style.color = Color.white;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(label);
            parent.Add(row);
            return label;
        }

        private VisualElement CreateFleetRow()
        {
            var row = new VisualElement { name = "FleetRow" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.FlexEnd;
            row.style.marginBottom = 16;

            for (int i = 0; i < FleetSize; i++)
                row.Add(CreateSlotColumn(i));

            return row;
        }

        private VisualElement CreateSlotColumn(int index)
        {
            var col = new VisualElement { name = $"FleetSlot_{index}" };
            col.style.alignItems = Align.Center;
            col.style.marginLeft = 10;
            col.style.marginRight = 10;

            var flagLabel = new Label(index == FlagShipIndex ? "Flag Ship" : " ");
            flagLabel.style.height = 36;
            flagLabel.style.minWidth = 92;
            flagLabel.style.fontSize = 13;
            flagLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            flagLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            flagLabel.style.color = index == FlagShipIndex ? Color.cyan : Color.clear;
            flagLabel.style.marginBottom = 6;
            col.Add(flagLabel);

            var frame = new VisualElement { name = $"SlotFrame_{index}" };
            frame.style.width = 88;
            frame.style.height = 88;
            frame.style.backgroundColor = new Color(0.12f, 0.16f, 0.30f, 0.95f);
            frame.style.borderTopWidth = 2;
            frame.style.borderRightWidth = 2;
            frame.style.borderBottomWidth = 2;
            frame.style.borderLeftWidth = 2;
            frame.style.borderTopColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderRightColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderBottomColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.borderLeftColor = new Color(0.4f, 0.8f, 1f, 0.9f);
            frame.style.position = Position.Relative;
            frame.style.overflow = Overflow.Hidden;
            
            ApplyHexSprite(frame);

            int frameIndex = index;
            frame.pickingMode = PickingMode.Position;
            frame.RegisterCallback<ClickEvent>(_ => ToggleSlotSelection(frameIndex));

            _slotFrames[index] = frame;
            ApplySlotSelectionVisual(index);
            col.Add(frame);

            var healthTrack = new VisualElement { name = $"SlotHealthTrack_{index}" };
            healthTrack.style.width = 88;
            healthTrack.style.height = 6;
            healthTrack.style.marginTop = 6;
            healthTrack.style.backgroundColor = new Color(0.05f, 0.06f, 0.10f, 0.95f);
            healthTrack.style.borderTopLeftRadius = 3;
            healthTrack.style.borderTopRightRadius = 3;
            healthTrack.style.borderBottomLeftRadius = 3;
            healthTrack.style.borderBottomRightRadius = 3;
            healthTrack.style.overflow = Overflow.Hidden;
            healthTrack.pickingMode = PickingMode.Ignore;

            var healthFill = new VisualElement { name = $"SlotHealthFill_{index}" };
            healthFill.style.height = Length.Percent(100);
            healthFill.style.width = Length.Percent(0);
            healthFill.style.backgroundColor = new Color(0.25f, 0.80f, 0.35f);
            healthFill.pickingMode = PickingMode.Ignore;
            healthTrack.Add(healthFill);

            _slotHealthTracks[index] = healthTrack;
            _slotHealthFills[index] = healthFill;
            col.Add(healthTrack);

            var btn = new Button();
            btn.style.minWidth = 92;
            btn.style.height = 36;
            btn.style.marginTop = 8;
            btn.style.fontSize = 13;
            btn.style.color = Color.white;
            btn.style.backgroundColor = new Color(0.18f, 0.22f, 0.38f);
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;

            int captured = index;
            btn.clicked += () => OnSlotButtonClicked(captured);
            _slotButtons[index] = btn;
            col.Add(btn);

            RefreshSlotHealthBar(index);
            return col;
        }

        // Slot health bar: ShipHealthFile first, else totalHealth for both. Empty slot hides the bar.
        private void RefreshSlotHealthBar(int index)
        {
            if (index < 0 || index >= FleetSize) return;

            var track = _slotHealthTracks[index];
            var fill = _slotHealthFills[index];
            if (track == null || fill == null) return;

            var ship = _slotOccupied[index] ? _slotShips[index] : null;
            if (ship == null)
            {
                fill.style.width = Length.Percent(0);
                track.style.visibility = Visibility.Hidden;
                return;
            }

            float max = ship.totalHealth > 0f ? ship.totalHealth : 100f;
            float current = max;
            if (!string.IsNullOrEmpty(ship.saveId)
                && ShipHealthFile.TryGet(ship.saveId, out float savedCurrent, out float savedMax))
            {
                max = savedMax;
                current = savedCurrent;
            }

            float pct = max > 0f ? Mathf.Clamp01(current / max) * 100f : 0f;
            fill.style.width = Length.Percent(pct);
            track.style.visibility = Visibility.Visible;
        }

        private void RefreshAllSlotHealthBars()
        {
            for (int i = 0; i < FleetSize; i++)
                RefreshSlotHealthBar(i);
        }

        private void ApplyHexSprite(VisualElement frame)
        {
            if (hexSlotSprite == null) return;

            frame.style.backgroundImage = new StyleBackground(hexSlotSprite);
            frame.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            frame.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            frame.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        }

        private void OnSlotButtonClicked(int index)
        {
            if (FleetIsAway())
            {
                Debug.Log("[Dock] That fleet is out.");
                return;
            }

            if (_slotOccupied[index])
            {
                _slotOccupied[index] = false;
                _slotShips[index] = null;
                ApplyDockSlotPortrait(index);
                RefreshSlotButton(index);
                RefreshFlagshipHealth();
                RefreshSlotHealthBar(index);
                RefreshShipStatusLabels();
                Debug.Log($"DockHUD: slot {index} emptied");
                return;
            }

            _pendingDockSlot = index;
            OpenMyShipsPanel();
        }

        private void RefreshAllSlotButtons()
        {
            for (int i = 0; i < FleetSize; i++)
                RefreshSlotButton(i);
        }

        private static bool FleetNameIsAway(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            ActiveFleets.Load();
            if (ActiveFleets.Current?.fleets == null)
                return false;

            foreach (var fleet in ActiveFleets.Current.fleets)
            {
                if (fleet == null || fleet.fleetName != name)
                    continue;

                return fleet.sceneName == ActiveFleets.FreeRoamScene
                    || fleet.sceneName == ActiveFleets.CombatScene;
            }

            return false;
        }

        private bool FleetIsAway()
        {
            string name = _fleetNameField != null ? _fleetNameField.value.Trim() : "";
            return FleetNameIsAway(name);
        }

        private void RefreshSlotButton(int index)
        {
            if (_slotButtons[index] == null)
                return;

            if (FleetIsAway() && _slotOccupied[index])
            {
                _slotButtons[index].text = "Away";
                return;
            }

            _slotButtons[index].text = _slotOccupied[index] ? "Remove Ship" : "Add Ship";
        }

        private VisualElement CreateCostsBlock()
        {
            var block = new VisualElement { name = "CostsBlock" };
            block.style.alignItems = Align.Center;
            block.style.marginBottom = 36;
            block.style.flexShrink = 0;

            var header = new Label("Costs");
            header.style.fontSize = 18;
            header.style.color = Color.white;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.unityTextAlign = TextAnchor.MiddleCenter;
            header.style.marginBottom = 10;
            block.Add(header);

            var grid = new VisualElement { name = "MaterialsGrid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            grid.style.width = Length.Percent(90f);

            for (int i = 0; i < MaterialNames.Length; i++)
                grid.Add(CreateMaterialCell(MaterialNames[i]));

            block.Add(grid);
            return block;
        }

        private VisualElement CreateMaterialCell(string materialName)
        {
            var cell = new VisualElement { name = $"Material_{materialName}" };
            cell.style.width = Length.Percent(31f);
            cell.style.flexDirection = FlexDirection.Row;
            cell.style.alignItems = Align.Center;
            cell.style.marginBottom = 8;
            cell.style.marginRight = 6;
            cell.style.paddingTop = 4;
            cell.style.paddingBottom = 4;
            cell.style.paddingLeft = 6;
            cell.style.paddingRight = 6;

            var check = new Toggle { name = $"Check_{materialName}", value = false };
            check.style.marginRight = 6;
            cell.Add(check);

            var amount = new Label("0");
            amount.name = $"Amount_{materialName}";
            amount.style.flexGrow = 1;
            amount.style.fontSize = 14;
            amount.style.color = Color.white;
            amount.style.borderBottomWidth = 1;
            amount.style.borderBottomColor = new Color(0.75f, 0.85f, 1f, 0.85f);
            amount.style.paddingBottom = 2;
            amount.style.marginRight = 8;
            cell.Add(amount);
            if (materialName == "Iron")
                _ironCostLabel = amount;
            
            var def = walletHolder != null && walletHolder.Catalog != null
                ? walletHolder.Catalog.Get(materialName)
                : null;

            var nameLab = new Label(def != null && !string.IsNullOrEmpty(def.displayName)
                ? def.displayName
                : materialName);
            nameLab.name = $"CostName_{materialName}";
            nameLab.style.fontSize = 11;
            nameLab.style.color = new Color(0.7f, 0.85f, 1f);
            nameLab.style.flexShrink = 0;
            nameLab.style.marginRight = 6;
            cell.Add(nameLab);
            

            var icon = new VisualElement { name = $"Icon_{materialName}" };
            icon.style.width = 22;
            icon.style.height = 22;
            icon.style.backgroundColor = new Color(0.25f, 0.32f, 0.48f, 0.9f);
            icon.style.borderTopLeftRadius = 4;
            icon.style.borderTopRightRadius = 4;
            icon.style.borderBottomLeftRadius = 4;
            icon.style.borderBottomRightRadius = 4;
            icon.style.flexShrink = 0;
            
            
            icon.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            icon.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            icon.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            
            cell.Add(icon);

            
            amount.text = "0";

            // var def = walletHolder != null && walletHolder.Catalog != null
            //     ? walletHolder.Catalog.Get(materialName)
            //     : null;
            if (def?.icon != null)
            {
                icon.style.backgroundImage = new StyleBackground(def.icon);
                icon.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
                icon.style.backgroundColor = Color.clear;
            }

            return cell;
            
            
        }

        private VisualElement CreateRepairBlock()
        {
            var row = new VisualElement { name = "RepairBlock" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.FlexStart;
            row.style.marginTop = 52;
            row.style.flexShrink = 0;

            row.Add(CreateBeginRepairsColumn());
            row.Add(CreateInstantRepairColumn());

            var selectFleet = new Button { text = "Select Fleet" };
            selectFleet.name = "SelectFleetChip";
            selectFleet.style.alignSelf = Align.FlexEnd;
            selectFleet.style.marginLeft = 24;
            selectFleet.style.height = 30;
            selectFleet.style.fontSize = 13;
            selectFleet.style.color = Color.white;
            selectFleet.style.backgroundColor = new Color(0.15f, 0.34f, 0.30f);
            selectFleet.style.borderTopLeftRadius = 15;
            selectFleet.style.borderTopRightRadius = 15;
            selectFleet.style.borderBottomLeftRadius = 15;
            selectFleet.style.borderBottomRightRadius = 15;
            selectFleet.clicked += SelectFleetSlots;
            row.Add(selectFleet);
            return row;
        }

        private VisualElement CreateBeginRepairsColumn()
        {
            var col = new VisualElement();
            col.style.alignItems = Align.Center;
            col.style.marginRight = 40;

            var btn = new Button { text = "Begin Repairs" };
            StyleRepairButton(btn);
            btn.clicked += BeginRepairs;
            col.Add(btn);

            var timerBox = new VisualElement { name = "RepairTimerBox" };
            StyleValueBox(timerBox);
            timerBox.style.marginTop = 8;

            _repairTimerLabel = new Label("00:00");
            _repairTimerLabel.style.fontSize = 16;
            _repairTimerLabel.style.color = Color.white;
            _repairTimerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            timerBox.Add(_repairTimerLabel);
            col.Add(timerBox);
            return col;
        }

        private VisualElement CreateInstantRepairColumn()
        {
            var col = new VisualElement();
            col.style.alignItems = Align.Center;

            var btn = new Button { text = "Repair Instantly" };
            StyleRepairButton(btn);
            btn.clicked += RepairInstantly;
            col.Add(btn);

            var costRow = new VisualElement();
            costRow.style.flexDirection = FlexDirection.Row;
            costRow.style.alignItems = Align.Center;
            costRow.style.marginTop = 8;

            var coin = new VisualElement { name = "CoinIcon" };
            coin.style.width = 28;
            coin.style.height = 28;
            coin.style.marginRight = 8;
            coin.style.backgroundColor = new Color(0.55f, 0.45f, 0.12f, 0.95f);
            coin.style.borderTopLeftRadius = 14;
            coin.style.borderTopRightRadius = 14;
            coin.style.borderBottomLeftRadius = 14;
            coin.style.borderBottomRightRadius = 14;
            if (coinSprite != null)
            {
                coin.style.backgroundImage = new StyleBackground(coinSprite);
                coin.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            costRow.Add(coin);

            var costBox = new VisualElement { name = "InstantRepairCostBox" };
            StyleValueBox(costBox);

            var costLabel = new Label("0");
            costLabel.style.fontSize = 16;
            costLabel.style.color = Color.white;
            costLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            costBox.Add(costLabel);
            costRow.Add(costBox);

            col.Add(costRow);
            return col;
        }

        private static void StyleRepairButton(Button btn)
        {
            btn.style.minWidth = 170;
            btn.style.height = 42;
            btn.style.fontSize = 15;
            btn.style.color = Color.white;
            btn.style.backgroundColor = new Color(0.18f, 0.22f, 0.38f);
            btn.style.borderTopLeftRadius = 6;
            btn.style.borderTopRightRadius = 6;
            btn.style.borderBottomLeftRadius = 6;
            btn.style.borderBottomRightRadius = 6;
        }

        private static void StyleValueBox(VisualElement box)
        {
            box.style.minWidth = 110;
            box.style.height = 32;
            box.style.justifyContent = Justify.Center;
            box.style.alignItems = Align.Center;
            box.style.backgroundColor = new Color(0.08f, 0.12f, 0.24f, 0.95f);
            box.style.borderTopWidth = 1;
            box.style.borderRightWidth = 1;
            box.style.borderBottomWidth = 1;
            box.style.borderLeftWidth = 1;
            box.style.borderTopColor = new Color(0.4f, 0.7f, 1f, 0.6f);
            box.style.borderRightColor = new Color(0.4f, 0.7f, 1f, 0.6f);
            box.style.borderBottomColor = new Color(0.4f, 0.7f, 1f, 0.6f);
            box.style.borderLeftColor = new Color(0.4f, 0.7f, 1f, 0.6f);
            box.style.borderTopLeftRadius = 4;
            box.style.borderTopRightRadius = 4;
            box.style.borderBottomLeftRadius = 4;
            box.style.borderBottomRightRadius = 4;
        }
    }
}