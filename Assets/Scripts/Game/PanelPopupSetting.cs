using UnityEngine;
using UnityEngine.UI;

public sealed class PanelPopupSetting : PanelBase
{
    [SerializeField, Tooltip("音乐关闭时的按钮图。")] private Sprite musicOff;
    [SerializeField, Tooltip("音效关闭时的按钮图。")] private Sprite soundOff;
    [SerializeField, Tooltip("振动关闭时的按钮图。")] private Sprite vibrateOff;

    protected override void OnInit()
    {
        var window = transform.Find("Window");
        window.Find("TitleText").GetComponent<Text>().text = Langs.Setting;
        window.Find("CloseButton").GetComponent<Button>().onClick.AddListener(Close);
        Bind(window.Find("MusicButton"), Langs.Music, GameSettings.Music, musicOff);
        Bind(window.Find("SoundButton"), Langs.Sound, GameSettings.Sound, soundOff);
        Bind(window.Find("VibrateButton"), Langs.Vibrate, GameSettings.Vibrate, vibrateOff);
    }

    private static void Bind(Transform node, string label, string key, Sprite off)
    {
        var button = node.GetComponent<Button>();
        button.GetComponentInChildren<Text>().text = label;
        button.image.overrideSprite = GameSettings.Enabled(key) ? null : off;
        button.onClick.AddListener(() =>
        {
            bool enabled = !GameSettings.Enabled(key);
            GameSettings.Set(key, enabled);
            button.image.overrideSprite = enabled ? null : off;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (enabled && key == GameSettings.Vibrate) Handheld.Vibrate();
#endif
        });
    }
}
