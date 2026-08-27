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

        public enum BuildMode { None, Road, Settlement, City, Outpost, Bakery, Blacksmith, RecruitKnight }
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

        /// <summary>Knight-military system; null unless the expansion is enabled.</summary>
        public KnightSystem Knights { get; private set; }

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
        private readonly bool _knightsExpansion;

        public TurnController(IReadOnlyList<Player> players, BoardData board, BoardGraph graph, System.Random rng,
            bool knightsExpansion = false)
        {
            _players = players;
            _board = board;
            _graph = graph;
            _rng = rng;
            _knightsExpansion = knightsExpansion;
        }

        public void Begin()
        {
            CurrentPlayerId = 0;
            RoundNumber = 1;
            BuildDevDeck();
            if (_knightsExpansion) Knights = new KnightSystem(_players, _graph);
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
            _bakeryUsedThisTurn = false;
            PendingDevChoice = DevChoice.None;
            foreach (var card in CurrentPlayer.DevCards) card.Playable = true; // cards bought on prior turns unlock
            Knights?.ResetMovement(CurrentPlayerId);
            if (Knights != null) DoUpkeep(CurrentPlayer);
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
                // An enemy knight occupying the building collects its production instead of the owner.
                int recipient = v.OwnerId;
                if (Knights != null)
                {
                    var occK = Knights.OccupierKnight(v);
                    if (occK != null)
                    {
                        if (!occK.Fed) continue;      // an unfed occupier collects nothing (nor does the owner)
                        recipient = occK.OwnerId;
                    }
                }
                int amount = v.Building == Building.City ? 2 : 1;
                foreach (var tile in v.Tiles)
                {
                    if (tile.Number != total || tile.HasRobber || tile.Resource == ResourceType.None) continue;
                    _players[recipient].AddResource(tile.Resource, amount);
                    gained[recipient] = (gained.TryGetValue(recipient, out var g) ? g : 0) + amount;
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

        public bool RobberBlocked(HexTile tile) => Knights != null && Knights.IsRobberImmune(tile);

        public bool MoveRobber(HexTile tile)
        {
            if (Phase != TurnPhase.AwaitRobberMove || tile == null || tile.HasRobber || RobberBlocked(tile)) return false;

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

        public bool CanBuildCity(Vertex v) => CanBuildSpecialization(v, Building.City);

        /// <summary>Upgrade a settlement to a City (base) or a specialization (expansion only). All cost a city.</summary>
        public bool CanBuildSpecialization(Vertex v, Building type) =>
            Phase == TurnPhase.AwaitEndTurn && Winner < 0 && v != null
            && v.OwnerId == CurrentPlayerId && v.Building == Building.Settlement
            && CanAfford(CurrentPlayer, CityCost)
            && (type == Building.City || Knights != null); // Outpost/Bakery/Blacksmith need the expansion

        public bool TryBuildSpecialization(Vertex v, Building type)
        {
            if (!CanBuildSpecialization(v, type)) return false;
            Pay(CurrentPlayer, CityCost);
            v.Building = type;
            if (type == Building.Outpost && Knights != null)
                for (int i = 0; i < 3; i++) Knights.Recruit(CurrentPlayerId, v); // free garrison
            Build = BuildMode.None;
            Message?.Invoke($"{CurrentPlayer.Name} built a {type}");
            CheckWin();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Dispatch a vertex build/recruit by the current build mode (used by the board interaction).</summary>
        public bool CanBuildInMode(Vertex v, BuildMode mode) => mode switch
        {
            BuildMode.Settlement => CanBuildSettlement(v),
            BuildMode.City => CanBuildSpecialization(v, Building.City),
            BuildMode.Outpost => CanBuildSpecialization(v, Building.Outpost),
            BuildMode.Bakery => CanBuildSpecialization(v, Building.Bakery),
            BuildMode.Blacksmith => CanBuildSpecialization(v, Building.Blacksmith),
            BuildMode.RecruitKnight => CanRecruitKnight(v),
            _ => false,
        };

        public bool TryBuildInMode(Vertex v, BuildMode mode) => mode switch
        {
            BuildMode.Settlement => TryBuildSettlement(v),
            BuildMode.City => TryBuildSpecialization(v, Building.City),
            BuildMode.Outpost => TryBuildSpecialization(v, Building.Outpost),
            BuildMode.Bakery => TryBuildSpecialization(v, Building.Bakery),
            BuildMode.Blacksmith => TryBuildSpecialization(v, Building.Blacksmith),
            BuildMode.RecruitKnight => TryRecruitKnight(v),
            _ => false,
        };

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

        public bool TryBuildCity(Vertex v) => TryBuildSpecialization(v, Building.City);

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

        // ---- Knights expansion ----

        private static readonly int[] KnightCost = Cost((ResourceType.Brick, 1), (ResourceType.Wool, 1));
        private static readonly int[] ArmCost = Cost((ResourceType.Ore, 1));
        public bool CanAffordKnight => Knights != null && CanAfford(CurrentPlayer, KnightCost);

        private bool _bakeryUsedThisTurn;

        private bool Owns(Building type) =>
            System.Linq.Enumerable.Any(_graph.Vertices, v => v.Building == type && v.OwnerId == CurrentPlayerId);

        // Bakery: convert 1 wheat -> 2 bread, once per turn.
        public bool CanUseBakery =>
            Knights != null && Phase == TurnPhase.AwaitEndTurn && Winner < 0 && !_bakeryUsedThisTurn
            && Owns(Building.Bakery) && CurrentPlayer.ResourceCount(ResourceType.Grain) >= 1;

        public bool TryUseBakery()
        {
            if (!CanUseBakery) return false;
            CurrentPlayer.AddResource(ResourceType.Grain, -1);
            CurrentPlayer.Bread += 2;
            _bakeryUsedThisTurn = true;
            Message?.Invoke($"{CurrentPlayer.Name} baked 2 bread");
            Changed?.Invoke();
            return true;
        }

        // Blacksmith: arm a stationed knight (strength 2) for 1 ore.
        private Knight ArmableKnight()
        {
            if (Knights == null) return null;
            foreach (var k in Knights.Knights)
                if (k.OwnerId == CurrentPlayerId && !k.Armed
                    && k.Location.Building == Building.Blacksmith && k.Location.OwnerId == CurrentPlayerId)
                    return k;
            return null;
        }

        public bool CanArmKnight =>
            Knights != null && Phase == TurnPhase.AwaitEndTurn && Winner < 0
            && CanAfford(CurrentPlayer, ArmCost) && ArmableKnight() != null;

        public bool TryArmKnight()
        {
            if (!CanArmKnight) return false;
            Pay(CurrentPlayer, ArmCost);
            ArmableKnight().Armed = true;
            Message?.Invoke($"{CurrentPlayer.Name} armed a knight (strength 2)");
            Changed?.Invoke();
            return true;
        }

        public bool CanRecruitKnight(Vertex v) =>
            Knights != null && Phase == TurnPhase.AwaitEndTurn && Winner < 0
            && CanAfford(CurrentPlayer, KnightCost) && Knights.CanRecruit(CurrentPlayerId, v);

        public bool TryRecruitKnight(Vertex v)
        {
            if (!CanRecruitKnight(v)) return false;
            Pay(CurrentPlayer, KnightCost);
            Knights.Recruit(CurrentPlayerId, v);
            Build = BuildMode.None;
            Message?.Invoke($"{CurrentPlayer.Name} recruited a knight");
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Feed the player's army at the start of their turn: 1 bread or 1 wheat per knight (bread first,
        /// to spare wheat). Unfed knights collect no occupation income and disband after 3 missed upkeeps.
        /// </summary>
        private void DoUpkeep(Player p)
        {
            var army = Knights.KnightsOf(p.Id);
            if (army.Count == 0) return;

            var disband = new List<Knight>();
            int fed = 0;
            foreach (var k in army)
            {
                if (p.Bread > 0) { p.Bread--; k.Fed = true; k.TurnsUnfed = 0; fed++; }
                else if (p.ResourceCount(ResourceType.Grain) > 0) { p.AddResource(ResourceType.Grain, -1); k.Fed = true; k.TurnsUnfed = 0; fed++; }
                else { k.Fed = false; k.TurnsUnfed++; if (k.TurnsUnfed >= 3) disband.Add(k); }
            }
            foreach (var k in disband) Knights.Knights.Remove(k);

            if (disband.Count > 0) Message?.Invoke($"{p.Name}'s starving army lost {disband.Count} knight(s)");
            else if (fed < army.Count) Message?.Invoke($"{p.Name} could only feed {fed}/{army.Count} knights");
        }

        public bool CanMoveKnight(Knight k, Vertex target) =>
            Knights != null && Phase == TurnPhase.AwaitEndTurn && Winner < 0
            && k != null && k.OwnerId == CurrentPlayerId && Knights.CanMove(k, target);

        public bool TryMoveKnight(Knight k, Vertex target)
        {
            if (!CanMoveKnight(k, target)) return false;
            var army = Knights.ArmyAt(k.OwnerId, k.Location);
            var outcome = Knights.ResolveMove(army, target);
            Message?.Invoke(outcome switch
            {
                KnightSystem.CombatOutcome.Moved => $"{CurrentPlayer.Name} moved an army",
                KnightSystem.CombatOutcome.AttackerWon => $"{CurrentPlayer.Name}'s army won the battle",
                KnightSystem.CombatOutcome.AttackerLost => $"{CurrentPlayer.Name}'s attack was repelled",
                KnightSystem.CombatOutcome.MutualLoss => "Both armies were destroyed",
                _ => "",
            });
            Changed?.Invoke();
            return true;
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
