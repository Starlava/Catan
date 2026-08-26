using System.Collections.Generic;
using System.Text;
using Catan.Config;
using Catan.Core;
using Catan.Game;
using UnityEngine;

/// <summary>
/// Connects the card-fan hand to the game: rebuilds the fan to show the current player's resource
/// cards, and refreshes when the hand changes. Put this on the HorizontalCardHolder's GameObject
/// (it auto-finds the holder) — no scene wiring beyond that.
/// </summary>
public class ResourceHandBinder : MonoBehaviour
{
    [Tooltip("The card holder to fill. Auto-found on this object / in the scene if left empty.")]
    [SerializeField] private HorizontalCardHolder holder;

    private static readonly ResourceType[] AllResources =
        { ResourceType.Lumber, ResourceType.Wool, ResourceType.Grain, ResourceType.Brick, ResourceType.Ore };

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
        // The GameManager is created at runtime by the bootstrap; latch onto it once it exists.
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

        var cards = new List<ResourceType>();
        var signature = new StringBuilder();
        signature.Append(player.Id).Append('|');
        foreach (var r in AllResources)
        {
            int count = player.ResourceCount(r);
            signature.Append((int)r).Append(':').Append(count).Append(',');
            for (int i = 0; i < count; i++) cards.Add(r);
        }

        // Only rebuild the fan when the displayed hand actually changed (StateChanged fires often).
        string sig = signature.ToString();
        if (sig == _lastSignature) return;
        _lastSignature = sig;

        holder.Populate(cards, _config.GetResourceSprite);
    }
}
