using System.Collections.Generic;
using System.Text;
using Catan.Config;
using Catan.Core;
using Catan.Game;
using UnityEngine;

/// <summary>
/// Connects the development-card fan to the game: shows the current player's dev cards, and routes
/// each card's Play button to the matching TurnController action. Put this on the dev-card
/// HorizontalCardHolder's GameObject (it auto-finds the holder).
/// </summary>
public class DevHandBinder : MonoBehaviour
{
    [SerializeField] private HorizontalCardHolder holder;

    private GameManager _game;
    private CatanConfig _config;
    private string _lastSignature;

    private void Awake()
    {
        if (holder == null) holder = GetComponent<HorizontalCardHolder>();
        if (holder == null) holder = FindFirstObjectByType<HorizontalCardHolder>();
    }

    private void Update()
    {
        if (_game != null) return;
        var game = GameManager.Instance;
        if (game == null) return;

        _game = game;
        if (_config == null) _config = Resources.Load<CatanConfig>("CatanConfig");
        _game.StateChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_game != null) _game.StateChanged -= Refresh;
    }

    private void Refresh()
    {
        if (holder == null || _config == null || _game == null) return;
        var player = _game.CurrentPlayer;
        if (player == null) return;

        var types = new List<DevCardType>();
        var signature = new StringBuilder();
        signature.Append(player.Id).Append('|');
        foreach (var card in player.DevCards)
        {
            types.Add(card.Type);
            signature.Append((int)card.Type).Append(',');
        }

        string sig = signature.ToString();
        if (sig == _lastSignature) return;
        _lastSignature = sig;

        holder.PopulateDevCards(types, _config.GetDevCardSprite);

        if (holder.cards != null)
            foreach (var card in holder.cards)
            {
                card.PlayRequested -= OnPlayRequested;
                card.PlayRequested += OnPlayRequested;
            }
    }

    private void OnPlayRequested(Card card)
    {
        if (_game == null || _game.Turn == null) { Debug.Log("[Catan] Dev play ignored: no active turn."); return; }
        bool ok = true;
        switch (card.DevCard)
        {
            case DevCardType.Knight: ok = _game.Turn.PlayKnight(); break;
            case DevCardType.RoadBuilding: ok = _game.Turn.PlayRoadBuilding(); break;
            case DevCardType.Monopoly: _game.Turn.RequestDevChoice(TurnController.DevChoice.Monopoly); break;
            case DevCardType.YearOfPlenty: _game.Turn.RequestDevChoice(TurnController.DevChoice.YearOfPlenty); break;
            default: Debug.Log("[Catan] Victory Point cards aren't played — they just count."); return;
        }
        if (!ok)
            Debug.Log($"[Catan] Couldn't play {card.DevCard}. Dev cards play only AFTER you roll, not the turn " +
                      "they're bought, and one per turn.");
    }
}
