using UnityEngine;
using UnityEngine.UI;

// 使用从左到右、从上到下排列的图集播放 UI 引导动画。
[AddComponentMenu("UI/引导帧动画")]
public sealed class GuideClickAnimation : RawImage
{
    [SerializeField, Min(1), Tooltip("图集列数。")]
    private int columns = 4;
    [SerializeField, Min(1), Tooltip("图集行数。")]
    private int rows = 4;
    [SerializeField, Min(1), Tooltip("播放的帧数。")]
    private int frameCount = 16;
    [SerializeField, Min(0.1f), Tooltip("每秒播放帧数，使用不受游戏暂停影响的时间。")]
    private float framesPerSecond = 12f;
    private float startTime;
    private int displayedFrame = -1;
    public bool Animate { get; set; } = true;

    protected override void OnEnable()
    {
        base.OnEnable();
        raycastTarget = false;
        startTime = Time.unscaledTime;
        displayedFrame = -1;
        UpdateFrame();
    }

    private void Update()
    {
        if (Animate) UpdateFrame();
    }

    private void UpdateFrame()
    {
        int width = Mathf.Max(1, columns);
        int height = Mathf.Max(1, rows);
        int count = Mathf.Clamp(frameCount, 1, width * height);
        int frame = Mathf.FloorToInt((Time.unscaledTime - startTime) * Mathf.Max(.1f, framesPerSecond)) % count;
        if (frame == displayedFrame) return;
        displayedFrame = frame;
        uvRect = new Rect((float)(frame % width) / width, 1f - (float)(frame / width + 1) / height,
            1f / width, 1f / height);
    }
}
