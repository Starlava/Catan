using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Keeps a label oriented to the main camera so text is always upright and never mirrored.
    /// With a straight-down camera this lays the text flat on the board; if the camera is later
    /// tilted the label turns to stay readable.
    /// </summary>
    public class FaceCamera : MonoBehaviour
    {
        private Camera _cam;

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null) transform.rotation = _cam.transform.rotation;
        }
    }
}
