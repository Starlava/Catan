using System.Collections.Generic;
using System.Linq;
using Catan.Core;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Builds a random-but-legal Catan board: shuffled terrain, standard number-token
    /// distribution (6/8 never adjacent), and 9 harbors of shuffled type at fixed coastal spots.
    /// </summary>
    public static class BoardGenerator
    {
        // 4 forest, 4 pasture, 4 field, 3 hills, 3 mountains, 1 desert = 19 tiles.
        private static readonly TerrainType[] TerrainBag =
            Repeat(TerrainType.Forest, 4)
                .Concat(Repeat(TerrainType.Pasture, 4))
                .Concat(Repeat(TerrainType.Field, 4))
                .Concat(Repeat(TerrainType.Hills, 3))
                .Concat(Repeat(TerrainType.Mountains, 3))
                .Concat(Repeat(TerrainType.Desert, 1))
                .ToArray();

        // Standard token bag for the 18 non-desert hexes (no 7).
        private static readonly int[] NumberBag =
            { 2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12 };

        // Nine coastal anchor hexes (ring of the radius-2 board), spread around the perimeter.
        private static readonly Hex[] HarborAnchors =
        {
            new Hex(2, 0), new Hex(1, 1), new Hex(-1, 2), new Hex(-2, 2), new Hex(-2, 1),
            new Hex(-2, 0), new Hex(0, -2), new Hex(1, -2), new Hex(2, -2),
        };

        // 4 generic (3:1) + one 2:1 for each resource = 9 harbors.
        private static readonly HarborType[] HarborBag =
        {
            HarborType.Generic, HarborType.Generic, HarborType.Generic, HarborType.Generic,
            HarborType.Lumber, HarborType.Wool, HarborType.Grain, HarborType.Brick, HarborType.Ore,
        };

        /// <summary>Generate a board. Pass a seed for a reproducible layout, or null for a fresh random one.</summary>
        public static BoardData Generate(int? seed = null)
        {
            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            var board = new BoardData();

            // --- Terrain ---
            var positions = Hex.Disc(2).ToList();          // the 19 hexes
            var terrains = TerrainBag.ToList();
            Shuffle(terrains, rng);

            for (int i = 0; i < positions.Count; i++)
            {
                board.Tiles.Add(new HexTile
                {
                    Coord = positions[i],
                    Terrain = terrains[i],
                    HasRobber = terrains[i] == TerrainType.Desert,
                });
            }

            AssignNumbers(board, rng);
            AssignHarbors(board, rng);
            return board;
        }

        private static void AssignNumbers(BoardData board, System.Random rng)
        {
            var landTiles = board.Tiles.Where(t => t.Terrain != TerrainType.Desert).ToList();

            // Reshuffle the token bag until no two red (6/8) tokens sit on adjacent hexes.
            const int maxAttempts = 2000;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                var numbers = NumberBag.ToList();
                Shuffle(numbers, rng);
                for (int i = 0; i < landTiles.Count; i++)
                    landTiles[i].Number = numbers[i];

                if (!HasAdjacentReds(landTiles))
                    return;
            }
            // Extremely unlikely to reach here; last shuffle stands as a fallback.
            Debug.LogWarning("[Catan] Could not satisfy the 6/8 adjacency rule; using last layout.");
        }

        private static bool HasAdjacentReds(List<HexTile> landTiles)
        {
            var reds = landTiles.Where(t => t.IsRedNumber).ToList();
            for (int i = 0; i < reds.Count; i++)
                for (int j = i + 1; j < reds.Count; j++)
                    if (reds[i].Coord.Distance(reds[j].Coord) == 1)
                        return true;
            return false;
        }

        private static void AssignHarbors(BoardData board, System.Random rng)
        {
            var types = HarborBag.ToList();
            Shuffle(types, rng);

            var occupied = new HashSet<Hex>(board.Tiles.Select(t => t.Coord));

            for (int i = 0; i < HarborAnchors.Length; i++)
            {
                var anchor = HarborAnchors[i];
                board.Harbors.Add(new Harbor
                {
                    AnchorHex = anchor,
                    OutwardDir = OutwardSeaDirection(anchor, occupied),
                    Type = types[i],
                });
            }
        }

        /// <summary>Pick the neighbour direction that points off-board and most directly away from the centre.</summary>
        private static int OutwardSeaDirection(Hex hex, HashSet<Hex> onBoard)
        {
            Vector3 radial = hex.ToWorld(1f).normalized;
            int best = 0;
            float bestDot = float.NegativeInfinity;
            for (int dir = 0; dir < 6; dir++)
            {
                if (onBoard.Contains(hex.Neighbor(dir)))
                    continue; // that edge faces another land hex, not the sea
                Vector3 edge = (hex.Neighbor(dir).ToWorld(1f) - hex.ToWorld(1f)).normalized;
                float dot = Vector3.Dot(edge, radial);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = dir;
                }
            }
            return best;
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private static IEnumerable<TerrainType> Repeat(TerrainType t, int n) => Enumerable.Repeat(t, n);
    }
}
