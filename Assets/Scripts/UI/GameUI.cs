using Catan.Board;
using Catan.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Catan.UI
{
    /// <summary>
    /// Behaviour for the UI prefab. Build the Canvas however you like in the editor, then drag the
    /// pieces into these fields. This script only wires up behaviour — layout and styling live in
    /// the prefab, so it's fully designable in the Inspector.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [Header("Setup screen")]
        public GameObject SetupPanel;
        [Tooltip("TMP InputField (UI > Input Field - TextMeshPro).")]
        public TMP_InputField PlayerCountInput;
        public Button StartButton;

        [Header("In-game HUD")]
        public GameObject HudPanel;
        [Tooltip("Shows e.g. \"Player 1's turn · Round 3\".")]
        public TMP_Text TurnLabel;
        [Tooltip("Coloured to the current player.")]
        public Image TurnSwatch;
        public Button EndTurnButton;
        public Button NewGameButton;

        private GameManager _game;
        private BoardView _board;

        public void Initialize(GameManager game, BoardView board)
        {
            _game = game;
            _board = board;

            if (StartButton != null) StartButton.onClick.AddListener(OnStart);
            if (EndTurnButton != null) EndTurnButton.onClick.AddListener(() => _game.EndTurn());
            if (NewGameButton != null) NewGameButton.onClick.AddListener(OnNewGame);

            _game.TurnChanged += RefreshHud;
            ShowSetup();
        }

        private void OnDestroy()
        {
            if (_game != null) _game.TurnChanged -= RefreshHud;
        }

        private void OnStart()
        {
            int count = GameManager.MaxPlayers;
            if (PlayerCountInput != null && int.TryParse(PlayerCountInput.text, out int parsed))
                count = parsed; // GameManager clamps to a legal range

            _game.StartGame(count);
            _board.Render(_game.Board);

            if (SetupPanel != null) SetupPanel.SetActive(false);
            if (HudPanel != null) HudPanel.SetActive(true);
            RefreshHud();
        }

        private void OnNewGame()
        {
            _board.Clear();
            ShowSetup();
        }

        private void ShowSetup()
        {
            if (SetupPanel != null) SetupPanel.SetActive(true);
            if (HudPanel != null) HudPanel.SetActive(false);
        }

        private void RefreshHud()
        {
            var p = _game.CurrentPlayer;
            if (p == null) return;
            if (TurnLabel != null) TurnLabel.text = $"{p.Name}'s turn  ·  Round {_game.TurnNumber}";
            if (TurnSwatch != null) TurnSwatch.color = p.Color;
        }
    }
}
