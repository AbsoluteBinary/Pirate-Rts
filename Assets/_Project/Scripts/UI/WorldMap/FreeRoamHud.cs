using _Project.Scripts.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace _Project.Scripts.UI.WorldMap
{
    // Look-only prototype HUD for the free-roam scene. No data and no click behaviour.
    public class FreeRoamHud : MonoBehaviour
    {
        [SerializeField] private UiPalette palette;
        [SerializeField] private PanelRenderer panelRenderer;

        [Header("Dock Icons")]
        [SerializeField] private Sprite homeIcon;
        [SerializeField] private Sprite resourcesIcon;
        [SerializeField] private Sprite garrisonIcon;
        [SerializeField] private Sprite bookmarkIcon;
        [SerializeField] private Sprite scienceIcon;
        [SerializeField] private Sprite locateIcon;

        private void OnEnable()
        {
            if (panelRenderer == null)
                panelRenderer = GetComponent<PanelRenderer>();

            if (panelRenderer == null)
            {
                Debug.LogError("FreeRoamHud: PanelRenderer is missing.", this);
                return;
            }

            panelRenderer.RegisterUIReloadCallback(OnUIReady);
        }

        private void OnDisable()
        {
            if (panelRenderer != null)
                panelRenderer.UnregisterUIReloadCallback(OnUIReady);
        }

        private void OnUIReady(PanelRenderer renderer, VisualElement root)
        {
            root.Clear();

            if (palette == null || palette.font == null)
            {
                Debug.LogError("FreeRoamHud: UiPalette or palette.font is missing. Nothing drawn.", this);
                return;
            }

            root.pickingMode = PickingMode.Ignore;
            root.Add(BuildResourceBar());
            root.Add(BuildTargetPanel());
            root.Add(BuildDockBar());
        }

        // A. Top resource bar, top center.
        private VisualElement BuildResourceBar()
        {
            var wrapper = new VisualElement { name = "FreeRoamResourceBarWrapper" };
            wrapper.style.position = Position.Absolute;
            wrapper.style.top = palette.space8;
            wrapper.style.left = 0;
            wrapper.style.right = 0;
            wrapper.style.alignItems = Align.Center;
            wrapper.pickingMode = PickingMode.Ignore;

            var bar = new VisualElement { name = "FreeRoamResourceBar" };
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.backgroundColor = palette.panel;
            SetRadius(bar, palette.radiusPanel);
            SetPadding(bar, palette.space8);

            bar.Add(MakeLabel("Iron  1,240", palette.numberSize, palette.text));
            Label wood = MakeLabel("Wood  860", palette.numberSize, palette.text);
            wood.style.marginLeft = palette.space16;
            bar.Add(wood);
            Label gold = MakeLabel("Gold  40", palette.numberSize, palette.text);
            gold.style.marginLeft = palette.space16;
            bar.Add(gold);

            wrapper.Add(bar);
            return wrapper;
        }

        // B. Target panel, upper right.
        private VisualElement BuildTargetPanel()
        {
            var panel = new VisualElement { name = "FreeRoamTargetPanel" };
            panel.style.position = Position.Absolute;
            panel.style.top = palette.space16;
            panel.style.right = palette.space16;
            panel.style.width = 280;
            panel.style.flexDirection = FlexDirection.Column;
            panel.style.backgroundColor = palette.panel;
            SetBorder(panel, palette.border, 1);
            SetRadius(panel, palette.radiusPanel);
            SetPadding(panel, palette.space16);

            var header = new VisualElement { name = "FreeRoamTargetHeader" };
            header.style.backgroundColor = palette.panelHeader;
            SetRadius(header, palette.radiusRow);
            SetPadding(header, palette.space8);
            header.style.marginBottom = palette.space8;
            header.Add(MakeLabel("Iron Garrison", palette.titleSize, palette.text));
            panel.Add(header);

            panel.Add(MakeLabel("Repair", palette.bodySize, palette.textMuted));
            panel.Add(MakeLabel("14:32", palette.numberSize, palette.text));

            Label resources = MakeLabel("Resources", palette.bodySize, palette.textMuted);
            resources.style.marginTop = palette.space8;
            panel.Add(resources);
            panel.Add(MakeLabel("Iron  620 / 1,000", palette.numberSize, palette.text));

            var attack = new Button { name = "FreeRoamAttackTargetButton", text = "Attack Target" };
            attack.style.backgroundColor = palette.accent;
            attack.style.color = palette.text;
            attack.style.unityFont = palette.font;
            attack.style.fontSize = palette.bodySize;
            SetRadius(attack, palette.radiusRow);
            SetBorder(attack, palette.border, 0);
            attack.style.height = 36;
            attack.style.width = Length.Percent(100);
            attack.style.marginTop = palette.space16;
            attack.style.marginLeft = 0;
            attack.style.marginRight = 0;
            attack.style.marginBottom = 0;
            panel.Add(attack);

            return panel;
        }

        // C. Centre-bottom dock. A long hexagon bar flush with the bottom edge, with six hex buttons. Nothing is clickable.
        private const float DockButtonWidth = 56f;
        private const float DockButtonHeight = 65f;   // pointy-top hex: 56 * 2 / sqrt(3)
        private const float DockBarHeight = 82f;      // button height + space8 above and below
        private const float DockEdgeWidth = 2f;
        private const float DockIconSize = 28f;

        private VisualElement BuildDockBar()
        {
            var wrapper = new VisualElement { name = "DockBarWrapper" };
            wrapper.style.position = Position.Absolute;
            wrapper.style.left = 0;
            wrapper.style.right = 0;
            wrapper.style.bottom = 0;
            wrapper.style.alignItems = Align.Center;
            wrapper.pickingMode = PickingMode.Ignore;

            Sprite[] icons = { homeIcon, resourcesIcon, garrisonIcon, bookmarkIcon, scienceIcon, locateIcon };
            string[] names = { "Home", "Resources", "Garrison", "Bookmark", "Science", "Locate" };

            float rowWidth = icons.Length * DockButtonWidth + (icons.Length - 1) * palette.space8;
            float slant = DockBarHeight / Mathf.Sqrt(3f);
            float barWidth = rowWidth + 2f * slant + 2f * palette.space16;

            var bar = new VisualElement { name = "DockBar" };
            bar.style.width = barWidth;
            bar.style.height = DockBarHeight;
            bar.style.marginTop = 0;
            bar.style.marginBottom = 0;
            bar.style.marginLeft = 0;
            bar.style.marginRight = 0;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.justifyContent = Justify.Center;
            bar.pickingMode = PickingMode.Ignore;
            bar.generateVisualContent += DrawDockBar;

            for (int i = 0; i < icons.Length; i++)
                bar.Add(MakeDockButton(names[i], icons[i], i > 0));

            wrapper.Add(bar);
            return wrapper;
        }

        private Button MakeDockButton(string slot, Sprite icon, bool gapBefore)
        {
            var button = new Button { name = $"Dock_{slot}", text = string.Empty };
            button.style.width = DockButtonWidth;
            button.style.height = DockButtonHeight;
            button.style.backgroundColor = StyleKeyword.None;
            button.style.backgroundImage = StyleKeyword.None;
            SetBorder(button, palette.dockBorder, 0);
            SetRadius(button, 0);
            button.style.marginTop = 0;
            button.style.marginBottom = 0;
            button.style.marginRight = 0;
            button.style.marginLeft = gapBefore ? palette.space8 : 0;
            button.style.paddingTop = 0;
            button.style.paddingBottom = 0;
            button.style.paddingLeft = 0;
            button.style.paddingRight = 0;
            button.style.alignItems = Align.Center;
            button.style.justifyContent = Justify.Center;
            button.generateVisualContent += DrawDockHex;

            if (icon != null)
            {
                var image = new Image { name = $"Dock_{slot}_Icon", sprite = icon, scaleMode = ScaleMode.ScaleToFit };
                image.style.width = DockIconSize;
                image.style.height = DockIconSize;
                image.pickingMode = PickingMode.Ignore;
                button.Add(image);
            }

            return button;
        }

        // Long hexagon: bottom edge full width, top edge shorter. The slanted ends meet the top edge at 120 degrees.
        // Horizontal inset at the top = height / tan(60) = height / sqrt(3).
        private void DrawDockBar(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            float w = r.width;
            float h = r.height;
            if (w <= 0f || h <= 0f)
                return;

            float inset = h / Mathf.Sqrt(3f);
            Painter2D p = ctx.painter2D;

            Color solid = palette.dockFill;
            Color edge = solid;
            edge.a = 0.55f;

            // Solid dockFill across the bar, with a thin inner-edge fade (about 10px) on all four sides.
            // Outer ring is dockFill at 0.55 alpha, the inner shape is solid dockFill.
            const float fade = 10f;
            float sqrt3 = Mathf.Sqrt(3f);
            float innerTopX = (h + fade) / sqrt3;     // inner corner on the top edge, offset from the left slant
            float innerBottomX = sqrt3 * fade;        // inner corner on the bottom edge, offset from the left slant

            MeshWriteData mesh = ctx.Allocate(8, 30);
            // Outer corners 0-3: top-left, top-right, bottom-right, bottom-left.
            mesh.SetNextVertex(new Vertex { position = new Vector3(inset, 0f, Vertex.nearZ), tint = edge });
            mesh.SetNextVertex(new Vertex { position = new Vector3(w - inset, 0f, Vertex.nearZ), tint = edge });
            mesh.SetNextVertex(new Vertex { position = new Vector3(w, h, Vertex.nearZ), tint = edge });
            mesh.SetNextVertex(new Vertex { position = new Vector3(0f, h, Vertex.nearZ), tint = edge });
            // Inner corners 4-7, same order.
            mesh.SetNextVertex(new Vertex { position = new Vector3(innerTopX, fade, Vertex.nearZ), tint = solid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(w - innerTopX, fade, Vertex.nearZ), tint = solid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(w - innerBottomX, h - fade, Vertex.nearZ), tint = solid });
            mesh.SetNextVertex(new Vertex { position = new Vector3(innerBottomX, h - fade, Vertex.nearZ), tint = solid });

            // Solid centre.
            ushort[] indices =
            {
                4, 5, 6,  6, 7, 4,
                // Top band, right band, bottom band, left band.
                0, 1, 5,  5, 4, 0,
                1, 2, 6,  6, 5, 1,
                2, 3, 7,  7, 6, 2,
                3, 0, 4,  4, 7, 3,
            };
            foreach (ushort i in indices)
                mesh.SetNextIndex(i);

            // Edge along the left slant, the top, and the right slant. No line along the bottom.
            p.strokeColor = palette.dockBorder;
            p.lineWidth = DockEdgeWidth;
            p.lineJoin = LineJoin.Miter;
            p.lineCap = LineCap.Butt;
            p.BeginPath();
            p.MoveTo(new Vector2(DockEdgeWidth * 0.5f, h));
            p.LineTo(new Vector2(inset, DockEdgeWidth * 0.5f));
            p.LineTo(new Vector2(w - inset, DockEdgeWidth * 0.5f));
            p.LineTo(new Vector2(w - DockEdgeWidth * 0.5f, h));
            p.Stroke();
        }

        // Pointy-top hexagon, inset by half the stroke so the 2px edge stays inside the element.
        private void DrawDockHex(MeshGenerationContext ctx)
        {
            Rect r = ctx.visualElement.contentRect;
            float w = r.width;
            float h = r.height;
            if (w <= 0f || h <= 0f)
                return;

            float inset = DockEdgeWidth * 0.5f;
            float left = inset;
            float right = w - inset;
            float top = inset;
            float bottom = h - inset;
            float midX = w * 0.5f;
            float quarterTop = top + (bottom - top) * 0.25f;
            float quarterBottom = top + (bottom - top) * 0.75f;

            Painter2D p = ctx.painter2D;
            p.BeginPath();
            p.MoveTo(new Vector2(midX, top));
            p.LineTo(new Vector2(right, quarterTop));
            p.LineTo(new Vector2(right, quarterBottom));
            p.LineTo(new Vector2(midX, bottom));
            p.LineTo(new Vector2(left, quarterBottom));
            p.LineTo(new Vector2(left, quarterTop));
            p.ClosePath();

            p.fillColor = palette.dockFill;
            p.Fill();

            p.strokeColor = palette.dockBorder;
            p.lineWidth = DockEdgeWidth;
            p.lineJoin = LineJoin.Miter;
            p.Stroke();
        }

        private Label MakeLabel(string text, int size, Color color)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = color;
            label.style.unityFont = palette.font;
            label.style.marginLeft = 0;
            label.style.marginRight = 0;
            label.style.marginTop = 0;
            label.style.marginBottom = 0;
            label.style.paddingLeft = 0;
            label.style.paddingRight = 0;
            label.style.paddingTop = 0;
            label.style.paddingBottom = 0;
            return label;
        }

        private static void SetRadius(VisualElement e, int r)
        {
            e.style.borderTopLeftRadius = r;
            e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = r;
            e.style.borderBottomRightRadius = r;
        }

        private static void SetPadding(VisualElement e, int p)
        {
            e.style.paddingTop = p;
            e.style.paddingBottom = p;
            e.style.paddingLeft = p;
            e.style.paddingRight = p;
        }

        private static void SetBorder(VisualElement e, Color c, int w)
        {
            e.style.borderTopColor = c;
            e.style.borderBottomColor = c;
            e.style.borderLeftColor = c;
            e.style.borderRightColor = c;
            e.style.borderTopWidth = w;
            e.style.borderBottomWidth = w;
            e.style.borderLeftWidth = w;
            e.style.borderRightWidth = w;
        }
    }
}
