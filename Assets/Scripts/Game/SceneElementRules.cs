using System;
using UnityEngine;

public sealed class SceneElementRules : ScriptableObject
{
    [Flags]
    public enum Traits { None = 0, Passable = 1, BlocksSight = 2, BlocksSmell = 4, BlocksHearing = 8, HideInLevelEditor = 16 }

    public bool ShowInLevelEditor(GameDataConfig.SceneElement element) => (Get(element) & Traits.HideInLevelEditor) == 0;

    [SerializeField] private Traits[] byElement = Array.Empty<Traits>();
    #region 场景元素初始缩放
    public const float MinScale = 0.25f;
    public const float MaxScale = 4f;

    [SerializeField, Tooltip("按元素编号保存初始缩放。未配置时使用 1，仅在新放置或恢复默认时读取。")]
    private float[] defaultScales = Array.Empty<float>();

    public static float DefaultScale(int id)
    {
        if (GameDataConfig.IsSeam(id)) return 0.3f;
        var rules = Shared;
        if (!rules || id <= 0 || id >= rules.defaultScales.Length) return 1f;
        float scale = rules.defaultScales[id];
        return scale > 0f ? Mathf.Clamp(scale, MinScale, MaxScale) : 1f;
    }

#if UNITY_EDITOR
    public void SetDefaultScale(int id, float value)
    {
        if (id <= 0 || float.IsNaN(value)) return;
        if (id >= defaultScales.Length) Array.Resize(ref defaultScales, id + 1);
        defaultScales[id] = Mathf.Clamp(value, MinScale, MaxScale);
    }
#endif
    #endregion

    private static SceneElementRules shared;
    public static SceneElementRules Shared => shared ? shared : shared = Resources.Load<SceneElementRules>("SceneElementRules");

    public Traits Get(GameDataConfig.SceneElement element)
    {
        int index = (int)element;
        if (index >= 0 && index < byElement.Length) return byElement[index];
        return element >= GameDataConfig.SceneElement.Dig1 && element <= GameDataConfig.SceneElement.Dig5
            ? Traits.Passable | Traits.HideInLevelEditor : Traits.None;
    }

#if UNITY_EDITOR
    public void Set(GameDataConfig.SceneElement element, Traits traits)
    {
        int index = (int)element;
        if (index >= byElement.Length) Array.Resize(ref byElement, index + 1);
        byElement[index] = traits;
    }
#endif
}
