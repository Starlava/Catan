using Catan.Board;
using Catan.Core;
using Catan.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Catan.UI
{
    /// <summary>
    /// Behaviour for the UI prefab. Build the Canvas however you like in the editor, then drag the
    /// pieces into these fields. Only behaviour lives here; layout and styling live in the prefab.
    /// Optional fields can be left unassigned.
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
        [Tooltip("Whose turn / current placement step.")]
        public TMP_Text TurnLabel;
        [Tooltip("Second line, e.g. \"roll the dice\". Optional.")]
        public TMP_Text InstructionLabel;
        [Tooltip("Coloured to the current player.")]
        public Image TurnSwatch;

        [Header("Turn controls")]
        public Button RollButton;
        [Tooltip("Shows the last dice result. Optional.")]
        public TMP_Text DiceLabel;
        [Tooltip("Shows the current player's resource cards. Optional.")]
        public TMP_Text HandLabel;
        [Tooltip("Shows the latest event (roll/production/robber). Optional.")]
        public TMP_Text MessageLabel;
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
            if (RollButton != null) RollButton.onClick.AddListener(() => _game.RollDice());
            if (EndTurnButton != null) EndTurnButton.onClick.AddListener(() => _game.EndTurn());
            if (NewGameButton != null) NewGameButton.onClick.AddListener(OnNewGame);

            _game.StateChanged += Refresh;
            _game.Message += OnMessage;
            ShowSetup();
        }

        private void OnDestroy()
        {
            if (_game == null) return;
            _game.StateChanged -= Refresh;
            _game.Message -= OnMessage;
        }

        private void OnStart()
        {
            int count = GameManager.MaxPlayers;
            if (PlayerCountInput != null && int.TryParse(PlayerCountInput.text, out int parsed))
                count = parsed; // GameManager clamps to a legal range

            _game.StartGame(count);
            _board.Render(_game.Board);
            _interaction.Build();

            if (SetupPanel != null) SetupPanel.SetActive(false);
            if (HudPanel != null) HudPanel.SetActive(true);
            if (MessageLabel != null) MessageLabel.text = "";
            Refresh();
        }

        private void OnNewGame()
        {
            _interaction.Clear();
            _board.Clear();
            ShowSetup();
        }

        private void ShowSetup()
        {
            if (SetupPanel != null) SetupPanel.SetActive(true);
            if (HudPanel != null) HudPanel.SetActive(false);
        }

        private void OnMessage(string message)
        {
            if (MessageLabel != null) MessageLabel.text = message;
        }

        private void Refresh()
        {
            var setup = _game.Setup;
            var turn = _game.Turn;
            bool placing = setup != null && !setup.Complete;

            bool canRoll = !placing && turn != null && turn.Phase == TurnController.TurnPhase.AwaitRoll;
            bool canEnd = !placing && turn != null && turn.Phase == TurnController.TurnPhase.AwaitEndTurn;
            if (RollButton != null) RollButton.interactable = canRoll;
            if (EndTurnButton != null) EndTurnButton.interactable = canEnd;

            Player p;
            string turnText, instruction;
            if (placing)
            {
                p = _game.Players[setup.CurrentPlayerId];
                turnText = $"{p.Name} — initial placement";
                instruction = setup.Current == SetupController.Step.PlaceSettlement
                    ? "place a settlement" : "place a road";
            }
            else if (turn != null)
            {
                p = turn.CurrentPlayer;
                turnText = $"{p.Name}'s turn  ·  Round {turn.RoundNumber}";
                instruction = turn.Phase switch
                {
                    TurnController.TurnPhase.AwaitRoll => "roll the dice",
                    TurnController.TurnPhase.AwaitRobberMove => "move the robber",
                    _ => "end your turn",
                };
            }
            else
            {
                p = _game.CurrentPlayer;
                turnText = "";
                instruction = "";
            }

            if (TurnLabel != null) TurnLabel.text = turnText;
            if (TurnSwatch != null && p != null) TurnSwatch.color = p.Color;
            if (InstructionLabel != null)
            {
                InstructionLabel.gameObject.SetActive(instruction.Length > 0);
                InstructionLabel.text = instruction;
            }

            if (DiceLabel != null)
                DiceLabel.text = (turn != null && turn.HasRolled)
                    ? $"Dice: {turn.LastRoll}  ({turn.LastDie1}+{turn.LastDie2})"
                    : "Dice: —";

            if (HandLabel != null && p != null) HandLabel.text = FormatHand(p);
        }

        private static string FormatHand(Player p) =>
            $"Wood {p.ResourceCount(ResourceType.Lumber)}   " +
            $"Brick {p.ResourceCount(ResourceType.Brick)}   " +
            $"Wool {p.ResourceCount(ResourceType.Wool)}   " +
            $"Grain {p.ResourceCount(ResourceType.Grain)}   " +
            $"Ore {p.ResourceCount(ResourceType.Ore)}";
    }
}
