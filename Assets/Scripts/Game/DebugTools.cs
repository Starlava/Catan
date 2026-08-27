using System.Linq;
using Catan.Core;
using UnityEngine;

namespace Catan.Game
{
    /// <summary>
    /// Playtest helper. Drop this on a GameObject in the scene and tick <see cref="Enabled"/>. On each
    /// new game it can fix the board seed, auto-complete the initial placement, and grant starting
    /// resources / dev cards so you can jump straight to testing. Right-click the component in Play
    /// mode for the on-demand actions. Untick <see cref="Enabled"/> (or disable the object) for normal play.
    /// </summary>
    public class DebugTools : MonoBehaviour
    {
        [Header("Master switch")]
        public bool Enabled;

        [Header("On new game")]
        [Tooltip("Fixed board seed for reproducible layouts; -1 = random.")]
        public int BoardSeed = -1;
        [Tooltip("Automatically place all initial settlements/roads so you skip the setup phase.")]
        public bool AutoCompleteSetup = true;

        [Header("Starting resources")]
        public bool ApplyToAllPlayers = true;
        public int Lumber, Brick, Wool, Grain, Ore;
        [Tooltip("Knights-expansion upkeep currency.")]
        public int Bread;

        [Header("Starting dev cards")]
        public int Knights, VictoryPoints, RoadBuildings, YearOfPlenties, Monopolies;

        private static readonly ResourceType[] AllResources =
            { ResourceType.Lumber, ResourceType.Brick, ResourceType.Wool, ResourceType.Grain, ResourceType.Ore };

        private GameManager _game;
        private SetupController _lastSetup;
        private bool _applied;
        private bool _busy;

        private void Awake()
        {
            GameManager.DebugSeed = (Enabled && BoardSeed >= 0) ? BoardSeed : (int?)null;
        }

        private void Update()
        {
            if (!Enabled) return;
            if (_game == null)
            {
                _game = GameManager.Instance;
                if (_game == null) return;
                _game.StateChanged += OnState;
            }
        }

        private void OnDestroy()
        {
            if (_game != null) _game.StateChanged -= OnState;
        }

        private void OnState()
        {
            if (!Enabled || _game == null || _busy) return;

            if (_game.Setup != _lastSetup) { _lastSetup = _game.Setup; _applied = false; } // new game

            if (AutoCompleteSetup && _game.Setup != null && !_game.Setup.Complete)
            {
                CompleteSetup();
                return;
            }

            if (!_applied && _game.Turn != null)
            {
                _applied = true;
                GrantStarting();
            }
        }

        private void CompleteSetup()
        {
            _busy = true;
            var setup = _game.Setup;
            int guard = 0;
            while (!setup.Complete && guard++ < 500)
            {
                if (setup.Current == SetupController.Step.PlaceSettlement)
                {
                    var v = _game.Graph.Vertices.FirstOrDefault(setup.CanPlaceSettlement);
                    if (v == null || !setup.TryPlaceSettlement(v)) break;
                }
                else if (setup.Current == SetupController.Step.PlaceRoad)
                {
                    var e = _game.Graph.Edges.FirstOrDefault(setup.CanPlaceRoad);
                    if (e == null || !setup.TryPlaceRoad(e)) break;
                }
                else break;
            }
            _busy = false;
            _game.NotifyChanged();
        }

        private void GrantStarting()
        {
            foreach (var p in _game.Players)
            {
                if (!ApplyToAllPlayers && _game.Turn != null && p.Id != _game.Turn.CurrentPlayerId) continue;
                p.AddResource(ResourceType.Lumber, Lumber);
                p.AddResource(ResourceType.Brick, Brick);
                p.AddResource(ResourceType.Wool, Wool);
                p.AddResource(ResourceType.Grain, Grain);
                p.AddResource(ResourceType.Ore, Ore);
                p.Bread += Bread;
                GrantDev(p, DevCardType.Knight, Knights);
                GrantDev(p, DevCardType.VictoryPoint, VictoryPoints);
                GrantDev(p, DevCardType.RoadBuilding, RoadBuildings);
                GrantDev(p, DevCardType.YearOfPlenty, YearOfPlenties);
                GrantDev(p, DevCardType.Monopoly, Monopolies);
            }
            _game.NotifyChanged();
        }

        private static void GrantDev(Player p, DevCardType type, int count)
        {
            for (int i = 0; i < count; i++) p.DevCards.Add(new DevCard(type, true)); // playable now, for testing
        }

        // ---- On-demand (right-click the component in Play mode) ----

        [ContextMenu("Grant the configured starting resources/cards now")]
        private void GrantNow()
        {
            if (Application.isPlaying && GameManager.Instance != null) { _game = GameManager.Instance; GrantStarting(); }
        }

        [ContextMenu("+5 of every resource (current player)")]
        private void GiveFiveEach()
        {
            var g = GameManager.Instance;
            var p = g != null ? g.CurrentPlayer : null;
            if (p == null) return;
            foreach (var r in AllResources) p.AddResource(r, 5);
            g.NotifyChanged();
        }
    }
}
