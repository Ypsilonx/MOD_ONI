using UnityEngine;
using UnityEngine.UI;

namespace PyCPU
{
    /// <summary>
    /// Neviditelná plocha herního UI pod oknem editoru. IMGUI okno herní UI nevidí, takže by klik v editoru
    /// zmáčkl i tlačítko hry schované pod ním (třeba „Rozebrat“ v detailu budovy).
    /// </summary>
    internal sealed class ClickShield
    {
        /// <summary>Pořadí vykreslení: nad veškerým UI hry.</summary>
        private const int SortingOrder = 30000;

        private readonly GameObject root;
        private readonly RectTransform area;

        /// <summary>Vytvoří skrytou plochu.</summary>
        /// <param name="parent">Objekt, se kterým má plocha zaniknout.</param>
        public ClickShield(Transform parent)
        {
            root = new GameObject("PyCpuEditorShield");
            root.transform.SetParent(parent, false);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            root.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Area");
            panel.transform.SetParent(root.transform, false);
            panel.AddComponent<Image>().color = Color.clear;
            area = (RectTransform)panel.transform;
            // Levý horní roh jako počátek, stejně jako souřadnice okna.
            area.anchorMin = area.anchorMax = area.pivot = new Vector2(0, 1);
            root.SetActive(false);
        }

        /// <summary>Zapne plochu a srovná ji s oknem.</summary>
        /// <param name="window">Obdélník okna v souřadnicích GUI (pixely).</param>
        public void SetRect(Rect window)
        {
            if (!root.activeSelf)
                root.SetActive(true);
            area.anchoredPosition = new Vector2(window.x, -window.y);
            area.sizeDelta = window.size;
        }

        /// <summary>Vypne plochu. Při ukončení hry už může být zničená.</summary>
        public void Hide()
        {
            if (root != null)
                root.SetActive(false);
        }
    }
}
