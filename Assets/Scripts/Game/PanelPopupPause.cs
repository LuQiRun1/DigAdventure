using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupPause : PanelBase
{
    private float previousScale;

    protected override void OnInit()
    {
        var window = transform.Find("Window");
        window.Find("TitleText").GetComponent<Text>().text = Langs.Paused;
        window.Find("HintText").GetComponent<Text>().text = Langs.QuitHint;
        var resume = window.Find("ResumeButton").GetComponent<Button>();
        var home = window.Find("HomeButton").GetComponent<Button>();
        resume.GetComponentInChildren<Text>().text = Langs.Continue;
        home.GetComponentInChildren<Text>().text = Langs.Home;
        resume.onClick.AddListener(Close);
        home.onClick.AddListener(() => Hub.Game.ReturnHome(false));
    }

    protected override void OnShow()
    {
        previousScale = Time.timeScale;
        Time.timeScale = 0;
    }

    protected override void OnHide() => Time.timeScale = previousScale;
}
