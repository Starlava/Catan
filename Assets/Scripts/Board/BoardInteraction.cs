using System.Collections.Generic;
using Catan.Config;
using Catan.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Catan.Board
{
    /// <summary>
    /// Spawns clickable corner/edge/hex markers, shows only the currently-legal ones, and on click
    /// drives the game: placing settlements/roads during setup, or moving the robber after a 7.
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
        private Camera _camera;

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

            float elev = _cfg.PieceElevation;

            foreach (var v in _game.Graph.Vertices)
            {
                if (_cfg.VertexMarkerPrefab == null) break;
                var go = Instantiate(_cfg.VertexMarkerPrefab, v.WorldPos + Vector3.up * elev, Quaternion.identity, _root);
                (go.GetComponent<VertexMarker>() ?? go.AddComponent<VertexMarker>()).Vertex = v;
                _vertexMarkers.Add(go.GetComponent<VertexMarker>());
            }

            foreach (var e in _game.Graph.Edges)
            {
                if (_cfg.EdgeMarkerPrefab == null) break;
                var rot = Quaternion.LookRotation(e.B.WorldPos - e.A.WorldPos, Vector3.up);
                var go = Instantiate(_cfg.EdgeMarkerPrefab, e.WorldPos + Vector3.up * elev, rot, _root);
                (go.GetComponent<EdgeMarker>() ?? go.AddComponent<EdgeMarker>()).Edge = e;
                _edgeMarkers.Add(go.GetComponent<EdgeMarker>());
            }

            var hexMarkerPrefab = _cfg.HexMarkerPrefab != null ? _cfg.HexMarkerPrefab : _cfg.VertexMarkerPrefab;
            foreach (var tile in _game.Board.Tiles)
            {
                if (hexMarkerPrefab == null) break;
                var pos = tile.Coord.ToWorld(_cfg.HexSize) + Vector3.up * elev;
                var go = Instantiate(hexMarkerPrefab, pos, Quaternion.identity, _root);
                (go.GetComponent<HexMarker>() ?? go.AddComponent<HexMarker>()).Tile = tile;
                _hexMarkers.Add(go.GetComponent<HexMarker>());
            }

            _game.StateChanged += RefreshMarkers;
            RefreshMarkers();
        }

        public void Clear()
        {
            if (_game != null) _game.StateChanged -= RefreshMarkers;
            _vertexMarkers.Clear();
            _edgeMarkers.Clear();
            _hexMarkers.Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        private void RefreshMarkers()
        {
            var setup = _game.Setup;
            bool inSetup = setup != null && !setup.Complete;
            bool movingRobber = !inSetup && _game.Turn != null
                                && _game.Turn.Phase == TurnController.TurnPhase.AwaitRobberMove;

            foreach (var m in _vertexMarkers) m.gameObject.SetActive(inSetup && setup.CanPlaceSettlement(m.Vertex));
            foreach (var m in _edgeMarkers) m.gameObject.SetActive(inSetup && setup.CanPlaceRoad(m.Edge));
            foreach (var m in _hexMarkers) m.gameObject.SetActive(movingRobber && !m.Tile.HasRobber);
        }

        private void Update()
        {
            if (_root == null) return;
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            var ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 1000f)) return;

            var vm = hit.collider.GetComponentInParent<VertexMarker>();
            if (vm != null && _game.Setup != null && _game.Setup.TryPlaceSettlement(vm.Vertex))
            {
                SpawnPiece(_cfg.SettlementPrefab, vm.Vertex.WorldPos, Quaternion.identity, vm.Vertex.OwnerId);
                return;
            }

            var em = hit.collider.GetComponentInParent<EdgeMarker>();
            if (em != null && _game.Setup != null && _game.Setup.TryPlaceRoad(em.Edge))
            {
                var rot = Quaternion.LookRotation(em.Edge.B.WorldPos - em.Edge.A.WorldPos, Vector3.up);
                SpawnPiece(_cfg.RoadPrefab, em.Edge.WorldPos, rot, em.Edge.OwnerId);
                return;
            }

            var hm = hit.collider.GetComponentInParent<HexMarker>();
            if (hm != null && _game.MoveRobber(hm.Tile))
                _boardView.MoveRobber(hm.Tile);
        }

        private void SpawnPiece(GameObject prefab, Vector3 pos, Quaternion rot, int ownerId)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, pos + Vector3.up * _cfg.PieceElevation, rot, _root);
            if (ownerId >= 0 && ownerId < _game.Players.Count)
                Tint(go, _game.Players[ownerId].Color);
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
