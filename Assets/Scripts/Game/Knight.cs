using System.Collections.Generic;
using System.Linq;
using Catan.Board;
using Catan.Core;

namespace Catan.Game
{
    /// <summary>
    /// A knight-military unit (garrison). Phase 1: garrisoned at a vertex under a settlement/city.
    /// Later phases add movement (an edge position), combat, and the Armed upgrade.
    /// </summary>
    public class Knight
    {
        public int OwnerId;
        public Vertex Location;   // the intersection it currently occupies
        public bool Armed;        // strength 2 when armed (Blacksmith upgrade, later phase)
        public bool MovedThisTurn;
        public bool Fed = true;   // whether it was fed at its owner's last upkeep
        public int TurnsUnfed;    // consecutive missed upkeeps; disbands at 3

        public int Strength => Armed ? 2 : 1;
    }

    /// <summary>
    /// Owns the knight units and the recruitment rules for the expansion. Created only when the
    /// expansion is enabled. Recruitment cost is handled by the caller (TurnController).
    /// </summary>
    public class KnightSystem
    {
        public readonly List<Knight> Knights = new();

        private readonly IReadOnlyList<Player> _players;
        private readonly BoardGraph _graph;

        public KnightSystem(IReadOnlyList<Player> players, BoardGraph graph)
        {
            _players = players;
            _graph = graph;
        }

        /// <summary>How many knights a building garrisons: settlement/bakery/blacksmith 1, city 2, outpost 3.</summary>
        public static int GarrisonCapacity(Vertex v) => v == null ? 0 : v.Building switch
        {
            Building.City => 2,
            Building.Outpost => 3,
            Building.Settlement or Building.Bakery or Building.Blacksmith => 1,
            _ => 0,
        };

        /// <summary>A hex is robber-immune if it touches an Outpost.</summary>
        public bool IsRobberImmune(HexTile tile)
        {
            foreach (var v in _graph.Vertices)
                if (v.Building == Building.Outpost && v.Tiles.Contains(tile)) return true;
            return false;
        }

        public int KnightsAt(Vertex v) => Knights.Count(k => k.Location == v);
        public int TotalKnights(int playerId) => Knights.Count(k => k.OwnerId == playerId);

        /// <summary>A player may field at most one knight per building (settlements + cities) they own.</summary>
        public int MaxKnights(int playerId) => _graph.Vertices.Count(v => v.OwnerId == playerId);

        public bool CanRecruit(int playerId, Vertex v)
        {
            if (v == null || v.OwnerId != playerId) return false;
            if (KnightsAt(v) >= GarrisonCapacity(v)) return false;
            if (TotalKnights(playerId) >= MaxKnights(playerId)) return false;
            return true;
        }

        public Knight Recruit(int playerId, Vertex v)
        {
            var knight = new Knight { OwnerId = playerId, Location = v };
            Knights.Add(knight);
            return knight;
        }

        // ---- Movement (Phase 2) ----

        /// <summary>Intersections a knight can move to this move: one road segment away, not enemy-held (yet).</summary>
        /// <summary>Intersections one road segment away along a built road. Enemy-held ones are attack targets.</summary>
        public IEnumerable<Vertex> ReachableFrom(Knight k)
        {
            var v = k.Location;
            foreach (var e in v.Edges)
            {
                if (e.OwnerId < 0) continue;          // travel only on built roads
                yield return e.A == v ? e.B : e.A;    // empty/friendly = move; enemy-held = attack
            }
        }

        public bool CanMove(Knight k, Vertex target) =>
            k != null && !k.MovedThisTurn && target != null && ReachableFrom(k).Contains(target);

        /// <summary>Reset per-turn movement for one player's knights (called at the start of their turn).</summary>
        public void ResetMovement(int playerId)
        {
            foreach (var k in Knights) if (k.OwnerId == playerId) k.MovedThisTurn = false;
        }

        // ---- Combat & occupation (Phase 3) ----

        public enum CombatOutcome { Moved, AttackerWon, AttackerLost, MutualLoss }

        public List<Knight> ArmyAt(int playerId, Vertex v) =>
            Knights.Where(k => k.OwnerId == playerId && k.Location == v).ToList();

        /// <summary>Move an army onto a target, resolving combat if it's enemy-held. Defeated knights are removed.</summary>
        public CombatOutcome ResolveMove(List<Knight> army, Vertex target)
        {
            int attacker = army[0].OwnerId;
            foreach (var k in army) k.MovedThisTurn = true;

            var defenders = Knights.Where(k => k.OwnerId != attacker && k.Location == target).ToList();
            bool siege = target.OwnerId >= 0 && target.OwnerId != attacker; // moving onto an enemy building

            if (defenders.Count == 0 && !siege)
            {
                MoveTo(army, target); // empty or friendly — no fight
                return CombatOutcome.Moved;
            }

            int aStr = army.Sum(k => k.Strength);
            int dStr = defenders.Sum(k => k.Strength);

            if (aStr > dStr)
            {
                RemoveAll(defenders);
                MoveTo(RemoveWeakest(army, dStr), target); // survivors take/occupy the spot
                return CombatOutcome.AttackerWon;
            }
            if (aStr == dStr)
            {
                RemoveAll(army);
                if (siege) return CombatOutcome.AttackerLost; // defender wins ties in a siege
                RemoveAll(defenders);                          // open-road tie = mutual destruction
                return CombatOutcome.MutualLoss;
            }

            RemoveAll(army);                 // attacker outnumbered
            RemoveWeakest(defenders, aStr);
            return CombatOutcome.AttackerLost;
        }

        public List<Knight> KnightsOf(int playerId) => Knights.Where(k => k.OwnerId == playerId).ToList();

        /// <summary>The enemy knight occupying a building (sitting on it), or null.</summary>
        public Knight OccupierKnight(Vertex v)
        {
            if (v.OwnerId < 0) return null;
            foreach (var k in Knights) if (k.Location == v && k.OwnerId != v.OwnerId) return k;
            return null;
        }

        private void MoveTo(IEnumerable<Knight> ks, Vertex target) { foreach (var k in ks) k.Location = target; }
        private void RemoveAll(IEnumerable<Knight> ks) { foreach (var k in ks.ToList()) Knights.Remove(k); }

        /// <summary>Remove whole knights (weakest first) totaling ~amount strength; returns the survivors.</summary>
        private List<Knight> RemoveWeakest(List<Knight> army, int amount)
        {
            int removed = 0;
            foreach (var k in army.OrderBy(k => k.Strength).ToList())
            {
                if (removed >= amount) break;
                Knights.Remove(k);
                removed += k.Strength;
            }
            return army.Where(k => Knights.Contains(k)).ToList();
        }
    }
}
