using System;
using System.Collections.Generic;
using Catan.Board;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>
    /// Owns the overall game state: players, the generated board + graph, the initial-placement phase,
    /// and — once placement is done — the main-play turn loop (dice, production, robber).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4; // base board supports up to 4 (5–6 needs the extension)

        /// <summary>The single game manager for this session (hotseat). Lets loose integration glue find it.</summary>
        public static GameManager Instance { get; private set; }

        /// <summary>Optional debug override for the board seed (set by DebugTools); null = random.</summary>
        public static int? DebugSeed;

        private void Awake() => Instance = this;

        /// <summary>Fire a UI/board refresh after external tools mutate state (e.g. DebugTools).</summary>
        public void NotifyChanged() => StateChanged?.Invoke();

        /// <summary>Assigned by the bootstrap from CatanConfig; falls back to <see cref="Player.Palette"/>.</summary>
        public Color[] PlayerColors;
        /// <summary>World spacing of the board; used to place the graph's vertices/edges. Set by the bootstrap.</summary>
        public float HexSize = 1f;
        /// <summary>Enable the knight-military expansion. Set by the bootstrap from CatanConfig.</summary>
        public bool KnightsExpansion;

        public IReadOnlyList<Player> Players => _players;
        public BoardData Board { get; private set; }
        public BoardGraph Graph { get; private set; }
        public SetupController Setup { get; private set; }
        public TurnController Turn { get; private set; }

        public Player CurrentPlayer =>
            Turn != null ? _players[Turn.CurrentPlayerId] : (_players.Count > 0 ? _players[0] : null);
        public int TurnNumber => Turn?.RoundNumber ?? 1;

        /// <summary>Fired after a new board + graph are created.</summary>
        public event Action GameStarted;
        /// <summary>Fired whenever anything the UI/interaction cares about changes (setup or turn state).</summary>
        public event Action StateChanged;
        /// <summary>Human-readable log lines from the turn loop.</summary>
        public event Action<string> Message;

        private readonly List<Player> _players = new();
        private readonly System.Random _rng = new();

        public void StartGame(int playerCount, int? seed = null)
        {
            playerCount = Mathf.Clamp(playerCount, MinPlayers, MaxPlayers);

            var palette = (PlayerColors != null && PlayerColors.Length > 0) ? PlayerColors : Player.Palette;

            _players.Clear();
            for (int i = 0; i < playerCount; i++)
                _players.Add(new Player(i, palette[i % palette.Length]));

            Board = BoardGenerator.Generate(seed ?? DebugSeed);
            Graph = BoardGraph.Build(Board, HexSize);
            Turn = null;

            Debug.Log($"[Catan] New game: {playerCount} players, {Board.Tiles.Count} hexes, " +
                      $"{Board.Harbors.Count} harbors, {Graph.Vertices.Count} vertices, {Graph.Edges.Count} edges.");

            Setup = new SetupController(Graph, _players);
            Setup.Changed += OnSetupChanged;

            GameStarted?.Invoke();
            Setup.Begin();
        }

        private void OnSetupChanged()
        {
            if (Setup.Complete && Turn == null)
            {
                Turn = new TurnController(_players, Board, Graph, _rng, KnightsExpansion);
                Turn.Changed += () => StateChanged?.Invoke();
                Turn.Message += m => { Debug.Log("[Catan] " + m); Message?.Invoke(m); };
                Turn.Begin();
            }
            StateChanged?.Invoke();
        }

        public void RollDice() => Turn?.Roll();

        public bool MoveRobber(HexTile tile) => Turn != null && Turn.MoveRobber(tile);

        public void EndTurn()
        {
            if (Setup == null || !Setup.Complete) return; // no free turns during initial placement
            Turn?.EndTurn();
        }
    }
}
