using System.Collections.Generic;
using UnityEngine;

namespace Catan.Core
{
    /// <summary>
    /// Axial hex coordinate (pointy-top orientation) with cube-coordinate helpers.
    /// The board lies flat on the world XZ plane; +y is up.
    /// See https://www.redblobgames.com/grids/hexagons/ for the math.
    /// </summary>
    public readonly struct Hex
    {
        public readonly int Q;
        public readonly int R;
        public int S => -Q - R;

        public Hex(int q, int r)
        {
            Q = q;
            R = r;
        }

        /// <summary>The six neighbour directions in axial coords (pointy-top).</summary>
        public static readonly Hex[] Directions =
        {
            new Hex(1, 0),   // 0: E
            new Hex(1, -1),  // 1: NE
            new Hex(0, -1),  // 2: NW
            new Hex(-1, 0),  // 3: W
            new Hex(-1, 1),  // 4: SW
            new Hex(0, 1),   // 5: SE
        };

        public Hex Neighbor(int direction) => this + Directions[((direction % 6) + 6) % 6];

        public static Hex operator +(Hex a, Hex b) => new Hex(a.Q + b.Q, a.R + b.R);
        public static Hex operator -(Hex a, Hex b) => new Hex(a.Q - b.Q, a.R - b.R);

        public int Distance(Hex other)
        {
            var d = this - other;
            return (Mathf.Abs(d.Q) + Mathf.Abs(d.R) + Mathf.Abs(d.S)) / 2;
        }

        /// <summary>Centre of this hex in world space for a pointy-top layout of the given size (circumradius).</summary>
        public Vector3 ToWorld(float size)
        {
            float x = size * (Mathf.Sqrt(3f) * Q + Mathf.Sqrt(3f) / 2f * R);
            float z = size * (1.5f * R);
            return new Vector3(x, 0f, -z); // negate z so +R reads as "up the screen" under a top-down camera
        }

        /// <summary>All hexes within <paramref name="radius"/> of the origin (a radius-2 disc == the 19-hex Catan board).</summary>
        public static IEnumerable<Hex> Disc(int radius)
        {
            for (int q = -radius; q <= radius; q++)
            {
                int rMin = Mathf.Max(-radius, -q - radius);
                int rMax = Mathf.Min(radius, -q + radius);
                for (int r = rMin; r <= rMax; r++)
                    yield return new Hex(q, r);
            }
        }

        public override string ToString() => $"({Q},{R})";

        public override bool Equals(object obj) => obj is Hex h && h.Q == Q && h.R == R;
        public override int GetHashCode() => (Q * 397) ^ R;
    }
}
