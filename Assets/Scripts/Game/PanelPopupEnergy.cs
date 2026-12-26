using UnityEngine.UI;

public sealed class PanelPopupEnergy : PanelBase
{
    private Text amount, recovery;
    private long lastSecond;

    protected override void OnInit()
    {
        var window = transform.Find("Window");
        window.Find("TitleText").GetComponent<Text>().text = Langs.EnergyTitle;
        window.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        amount = window.Find("AmountText").GetComponent<Text>();
        recovery = window.Find("RecoveryText").GetComponent<Text>();
    }

    protected override void OnShow() => Refresh(DigAdventureGameManager.Now);

    private void Update()
    {
        long now = DigAdventureGameManager.Now;
        if (now != lastSecond) Refresh(now);
    }

    private void Refresh(long now)
    {
        lastSecond = now;
        var game = Hub.Game;
        int seconds = game.RefreshEnergy(now);
        amount.text = $"{game.Energy}/{game.MaxEnergy}";
        recovery.text = seconds > 0 ? Langs.Recover(seconds) : Langs.EnergyFull;
    }
}
