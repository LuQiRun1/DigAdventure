using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupVictory : PanelBase
{
    [SerializeField] private RectTransform layout;
    [SerializeField] private Text duration, gainedEmpty, consumedEmpty;
    [SerializeField] private ScrollRect gainedRow, consumedRow;
    [SerializeField] private Button home, next;

    private ChestCatalog catalog;

    protected override void OnInit()
    {
        catalog = Resources.Load<ChestCatalog>("ChestCatalog");
        home.onClick.AddListener(() => Leave(false));
        next.onClick.AddListener(() => Leave(true));
    }

    internal void ShowResult(float seconds, IReadOnlyList<Warehouse.Entry> gained,
        IReadOnlyList<Warehouse.Entry> consumed, bool hasNext)
    {
        int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
        duration.text = $"{total / 60:00}:{total % 60:00}";
        SettlementItems.Fill(gainedRow, gainedEmpty, gained, catalog);
        SettlementItems.Fill(consumedRow, consumedEmpty, consumed, catalog);
        next.interactable = hasNext;
        ShowPanel();
    }

    private void Leave(bool advance)
    {
        Close();
        Hub.Game.LeaveVictory(advance);
    }

    protected override void OnShow() => FitLayout();

    private void OnRectTransformDimensionsChange() => FitLayout();

    private void FitLayout()
    {
        if (!layout) return;
        Rect area = ((RectTransform)transform).rect;
        Vector2 size = layout.sizeDelta;
        layout.localScale = Vector3.one * (0.94f * Mathf.Min(area.width / size.x, area.height / size.y));
    }

}

internal static class SettlementItems
{
    internal static void Fill(ScrollRect row, Text empty, IReadOnlyList<Warehouse.Entry> items, ChestCatalog catalog)
    {
        RectTransform content = row.content;
        int count = items.Count;
        while (content.childCount < count)
            Object.Instantiate(content.GetChild(0), content, false);

        float width = 0f;
        for (int i = 0; i < content.childCount; i++)
        {
            var card = (RectTransform)content.GetChild(i);
            bool visible = i < count;
            card.gameObject.SetActive(visible);
            if (!visible) continue;
            card.anchoredPosition = new Vector2(i * (card.sizeDelta.x + 18f), 0f);

            Warehouse.Entry entry = items[i];
            var icon = card.Find("Icon").GetComponent<Image>();
            var label = card.Find("Name").GetComponent<Text>();
            icon.sprite = catalog ? entry.Resolve(catalog)?.PreviewSprite : null;
            icon.enabled = icon.sprite != null;
            label.enabled = !icon.enabled;
            label.text = label.enabled ? (catalog ? entry.Label(catalog) : entry.type.ToString()) : "";
            card.Find("Quantity").GetComponent<Text>().text = $"×{entry.quantity}";
            width = Mathf.Max(width, card.anchoredPosition.x + card.rect.width);
        }

        empty.gameObject.SetActive(count == 0);
        float viewportWidth = row.viewport.rect.width;
        row.StopMovement();
        row.enabled = width > viewportWidth;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        content.anchoredPosition = new Vector2(Mathf.Max(0f, (viewportWidth - width) * 0.5f), 0f);
    }
}
