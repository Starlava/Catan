using System.Collections.Generic;
using Catan.Config;
using Catan.Core;
using Catan.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Catan.Board
{
    /// <summary>
    /// Spawns clickable corner/edge/hex markers, shows only the currently-legal ones, and on click
    /// drives the game: placing settlements/roads during setup, building during a turn, or moving
    /// the robber after a 7.
    /// </summary>
    public class BoardInteraction : MonoBehaviour
    {
        private CatanConfig _cfg;
        private GameManager _game;
        private BoardView _boardView;

        private Transform _root;
        private readonly List<VertexMarker> _vertexMarkers = new();
        private readonly List<EdgeMarker> _edgeMarkers = new();
        private readonly List<HexMarker> _hexMarkers = new();
        private readonly Dictionary<Vertex, GameObject> _vertexPieces = new();
        private readonly Dictionary<Vertex, Building> _vertexBuilt = new();
        private readonly Dictionary<Edge, GameObject> _edgePieces = new();
        private readonly Dictionary<Knight, GameObject> _knightPieces = new();
        private Knight _selectedKnight;
        private Camera _camera;

        [Tooltip("Debug: log which UI element swallowed a board click (helps find stray Raycast Target graphics).")]
        public bool LogPointerBlockers;

        public void Initialize(CatanConfig cfg, GameManager game, BoardView boardView)
        {
            _cfg = cfg;
            _game = game;
            _boardView = boardView;
        }

        public void Build()
        {
            Clear();
            _root = new GameObject("Interaction").transform;
            _root.SetParent(transform, false);

            float elev = _cfg.MarkerElevation; // markers float above pieces so they highlight over buildings

            foreach (var v in _game.Graph.Vertices)
            {
                if (_cfg.VertexMarkerPrefab == null) break;
                var go = Instantiate(_cfg.VertexMarkerPrefab, v.WorldPos + Vector3.up * elev, Quaternion.identity, _root);
                var m = go.GetComponent<VertexMarker>() ?? go.AddComponent<VertexMarker>();
                m.Vertex = v;
                _vertexMarkers.Add(m);
            }

            foreach (var e in _game.Graph.Edges)
            {
                if (_cfg.EdgeMarkerPrefab == null) break;
                var rot = Quaternion.LookRotation(e.B.WorldPos - e.A.WorldPos, Vector3.up);
                var go = Instantiate(_cfg.EdgeMarkerPrefab, e.WorldPos + Vector3.up * elev, rot, _root);
                var m = go.GetComponent<EdgeMarker>() ?? go.AddComponent<EdgeMarker>();
                m.Edge = e;
                _edgeMarkers.Add(m);
            }

            var hexMarkerPrefab = _cfg.HexMarkerPrefab != null ? _cfg.HexMarkerPrefab : _cfg.VertexMarkerPrefab;
            foreach (var tile in _game.Board.Tiles)
            {
                if (hexMarkerPrefab == null) break;
                var pos = tile.Coord.ToWorld(_cfg.HexSize) + Vector3.up * elev;
                var go = Instantiate(hexMarkerPrefab, pos, Quaternion.identity, _root);
                var m = go.GetComponent<HexMarker>() ?? go.AddComponent<HexMarker>();
                m.Tile = tile;
                _hexMarkers.Add(m);
            }

            _game.StateChanged += OnGameStateChanged;
            OnGameStateChanged();
        }

        public void Clear()
        {
            if (_game != null) _game.StateChanged -= OnGameStateChanged;
            _vertexMarkers.Clear();
            _edgeMarkers.Clear();
            _hexMarkers.Clear();
            _vertexPieces.Clear();
            _vertexBuilt.Clear();
            _edgePieces.Clear();
            _knightPieces.Clear();
            _selectedKnight = null;
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        private void OnGameStateChanged()
        {
            SyncPieces();   // render settlements/cities/roads from board state (clicks and debug both)
            RefreshMarkers();
        }

        private void RefreshMarkers()
        {
            var setup = _game.Setup;
            var turn = _game.Turn;

            // Knight move mode: highlight only the selected knight's reachable intersections.
            if (_selectedKnight != null && turn != null && turn.Knights != null)
            {
                var reachable = new HashSet<Vertex>(turn.Knights.ReachableFrom(_selectedKnight));
                foreach (var m in _vertexMarkers) m.gameObject.SetActive(reachable.Contains(m.Vertex));
                foreach (var m in _edgeMarkers) m.gameObject.SetActive(false);
                foreach (var m in _hexMarkers) m.gameObject.SetActive(false);
                return;
            }

            bool inSetup = setup != null && !setup.Complete;
            bool movingRobber = !inSetup && turn != null && turn.Phase == TurnController.TurnPhase.AwaitRobberMove;
            var mode = (!inSetup && turn != null && turn.Phase == TurnController.TurnPhase.AwaitEndTurn)
                ? turn.Build : TurnController.BuildMode.None;

            foreach (var m in _vertexMarkers)
                m.gameObject.SetActive(
                    (inSetup && setup.CanPlaceSettlement(m.Vertex))
                    || (turn != null && turn.CanBuildInMode(m.Vertex, mode)));

            foreach (var m in _edgeMarkers)
                m.gameObject.SetActive(
                    (inSetup && setup.CanPlaceRoad(m.Edge))
                    || (mode == TurnController.BuildMode.Road && turn.CanBuildRoad(m.Edge)));

            foreach (var m in _hexMarkers)
                m.gameObject.SetActive(movingRobber && !m.Tile.HasRobber && !(turn != null && turn.RobberBlocked(m.Tile)));
        }

        private void Update()
        {
            if (_root == null) return;
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

            // Don't let clicks on UI (HUD buttons, cards, panels) fall through to the board.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                if (LogPointerBlockers) LogBlockingUI();
                return;
            }

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            var ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 1000f)) return;

            var setup = _game.Setup;
            var turn = _game.Turn;

            // Clicks just drive the game; rendering happens in SyncPieces off the resulting StateChanged.
            var vm = hit.collider.GetComponentInParent<VertexMarker>();

            // Knight movement (expansion): with a knight selected, a highlighted intersection moves it.
            if (_selectedKnight != null && vm != null)
            {
                if (turn != null) turn.TryMoveKnight(_selectedKnight, vm.Vertex);
                _selectedKnight = null;
                RefreshMarkers();
                return;
            }
            var kmk = hit.collider.GetComponentInParent<KnightMarker>();
            if (kmk != null)
            {
                if (turn != null && turn.Build == TurnController.BuildMode.None
                    && turn.Phase == TurnController.TurnPhase.AwaitEndTurn
                    && kmk.Knight.OwnerId == turn.CurrentPlayerId && !kmk.Knight.MovedThisTurn)
                {
                    _selectedKnight = _selectedKnight == kmk.Knight ? null : kmk.Knight; // toggle select
                    RefreshMarkers();
                }
                return;
            }
            if (_selectedKnight != null) { _selectedKnight = null; RefreshMarkers(); return; } // click away = deselect

            if (vm != null)
            {
                if (setup != null && !setup.Complete) setup.TryPlaceSettlement(vm.Vertex);
                else if (turn != null) turn.TryBuildInMode(vm.Vertex, turn.Build);
                return;
            }

            var em = hit.collider.GetComponentInParent<EdgeMarker>();
            if (em != null)
            {
                if (setup != null && !setup.Complete) setup.TryPlaceRoad(em.Edge);
                else if (turn != null && turn.Build == TurnController.BuildMode.Road) turn.TryBuildRoad(em.Edge);
                return;
            }

            var hm = hit.collider.GetComponentInParent<HexMarker>();
            if (hm != null && _game.MoveRobber(hm.Tile))
                _boardView.MoveRobber(hm.Tile);
        }

        /// <summary>Ensure every owned corner/edge shows the right piece (settlement/city/road).</summary>
        private void SyncPieces()
        {
            if (_root == null || _game == null || _game.Graph == null) return;

            foreach (var v in _game.Graph.Vertices)
            {
                if (v.OwnerId < 0) continue;
                bool current = _vertexBuilt.TryGetValue(v, out var built) && built == v.Building
                               && _vertexPieces.TryGetValue(v, out var existing) && existing != null;
                if (current) continue;

                if (_vertexPieces.TryGetValue(v, out var old) && old != null) Destroy(old); // e.g. settlement → city/specialization
                _vertexPieces[v] = SpawnPiece(_cfg.BuildingPrefab(v.Building), v.WorldPos, Quaternion.identity, v.OwnerId);
                _vertexBuilt[v] = v.Building;
            }

            foreach (var e in _game.Graph.Edges)
            {
                if (e.OwnerId < 0) continue;
                if (_edgePieces.TryGetValue(e, out var go) && go != null) continue;
                var rot = Quaternion.LookRotation(e.B.WorldPos - e.A.WorldPos, Vector3.up);
                _edgePieces[e] = SpawnPiece(_cfg.RoadPrefab, e.WorldPos, rot, e.OwnerId);
            }

            // Knights (expansion) — a token per knight, spawned once then repositioned as they move/stack.
            if (_game.Turn != null && _game.Turn.Knights != null && _cfg.KnightPrefab != null)
            {
                var knights = _game.Turn.Knights.Knights;
                for (int i = 0; i < knights.Count; i++)
                {
                    var k = knights[i];
                    if (!_knightPieces.TryGetValue(k, out var kg) || kg == null)
                    {
                        kg = SpawnPiece(_cfg.KnightPrefab, k.Location.WorldPos, Quaternion.identity, k.OwnerId);
                        if (kg == null) continue;
                        (kg.GetComponent<KnightMarker>() ?? kg.AddComponent<KnightMarker>()).Knight = k;
                        _knightPieces[k] = kg;
                    }
                    int stack = 0;
                    for (int j = 0; j < i; j++) if (knights[j].Location == k.Location) stack++;
                    kg.transform.position = k.Location.WorldPos + Vector3.up * _cfg.PieceElevation + Vector3.right * (0.18f * stack);
                }

                // Remove tokens for knights that died in combat.
                var stale = new List<Knight>();
                foreach (var kv in _knightPieces) if (!knights.Contains(kv.Key)) stale.Add(kv.Key);
                foreach (var dead in stale)
                {
                    if (_knightPieces[dead] != null) Destroy(_knightPieces[dead]);
                    _knightPieces.Remove(dead);
                }
            }
        }

        private GameObject SpawnPiece(GameObject prefab, Vector3 pos, Quaternion rot, int ownerId)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, pos + Vector3.up * _cfg.PieceElevation, rot, _root);
            if (ownerId >= 0 && ownerId < _game.Players.Count)
                Tint(go, _game.Players[ownerId].Color);
            return go;
        }

        private static readonly List<RaycastResult> _uiHits = new();

        /// <summary>Logs the UI elements under the pointer when a board click is swallowed by the UI.</summary>
        private void LogBlockingUI()
        {
            if (EventSystem.current == null || Mouse.current == null) return;
            var data = new PointerEventData(EventSystem.current) { position = Mouse.current.position.ReadValue() };
            _uiHits.Clear();
            EventSystem.current.RaycastAll(data, _uiHits);
            if (_uiHits.Count == 0) return;
            var sb = new System.Text.StringBuilder("[Catan] Board click blocked by UI (top-most first): ");
            foreach (var h in _uiHits) sb.Append(h.gameObject.name).Append(" < ");
            Debug.Log(sb.ToString());
        }

        private static readonly List<Renderer> _tmp = new();

        private static void Tint(GameObject go, Color color)
        {
            go.GetComponentsInChildren(_tmp);
            var mpb = new MaterialPropertyBlock();
            foreach (var r in _tmp)
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", color);
                mpb.SetColor("_Color", color);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
