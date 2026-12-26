using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelShop : PanelItemList
{
    protected override bool IsShop => true;
    private List<Warehouse.Entry> offers;
    private Text balance, pageText;
    private Button previous, next;
    private Transform grid;
    private int page;
    private int FirstIndex => page * grid.childCount;

    protected override void OnInit()
    {
        base.OnInit();
        balance = Body.Find("BalanceText").GetComponent<Text>();
        pageText = Body.Find("PageText").GetComponent<Text>();
        previous = Body.Find("PreviousPageButton").GetComponent<Button>();
        next = Body.Find("NextPageButton").GetComponent<Button>();
        previous.GetComponentInChildren<Text>().text = Langs.Previous;
        next.GetComponentInChildren<Text>().text = Langs.Next;
        previous.onClick.AddListener(() => ShowPage(page - 1));
        next.onClick.AddListener(() => ShowPage(page + 1));
        grid = Body.Find("ItemGrid");
        for (int i = 0; i < grid.childCount; i++)
        {
            int slot = i;
            var card = grid.GetChild(i);
            card.GetComponent<Button>().onClick.AddListener(() => ShowDetails(offers[FirstIndex + slot]));
            card.Find("BuyButton").GetComponent<Button>().onClick.AddListener(() => Buy(offers[FirstIndex + slot]));
        }
    }

    protected override void OnShow()
    {
        base.OnShow();
        offers = Warehouse.Offers(Catalog);
        ShowPage(0);
    }

    #region 翻页与购买
    private void ShowPage(int requested)
    {
        int size = grid.childCount;
        int pages = Mathf.Max(1, (offers.Count + size - 1) / size);
        page = Mathf.Clamp(requested, 0, pages - 1);
        balance.text = Langs.Balance(Inventory.coins);
        Message.text = offers.Count > 0 ? "" : Langs.EmptyShop;
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(page + 1 < pages);
        pageText.text = pages > 1 ? Langs.Page(page + 1, pages) : "";
        for (int i = 0; i < size; i++)
        {
            var card = grid.GetChild(i);
            int index = FirstIndex + i;
            card.gameObject.SetActive(index < offers.Count);
            if (index < offers.Count) RenderCard(card, offers[index]);
        }
    }

    private void Buy(Warehouse.Entry offer)
    {
        if (!Inventory.Buy(offer, Catalog))
        {
            Message.text = Langs.NotEnoughCoins;
            return;
        }
        ShowPage(page);
        Message.text = Langs.Purchased(offer.Label(Catalog));
    }
    #endregion
}
