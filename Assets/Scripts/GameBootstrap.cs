using Catan.Board;
using Catan.Config;
using Catan.Game;
using Catan.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Catan
{
    /// <summary>
    /// Single entry point. On Play it loads the CatanConfig from a Resources folder, sets up the
    /// top-down camera, creates the game manager + board renderer, and instantiates the UI prefab.
    /// Everything it needs is data-driven through the config, so reskinning is done in the Inspector.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        private static GameBootstrap _instance;

        [Tooltip("Optional: assign a config directly. If left empty, one named 'CatanConfig' is loaded from a Resources folder.")]
        public CatanConfig Config;

        /// <summary>
        /// Auto-creates the bootstrap when a scene loads that doesn't already contain one, so the
        /// game "just works" on Play. Drop a GameBootstrap onto a scene object to take manual control.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (FindFirstObjectByType<GameBootstrap>() != null) return;
            new GameObject("Catan").AddComponent<GameBootstrap>();
        }

        private void Start()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;

            var cfg = Config != null ? Config : Resources.Load<CatanConfig>("CatanConfig");
            if (cfg == null)
            {
                Debug.LogError("[Catan] No CatanConfig found. Create one via Assets > Create > Catan > " +
                               "Catan Config and put it in a folder named 'Resources' (or assign it on the GameBootstrap).");
                return;
            }

            ConfigureCamera(cfg);
            EnsureEventSystem();

            var game = gameObject.AddComponent<GameManager>();
            game.PlayerColors = cfg.PlayerColors;
            game.HexSize = cfg.HexSize;
            game.KnightsExpansion = cfg.KnightsExpansion;

            var boardView = gameObject.AddComponent<BoardView>();
            boardView.Initialize(cfg);

            var interaction = gameObject.AddComponent<BoardInteraction>();
            interaction.Initialize(cfg, game, boardView);

            // The UI (canvases + its overlay UI camera) lives in the scene so it can use URP camera
            // stacking and reference scene cameras — things a prefab can't do. We just find and wire it.
            var ui = FindFirstObjectByType<GameUI>(FindObjectsInactive.Include);
            if (ui == null)
            {
                Debug.LogError("[Catan] No GameUI found in the scene. Add your UI canvas (with a GameUI " +
                               "component) and its UI camera to the scene.");
                return;
            }
            ui.Initialize(game, boardView, interaction);
        }

        private void ConfigureCamera(CatanConfig cfg)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                go.tag = "MainCamera";
                cam = go.GetComponent<Camera>();
            }

            float tilt = Mathf.Clamp(cfg.CameraTilt, 20f, 90f);
            float z = tilt >= 89.9f ? 0f : -cfg.CameraHeight / Mathf.Tan(tilt * Mathf.Deg2Rad);

            cam.transform.position = new Vector3(0f, cfg.CameraHeight, z);
            cam.transform.rotation = Quaternion.Euler(tilt, 0f, 0f);
            cam.orthographic = false;
            cam.fieldOfView = cfg.CameraFieldOfView;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.SeaColor;
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
