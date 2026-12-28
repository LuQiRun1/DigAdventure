using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class PanelPopupPause : PanelPauseBase
{
    protected override void OnInit() => BindWindow(Langs.Paused, Langs.QuitHint, Langs.QuitRun, OpenConfirmation);

    private void OpenConfirmation()
    {
        var confirmation = GetPanel(ViewManager.Quit);
        if (!confirmation) return;

        // 同一帧切换面板，确认页会记住暂停前的时间倍率。
        Close();
        confirmation.ShowPanel();
    }
}

public abstract class PanelPauseBase : PanelBase
{
    [SerializeField] private Text title, hint;
    [SerializeField] private Button resume, exit;
    private float previousScale;

    protected void BindWindow(string caption, string message, string exitLabel, UnityAction onExit)
    {
        title.text = caption;
        hint.text = message;
        resume.GetComponentInChildren<Text>(true).text = Langs.Continue;
        exit.GetComponentInChildren<Text>(true).text = exitLabel;
        resume.onClick.AddListener(Close);
        exit.onClick.AddListener(onExit);
    }

    protected override void OnShow()
    {
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    protected override void OnHide() => Time.timeScale = previousScale;
}
