using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Generates the flat hexagon mesh for a terrain tile so a freshly-created prefab shows a hex
    /// immediately. Edit Size/Height in the Inspector, swap the MeshRenderer's material, or add
    /// child models (trees, mountains…) to design each terrain however you like. Delete this
    /// component entirely if you replace the tile with your own authored mesh.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class HexTileVisual : MonoBehaviour
    {
        [Tooltip("Circumradius of the hexagon. Leave a little smaller than the config HexSize for a gap between tiles.")]
        public float Size = 0.94f;
        public float Height = 0.2f;

        [Tooltip("Optional tint applied on top of the material (via a property block) so you can colour-code without making six materials.")]
        public Color Tint = Color.white;

        private MaterialPropertyBlock _mpb;

        private void OnEnable() => Rebuild();
        private void OnValidate() => Rebuild();

        public void Rebuild()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = HexMeshBuilder.Build(Size, Height);

            var mr = GetComponent<MeshRenderer>();
            if (mr != null)
            {
                _mpb ??= new MaterialPropertyBlock();
                mr.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", Tint);
                _mpb.SetColor("_Color", Tint);
                mr.SetPropertyBlock(_mpb);
            }
        }
    }
}
