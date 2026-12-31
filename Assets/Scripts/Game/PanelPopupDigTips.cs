using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupDigTips : PanelBase
{
    [SerializeField] private float angleSpacing = 20f;
    [SerializeField, Min(0f)] private float radius = 100f;
    [SerializeField, Tooltip("从屏幕向右方向开始，逆时针计量角度。")] private float axisAngle = 70f;
    [SerializeField, Min(0.1f)] private float displaySeconds = 2f;
    [SerializeField] private bool includeDepth = true;
    [SerializeField, Min(1)] private int maxMarks = 3;
    [SerializeField, Tooltip("是否让感叹号闪烁。")] private bool blinkEnabled = true;
    [SerializeField, Min(0.05f), Tooltip("一次完整明暗变化的秒数。")] private float blinkPeriod = 0.5f;
    [SerializeField, Range(0f, 1f), Tooltip("闪烁时最低不透明度。")] private float blinkMinAlpha = 0.15f;
    [SerializeField, Range(0f, 1f), Tooltip("闪烁时最高不透明度。")] private float blinkMaxAlpha = 1f;
    private readonly List<Image> marks = new List<Image>();
    private RectTransform panel;
    private Canvas canvas;
    private Vector3 worldCenter;
    private float hideAt;
    private float blinkStartedAt;
    private AdventurerView player;
    private bool keepForGuide;
    public bool IncludeDepth => includeDepth;

    internal bool TryGetMarkScreenPosition(out Vector2 position)
    {
        position = default;
        if (!isActiveAndEnabled || marks.Count == 0 || !marks[0].gameObject.activeInHierarchy) return false;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        position = RectTransformUtility.WorldToScreenPoint(uiCamera, marks[0].rectTransform.position);
        return true;
    }

    protected override void OnInit()
    {
        panel = (RectTransform)transform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        marks.Add(transform.Find("ExclamationMark").GetComponent<Image>());
        marks[0].raycastTarget = false;
    }

    public void ShowAt(Vector3 position, int? distance, AdventurerView adventurer)
    {
        player = adventurer;
        keepForGuide = Hub && Hub.IsTreasureGuideActive;
        worldCenter = position;
        int count = distance.HasValue ? distance.Value / 3 + (distance.Value % 3 == 0 ? 0 : 1) : 0;
        bool unknown = !distance.HasValue || count > maxMarks;
        while (!unknown && marks.Count < count)
        {
            var mark = Instantiate(marks[0], transform, false);
            mark.name = $"ExclamationMark{marks.Count + 1:D2}";
            marks.Add(mark);
        }
        int remainder = distance.GetValueOrDefault() % 3;
        for (int i = 0; i < marks.Count; i++)
        {
            bool visible = !unknown && i < count;
            marks[i].gameObject.SetActive(visible);
            if (!visible) continue;
            int value = i == 0 && remainder > 0 ? remainder : 3;
            marks[i].color = value == 1 ? Color.red : value == 2 ? Color.yellow : Color.white;
            float angle = axisAngle + (i - (count - 1) * 0.5f) * angleSpacing;
            var rect = marks[i].rectTransform;
            rect.anchoredPosition = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)) * radius;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle - 90f);
        }
        blinkStartedAt = Time.unscaledTime;
        hideAt = Time.unscaledTime + displaySeconds;
        if (unknown || count == 0)
        {
            Close();
            return;
        }
        ShowPanel();
        UpdatePosition();
    }

    private void LateUpdate()
    {
        if (!player || !player.isActiveAndEnabled ||
            !player.IsOnCell(worldCenter) || (keepForGuide && player.IsMoving) ||
            (!keepForGuide && Time.unscaledTime >= hideAt))
        {
            Close();
            return;
        }
        float wave = (1f + Mathf.Cos((Time.unscaledTime - blinkStartedAt) * 2f * Mathf.PI /
            Mathf.Max(0.05f, blinkPeriod))) * 0.5f;
        float alpha = blinkEnabled && !keepForGuide ? Mathf.Lerp(Mathf.Min(blinkMinAlpha, blinkMaxAlpha),
            Mathf.Max(blinkMinAlpha, blinkMaxAlpha), wave) : 1f;
        foreach (var mark in marks)
        {
            if (!mark.gameObject.activeSelf) continue;
            var color = mark.color;
            color.a = alpha;
            mark.color = color;
        }
        UpdatePosition();
    }

    protected override void OnHide()
    {
        player = null;
        keepForGuide = false;
        foreach (var mark in marks)
        {
            if (!mark) continue;
            var color = mark.color;
            color.a = 1f;
            mark.color = color;
        }
    }

    private void UpdatePosition()
    {
        var worldCamera = Camera.main;
        if (!worldCamera) return;
        var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)panel.parent,
            worldCamera.WorldToScreenPoint(worldCenter), uiCamera, out var local))
            panel.localPosition = local;
    }
}
