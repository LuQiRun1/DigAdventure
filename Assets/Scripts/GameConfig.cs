public static class GameConfig
{
    #region 关卡编辑
#if UNITY_EDITOR
    public static bool isGm { get; private set; }
    public static event System.Action GmChanged;

    // 由关卡编辑器窗口维护，切换到 Game 视图试玩时仍然有效。
    public static void SetLevelEditorOpen(bool open)
    {
        if (isGm == open) return;
        isGm = open;
        GmChanged?.Invoke();
    }
#else
    public static bool isGm => false;
#endif
    #endregion
}
