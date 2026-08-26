using System.Collections.Generic;
using System.Linq;
using Catan.Core;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>A corner of the board where settlements/cities go. Shared by up to three hexes.</summary>
    public class Vertex
    {
        public int Id;
        public Vector3 WorldPos;                       // y = 0; centre of the corner
        public readonly List<Hex> Hexes = new();       // 1..3 surrounding hexes (may include off-board)
        public readonly List<HexTile> Tiles = new();   // the on-board tiles among Hexes (for production)
        public readonly List<Vertex> Adjacent = new(); // vertices one edge away (the distance rule)
        public readonly List<Edge> Edges = new();      // incident edges

        public int OwnerId = -1;
        public Building Building = Building.None;

        public bool IsEmpty => OwnerId < 0;
    }

    /// <summary>An edge of the board where roads go. Shared by up to two hexes; connects two vertices.</summary>
    public class Edge
    {
        public int Id;
        public Vertex A;
        public Vertex B;
        public readonly List<Edge> Adjacent = new(); // edges sharing a vertex with this one

        public int OwnerId = -1; // road owner, or -1

        public Vector3 WorldPos => Vector3.Lerp(A.WorldPos, B.WorldPos, 0.5f);
        public bool IsEmpty => OwnerId < 0;
        public bool Touches(Vertex v) => A == v || B == v;
        public Vertex Other(Vertex v) => v == A ? B : A;
    }

    /// <summary>
    /// The corner/edge graph over the 19 hexes: 54 vertices and 72 edges, de-duplicated so a corner
    /// shared by three hexes is one <see cref="Vertex"/>. Topology is fixed; only terrain/numbers vary.
    /// Vertices/edges are identified exactly by the SET of hexes that meet there (integer, no float rounding),
    /// while world positions come from averaging those hexes' centres so they stay consistent with the tiles.
    /// </summary>
    public class BoardGraph
    {
        public readonly List<Vertex> Vertices = new();
        public readonly List<Edge> Edges = new();

        // Corner i (matching HexMeshBuilder's 60*i+30° corners) is shared with these two neighbour directions.
        private static readonly (int, int)[] CornerDirs =
        {
            (0, 5), (5, 4), (4, 3), (3, 2), (2, 1), (1, 0),
        };

        // The two corners that bound the edge toward neighbour direction d.
        private static readonly (int, int)[] EdgeCorners =
        {
            (0, 5), // dir 0
            (4, 5), // dir 1
            (3, 4), // dir 2
            (2, 3), // dir 3
            (1, 2), // dir 4
            (0, 1), // dir 5
        };

        public static BoardGraph Build(BoardData board, float hexSize)
        {
            var graph = new BoardGraph();
            var vertexByKey = new Dictionary<string, Vertex>();
            var edgeByKey = new Dictionary<string, Edge>();

            // Pass 1: create every vertex from each on-board hex's six corners.
            foreach (var tile in board.Tiles)
                for (int corner = 0; corner < 6; corner++)
                    graph.GetOrCreateVertex(tile.Coord, corner, board, hexSize, vertexByKey);

            // Pass 2: create every edge and link it to its two endpoint vertices.
            foreach (var tile in board.Tiles)
                for (int dir = 0; dir < 6; dir++)
                    graph.GetOrCreateEdge(tile.Coord, dir, board, hexSize, vertexByKey, edgeByKey);

            // Link each harbor to the two coastal corners that grant its trade rate.
            foreach (var harbor in board.Harbors)
            {
                var (cA, cB) = EdgeCorners[harbor.OutwardDir];
                harbor.Vertices.Add(graph.GetOrCreateVertex(harbor.AnchorHex, cA, board, hexSize, vertexByKey));
                harbor.Vertices.Add(graph.GetOrCreateVertex(harbor.AnchorHex, cB, board, hexSize, vertexByKey));
            }

            // Pass 3: derive vertex-vertex adjacency and edge-edge adjacency from the shared vertices/edges.
            foreach (var e in graph.Edges)
            {
                if (!e.A.Adjacent.Contains(e.B)) e.A.Adjacent.Add(e.B);
                if (!e.B.Adjacent.Contains(e.A)) e.B.Adjacent.Add(e.A);
            }
            foreach (var v in graph.Vertices)
                foreach (var e1 in v.Edges)
                    foreach (var e2 in v.Edges)
                        if (e1 != e2 && !e1.Adjacent.Contains(e2))
                            e1.Adjacent.Add(e2);

            return graph;
        }

        private Vertex GetOrCreateVertex(Hex hex, int corner, BoardData board, float hexSize,
            Dictionary<string, Vertex> byKey)
        {
            var (dA, dB) = CornerDirs[corner];
            var hexes = new[] { hex, hex.Neighbor(dA), hex.Neighbor(dB) };
            string key = HexSetKey(hexes);

            if (byKey.TryGetValue(key, out var existing))
                return existing;

            var v = new Vertex { Id = Vertices.Count };
            Vector3 sum = Vector3.zero;
            foreach (var h in hexes)
            {
                v.Hexes.Add(h);
                sum += h.ToWorld(hexSize);
                var tile = board.TileAt(h);
                if (tile != null) v.Tiles.Add(tile);
            }
            v.WorldPos = sum / hexes.Length;

            byKey[key] = v;
            Vertices.Add(v);
            return v;
        }

        private void GetOrCreateEdge(Hex hex, int dir, BoardData board, float hexSize,
            Dictionary<string, Vertex> vertexByKey, Dictionary<string, Edge> edgeByKey)
        {
            var hexes = new[] { hex, hex.Neighbor(dir) };
            string key = HexSetKey(hexes);
            if (edgeByKey.ContainsKey(key)) return;

            var (cA, cB) = EdgeCorners[dir];
            var vA = GetOrCreateVertex(hex, cA, board, hexSize, vertexByKey);
            var vB = GetOrCreateVertex(hex, cB, board, hexSize, vertexByKey);

            var e = new Edge { Id = Edges.Count, A = vA, B = vB };
            if (!vA.Edges.Contains(e)) vA.Edges.Add(e);
            if (!vB.Edges.Contains(e)) vB.Edges.Add(e);

            edgeByKey[key] = e;
            Edges.Add(e);
        }

        /// <summary>Order-independent key for a set of hexes (sorted by q then r).</summary>
        private static string HexSetKey(IEnumerable<Hex> hexes)
        {
            return string.Join("|", hexes
                .OrderBy(h => h.Q).ThenBy(h => h.R)
                .Select(h => $"{h.Q},{h.R}"));
        }
    }
}
