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
        [Tooltip("Shows whose turn it is, or the current placement step during setup.")]
        public TMP_Text TurnLabel;
        [Tooltip("A second line for instructions, e.g. \"place a settlement\". Optional.")]
        public TMP_Text InstructionLabel;
        [Tooltip("Coloured to the current player.")]
        public Image TurnSwatch;
        public Button EndTurnButton;
        public Button NewGameButton;

        private GameManager _game;
        private BoardView _board;
        private BoardInteraction _interaction;

        public void Initialize(GameManager game, BoardView board, BoardInteraction interaction)
        {
            _game = game;
            _board = board;
            _interaction = interaction;

            if (StartButton != null) StartButton.onClick.AddListener(OnStart);
            if (EndTurnButton != null) EndTurnButton.onClick.AddListener(() => _game.EndTurn());
            if (NewGameButton != null) NewGameButton.onClick.AddListener(OnNewGame);

            _game.TurnChanged += Refresh;
            ShowSetup();
        }

        private void OnDestroy()
        {
            if (_game != null) _game.TurnChanged -= Refresh;
        }

        private void OnStart()
        {
            int count = GameManager.MaxPlayers;
            if (PlayerCountInput != null && int.TryParse(PlayerCountInput.text, out int parsed))
                count = parsed; // GameManager clamps to a legal range

            _game.StartGame(count);
            _board.Render(_game.Board);
            _interaction.Build();

            _game.Setup.Changed += Refresh;

            if (SetupPanel != null) SetupPanel.SetActive(false);
            if (HudPanel != null) HudPanel.SetActive(true);
            Refresh();
        }

        private void OnNewGame()
        {
            if (_game.Setup != null) _game.Setup.Changed -= Refresh;
            _interaction.Clear();
            _board.Clear();
            ShowSetup();
        }

        private void ShowSetup()
        {
            if (SetupPanel != null) SetupPanel.SetActive(true);
            if (HudPanel != null) HudPanel.SetActive(false);
        }

        private void Refresh()
        {
            var setup = _game.Setup;
            bool placing = setup != null && !setup.Complete;

            if (EndTurnButton != null) EndTurnButton.interactable = !placing;

            Player p;
            string instruction;
            if (placing)
            {
                p = _game.Players[setup.CurrentPlayerId];
                instruction = setup.Current == SetupController.Step.PlaceSettlement
                    ? "place a settlement" : "place a road";
                if (TurnLabel != null) TurnLabel.text = $"{p.Name} — initial placement";
            }
            else
            {
                p = _game.CurrentPlayer;
                instruction = "";
                if (TurnLabel != null && p != null) TurnLabel.text = $"{p.Name}'s turn  ·  Round {_game.TurnNumber}";
            }

            if (TurnSwatch != null && p != null) TurnSwatch.color = p.Color;
            if (InstructionLabel != null)
            {
                InstructionLabel.gameObject.SetActive(instruction.Length > 0);
                InstructionLabel.text = instruction;
            }
        }
    }
}
