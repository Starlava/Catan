using UnityEngine;

namespace Catan.Core
{
    /// <summary>The five tradeable resources plus the barren desert.</summary>
    public enum ResourceType
    {
        None,   // desert produces nothing
        Lumber, // from forest
        Wool,   // from pasture
        Grain,  // from field
        Brick,  // from hills
        Ore,    // from mountains
    }

    /// <summary>Terrain painted on each of the 19 land hexes.</summary>
    public enum TerrainType
    {
        Forest,   // Lumber
        Pasture,  // Wool
        Field,    // Grain
        Hills,    // Brick
        Mountains,// Ore
        Desert,   // nothing (robber starts here)
    }

    /// <summary>What occupies a board corner. Specializations (knights expansion) replace the city upgrade.</summary>
    public enum Building
    {
        None,
        Settlement,
        City,       // 2 VP, double yield, garrisons 2
        Outpost,    // 1 VP, garrisons 3 free knights, robber can't touch adjacent hexes
        Bakery,     // 1 VP, converts wheat → bread
        Blacksmith, // 1 VP, arms stationed knights
    }

    /// <summary>The five base-game development cards.</summary>
    public enum DevCardType
    {
        Knight,
        VictoryPoint,
        RoadBuilding,
        YearOfPlenty,
        Monopoly,
    }

    /// <summary>Harbor trade type. Generic == 3:1; the rest are 2:1 for that one resource.</summary>
    public enum HarborType
    {
        Generic, // 3:1 any resource
        Lumber,  // 2:1 lumber
        Wool,    // 2:1 wool
        Grain,   // 2:1 grain
        Brick,   // 2:1 brick
        Ore,     // 2:1 ore
    }

    public static class CatanTypes
    {
        public static ResourceType Resource(this TerrainType t) => t switch
        {
            TerrainType.Forest => ResourceType.Lumber,
            TerrainType.Pasture => ResourceType.Wool,
            TerrainType.Field => ResourceType.Grain,
            TerrainType.Hills => ResourceType.Brick,
            TerrainType.Mountains => ResourceType.Ore,
            _ => ResourceType.None,
        };

        /// <summary>Base tile colour for the procedural hex material.</summary>
        public static Color Color(this TerrainType t) => t switch
        {
            TerrainType.Forest => new Color(0.13f, 0.42f, 0.16f),   // deep green
            TerrainType.Pasture => new Color(0.55f, 0.78f, 0.34f),  // light green
            TerrainType.Field => new Color(0.92f, 0.78f, 0.28f),    // wheat gold
            TerrainType.Hills => new Color(0.72f, 0.36f, 0.20f),    // brick orange-brown
            TerrainType.Mountains => new Color(0.53f, 0.55f, 0.60f),// grey stone
            TerrainType.Desert => new Color(0.86f, 0.78f, 0.55f),   // sand
            _ => UnityEngine.Color.magenta,
        };

        public static Color Color(this HarborType h) => h switch
        {
            HarborType.Generic => new Color(0.90f, 0.90f, 0.95f),
            HarborType.Lumber => new Color(0.13f, 0.42f, 0.16f),
            HarborType.Wool => new Color(0.55f, 0.78f, 0.34f),
            HarborType.Grain => new Color(0.92f, 0.78f, 0.28f),
            HarborType.Brick => new Color(0.72f, 0.36f, 0.20f),
            HarborType.Ore => new Color(0.53f, 0.55f, 0.60f),
            _ => UnityEngine.Color.white,
        };

        /// <summary>Short label shown on the harbor marker, e.g. "3:1" or "2:1 Ore".</summary>
        public static string Label(this HarborType h) =>
            h == HarborType.Generic ? "3:1" : $"2:1\n{h}";

        /// <summary>The specific resource a 2:1 harbor trades, or None for a generic 3:1 harbor.</summary>
        public static ResourceType Resource(this HarborType h) => h switch
        {
            HarborType.Lumber => ResourceType.Lumber,
            HarborType.Wool => ResourceType.Wool,
            HarborType.Grain => ResourceType.Grain,
            HarborType.Brick => ResourceType.Brick,
            HarborType.Ore => ResourceType.Ore,
            _ => ResourceType.None,
        };
    }
}
