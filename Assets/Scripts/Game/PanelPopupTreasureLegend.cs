using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupTreasureLegend : PanelBase
{
    private float previousTimeScale;
    private Text backText;
    private System.Action tutorialReturn;
    private Text instruction;
    private readonly Outline[] highlights = new Outline[9];
    private RectTransform guideHand;
    protected override void OnInit()
    {
        var window = transform.Find("Window");
        window.Find("Title").GetComponent<Text>().text = Langs.GuideLegendTitle;
        instruction = window.Find("Instruction").GetComponent<Text>();
        instruction.text = Langs.GuideLegendInstruction;
        window.Find("Limit").GetComponent<Text>().text = Langs.GuideLegendLimit;
        backText = window.Find("Back/Text").GetComponent<Text>();
        for (int i = 0; i < 3; i++)
            window.Find("Value" + i).GetComponent<Text>().text = Langs.GuideLegendKey(i + 1);
        for (int i = 1; i <= 9; i++)
        {
            window.Find("Distance" + i + "/Text").GetComponent<Text>().text = Langs.GuideLegendValue(i);
            var item = window.Find("Distance" + i).GetComponent<Image>();
            highlights[i - 1] = item.gameObject.AddComponent<Outline>();
            highlights[i - 1].effectColor = new Color(1f, .86f, .15f, 1f);
            highlights[i - 1].effectDistance = new Vector2(7f, -7f);
            highlights[i - 1].enabled = false;
        }
        transform.Find("Window/Back").GetComponent<Button>().onClick.AddListener(Back);
    }

    internal void ShowFromTutorial(System.Action onReturn = null, int? distance = null, GameObject handPrefab = null)
    {
        if (isActiveAndEnabled) return;
        tutorialReturn = onReturn;
        SetExample(distance, handPrefab);
        backText.text = Langs.GuideLegendBack;
        ShowPanel();
    }

    internal void ShowFromTask()
    {
        if (isActiveAndEnabled) return;
        tutorialReturn = null;
        SetExample(null, null);
        backText.text = Langs.GuideLegendBackToTask;
        ShowPanel();
    }

    private void SetExample(int? distance, GameObject handPrefab)
    {
        int index = distance.HasValue && distance.Value >= 1 && distance.Value <= 9 ? distance.Value - 1 : -1;
        for (int i = 0; i < highlights.Length; i++) highlights[i].enabled = i == index;
        instruction.text = index >= 0 ? Langs.GuideLegendCurrentDistance(distance.Value) : Langs.GuideLegendInstruction;
        if (!guideHand && handPrefab)
        {
            guideHand = Instantiate(handPrefab, transform.Find("Window"), false).GetComponent<RectTransform>();
            guideHand.name = "当前距离指引";
        }
        if (guideHand) guideHand.gameObject.SetActive(index >= 0 && handPrefab);
        if (index < 0 || !handPrefab || !guideHand) return;
        guideHand.anchoredPosition = ((RectTransform)highlights[index].transform).anchoredPosition + new Vector2(80f, -35f);
        guideHand.sizeDelta = new Vector2(100f, 96f);
    }

    protected override void OnShow()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    private void Back()
    {
        var callback = tutorialReturn;
        tutorialReturn = null;
        Close();
        callback?.Invoke();
    }

    protected override void OnHide()
    {
        tutorialReturn = null;
        Time.timeScale = previousTimeScale;
    }
}
