using UnityEngine;
using UnityEngine.UI;

public abstract class PanelItemList : PanelBase
{
    protected abstract bool IsShop { get; }
    protected ChestCatalog Catalog { get; private set; }
    protected Transform Body { get; private set; }
    protected Text Message { get; private set; }
    private protected Warehouse Inventory { get; private set; }

    protected override void OnInit()
    {
        Catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        Body = transform.Find("PanelContent");
        Body.Find("TitleText").GetComponent<Text>().text = IsShop ? Langs.Shop : Langs.Warehouse;
        Body.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        Message = Body.Find("MessageText").GetComponent<Text>();
    }

    protected override void OnShow() => Inventory = Warehouse.Load();

    #region 物品卡片与详情
    private protected void RenderCard(Transform card, Warehouse.Entry entry)
    {
        var item = entry.Resolve(Catalog);
        var icon = card.Find("ItemIcon").GetComponent<Image>();
        icon.sprite = item?.PreviewSprite;
        icon.enabled = icon.sprite != null;
        card.Find("ItemNameText").GetComponent<Text>().text = entry.Label(Catalog);
        card.Find("QuantityText").GetComponent<Text>().text =
            IsShop ? Langs.Owned(Inventory.Count(entry)) : Langs.Quantity(entry.quantity);
        if (IsShop)
            card.Find("BuyButton/Label").GetComponent<Text>().text = Langs.Price(item.Price);
    }

    private protected void ShowDetails(Warehouse.Entry entry)
    {
        var panel = GetPanel(ViewManager.ItemDetail);
        if (panel) panel.Show(entry, Catalog, IsShop ? Inventory.Count(entry) : entry.quantity, IsShop);
    }
    #endregion
}
