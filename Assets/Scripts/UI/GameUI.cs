using System.Collections.Generic;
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
    /// Every field except Start/Roll/EndTurn is optional — wire what you want.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        [Header("Setup screen")]
        public GameObject SetupPanel;
        public TMP_InputField PlayerCountInput;
        public Button StartButton;

        [Header("In-game HUD")]
        public GameObject HudPanel;
        public TMP_Text TurnLabel;
        public TMP_Text InstructionLabel;
        public Image TurnSwatch;
        public TMP_Text PointsLabel;

        [Header("Turn controls")]
        public Button RollButton;
        public TMP_Text DiceLabel;
        public TMP_Text HandLabel;
        public TMP_Text MessageLabel;
        public Button EndTurnButton;
        public Button NewGameButton;

        [Header("Build (cost: Road L+B · Settlement L+B+W+G · City 2G+3O)")]
        public Button BuildRoadButton;
        public Button BuildSettlementButton;
        public Button BuildCityButton;

        [Header("Bank / harbor trade")]
        public TMP_Dropdown GiveDropdown;
        public TMP_Dropdown GetDropdown;
        public Button TradeButton;
        public TMP_Text TradeRateLabel;

        [Header("Development cards")]
        public Button BuyDevButton;
        [Tooltip("Panel shown when a Monopoly / Year of Plenty card needs a resource pick.")]
        public GameObject DevPickerPanel;
        public TMP_Text DevPickerLabel;
        public TMP_Dropdown DevPickA;
        [Tooltip("Second pick, used only by Year of Plenty.")]
        public TMP_Dropdown DevPickB;
        public Button DevConfirmButton;
        public Button DevCancelButton;

        [Header("Knights expansion")]
        [Tooltip("Only usable when the expansion is on; recruits a knight (1 brick + 1 wool) onto your settlement/city.")]
        public Button RecruitKnightButton;
        [Tooltip("Specializations (cost like a city): upgrade a settlement instead of building a city.")]
        public Button BuildOutpostButton;
        public Button BuildBakeryButton;
        public Button BuildBlacksmithButton;
        [Tooltip("Bakery: convert 1 wheat -> 2 bread (once per turn).")]
        public Button BakeryConvertButton;
        [Tooltip("Blacksmith: arm a stationed knight to strength 2 for 1 ore.")]
        public Button ArmKnightButton;

        private static readonly string[] ResourceNames = { "Wood", "Brick", "Wool", "Grain", "Ore" };
        private static readonly ResourceType[] ResourceOrder =
            { ResourceType.Lumber, ResourceType.Brick, ResourceType.Wool, ResourceType.Grain, ResourceType.Ore };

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

            if (BuildRoadButton != null) BuildRoadButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.Road));
            if (BuildSettlementButton != null) BuildSettlementButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.Settlement));
            if (BuildCityButton != null) BuildCityButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.City));

            PopulateResourceDropdown(GiveDropdown);
            PopulateResourceDropdown(GetDropdown, 1);
            if (GiveDropdown != null) GiveDropdown.onValueChanged.AddListener(_ => Refresh());
            if (TradeButton != null) TradeButton.onClick.AddListener(OnTrade);

            if (BuyDevButton != null) BuyDevButton.onClick.AddListener(() => _game.Turn?.TryBuyDevCard());
            PopulateResourceDropdown(DevPickA);
            PopulateResourceDropdown(DevPickB, 1);
            if (DevConfirmButton != null) DevConfirmButton.onClick.AddListener(OnDevConfirm);
            if (DevCancelButton != null) DevCancelButton.onClick.AddListener(() => _game.Turn?.CancelDevChoice());

            if (RecruitKnightButton != null) RecruitKnightButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.RecruitKnight));
            if (BuildOutpostButton != null) BuildOutpostButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.Outpost));
            if (BuildBakeryButton != null) BuildBakeryButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.Bakery));
            if (BuildBlacksmithButton != null) BuildBlacksmithButton.onClick.AddListener(() => SetBuild(TurnController.BuildMode.Blacksmith));
            if (BakeryConvertButton != null) BakeryConvertButton.onClick.AddListener(() => _game.Turn?.TryUseBakery());
            if (ArmKnightButton != null) ArmKnightButton.onClick.AddListener(() => _game.Turn?.TryArmKnight());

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

        private void SetBuild(TurnController.BuildMode mode) => _game.Turn?.SetBuildMode(mode);

        private void OnTrade()
        {
            if (_game.Turn == null || GiveDropdown == null || GetDropdown == null) return;
            _game.Turn.TryBankTrade(ResourceOrder[GiveDropdown.value], ResourceOrder[GetDropdown.value]);
        }

        private void OnDevConfirm()
        {
            var turn = _game.Turn;
            if (turn == null || DevPickA == null) return;
            if (turn.PendingDevChoice == TurnController.DevChoice.Monopoly)
                turn.PlayMonopoly(ResourceOrder[DevPickA.value]);
            else if (turn.PendingDevChoice == TurnController.DevChoice.YearOfPlenty && DevPickB != null)
                turn.PlayYearOfPlenty(ResourceOrder[DevPickA.value], ResourceOrder[DevPickB.value]);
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
            bool won = turn != null && turn.Winner >= 0;
            bool endPhase = !placing && !won && turn != null && turn.Phase == TurnController.TurnPhase.AwaitEndTurn;

            if (RollButton != null) RollButton.interactable = !placing && !won && turn != null && turn.Phase == TurnController.TurnPhase.AwaitRoll;
            if (EndTurnButton != null) EndTurnButton.interactable = endPhase;
            if (BuildRoadButton != null) BuildRoadButton.interactable = endPhase && turn.CanAffordRoad;
            if (BuildSettlementButton != null) BuildSettlementButton.interactable = endPhase && turn.CanAffordSettlement;
            if (BuildCityButton != null) BuildCityButton.interactable = endPhase && turn.CanAffordCity;
            if (TradeButton != null) TradeButton.interactable = endPhase;
            if (BuyDevButton != null) BuyDevButton.interactable = endPhase && turn.CanBuyDevCard;
            bool expansion = turn != null && turn.Knights != null;
            if (RecruitKnightButton != null) RecruitKnightButton.interactable = endPhase && turn.CanAffordKnight;
            if (BuildOutpostButton != null) BuildOutpostButton.interactable = endPhase && expansion && turn.CanAffordCity;
            if (BuildBakeryButton != null) BuildBakeryButton.interactable = endPhase && expansion && turn.CanAffordCity;
            if (BuildBlacksmithButton != null) BuildBlacksmithButton.interactable = endPhase && expansion && turn.CanAffordCity;
            if (BakeryConvertButton != null) BakeryConvertButton.interactable = turn != null && turn.CanUseBakery;
            if (ArmKnightButton != null) ArmKnightButton.interactable = turn != null && turn.CanArmKnight;

            // Monopoly / Year of Plenty resource picker.
            var pending = turn != null ? turn.PendingDevChoice : TurnController.DevChoice.None;
            if (DevPickerPanel != null) DevPickerPanel.SetActive(pending != TurnController.DevChoice.None);
            if (pending != TurnController.DevChoice.None)
            {
                bool yop = pending == TurnController.DevChoice.YearOfPlenty;
                if (DevPickerLabel != null) DevPickerLabel.text = yop ? "Year of Plenty — pick 2" : "Monopoly — pick 1";
                if (DevPickB != null) DevPickB.gameObject.SetActive(yop);
            }

            Player p;
            string turnText, instruction;
            if (placing)
            {
                p = _game.Players[setup.CurrentPlayerId];
                turnText = $"{p.Name} — initial placement";
                instruction = setup.Current == SetupController.Step.PlaceSettlement ? "place a settlement" : "place a road";
            }
            else if (won)
            {
                p = _game.Players[turn.Winner];
                turnText = $"{p.Name} WINS!";
                instruction = "";
            }
            else if (turn != null)
            {
                p = turn.CurrentPlayer;
                turnText = $"{p.Name}'s turn  ·  Round {turn.RoundNumber}";
                instruction = turn.Phase switch
                {
                    TurnController.TurnPhase.AwaitRoll => "roll the dice",
                    TurnController.TurnPhase.AwaitRobberMove => "move the robber",
                    _ => BuildHint(turn.Build),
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

            if (HandLabel != null && p != null) HandLabel.text = FormatHand(p, _game.KnightsExpansion);
            if (PointsLabel != null && turn != null) PointsLabel.text = FormatPoints(turn);

            if (TradeRateLabel != null && turn != null && GiveDropdown != null)
                TradeRateLabel.text = $"{turn.BestTradeRate(turn.CurrentPlayerId, ResourceOrder[GiveDropdown.value])} : 1";
        }

        private static string BuildHint(TurnController.BuildMode mode) => mode switch
        {
            TurnController.BuildMode.Road => "click an edge to build a road",
            TurnController.BuildMode.Settlement => "click a corner to build a settlement",
            TurnController.BuildMode.City => "click a settlement to upgrade",
            TurnController.BuildMode.Outpost => "click your settlement to build an Outpost",
            TurnController.BuildMode.Bakery => "click your settlement to build a Bakery",
            TurnController.BuildMode.Blacksmith => "click your settlement to build a Blacksmith",
            TurnController.BuildMode.RecruitKnight => "click your settlement/city to garrison a knight",
            _ => "build, trade, or end turn",
        };

        private void PopulateResourceDropdown(TMP_Dropdown d, int defaultIndex = 0)
        {
            if (d == null) return;
            d.ClearOptions();
            d.AddOptions(new List<string>(ResourceNames));
            d.value = defaultIndex;
        }

        private static string FormatHand(Player p, bool showBread)
        {
            var hand =
                $"Wood {p.ResourceCount(ResourceType.Lumber)}   " +
                $"Brick {p.ResourceCount(ResourceType.Brick)}   " +
                $"Wool {p.ResourceCount(ResourceType.Wool)}   " +
                $"Grain {p.ResourceCount(ResourceType.Grain)}   " +
                $"Ore {p.ResourceCount(ResourceType.Ore)}";
            if (showBread) hand += $"   Bread {p.Bread}";
            return hand;
        }

        private string FormatPoints(TurnController turn)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _game.Players.Count; i++)
            {
                if (i > 0) sb.Append("   ");
                sb.Append($"{_game.Players[i].Name}: {turn.VictoryPoints(i)}");
            }
            return sb.ToString();
        }
    }
}
