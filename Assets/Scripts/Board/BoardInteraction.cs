using System.Collections.Generic;
using Catan.Config;
using Catan.Game;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Catan.Board
{
    /// <summary>
    /// Spawns clickable corner/edge markers, shows only the currently-legal spots, and on click places
    /// the player's settlement or road via the <see cref="SetupController"/>, spawning the tinted piece.
    /// </summary>
    public class BoardInteraction : MonoBehaviour
    {
        private CatanConfig _cfg;
        private GameManager _game;

        private Transform _root;
        private readonly List<VertexMarker> _vertexMarkers = new();
        private readonly List<EdgeMarker> _edgeMarkers = new();
        private Camera _camera;

        public void Initialize(CatanConfig cfg, GameManager game)
        {
            _cfg = cfg;
            _game = game;
        }

        /// <summary>Build the markers for the current graph and start reacting to placement changes.</summary>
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

            _game.Setup.Changed += RefreshMarkers;
            RefreshMarkers();
        }

        public void Clear()
        {
            if (_game != null && _game.Setup != null) _game.Setup.Changed -= RefreshMarkers;
            _vertexMarkers.Clear();
            _edgeMarkers.Clear();
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
        }

        private void RefreshMarkers()
        {
            var setup = _game.Setup;
            foreach (var m in _vertexMarkers) m.gameObject.SetActive(setup.CanPlaceSettlement(m.Vertex));
            foreach (var m in _edgeMarkers) m.gameObject.SetActive(setup.CanPlaceRoad(m.Edge));
        }

        private void Update()
        {
            if (_root == null || _game.Setup == null || _game.Setup.Complete) return;
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return;

            var ray = _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 1000f)) return;

            var vm = hit.collider.GetComponentInParent<VertexMarker>();
            if (vm != null && _game.Setup.TryPlaceSettlement(vm.Vertex))
            {
                SpawnPiece(_cfg.SettlementPrefab, vm.Vertex.WorldPos, Quaternion.identity, vm.Vertex.OwnerId);
                return;
            }

            var em = hit.collider.GetComponentInParent<EdgeMarker>();
            if (em != null && _game.Setup.TryPlaceRoad(em.Edge))
            {
                var rot = Quaternion.LookRotation(em.Edge.B.WorldPos - em.Edge.A.WorldPos, Vector3.up);
                SpawnPiece(_cfg.RoadPrefab, em.Edge.WorldPos, rot, em.Edge.OwnerId);
            }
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
