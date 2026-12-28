using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class GlobalToast : MonoBehaviour
{
    [SerializeField] private RectTransform template;
    [SerializeField, Min(0f)] private float holdSeconds = 2f;
    [SerializeField, Min(0.01f)] private float fadeSeconds = 2f;
    [SerializeField, Min(0f)] private float riseDistance = 96f;
    [SerializeField, Range(0f, 1f)] private float screenY = 0.8f;
    [SerializeField, Min(0f)] private float gap = 8f;
    [SerializeField, Min(0f)] private float sideMargin = 24f;

    private sealed class Entry
    {
        public RectTransform rect;
        public CanvasGroup opacity;
        public float shownAt;
        public float startY;
    }

    private readonly Queue<string> pending = new Queue<string>();
    private readonly List<Entry> visible = new List<Entry>();

    public void Show(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
            pending.Enqueue(message);
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        float duration = Mathf.Max(0.01f, fadeSeconds);
        var anchor = new Vector2(0.5f, Mathf.Clamp01(screenY));

        for (int i = visible.Count - 1; i >= 0; i--)
        {
            if (now - visible[i].shownAt < holdSeconds + duration) continue;
            visible[i].opacity.alpha = 0f;
            Destroy(visible[i].rect.gameObject);
            visible.RemoveAt(i);
        }

        Entry previous = null;
        foreach (var entry in visible)
        {
            float progress = Mathf.Clamp01((now - entry.shownAt - holdSeconds) / duration);
            float movement = Mathf.SmoothStep(0f, 1f, progress);
            float y = entry.startY + riseDistance * movement;
            if (previous != null)
                y = Mathf.Min(y, Below(previous, entry.rect.sizeDelta.y));
            if (entry.rect.anchorMin != anchor)
                entry.rect.anchorMin = entry.rect.anchorMax = anchor;
            entry.rect.anchoredPosition = new Vector2(0f, y);
            entry.opacity.alpha = 1f - movement;
            previous = entry;
        }

        if (pending.Count == 0) return;
        Vector2 area = ((RectTransform)transform).rect.size;
        float baseline = area.y * anchor.y;
        if (area.x <= sideMargin * 2f || area.y <= 0f) return;

        var sample = template.GetComponentInChildren<Text>(true);
        while (pending.Count > 0)
        {
            Vector2 size = Measure(sample, pending.Peek(), area.x - sideMargin * 2f, area.y);
            float halfHeight = size.y * 0.5f;
            float initialY = Mathf.Clamp(0f, halfHeight - baseline, area.y - baseline - halfHeight);
            float startY = previous == null ? initialY : Mathf.Min(initialY, Below(previous, size.y));
            if (previous != null && baseline + startY - size.y * 0.5f < 0f)
                break;

            RectTransform instance = Instantiate(template, transform, false);
            instance.name = "Toast";
            instance.anchorMin = instance.anchorMax = anchor;
            instance.sizeDelta = size;
            instance.anchoredPosition = new Vector2(0f, startY);
            var label = instance.GetComponentInChildren<Text>(true);
            label.text = pending.Dequeue();
            label.resizeTextForBestFit = label.preferredHeight > label.rectTransform.rect.height;
            var entry = new Entry
            {
                rect = instance,
                opacity = instance.GetComponent<CanvasGroup>(),
                startY = startY,
                shownAt = now
            };
            instance.gameObject.SetActive(true);
            visible.Add(entry);
            previous = entry;
        }
    }

    private static Vector2 Measure(Text label, string message, float maxWidth, float maxHeight)
    {
        label.text = message;
        RectTransform rect = label.rectTransform;
        Vector2 padding = rect.offsetMin - rect.offsetMax;
        var templateRect = (RectTransform)rect.parent;
        // Respect the padding and minimum height authored on the prefab.
        float width = Mathf.Min(maxWidth, Mathf.Ceil(label.preferredWidth + padding.x));
        templateRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        float height = Mathf.Min(maxHeight, Mathf.Max(76f, Mathf.Ceil(label.preferredHeight + padding.y)));
        return new Vector2(width, height);
    }

    private float Below(Entry previous, float height) =>
        previous.rect.anchoredPosition.y - (previous.rect.sizeDelta.y + height) * 0.5f - gap;
}
