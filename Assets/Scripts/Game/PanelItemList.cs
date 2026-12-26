using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public abstract class PanelItemList : PanelBase
{
    protected abstract bool IsShop { get; }
    private ChestCatalog catalog;
    private Warehouse inventory;
    private List<Warehouse.Entry> entries;
    private Text balance, message, pageText;
    private Button previous, next;
    private Transform grid;
    private int page;

    #region 面板初始化
    protected override void OnInit()
    {
        catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        var body = transform.Find("PanelContent");
        body.Find("TitleText").GetComponent<Text>().text = IsShop ? Langs.Shop : Langs.Warehouse;
        body.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        balance = body.Find("BalanceText").GetComponent<Text>();
        message = body.Find("MessageText").GetComponent<Text>();
        pageText = body.Find("PageText").GetComponent<Text>();
        previous = body.Find("PreviousPageButton").GetComponent<Button>();
        next = body.Find("NextPageButton").GetComponent<Button>();
        previous.GetComponentInChildren<Text>().text = Langs.Previous;
        next.GetComponentInChildren<Text>().text = Langs.Next;
        previous.onClick.AddListener(() => ShowPage(page - 1));
        next.onClick.AddListener(() => ShowPage(page + 1));
        grid = body.Find("ItemGrid");
        if (!IsShop) return;
        for (int i = 0; i < grid.childCount; i++)
        {
            int slot = i;
            grid.GetChild(i).Find("BuyButton").GetComponent<Button>().onClick.AddListener(() => Buy(slot));
        }
    }

    protected override void OnShow()
    {
        inventory = Warehouse.Load();
        entries = IsShop ? Warehouse.Offers(catalog) : inventory.items;
        ShowPage(0);
    }
    #endregion

    #region 翻页与购买
    private void ShowPage(int requested)
    {
        int size = grid.childCount;
        int pages = Mathf.Max(1, (entries.Count + size - 1) / size);
        page = Mathf.Clamp(requested, 0, pages - 1);
        balance.text = Langs.Balance(inventory.coins);
        message.text = entries.Count > 0 ? "" : IsShop ? Langs.EmptyShop : Langs.EmptyWarehouse;
        previous.gameObject.SetActive(page > 0);
        next.gameObject.SetActive(page + 1 < pages);
        pageText.text = pages > 1 ? Langs.Page(page + 1, pages) : "";
        for (int i = 0; i < size; i++)
        {
            var card = grid.GetChild(i);
            int index = page * size + i;
            card.gameObject.SetActive(index < entries.Count);
            if (index >= entries.Count) continue;
            var entry = entries[index];
            var item = entry.Resolve(catalog);
            var icon = card.Find("ItemIcon").GetComponent<Image>();
            icon.sprite = item?.PreviewSprite;
            icon.enabled = icon.sprite != null;
            card.Find("ItemNameText").GetComponent<Text>().text = entry.Label(catalog);
            card.Find("QuantityText").GetComponent<Text>().text = Langs.Owned(inventory.Count(entry));
            if (IsShop)
                card.Find("BuyButton/Label").GetComponent<Text>().text = Langs.Price(item.Price);
        }
    }

    private void Buy(int slot)
    {
        var offer = entries[page * grid.childCount + slot];
        if (!inventory.Buy(offer, catalog))
        {
            message.text = Langs.NotEnoughCoins;
            return;
        }
        ShowPage(page);
        message.text = Langs.Purchased(offer.Label(catalog));
    }
    #endregion
}
