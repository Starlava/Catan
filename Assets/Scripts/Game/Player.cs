using UnityEngine;

namespace Catan.Game
{
    /// <summary>A single participant in the hotseat game.</summary>
    public class Player
    {
        public int Id;
        public string Name;
        public Color Color;

        public Player(int id, Color color)
        {
            Id = id;
            Color = color;
            Name = $"Player {id + 1}";
        }

        /// <summary>Distinct player colours (supports up to 6 for the future extension).</summary>
        public static readonly Color[] Palette =
        {
            new Color(0.85f, 0.20f, 0.20f), // red
            new Color(0.20f, 0.45f, 0.85f), // blue
            new Color(0.95f, 0.95f, 0.95f), // white
            new Color(0.95f, 0.60f, 0.15f), // orange
            new Color(0.25f, 0.70f, 0.35f), // green
            new Color(0.55f, 0.30f, 0.70f), // purple
        };
    }
}
