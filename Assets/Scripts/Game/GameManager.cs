using System;
using System.Collections.Generic;
using Catan.Board;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>
    /// Owns the overall game state: the player list, the generated board + graph, the initial-placement
    /// phase, and whose turn it is once placement is done.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4; // base board supports up to 4 (5–6 needs the extension)

        /// <summary>Assigned by the bootstrap from CatanConfig; falls back to <see cref="Player.Palette"/>.</summary>
        public Color[] PlayerColors;
        /// <summary>World spacing of the board; used to place the graph's vertices/edges. Set by the bootstrap.</summary>
        public float HexSize = 1f;

        public IReadOnlyList<Player> Players => _players;
        public BoardData Board { get; private set; }
        public BoardGraph Graph { get; private set; }
        public SetupController Setup { get; private set; }
        public Player CurrentPlayer => _players.Count > 0 ? _players[_currentIndex] : null;
        public int TurnNumber { get; private set; }

        /// <summary>Fired after a new board + graph are created.</summary>
        public event Action GameStarted;
        /// <summary>Fired whenever the active player changes, and once when initial placement completes.</summary>
        public event Action TurnChanged;

        private readonly List<Player> _players = new();
        private int _currentIndex;

        public void StartGame(int playerCount, int? seed = null)
        {
            playerCount = Mathf.Clamp(playerCount, MinPlayers, MaxPlayers);

            var palette = (PlayerColors != null && PlayerColors.Length > 0) ? PlayerColors : Player.Palette;

            _players.Clear();
            for (int i = 0; i < playerCount; i++)
                _players.Add(new Player(i, palette[i % palette.Length]));

            Board = BoardGenerator.Generate(seed);
            Graph = BoardGraph.Build(Board, HexSize);
            _currentIndex = 0;
            TurnNumber = 1;

            Debug.Log($"[Catan] New game: {playerCount} players, {Board.Tiles.Count} hexes, " +
                      $"{Board.Harbors.Count} harbors, {Graph.Vertices.Count} vertices, {Graph.Edges.Count} edges.");

            Setup = new SetupController(Graph, _players);
            Setup.Changed += OnSetupChanged;

            GameStarted?.Invoke();
            Setup.Begin();
        }

        private void OnSetupChanged()
        {
            // When placement finishes, kick off normal play so the turn HUD takes over.
            if (Setup.Complete) TurnChanged?.Invoke();
        }

        public void EndTurn()
        {
            if (_players.Count == 0) return;
            if (Setup != null && !Setup.Complete) return; // no free turns during initial placement

            _currentIndex = (_currentIndex + 1) % _players.Count;
            if (_currentIndex == 0) TurnNumber++;
            TurnChanged?.Invoke();
        }
    }
}
