using System;
using System.Collections.Generic;
using System.Linq;
using Catan.Board;
using Catan.Core;

namespace Catan.Game
{
    /// <summary>
    /// Runs a main-play turn: roll 2d6, then either distribute production or (on a 7) run the robber —
    /// players over 7 cards discard half, the current player moves the robber, and steals one random
    /// card from an opponent on the new hex. Then the turn waits for End Turn.
    /// </summary>
    public class TurnController
    {
        public enum TurnPhase { AwaitRoll, AwaitRobberMove, AwaitEndTurn }

        public TurnPhase Phase { get; private set; } = TurnPhase.AwaitRoll;
        public int CurrentPlayerId { get; private set; }
        public int RoundNumber { get; private set; } = 1;
        public int LastDie1 { get; private set; }
        public int LastDie2 { get; private set; }
        public int LastRoll => LastDie1 + LastDie2;
        public bool HasRolled { get; private set; }

        public Player CurrentPlayer => _players[CurrentPlayerId];

        /// <summary>Raised whenever the phase or current player changes.</summary>
        public event Action Changed;
        /// <summary>Human-readable log lines (rolls, production, robber events).</summary>
        public event Action<string> Message;

        private static readonly ResourceType[] AllResources =
            { ResourceType.Lumber, ResourceType.Wool, ResourceType.Grain, ResourceType.Brick, ResourceType.Ore };

        private readonly IReadOnlyList<Player> _players;
        private readonly BoardData _board;
        private readonly BoardGraph _graph;
        private readonly System.Random _rng;

        public TurnController(IReadOnlyList<Player> players, BoardData board, BoardGraph graph, System.Random rng)
        {
            _players = players;
            _board = board;
            _graph = graph;
            _rng = rng;
        }

        public void Begin()
        {
            CurrentPlayerId = 0;
            RoundNumber = 1;
            StartTurn();
        }

        private void StartTurn()
        {
            HasRolled = false;
            Phase = TurnPhase.AwaitRoll;
            Changed?.Invoke();
        }

        public void Roll()
        {
            if (Phase != TurnPhase.AwaitRoll) return;

            LastDie1 = _rng.Next(1, 7);
            LastDie2 = _rng.Next(1, 7);
            HasRolled = true;
            int total = LastRoll;

            if (total == 7)
            {
                Message?.Invoke($"{CurrentPlayer.Name} rolled 7 — robber!");
                DiscardOverLimit();
                Phase = TurnPhase.AwaitRobberMove;
            }
            else
            {
                Produce(total);
                Phase = TurnPhase.AwaitEndTurn;
            }
            Changed?.Invoke();
        }

        private void Produce(int total)
        {
            var gained = new Dictionary<int, int>();
            foreach (var v in _graph.Vertices)
            {
                if (v.OwnerId < 0) continue;
                int amount = v.Building == Building.City ? 2 : 1;
                foreach (var tile in v.Tiles)
                {
                    if (tile.Number != total || tile.HasRobber || tile.Resource == ResourceType.None) continue;
                    _players[v.OwnerId].AddResource(tile.Resource, amount);
                    gained[v.OwnerId] = (gained.TryGetValue(v.OwnerId, out var g) ? g : 0) + amount;
                }
            }

            Message?.Invoke(gained.Count == 0
                ? $"Rolled {total} — no production"
                : $"Rolled {total} — " + string.Join(", ", gained.Select(kv => $"{_players[kv.Key].Name} +{kv.Value}")));
        }

        private void DiscardOverLimit()
        {
            foreach (var p in _players)
            {
                int count = p.TotalCards;
                if (count <= 7) continue;
                int discard = count / 2;
                for (int i = 0; i < discard; i++) RemoveRandomCard(p);
                Message?.Invoke($"{p.Name} discards {discard} card(s)");
            }
        }

        public bool MoveRobber(HexTile tile)
        {
            if (Phase != TurnPhase.AwaitRobberMove || tile == null || tile.HasRobber) return false;

            foreach (var t in _board.Tiles) t.HasRobber = false;
            tile.HasRobber = true;

            StealFrom(tile);
            Phase = TurnPhase.AwaitEndTurn;
            Changed?.Invoke();
            return true;
        }

        private void StealFrom(HexTile tile)
        {
            var victims = _graph.Vertices
                .Where(v => v.OwnerId >= 0 && v.OwnerId != CurrentPlayerId
                            && v.Tiles.Contains(tile) && _players[v.OwnerId].TotalCards > 0)
                .Select(v => v.OwnerId)
                .Distinct()
                .ToList();

            if (victims.Count == 0)
            {
                Message?.Invoke("Robber moved — nobody to steal from");
                return;
            }

            var victim = _players[victims[_rng.Next(victims.Count)]];
            var stolen = RemoveRandomCard(victim);
            if (stolen != ResourceType.None)
            {
                CurrentPlayer.AddResource(stolen, 1);
                Message?.Invoke($"{CurrentPlayer.Name} steals from {victim.Name}");
            }
        }

        /// <summary>Removes one random card from a player and returns which resource it was.</summary>
        private ResourceType RemoveRandomCard(Player p)
        {
            var pool = new List<ResourceType>();
            foreach (var r in AllResources)
                for (int i = 0; i < p.ResourceCount(r); i++) pool.Add(r);
            if (pool.Count == 0) return ResourceType.None;

            var pick = pool[_rng.Next(pool.Count)];
            p.AddResource(pick, -1);
            return pick;
        }

        public void EndTurn()
        {
            if (Phase != TurnPhase.AwaitEndTurn) return;

            CurrentPlayerId = (CurrentPlayerId + 1) % _players.Count;
            if (CurrentPlayerId == 0) RoundNumber++;
            StartTurn();
        }
    }
}
