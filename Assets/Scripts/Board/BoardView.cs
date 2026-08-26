using Catan.Config;
using Catan.Core;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>
    /// Instantiates the board's prefabs from the <see cref="CatanConfig"/>. Purely presentational:
    /// it reads <see cref="BoardData"/> and spawns terrain tiles, number tokens, the robber and
    /// harbors. If a prefab is missing it logs a warning and skips that piece.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        private CatanConfig _cfg;
        private Transform _root;
        private Transform _robber;

        public void Initialize(CatanConfig config) => _cfg = config;

        public void Render(BoardData board)
        {
            Clear();
            _root = new GameObject("Board").transform;
            _root.SetParent(transform, false);

            foreach (var tile in board.Tiles)
                CreateTile(tile);

            foreach (var harbor in board.Harbors)
                CreateHarbor(harbor);
        }

        public void Clear()
        {
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
            _robber = null;
        }

        /// <summary>Reposition the robber piece onto the given tile (called when a 7 sends it there).</summary>
        public void MoveRobber(HexTile tile)
        {
            if (_robber == null) return;
            _robber.position = tile.Coord.ToWorld(_cfg.HexSize) + Vector3.up * _cfg.PieceElevation;
        }

        private void CreateTile(HexTile tile)
        {
            var prefab = _cfg.GetTerrainPrefab(tile.Terrain);
            if (prefab == null)
            {
                Debug.LogWarning($"[Catan] No prefab assigned for terrain '{tile.Terrain}' in CatanConfig.");
                return;
            }

            Vector3 center = tile.Coord.ToWorld(_cfg.HexSize);
            Instantiate(prefab, center, Quaternion.identity, _root);

            Vector3 top = center + Vector3.up * _cfg.PieceElevation;

            if (tile.HasRobber)
            {
                if (_cfg.RobberPrefab != null)
                    _robber = Instantiate(_cfg.RobberPrefab, top, Quaternion.identity, _root).transform;
            }
            else if (_cfg.NumberTokenPrefab != null)
            {
                var token = Instantiate(_cfg.NumberTokenPrefab, top, Quaternion.identity, _root);
                var nt = token.GetComponent<NumberToken>();
                if (nt != null) nt.SetValue(tile.Number, tile.IsRedNumber);
                else Debug.LogWarning("[Catan] NumberTokenPrefab has no NumberToken component.");
            }
        }

        private void CreateHarbor(Harbor harbor)
        {
            if (_cfg.HarborPrefab == null) return;

            Vector3 hexCenter = harbor.AnchorHex.ToWorld(_cfg.HexSize);
            Vector3 seaCenter = harbor.AnchorHex.Neighbor(harbor.OutwardDir).ToWorld(_cfg.HexSize);
            Vector3 outward = (seaCenter - hexCenter).normalized;
            Vector3 pos = Vector3.Lerp(hexCenter, seaCenter, 0.5f) + outward * (_cfg.HexSize * 0.25f);
            pos.y = _cfg.PieceElevation;

            var rot = outward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(outward, Vector3.up)
                : Quaternion.identity;

            var go = Instantiate(_cfg.HarborPrefab, pos, rot, _root);
            var hv = go.GetComponent<HarborVisual>();
            if (hv != null) hv.SetType(harbor.Type);
            else Debug.LogWarning("[Catan] HarborPrefab has no HarborVisual component.");
        }
    }
}
