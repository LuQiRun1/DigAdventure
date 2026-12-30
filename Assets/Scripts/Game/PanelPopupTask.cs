using UnityEngine.UI;

public sealed class PanelPopupTask : PanelBase
{
    protected override void OnInit()
    {
        transform.Find("TaskList/TaskCard/CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        var entry = transform.Find("TaskList/TreasureLegendEntry");
        entry.Find("TaskNameText").GetComponent<Text>().text = Langs.GuideLegendTitle;
        entry.Find("DescriptionText").GetComponent<Text>().text = Langs.TaskLegendDescription;
        entry.GetComponent<Button>().onClick.AddListener(OpenLegend);
    }

    private void OpenLegend()
    {
        var legend = GetPanel(ViewManager.TreasureLegend);
        if (legend) legend.ShowFromTask();
    }
}
