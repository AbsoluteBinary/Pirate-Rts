using UnityEngine;

namespace _Project.Scripts.UI
{
    [CreateAssetMenu(menuName = "UI/Ui Palette", fileName = "UiPalette")]
    public class UiPalette : ScriptableObject
    {
        [Header("Color")]
        public Color steel = new Color(0.620f, 0.741f, 0.871f, 1f);
        public Color panel = new Color(0.16f, 0.22f, 0.32f, 0.94f);
        public Color panelHeader = new Color(0.22f, 0.32f, 0.46f, 1f);
        public Color border = new Color(0.45f, 0.62f, 0.78f, 1f);
        public Color text = Color.white;
        public Color textMuted = new Color(0.75f, 0.82f, 0.88f, 1f);
        public Color accent = new Color(0.35f, 0.75f, 0.95f, 1f);
        public Color danger = new Color(0.86f, 0.28f, 0.28f, 1f);
        public Color warning = new Color(0.93f, 0.76f, 0.28f, 1f);
        public Color disabled = new Color(0.45f, 0.48f, 0.52f, 1f);

        [Header("Type")]
        public int titleSize = 18;
        public int bodySize = 14;
        public int numberSize = 16;
        public Font font;

        [Header("Space")]
        public int space4 = 4;
        public int space8 = 8;
        public int space16 = 16;

        [Header("Radius")]
        public int radiusRow = 4;
        public int radiusPanel = 6;

        [Header("Dock")]
        public Color dockBorder = new Color(1f, 0.55f, 0.12f, 1f);
        public Color dockFill = new Color(0.620f, 0.741f, 0.871f, 1f);
    }
}
