using Catan.Core;
using TMPro;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Drives a harbor prefab's label and (optionally) tints its marker to match the trade type.
    /// Put this on the harbor root, drag in the label TextMeshPro and the marker Renderer.
    /// </summary>
    public class HarborVisual : MonoBehaviour
    {
        [Tooltip("The world-space TextMeshPro showing e.g. \"3:1\" or \"2:1 Ore\".")]
        public TMP_Text Label;
        [Tooltip("Leave empty to use TextMeshPro's default font asset.")]
        public TMP_FontAsset Font;

        [Tooltip("Optional: a renderer tinted to the resource colour.")]
        public Renderer Marker;
        public bool TintMarker = true;

        private MaterialPropertyBlock _mpb;

        public void SetType(HarborType type)
        {
            if (Label != null)
            {
                if (Font != null) Label.font = Font;
                Label.alignment = TextAlignmentOptions.Center;
                Label.text = type.Label();

                if (Label.GetComponent<FaceCamera>() == null)
                    Label.gameObject.AddComponent<FaceCamera>();
            }

            if (TintMarker && Marker != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                Marker.GetPropertyBlock(_mpb);
                var c = type.Color();
                _mpb.SetColor("_BaseColor", c);
                _mpb.SetColor("_Color", c);
                Marker.SetPropertyBlock(_mpb);
            }
        }
    }
}
