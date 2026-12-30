using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 高亮矩形使用当前遮罩的局部坐标，支持动态传入屏幕、UI 和世界目标。
[RequireComponent(typeof(RawImage))]
public sealed class GuideSpotlight : MonoBehaviour, ICanvasRaycastFilter
{
    [SerializeField, Range(0f, 1f), Tooltip("非高亮区域的黑色透明度。")] private float darkness = .48f;
    [SerializeField, Min(0f), Tooltip("高亮区域圆角半径，单位为画布坐标。")] private float cornerRadius = 90f;
    [SerializeField, Min(0f), Tooltip("从高亮区域向外渐暗的距离，单位为画布坐标。")] private float softness = 140f;
    [SerializeField, Tooltip("勾选后拦截高亮区域以外的点击。教程提示按钮应放在遮罩上层。")]
    private bool restrictInput;
    private readonly Rect[] holes = new Rect[4];
    private int count;
    private RectTransform rect;
    private RawImage image;
    private Material instance;
    private static readonly int[] HoleIds = {
        Shader.PropertyToID("_Hole0"), Shader.PropertyToID("_Hole1"),
        Shader.PropertyToID("_Hole2"), Shader.PropertyToID("_Hole3") };
    private static readonly int ViewportId = Shader.PropertyToID("_Viewport");
    private static readonly int DarknessId = Shader.PropertyToID("_Darkness");
    private static readonly int RadiusId = Shader.PropertyToID("_Radius");
    private static readonly int SoftnessId = Shader.PropertyToID("_Softness");

    public void Initialize(Shader shader)
    {
        rect = (RectTransform)transform;
        image = GetComponent<RawImage>();
        image.raycastTarget = restrictInput;
        if (!shader || !shader.isSupported)
        {
            Debug.LogError("新手引导遮罩 Shader 缺失或当前设备不支持。", this);
            image.enabled = false;
            return;
        }
        instance = new Material(shader) { name = "GuideSpotlight (Instance)" };
        image.material = instance;
        Apply();
    }

    public void SetRegions(Rect[] regions, int regionCount)
    {
        count = Mathf.Clamp(regionCount, 0, Mathf.Min(holes.Length, regions == null ? 0 : regions.Length));
        for (int i = 0; i < count; i++) holes[i] = regions[i];
        Apply();
    }

    public void SetRestrictInput(bool enabled)
    {
        restrictInput = enabled;
        if (image) image.raycastTarget = enabled;
    }

    public void Configure(float alpha, float radius, float edgeWidth)
    {
        darkness = Mathf.Clamp01(alpha);
        cornerRadius = Mathf.Max(0f, radius);
        softness = Mathf.Max(0f, edgeWidth);
        Apply();
    }

    private void Apply()
    {
        if (!instance || !rect) return;
        Rect bounds = rect.rect;
        instance.SetVector(ViewportId, new Vector4(bounds.width, bounds.height, 0f, 0f));
        instance.SetFloat(DarknessId, darkness);
        instance.SetFloat(RadiusId, cornerRadius);
        instance.SetFloat(SoftnessId, softness);
        for (int i = 0; i < holes.Length; i++)
        {
            var h = i < count ? holes[i] : default;
            instance.SetVector(HoleIds[i], i < count
                ? new Vector4(h.center.x - bounds.xMin, h.center.y - bounds.yMin, h.width, h.height)
                : Vector4.zero);
        }
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
    {
        if (!restrictInput || !instance || !image || !image.isActiveAndEnabled || !rect ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out var p)) return false;
        for (int i = 0; i < count; i++)
        {
            var h = holes[i];
            float r = Mathf.Min(cornerRadius, Mathf.Min(h.width, h.height) * .5f);
            Vector2 q = new Vector2(Mathf.Abs(p.x - h.center.x), Mathf.Abs(p.y - h.center.y))
                - h.size * .5f + Vector2.one * r;
            float distance = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
            if (distance <= 0f) return false;
        }
        return true;
    }

    private void OnDestroy()
    {
        if (instance) Destroy(instance);
    }
}
