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

        public enum BuildMode { None, Road, Settlement, City }
        /// <summary>Which build the player is currently placing (highlights valid spots).</summary>
        public BuildMode Build { get; private set; } = BuildMode.None;

        public const int WinningPoints = 10;
        /// <summary>Player id who reached the winning score, or -1.</summary>
        public int Winner { get; private set; } = -1;

        public const int LargestArmyThreshold = 3;
        /// <summary>Free roads still to place (from a Road Building card).</summary>
        public int FreeRoads { get; private set; }
        /// <summary>Player id holding Largest Army (3+ knights, most), or -1.</summary>
        public int LargestArmyPlayer { get; private set; } = -1;

        public enum DevChoice { None, Monopoly, YearOfPlenty }
        /// <summary>A played dev card is waiting on a resource pick (the UI shows a picker); card isn't consumed yet.</summary>
        public DevChoice PendingDevChoice { get; private set; } = DevChoice.None;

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
        private readonly List<DevCardType> _devDeck = new();
        private bool _playedDevThisTurn;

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
            BuildDevDeck();
            StartTurn();
        }

        private void BuildDevDeck()
        {
            _devDeck.Clear();
            void Add(DevCardType t, int n) { for (int i = 0; i < n; i++) _devDeck.Add(t); }
            Add(DevCardType.Knight, 14);
            Add(DevCardType.VictoryPoint, 5);
            Add(DevCardType.RoadBuilding, 2);
            Add(DevCardType.YearOfPlenty, 2);
            Add(DevCardType.Monopoly, 2);
            for (int i = _devDeck.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_devDeck[i], _devDeck[j]) = (_devDeck[j], _devDeck[i]);
            }
        }

        private void StartTurn()
        {
            HasRolled = false;
            Build = BuildMode.None;
            FreeRoads = 0;
            _playedDevThisTurn = false;
            PendingDevChoice = DevChoice.None;
            foreach (var card in CurrentPlayer.DevCards) card.Playable = true; // cards bought on prior turns unlock
            Phase = TurnPhase.AwaitRoll;
            Changed?.Invoke();
        }

        public void Roll()
        {
            if (Phase != TurnPhase.AwaitRoll || Winner >= 0) return;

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

        // ---- Building ----

        private static readonly int[] RoadCost = Cost((ResourceType.Lumber, 1), (ResourceType.Brick, 1));
        private static readonly int[] SettlementCost =
            Cost((ResourceType.Lumber, 1), (ResourceType.Brick, 1), (ResourceType.Wool, 1), (ResourceType.Grain, 1));
        private static readonly int[] CityCost = Cost((ResourceType.Grain, 2), (ResourceType.Ore, 3));
        private static readonly int[] DevCardCost = Cost((ResourceType.Ore, 1), (ResourceType.Wool, 1), (ResourceType.Grain, 1));

        private static int[] Cost(params (ResourceType r, int n)[] items)
        {
            var c = new int[6];
            foreach (var it in items) c[(int)it.r] = it.n;
            return c;
        }

        private static bool CanAfford(Player p, int[] cost)
        {
            for (int i = 0; i < 6; i++) if (p.Resources[i] < cost[i]) return false;
            return true;
        }

        private static void Pay(Player p, int[] cost)
        {
            for (int i = 0; i < 6; i++) p.Resources[i] -= cost[i];
        }

        public bool CanAffordRoad => FreeRoads > 0 || CanAfford(CurrentPlayer, RoadCost);
        public bool CanAffordSettlement => CanAfford(CurrentPlayer, SettlementCost);
        public bool CanAffordCity => CanAfford(CurrentPlayer, CityCost);

        /// <summary>Toggle which piece is being placed. Clicking the same mode again cancels it.</summary>
        public void SetBuildMode(BuildMode mode)
        {
            if (Phase != TurnPhase.AwaitEndTurn || Winner >= 0) { Build = BuildMode.None; return; }
            Build = Build == mode ? BuildMode.None : mode;
            Changed?.Invoke();
        }

        public bool CanBuildRoad(Edge e) =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && e != null && e.IsEmpty
            && (FreeRoads > 0 || CanAfford(CurrentPlayer, RoadCost)) && RoadConnects(e, CurrentPlayerId);

        public bool CanBuildSettlement(Vertex v) =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && v != null && v.IsEmpty
            && DistanceOk(v) && TouchesOwnRoad(v, CurrentPlayerId) && CanAfford(CurrentPlayer, SettlementCost);

        public bool CanBuildCity(Vertex v) =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && v != null
            && v.OwnerId == CurrentPlayerId && v.Building == Building.Settlement
            && CanAfford(CurrentPlayer, CityCost);

        public bool TryBuildRoad(Edge e)
        {
            if (!CanBuildRoad(e)) return false;
            if (FreeRoads > 0) FreeRoads--;
            else Pay(CurrentPlayer, RoadCost);
            e.OwnerId = CurrentPlayerId;
            if (FreeRoads == 0) Build = BuildMode.None; // stay in Road mode while free roads remain
            Message?.Invoke($"{CurrentPlayer.Name} built a road");
            Changed?.Invoke();
            return true;
        }

        public bool TryBuildSettlement(Vertex v)
        {
            if (!CanBuildSettlement(v)) return false;
            Pay(CurrentPlayer, SettlementCost);
            v.OwnerId = CurrentPlayerId;
            v.Building = Building.Settlement;
            Build = BuildMode.None;
            Message?.Invoke($"{CurrentPlayer.Name} built a settlement");
            CheckWin();
            Changed?.Invoke();
            return true;
        }

        public bool TryBuildCity(Vertex v)
        {
            if (!CanBuildCity(v)) return false;
            Pay(CurrentPlayer, CityCost);
            v.Building = Building.City;
            Build = BuildMode.None;
            Message?.Invoke($"{CurrentPlayer.Name} upgraded to a city");
            CheckWin();
            Changed?.Invoke();
            return true;
        }

        private static bool DistanceOk(Vertex v)
        {
            foreach (var n in v.Adjacent) if (!n.IsEmpty) return false;
            return true;
        }

        private static bool TouchesOwnRoad(Vertex v, int playerId)
        {
            foreach (var e in v.Edges) if (e.OwnerId == playerId) return true;
            return false;
        }

        private static bool RoadConnects(Edge e, int playerId)
        {
            // Connects if an endpoint holds your building, or an adjacent edge is your road and the
            // shared corner isn't blocked by an opponent's building.
            if (e.A.OwnerId == playerId || e.B.OwnerId == playerId) return true;
            foreach (var ae in e.Adjacent)
            {
                if (ae.OwnerId != playerId) continue;
                var shared = SharedVertex(e, ae);
                if (shared != null && (shared.IsEmpty || shared.OwnerId == playerId)) return true;
            }
            return false;
        }

        private static Vertex SharedVertex(Edge a, Edge b)
        {
            if (a.A == b.A || a.A == b.B) return a.A;
            if (a.B == b.A || a.B == b.B) return a.B;
            return null;
        }

        // ---- Trading ----

        /// <summary>Best bank/harbor rate for giving away <paramref name="give"/>: 4, 3 (generic harbor) or 2 (matching harbor).</summary>
        public int BestTradeRate(int playerId, ResourceType give)
        {
            int rate = 4;
            foreach (var harbor in _board.Harbors)
            {
                if (!harbor.Vertices.Exists(v => v.OwnerId == playerId)) continue;
                if (harbor.Type == HarborType.Generic) rate = Math.Min(rate, 3);
                else if (harbor.Type.Resource() == give) rate = Math.Min(rate, 2);
            }
            return rate;
        }

        public bool TryBankTrade(ResourceType give, ResourceType get)
        {
            if (Phase != TurnPhase.AwaitEndTurn || Winner >= 0) return false;
            if (give == ResourceType.None || get == ResourceType.None || give == get) return false;
            int rate = BestTradeRate(CurrentPlayerId, give);
            if (CurrentPlayer.ResourceCount(give) < rate) return false;
            CurrentPlayer.AddResource(give, -rate);
            CurrentPlayer.AddResource(get, 1);
            Message?.Invoke($"{CurrentPlayer.Name} traded {rate} {give} → 1 {get}");
            Changed?.Invoke();
            return true;
        }

        // ---- Development cards ----

        public bool DevDeckEmpty => _devDeck.Count == 0;
        public bool CanAffordDevCard => CanAfford(CurrentPlayer, DevCardCost);
        public bool CanBuyDevCard =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && _devDeck.Count > 0 && CanAfford(CurrentPlayer, DevCardCost);

        public bool TryBuyDevCard()
        {
            if (!CanBuyDevCard) return false;
            Pay(CurrentPlayer, DevCardCost);
            var type = _devDeck[_devDeck.Count - 1];
            _devDeck.RemoveAt(_devDeck.Count - 1);
            // VP cards count immediately; everything else can't be played the turn it's bought.
            CurrentPlayer.DevCards.Add(new DevCard(type, type == DevCardType.VictoryPoint));
            Message?.Invoke($"{CurrentPlayer.Name} bought a development card");
            CheckWin(); // a bought VP card can win immediately
            Changed?.Invoke();
            return true;
        }

        public bool CanPlayDevCard(DevCardType type) =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && !_playedDevThisTurn
            && type != DevCardType.VictoryPoint
            && CurrentPlayer.DevCards.Any(c => c.Type == type && c.Playable);

        private bool ConsumeDevCard(DevCardType type)
        {
            var card = CurrentPlayer.DevCards.FirstOrDefault(c => c.Type == type && c.Playable);
            if (card == null) return false;
            CurrentPlayer.DevCards.Remove(card);
            _playedDevThisTurn = true;
            return true;
        }

        public bool PlayKnight()
        {
            if (!CanPlayDevCard(DevCardType.Knight) || !ConsumeDevCard(DevCardType.Knight)) return false;
            CurrentPlayer.KnightsPlayed++;
            UpdateLargestArmy();
            Message?.Invoke($"{CurrentPlayer.Name} played a Knight");
            Phase = TurnPhase.AwaitRobberMove; // reuse the robber move flow (no discard for a knight)
            CheckWin();
            Changed?.Invoke();
            return true;
        }

        public bool PlayRoadBuilding()
        {
            if (!CanPlayDevCard(DevCardType.RoadBuilding) || !ConsumeDevCard(DevCardType.RoadBuilding)) return false;
            FreeRoads = 2;
            Build = BuildMode.Road;
            Message?.Invoke($"{CurrentPlayer.Name} played Road Building — place 2 free roads");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Mark that a Monopoly/Year-of-Plenty card is being played; the UI then collects the pick.</summary>
        public void RequestDevChoice(DevChoice choice)
        {
            if (choice == DevChoice.Monopoly && !CanPlayDevCard(DevCardType.Monopoly)) return;
            if (choice == DevChoice.YearOfPlenty && !CanPlayDevCard(DevCardType.YearOfPlenty)) return;
            PendingDevChoice = choice;
            Changed?.Invoke();
        }

        public void CancelDevChoice()
        {
            if (PendingDevChoice == DevChoice.None) return;
            PendingDevChoice = DevChoice.None;
            Changed?.Invoke();
        }

        public bool PlayMonopoly(ResourceType resource)
        {
            if (resource == ResourceType.None) return false;
            if (!CanPlayDevCard(DevCardType.Monopoly) || !ConsumeDevCard(DevCardType.Monopoly)) return false;
            PendingDevChoice = DevChoice.None;
            int taken = 0;
            foreach (var p in _players)
            {
                if (p.Id == CurrentPlayerId) continue;
                int n = p.ResourceCount(resource);
                if (n <= 0) continue;
                p.AddResource(resource, -n);
                taken += n;
            }
            CurrentPlayer.AddResource(resource, taken);
            Message?.Invoke($"{CurrentPlayer.Name} played Monopoly on {resource} — took {taken}");
            Changed?.Invoke();
            return true;
        }

        public bool PlayYearOfPlenty(ResourceType a, ResourceType b)
        {
            if (a == ResourceType.None || b == ResourceType.None) return false;
            if (!CanPlayDevCard(DevCardType.YearOfPlenty) || !ConsumeDevCard(DevCardType.YearOfPlenty)) return false;
            PendingDevChoice = DevChoice.None;
            CurrentPlayer.AddResource(a, 1);
            CurrentPlayer.AddResource(b, 1);
            Message?.Invoke($"{CurrentPlayer.Name} played Year of Plenty — took {a} and {b}");
            Changed?.Invoke();
            return true;
        }

        private void UpdateLargestArmy()
        {
            int threshold = LargestArmyPlayer >= 0 ? _players[LargestArmyPlayer].KnightsPlayed : LargestArmyThreshold - 1;
            var me = _players[CurrentPlayerId];
            if (me.KnightsPlayed >= LargestArmyThreshold && me.KnightsPlayed > threshold)
            {
                if (LargestArmyPlayer != CurrentPlayerId) Message?.Invoke($"{me.Name} takes Largest Army (+2)");
                LargestArmyPlayer = CurrentPlayerId;
            }
        }

        // ---- Scoring ----

        public int VictoryPoints(int playerId)
        {
            int pts = 0;
            foreach (var v in _graph.Vertices)
                if (v.OwnerId == playerId)
                    pts += v.Building == Building.City ? 2 : 1;
            pts += _players[playerId].VictoryPointCards;
            if (LargestArmyPlayer == playerId) pts += 2;
            return pts;
        }

        private void CheckWin()
        {
            if (Winner < 0 && VictoryPoints(CurrentPlayerId) >= WinningPoints)
            {
                Winner = CurrentPlayerId;
                Message?.Invoke($"{CurrentPlayer.Name} wins with {WinningPoints}+ points!");
            }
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
