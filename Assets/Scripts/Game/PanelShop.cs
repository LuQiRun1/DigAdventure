using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelShop : PanelItemList
{
    protected override bool IsShop => true;

    [SerializeField] private Text balance, pageText;
    [SerializeField] private Button previous, next;
    [SerializeField] private Transform grid;
    [SerializeField] private RectTransform detail;
    [SerializeField] private Button preview, minus, plus, buy;
    [SerializeField] private Image previewIcon;
    [SerializeField] private Text itemName, category, owned, effect, quantityText, totalPrice;

    private List<Warehouse.Entry> offers;
    private int page, quantity;
    private Warehouse.Entry selected;
    private ChestCatalog.Item item;
    private int FirstIndex => page * grid.childCount;

    protected override void OnInit()
    {
        base.OnInit();
        previous.onClick.AddListener(() => ShowPage(page - 1));
        next.onClick.AddListener(() => ShowPage(page + 1));
        preview.onClick.AddListener(() => ShowDetails(selected));
        minus.onClick.AddListener(() => SetQuantity(quantity - 1));
        plus.onClick.AddListener(() => SetQuantity(quantity + 1));
        buy.transform.Find("Label").GetComponent<Text>().text = Langs.Buy;
        buy.onClick.AddListener(Buy);
        for (int i = 0; i < grid.childCount; i++)
        {
            int slot = i;
            grid.GetChild(i).GetComponent<Button>().onClick.AddListener(() => Select(slot));
        }
    }

    protected override void OnShow()
    {
        base.OnShow();
        offers = Warehouse.Offers(Catalog);
        ShowPage(0);
    }

    private void ShowPage(int requested)
    {
        int size = grid.childCount;
        int pages = Mathf.Max(1, (offers.Count + size - 1) / size);
        page = Mathf.Clamp(requested, 0, pages - 1);
        balance.text = Inventory.coins.ToString();
        previous.interactable = page > 0;
        next.interactable = page + 1 < pages;
        pageText.text = Langs.Page(page + 1, pages);
        for (int i = 0; i < size; i++)
        {
            var card = grid.GetChild(i);
            int index = FirstIndex + i;
            card.gameObject.SetActive(index < offers.Count);
            if (index < offers.Count) RenderCard(card, offers[index]);
        }

        detail.gameObject.SetActive(offers.Count > 0);
        if (offers.Count > 0) Select(0);
        else Message.text = Langs.EmptyShop;
    }

    private void Select(int slot)
    {
        selected = offers[FirstIndex + slot];
        item = selected.Resolve(Catalog);
        for (int i = 0; i < grid.childCount; i++)
            grid.GetChild(i).Find("Selection").gameObject.SetActive(i == slot);

        RenderIcon(previewIcon, selected, item);
        itemName.text = selected.Label(Catalog);
        category.text = Langs.ShopCategory(item);
        effect.text = Langs.ShopEffect(selected.type, item);
        SetQuantity(1);
    }

    private void SetQuantity(int requested)
    {
        int limit = Inventory.PurchaseLimit(selected, item);
        quantity = Mathf.Clamp(requested, 1, Mathf.Max(1, limit));
        quantityText.text = quantity.ToString();
        totalPrice.text = (item.Price * quantity).ToString();
        int stock = Inventory.Count(selected);
        owned.text = Langs.Owned(stock);
        minus.interactable = quantity > 1;
        plus.interactable = quantity < limit;
        buy.interactable = limit > 0;
        Message.text = limit > 0 ? "" : stock == int.MaxValue ? Langs.InventoryFull : Langs.NotEnoughCoins;
    }

    private void Buy()
    {
        int purchased = quantity;
        if (!Inventory.Buy(selected, Catalog, purchased))
        {
            SetQuantity(1);
            return;
        }
        balance.text = Inventory.coins.ToString();
        SetQuantity(1);
        Message.text = Langs.Purchased(selected.Label(Catalog), purchased);
    }
}
