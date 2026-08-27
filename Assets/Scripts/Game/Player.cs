using System.Collections.Generic;
using System.Linq;
using Catan.Core;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>One held development card. Kept as an object (not a raw enum) so a card can carry
    /// state — today just "can it be played yet", and a seam for the future knight-unit expansion.</summary>
    public class DevCard
    {
        public DevCardType Type;
        public bool Playable; // false the turn it's bought

        public DevCard(DevCardType type, bool playable)
        {
            Type = type;
            Playable = playable;
        }
    }

    /// <summary>A single participant in the hotseat game.</summary>
    public class Player
    {
        public int Id;
        public string Name;
        public Color Color;

        /// <summary>Cards in hand, indexed by <see cref="ResourceType"/> (index 0 = None, unused).</summary>
        public readonly int[] Resources = new int[6];

        /// <summary>Development cards held (including hidden victory-point cards).</summary>
        public readonly List<DevCard> DevCards = new();
        /// <summary>Knights played over the game — drives Largest Army.</summary>
        public int KnightsPlayed;
        /// <summary>Bread (knights expansion): upkeep-only currency; can't build or buy dev cards with it.</summary>
        public int Bread;

        public int VictoryPointCards => DevCards.Count(c => c.Type == DevCardType.VictoryPoint);

        public Player(int id, Color color)
        {
            Id = id;
            Color = color;
            Name = $"Player {id + 1}";
        }

        public void AddResource(ResourceType type, int amount = 1)
        {
            if (type != ResourceType.None) Resources[(int)type] += amount;
        }

        public int ResourceCount(ResourceType type) => Resources[(int)type];
        public int TotalCards => Resources.Sum();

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
