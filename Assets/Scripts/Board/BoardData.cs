using System.Collections.Generic;
using Catan.Core;

namespace Catan.Board
{
    /// <summary>A single land hex: its position, terrain, dice number and robber state.</summary>
    public class HexTile
    {
        public Hex Coord;
        public TerrainType Terrain;
        public int Number;       // 2..12, or 0 for the desert (no token)
        public bool HasRobber;   // the robber starts on the desert

        public ResourceType Resource => Terrain.Resource();

        /// <summary>6 and 8 are the "red" high-probability numbers.</summary>
        public bool IsRedNumber => Number == 6 || Number == 8;
    }

    /// <summary>A harbor anchored to a coastal hex, facing out over a sea edge.</summary>
    public class Harbor
    {
        public Hex AnchorHex;   // the land hex the harbor sits beside
        public int OutwardDir;  // direction index (0..5) of the sea edge it faces
        public HarborType Type;

        /// <summary>The two coastal corners that grant this harbor's trade rate (filled by BoardGraph).</summary>
        public readonly List<Vertex> Vertices = new();
    }

    /// <summary>The full generated board: 19 land hexes plus 9 harbors.</summary>
    public class BoardData
    {
        public readonly List<HexTile> Tiles = new();
        public readonly List<Harbor> Harbors = new();

        public HexTile TileAt(Hex h) => Tiles.Find(t => t.Coord.Equals(h));
    }
}
