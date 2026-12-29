using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupMonsterIntro : PanelBase
{
    [SerializeField] private Image illustration;
    [SerializeField] private Text monsterName, trait;
    [SerializeField] private Button confirm;
    private string discoveryKey;
    private float previousScale;

    protected override void OnInit()
    {
        confirm.onClick.AddListener(() =>
        {
            PlayerPrefs.SetInt(discoveryKey, 1);
            PlayerPrefs.Save();
            Close();
        });
    }

    internal void ShowMonster(MonsterPatrolView monster)
    {
        discoveryKey = monster.IntroductionKey;
        illustration.sprite = monster.IntroductionIllustration;
        monsterName.text = monster.IntroductionName;
        trait.text = monster.IntroductionTrait;
        ShowPanel();
    }

    protected override void OnShow()
    {
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    protected override void OnHide() => Time.timeScale = previousScale;
}
