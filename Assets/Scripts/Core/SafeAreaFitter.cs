using UnityEngine;

namespace PostureCheck
{
    /// <summary>
    /// Fits its RectTransform to <see cref="Screen.safeArea"/> (inside a full-screen parent), and again when the
    /// screen size or safe area changes. Made by <see cref="Ui.SafeArea"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect m_Area;
        Vector2Int m_Screen;

        void Update()
        {
            if (Screen.safeArea != m_Area || m_Screen.x != Screen.width || m_Screen.y != Screen.height) Fit();
        }

        public void Fit()
        {
            m_Area = Screen.safeArea;
            m_Screen = new Vector2Int(Screen.width, Screen.height);
            var rt = (RectTransform)transform;
            if (m_Screen.x <= 0 || m_Screen.y <= 0)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
            }
            else
            {
                rt.anchorMin = new Vector2(m_Area.xMin / m_Screen.x, m_Area.yMin / m_Screen.y);
                rt.anchorMax = new Vector2(m_Area.xMax / m_Screen.x, m_Area.yMax / m_Screen.y);
            }
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
