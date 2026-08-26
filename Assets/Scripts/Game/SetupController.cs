using System;
using System.Collections.Generic;
using Catan.Board;
using Catan.Core;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>
    /// Runs the official Catan initial-placement phase: a snake draft (P1..Pn, then Pn..P1) where each
    /// player places a settlement then a road, twice. Enforces the distance rule and road connectivity.
    /// The second settlement grants that player one card from each adjacent resource tile.
    /// </summary>
    public class SetupController
    {
        public enum Step { PlaceSettlement, PlaceRoad, Done }

        public Step Current { get; private set; } = Step.Done;
        public bool Complete => Current == Step.Done;
        public int CurrentPlayerId => _order.Count > 0 && _index < _order.Count ? _order[_index] : -1;

        /// <summary>Raised whenever the expected action or current player changes.</summary>
        public event Action Changed;

        private readonly BoardGraph _graph;
        private readonly IReadOnlyList<Player> _players;
        private readonly List<int> _order = new();
        private int _index;                 // position within the snake order
        private int _playerCount;
        private Vertex _lastSettlement;      // the settlement placed this turn (roads must connect to it)

        public SetupController(BoardGraph graph, IReadOnlyList<Player> players)
        {
            _graph = graph;
            _players = players;
        }

        public void Begin()
        {
            _playerCount = _players.Count;
            _order.Clear();
            for (int i = 0; i < _playerCount; i++) _order.Add(i);          // forward
            for (int i = _playerCount - 1; i >= 0; i--) _order.Add(i);     // back
            _index = 0;
            _lastSettlement = null;
            Current = Step.PlaceSettlement;
            Changed?.Invoke();
        }

        // ---- Validation (used to show only legal spots) ----

        public bool CanPlaceSettlement(Vertex v)
        {
            if (Current != Step.PlaceSettlement || v == null || !v.IsEmpty) return false;
            foreach (var n in v.Adjacent)
                if (!n.IsEmpty) return false; // distance rule
            return true;
        }

        public bool CanPlaceRoad(Edge e)
        {
            if (Current != Step.PlaceRoad || e == null || !e.IsEmpty) return false;
            return _lastSettlement != null && e.Touches(_lastSettlement); // must extend the settlement just placed
        }

        // ---- Actions ----

        public bool TryPlaceSettlement(Vertex v)
        {
            if (!CanPlaceSettlement(v)) return false;

            int playerId = CurrentPlayerId;
            v.OwnerId = playerId;
            v.Building = Building.Settlement;
            _lastSettlement = v;

            // Second settlement (the return leg of the snake) yields starting resources.
            if (_index >= _playerCount)
                foreach (var tile in v.Tiles)
                    _players[playerId].AddResource(tile.Resource);

            Current = Step.PlaceRoad;
            Changed?.Invoke();
            return true;
        }

        public bool TryPlaceRoad(Edge e)
        {
            if (!CanPlaceRoad(e)) return false;

            e.OwnerId = CurrentPlayerId;
            Advance();
            return true;
        }

        private void Advance()
        {
            _index++;
            _lastSettlement = null;
            Current = _index >= _order.Count ? Step.Done : Step.PlaceSettlement;
            Changed?.Invoke();
        }
    }
}
