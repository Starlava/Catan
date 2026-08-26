using UnityEngine;

namespace Catan.Board
{
    /// <summary>Tag component placed on a spawned corner marker so a raycast can find its Vertex.</summary>
    public class VertexMarker : MonoBehaviour
    {
        public Vertex Vertex;
    }

    /// <summary>Tag component placed on a spawned edge marker so a raycast can find its Edge.</summary>
    public class EdgeMarker : MonoBehaviour
    {
        public Edge Edge;
    }

    /// <summary>Tag component placed on a spawned hex marker (robber targeting) so a raycast can find its tile.</summary>
    public class HexMarker : MonoBehaviour
    {
        public HexTile Tile;
    }
}
