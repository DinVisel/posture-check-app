using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>Vertical two-colour gradient on a UI graphic's vertices (works with sliced images).</summary>
    [DisallowMultipleComponent]
    public class UiGradient : BaseMeshEffect
    {
        Color m_Top = Color.white, m_Bottom = Color.white;

        public void Set(Color top, Color bottom)
        {
            m_Top = top;
            m_Bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var rect = graphic.rectTransform.rect;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y);
                v.color = (Color32)((Color)v.color * Color.Lerp(m_Bottom, m_Top, t));
                vh.SetUIVertex(v, i);
            }
        }
    }
}
