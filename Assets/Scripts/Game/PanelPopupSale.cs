using System;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupSale : PanelBase
{
    [SerializeField] private Image icon;
    [SerializeField] private Text itemName, owned, unitPrice, quantityText, proceeds, notice;
    [SerializeField] private Button minus, plus, all, cancel, confirm;

    private Warehouse inventory;
    private Warehouse.Entry entry;
    private ChestCatalog catalog;
    private Action onSold;
    private int quantity, price;

    protected override void OnInit()
    {
        minus.onClick.AddListener(() => SetQuantity(quantity - 1));
        plus.onClick.AddListener(() => SetQuantity(quantity + 1));
        all.onClick.AddListener(() => SetQuantity(inventory.Remaining(entry)));
        cancel.onClick.AddListener(Close);
        confirm.onClick.AddListener(Confirm);
    }

    internal void Show(Warehouse owner, Warehouse.Entry stock, ChestCatalog items, Action sold)
    {
        var item = stock.Resolve(items);
        int available = owner.Remaining(stock);
        if (item == null || available <= 0) return;
        inventory = owner;
        entry = stock;
        catalog = items;
        onSold = sold;

        icon.sprite = item.PreviewSprite;
        icon.enabled = icon.sprite != null;
        bool padded = stock.type == GameDataConfig.ItemType.SpeedPotion ||
                      stock.type == GameDataConfig.ItemType.FastGrowthGrassSeed;
        icon.rectTransform.localScale = Vector3.one * (padded ? 1.24f : 1f);
        itemName.text = stock.Label(items);
        owned.text = $"可出售数量：{available}";
        price = Mathf.Max(0, item.SellPrice);
        unitPrice.text = price.ToString();
        SetQuantity(1);
        ShowPanel();
    }

    private void SetQuantity(int requested)
    {
        int available = inventory.Remaining(entry);
        quantity = Mathf.Clamp(requested, 1, available);
        minus.interactable = quantity > 1;
        plus.interactable = all.interactable = quantity < available;
        quantityText.text = quantity.ToString();

        long total = (long)price * quantity;
        proceeds.text = total.ToString();
        bool exceedsLimit = total + inventory.coins > int.MaxValue;
        confirm.interactable = price > 0 && !exceedsLimit;
        notice.text = price == 0 ? "未设置售价，暂不可出售" : exceedsLimit ? "金币将超出上限，请减少数量" : "";
    }

    private void Confirm()
    {
        if (!isActiveAndEnabled || !confirm.interactable) return;
        if (entry.Resolve(catalog)?.SellPrice != price || !inventory.TrySell(entry, catalog, quantity))
        {
            confirm.interactable = false;
            notice.text = "物品信息已变化，请重新选择";
            return;
        }
        onSold?.Invoke();
        Close();
    }

    protected override void OnHide()
    {
        onSold = null;
        inventory = null;
        entry = null;
        catalog = null;
    }
}
