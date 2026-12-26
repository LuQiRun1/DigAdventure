using UnityEngine.UI;

public sealed class PanelPopupTask : PanelBase
{
    protected override void OnInit()
    {
        transform.Find("TaskList/TaskCard/CloseButton").GetComponent<Button>().onClick.AddListener(Close);
    }
}
