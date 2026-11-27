using UnityEngine;
using UnityEngine.UI;

namespace PostureCheck
{
    /// <summary>Frees a generated background texture with its image.</summary>
    public class DestroyTexture : MonoBehaviour
    {
        void OnDestroy()
        {
            var img = GetComponent<RawImage>();
            if (img != null && img.texture != null) Destroy(img.texture);
        }
    }
}
