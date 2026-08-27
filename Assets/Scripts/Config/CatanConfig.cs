using Catan.Core;
using UnityEngine;

namespace Catan.Config
{
    /// <summary>
    /// Central, designer-facing configuration for the game. Create one asset
    /// (Assets > Create > Catan > Catan Config) and place it in a folder named
    /// "Resources" so it loads automatically at play time. Everything the game
    /// spawns or styles is wired here, so you rarely need to touch code to reskin.
    /// </summary>
    [CreateAssetMenu(menuName = "Catan/Catan Config", fileName = "CatanConfig")]
    public class CatanConfig : ScriptableObject
    {
        [Header("Board Layout")]
        [Tooltip("World distance between adjacent hex centres. Your terrain prefabs should be roughly this circumradius.")]
        public float HexSize = 1f;
        [Tooltip("Height above the tile top where tokens / robber / harbors sit.")]
        public float PieceElevation = 0.22f;
        [Tooltip("Height for the clickable placement markers. Raise it if markers hide behind tall pieces.")]
        public float MarkerElevation = 0.2f;

        [Header("Terrain Prefabs (one per terrain type)")]
        public GameObject ForestPrefab;
        public GameObject PasturePrefab;
        public GameObject FieldPrefab;
        public GameObject HillsPrefab;
        public GameObject MountainsPrefab;
        public GameObject DesertPrefab;

        [Header("Piece Prefabs")]
        [Tooltip("Needs a NumberToken component so its value can be set.")]
        public GameObject NumberTokenPrefab;
        public GameObject RobberPrefab;
        [Tooltip("Needs a HarborVisual component so its type can be set.")]
        public GameObject HarborPrefab;

        [Header("Knights Expansion (optional)")]
        [Tooltip("Enable the knight-military expansion layer. Off = base game exactly as before.")]
        public bool KnightsExpansion;
        [Tooltip("Token for a garrisoned knight; tinted to the owner.")]
        public GameObject KnightPrefab;
        [Tooltip("Specialization building pieces (fall back to the settlement piece if unassigned).")]
        public GameObject OutpostPrefab;
        public GameObject BakeryPrefab;
        public GameObject BlacksmithPrefab;

        [Header("Placement Prefabs")]
        [Tooltip("Small clickable marker shown on each buildable corner. Needs a collider.")]
        public GameObject VertexMarkerPrefab;
        [Tooltip("Small clickable marker shown on each buildable edge. Needs a collider. Long axis along local +Z.")]
        public GameObject EdgeMarkerPrefab;
        [Tooltip("Tinted to the owning player when built.")]
        public GameObject SettlementPrefab;
        public GameObject CityPrefab;
        [Tooltip("Long axis along local +Z; tinted to the owning player.")]
        public GameObject RoadPrefab;
        [Tooltip("Clickable marker on each hex when moving the robber. Needs a collider. Optional — falls back to the vertex marker.")]
        public GameObject HexMarkerPrefab;

        [Header("UI")]
        [Tooltip("A Canvas prefab whose root has a GameUI component with its references wired.")]
        public GameObject UiPrefab;

        [Header("Resource Card Art (shown on the hand cards)")]
        public Sprite LumberSprite;
        public Sprite WoolSprite;
        public Sprite GrainSprite;
        public Sprite BrickSprite;
        public Sprite OreSprite;

        [Header("Development Card Art")]
        public Sprite KnightSprite;
        public Sprite VictoryPointSprite;
        public Sprite RoadBuildingSprite;
        public Sprite YearOfPlentySprite;
        public Sprite MonopolySprite;

        [Header("Camera")]
        public float CameraHeight = 16f;
        [Range(20f, 90f)] [Tooltip("90 = straight down; lower tilts the board toward you.")]
        public float CameraTilt = 90f;
        public float CameraFieldOfView = 55f;
        public Color SeaColor = new Color(0.16f, 0.38f, 0.55f);

        [Header("Players")]
        public Color[] PlayerColors =
        {
            new Color(0.85f, 0.20f, 0.20f),
            new Color(0.20f, 0.45f, 0.85f),
            new Color(0.95f, 0.95f, 0.95f),
            new Color(0.95f, 0.60f, 0.15f),
        };

        public Sprite GetResourceSprite(ResourceType resource) => resource switch
        {
            ResourceType.Lumber => LumberSprite,
            ResourceType.Wool => WoolSprite,
            ResourceType.Grain => GrainSprite,
            ResourceType.Brick => BrickSprite,
            ResourceType.Ore => OreSprite,
            _ => null,
        };

        public Sprite GetDevCardSprite(DevCardType type) => type switch
        {
            DevCardType.Knight => KnightSprite,
            DevCardType.VictoryPoint => VictoryPointSprite,
            DevCardType.RoadBuilding => RoadBuildingSprite,
            DevCardType.YearOfPlenty => YearOfPlentySprite,
            DevCardType.Monopoly => MonopolySprite,
            _ => null,
        };

        /// <summary>The prefab for a building type, falling back to the settlement piece.</summary>
        public GameObject BuildingPrefab(Building building) => building switch
        {
            Building.City => CityPrefab != null ? CityPrefab : SettlementPrefab,
            Building.Outpost => OutpostPrefab != null ? OutpostPrefab : SettlementPrefab,
            Building.Bakery => BakeryPrefab != null ? BakeryPrefab : SettlementPrefab,
            Building.Blacksmith => BlacksmithPrefab != null ? BlacksmithPrefab : SettlementPrefab,
            _ => SettlementPrefab,
        };

        public GameObject GetTerrainPrefab(TerrainType terrain) => terrain switch
        {
            TerrainType.Forest => ForestPrefab,
            TerrainType.Pasture => PasturePrefab,
            TerrainType.Field => FieldPrefab,
            TerrainType.Hills => HillsPrefab,
            TerrainType.Mountains => MountainsPrefab,
            TerrainType.Desert => DesertPrefab,
            _ => null,
        };
    }
}
