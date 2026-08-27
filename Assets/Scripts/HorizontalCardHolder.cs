using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using DG.Tweening;
using System.Linq;
using Catan.Core;

public class HorizontalCardHolder : MonoBehaviour
{

    [SerializeField] private Card selectedCard;
    [SerializeReference] private Card hoveredCard;

    [SerializeField] private GameObject slotPrefab;
    private RectTransform rect;

    [Header("Spawn Settings")]
    [SerializeField] private int cardsToSpawn = 7;
    public List<Card> cards;

    bool isCrossing = false;
    [SerializeField] private bool tweenCardReturn = true;

    void Start()
    {
        for (int i = 0; i < cardsToSpawn; i++)
        {
            Instantiate(slotPrefab, transform);
        }

        rect = GetComponent<RectTransform>();
        cards = GetComponentsInChildren<Card>().ToList();

        int cardCount = 0;

        foreach (Card card in cards)
        {
            WireCard(card);
            card.name = cardCount.ToString();
            cardCount++;
        }

        StartCoroutine(UpdateIndicesNextFrame());
    }

    private void WireCard(Card card)
    {
        card.PointerEnterEvent.AddListener(CardPointerEnter);
        card.PointerExitEvent.AddListener(CardPointerExit);
        card.BeginDragEvent.AddListener(BeginDrag);
        card.EndDragEvent.AddListener(EndDrag);
    }

    private IEnumerator UpdateIndicesNextFrame()
    {
        yield return new WaitForSecondsRealtime(.1f);
        for (int i = 0; i < cards.Count; i++)
            if (cards[i] != null && cards[i].cardVisual != null)
                cards[i].cardVisual.UpdateIndex(transform.childCount);
    }

    /// <summary>Rebuild the hand: one card per resource, each showing its art.</summary>
    public void Populate(IReadOnlyList<ResourceType> resources, Func<ResourceType, Sprite> spriteFor)
        => PopulateInternal(resources.Count,
            (card, i) => card.SetResource(resources[i], spriteFor != null ? spriteFor(resources[i]) : null));

    /// <summary>Rebuild the hand: one card per development card, each showing its art.</summary>
    public void PopulateDevCards(IReadOnlyList<DevCardType> devCards, Func<DevCardType, Sprite> spriteFor)
        => PopulateInternal(devCards.Count,
            (card, i) => card.SetDevCard(devCards[i], spriteFor != null ? spriteFor(devCards[i]) : null));

    private void PopulateInternal(int count, Action<Card, int> setup)
    {
        if (rect == null) rect = GetComponent<RectTransform>();

        if (cards != null)
            foreach (var c in cards)
                if (c != null) Destroy(c.transform.parent.gameObject); // destroy the slot (and its card + visual)

        cards = new List<Card>();
        for (int i = 0; i < count; i++)
        {
            var slot = Instantiate(slotPrefab, transform);
            var card = slot.GetComponentInChildren<Card>();
            WireCard(card);
            card.name = i.ToString();
            setup(card, i);
            cards.Add(card);
        }

        StartCoroutine(UpdateIndicesNextFrame());
    }

    private void BeginDrag(Card card)
    {
        selectedCard = card;
    }


    void EndDrag(Card card)
    {
        if (selectedCard == null)
            return;

        selectedCard.transform.DOLocalMove(selectedCard.selected ? new Vector3(0,selectedCard.selectionOffset,0) : Vector3.zero, tweenCardReturn ? .15f : 0).SetEase(Ease.OutBack);

        rect.sizeDelta += Vector2.right;
        rect.sizeDelta -= Vector2.right;

        selectedCard = null;

    }

    void CardPointerEnter(Card card)
    {
        hoveredCard = card;
    }

    void CardPointerExit(Card card)
    {
        hoveredCard = null;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.deleteKey.wasPressedThisFrame)
        {
            if (hoveredCard != null)
            {
                Destroy(hoveredCard.transform.parent.gameObject);
                cards.Remove(hoveredCard);

            }
        }

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            foreach (Card card in cards)
            {
                card.Deselect();
            }
        }

        if (selectedCard == null)
            return;

        if (isCrossing)
            return;

        for (int i = 0; i < cards.Count; i++)
        {

            if (selectedCard.transform.position.x > cards[i].transform.position.x)
            {
                if (selectedCard.ParentIndex() < cards[i].ParentIndex())
                {
                    Swap(i);
                    break;
                }
            }

            if (selectedCard.transform.position.x < cards[i].transform.position.x)
            {
                if (selectedCard.ParentIndex() > cards[i].ParentIndex())
                {
                    Swap(i);
                    break;
                }
            }
        }
    }

    void Swap(int index)
    {
        isCrossing = true;

        Transform focusedParent = selectedCard.transform.parent;
        Transform crossedParent = cards[index].transform.parent;

        cards[index].transform.SetParent(focusedParent);
        cards[index].transform.localPosition = cards[index].selected ? new Vector3(0, cards[index].selectionOffset, 0) : Vector3.zero;
        selectedCard.transform.SetParent(crossedParent);

        isCrossing = false;

        if (cards[index].cardVisual == null)
            return;

        bool swapIsRight = cards[index].ParentIndex() > selectedCard.ParentIndex();
        cards[index].cardVisual.Swap(swapIsRight ? -1 : 1);

        //Updated Visual Indexes
        foreach (Card card in cards)
        {
            card.cardVisual.UpdateIndex(transform.childCount);
        }
    }

}
