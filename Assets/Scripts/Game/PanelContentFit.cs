using UnityEngine;

// 仅缩放弹窗内容，底图和点击遮罩始终铺满屏幕。
[RequireComponent(typeof(RectTransform))]
public sealed class PanelContentFit : MonoBehaviour
{
    [SerializeField, Tooltip("以设计尺寸居中显示的内容节点。")] private RectTransform content;

    private void OnEnable() => OnRectTransformDimensionsChange();

    private void OnRectTransformDimensionsChange()
    {
        if (!content) return;
        var area = ((RectTransform)transform).rect.size;
        var size = content.sizeDelta;
        if (size.x <= 0 || size.y <= 0) return;
        content.localScale = Vector3.one * Mathf.Min(area.x / size.x, area.y / size.y, 1f);
    }
}
