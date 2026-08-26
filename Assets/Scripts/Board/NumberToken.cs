using TMPro;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Drives the number shown on a token prefab. Put this on the token root and drag its
    /// child <see cref="TMP_Text"/> (a world-space "Text - TextMeshPro" object) into
    /// <see cref="Label"/>. Font, size and colours are all editable here in the Inspector.
    /// </summary>
    public class NumberToken : MonoBehaviour
    {
        [Tooltip("The world-space TextMeshPro child that displays the number.")]
        public TMP_Text Label;

        [Header("Text style")]
        [Tooltip("Leave empty to use TextMeshPro's default font asset.")]
        public TMP_FontAsset Font;
        public float FontSize = 8f;

        [Header("Colours")]
        public Color NormalColor = Color.black;
        [Tooltip("Used for the high-probability 6 and 8.")]
        public Color RedColor = new Color(0.75f, 0.10f, 0.10f);

        /// <summary>Called by BoardView when the token is placed.</summary>
        public void SetValue(int number, bool isRed)
        {
            if (Label == null) return;

            if (Font != null) Label.font = Font;
            Label.fontSize = FontSize;
            Label.alignment = TextAlignmentOptions.Center;
            Label.text = number.ToString();
            Label.color = isRed ? RedColor : NormalColor;

            if (Label.GetComponent<FaceCamera>() == null)
                Label.gameObject.AddComponent<FaceCamera>();
        }
    }
}
