using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupSelectLevel : PanelBase
{
    private const int Columns = 5;
    private const float Spacing = 14f;
    private const int Padding = 12;

    private readonly List<Button> slots = new List<Button>();
    private ScrollRect scroll;
    private float rowPitch;
    private DigAdventureGameManager Game => Hub.Game;

    protected override void OnInit()
    {
        var window = (RectTransform)transform.Find("Window");
        window.Find("TitleText").GetComponent<Text>().text = Langs.SelectTitle;
        window.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);

        var viewport = (RectTransform)window.Find("LevelGrid");
        var template = viewport.GetComponentInChildren<Button>(true);
        float width = viewport.rect.width;
        float cellSize = (width - 2 * Padding - (Columns - 1) * Spacing) / Columns;
        rowPitch = cellSize + Spacing;
        // 窗口和视口由预制体固定，关卡增多时只扩展滚动内容。
        int rows = Mathf.CeilToInt(Game.Levels.Count / (float)Columns);
        float contentHeight = Mathf.Max(viewport.rect.height, 2 * Padding + rows * rowPitch - Spacing);
        // 空白区域也能接收拖拽，超出窗口的关卡由遮罩裁剪。
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup));
        content.layer = viewport.gameObject.layer;
        var rect = (RectTransform)content.transform;
        rect.SetParent(viewport, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(width, contentHeight);
        var grid = content.GetComponent<GridLayoutGroup>();
        grid.cellSize = Vector2.one * cellSize;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.spacing = Vector2.one * Spacing;
        grid.padding = new RectOffset(Padding, Padding, Padding, Padding);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;

        scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = rect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 45f;
        scroll.movementType = ScrollRect.MovementType.Clamped;

        for (int i = 0; i < Game.Levels.Count; i++)
        {
            int id = Game.Levels[i];
            var button = Instantiate(template, rect, false);
            button.name = $"LevelButton_{id}";
            button.gameObject.SetActive(true);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                Close();
                Game.SelectLevel(id);
            });
            button.GetComponentInChildren<Text>(true).text = id.ToString();
            slots.Add(button);
        }
        template.gameObject.SetActive(false);
        Destroy(template.gameObject);
    }

    protected override void OnShow()
    {
        int selectedIndex = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            bool selected = Game.Levels[i] == Game.SelectedLevel;
            slots[i].image.color = selected ? Color.white : new Color(1f, 0.94f, 0.82f);
            if (selected) selectedIndex = i;
        }

        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        float overflow = scroll.content.rect.height - scroll.viewport.rect.height;
        float rowOffset = (selectedIndex / Columns) * rowPitch;
        scroll.verticalNormalizedPosition = overflow > 0f ? 1f - Mathf.Clamp01(rowOffset / overflow) : 1f;
    }
}
