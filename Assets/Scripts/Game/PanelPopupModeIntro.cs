using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupModeIntro : PanelBase
{
    [SerializeField] private Text title, description;
    [SerializeField] private ScrollRect descriptionScroll;
    [SerializeField] private Button confirm;
    private float previousScale;

    protected override void OnInit() => confirm.onClick.AddListener(Close);

    public void ShowContent(string modeTitle, string modeDescription)
    {
        title.text = modeTitle ?? "";
        description.text = modeDescription ?? "";
        ShowPanel();
        Canvas.ForceUpdateCanvases();
        descriptionScroll.verticalNormalizedPosition = 1f;
    }

    protected override void OnShow()
    {
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        descriptionScroll.StopMovement();
        descriptionScroll.verticalNormalizedPosition = 1f;
    }

    protected override void OnHide() => Time.timeScale = previousScale;
}
