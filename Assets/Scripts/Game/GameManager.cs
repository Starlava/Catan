using System;
using System.Collections.Generic;
using Catan.Board;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>
    /// Owns the overall game state: the player list, the generated board, and whose turn it is.
    /// Turn logic is deliberately minimal for now — enough to start testing mechanics on top of.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 4; // base board supports up to 4 (5–6 needs the extension)

        /// <summary>Assigned by the bootstrap from CatanConfig; falls back to <see cref="Player.Palette"/>.</summary>
        public Color[] PlayerColors;

        public IReadOnlyList<Player> Players => _players;
        public BoardData Board { get; private set; }
        public Player CurrentPlayer => _players.Count > 0 ? _players[_currentIndex] : null;
        public int TurnNumber { get; private set; }

        /// <summary>Fired after a new board + players are created.</summary>
        public event Action GameStarted;
        /// <summary>Fired whenever the active player changes (including the first turn).</summary>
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
            _currentIndex = 0;
            TurnNumber = 1;

            Debug.Log($"[Catan] New game: {playerCount} players, " +
                      $"{Board.Tiles.Count} hexes, {Board.Harbors.Count} harbors.");

            GameStarted?.Invoke();
            TurnChanged?.Invoke();
        }

        public void EndTurn()
        {
            if (_players.Count == 0) return;
            _currentIndex = (_currentIndex + 1) % _players.Count;
            if (_currentIndex == 0) TurnNumber++;
            TurnChanged?.Invoke();
        }
    }
}
