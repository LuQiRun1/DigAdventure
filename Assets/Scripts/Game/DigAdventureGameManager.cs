using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DigAdventureGameManager : MonoBehaviour
{
    [SerializeField, Tooltip("未激活的棋盘模板，每次开始游戏时创建独立实例。")]
    private DigAdventureGameBoard boardTemplate;
    [SerializeField, Min(1), Tooltip("体力上限及新玩家初始体力。")] private int maxEnergy = 5;
    [SerializeField, Min(1), Tooltip("成功进入关卡后扣除的体力。")] private int startCost = 1;
    [SerializeField, Min(1), Tooltip("自动恢复一点体力需要的秒数。")] private int recoverySeconds = 300;

    private readonly List<int> levels = new List<int>();
    private readonly Dictionary<int, TextAsset> maps = new Dictionary<int, TextAsset>();
    private fightHub hub;
    private PanelManager panels;
    private PanelHomeUI home;
    private DigAdventureGameBoard board;
    internal IReadOnlyList<int> Levels => levels;
    internal int SelectedLevel => PlayerData.I.CurLevel;
    internal int MaxEnergy => maxEnergy;
    internal int StartCost => startCost;
    internal int Energy => PlayerData.I.Energy;
    internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private void OnValidate()
    {
        maxEnergy = Mathf.Max(1, maxEnergy);
        startCost = Mathf.Clamp(startCost, 1, maxEnergy);
        recoverySeconds = Mathf.Max(1, recoverySeconds);
    }

    private void Start()
    {
        hub = FindObjectOfType<fightHub>(true);
        panels = hub.Initialize(this);
        foreach (var json in Resources.LoadAll<TextAsset>("Levels"))
        {
            const string prefix = "Level_";
            if (!json.name.StartsWith(prefix, StringComparison.Ordinal) ||
                !int.TryParse(json.name.Substring(prefix.Length), out int id) || id < 1) continue;
            if (!maps.TryAdd(id, json)) continue;
            levels.Add(id);
        }
        levels.Sort();
        if (levels.Count > 0 && !maps.ContainsKey(SelectedLevel)) PlayerData.I.CurLevel = levels[0];
        home = panels.GetPanel(ViewManager.Home);
        if (home) panels.ShowPanel(home);
#if UNITY_EDITOR
        GameConfig.GmChanged += OnGmChanged;
#endif
    }

    #region 体力
    internal int RefreshEnergy(long now)
    {
        var data = PlayerData.I;
        int value = data.Energy;
        long next = data.NextEnergyAt;
        if (value < 0 || value >= maxEnergy)
        {
            value = maxEnergy;
            next = 0;
        }
        else if (next <= 0 || next > now + recoverySeconds)
            next = now + recoverySeconds;
        else if (now >= next)
        {
            long recovered = Math.Min(maxEnergy - value, 1 + (now - next) / recoverySeconds);
            value += (int)recovered;
            next = value == maxEnergy ? 0 : next + recovered * recoverySeconds;
        }
        if (data.Energy != value || data.NextEnergyAt != next)
        {
            data.Energy = value;
            data.NextEnergyAt = next;
            data.Save();
        }
        return next == 0 ? 0 : (int)(next - now);
    }

    private void SpendEnergy()
    {
        var data = PlayerData.I;
        // 仅在从满体力开始消耗时启动计时，连续开局保留已等待的时间。
        if (data.Energy == maxEnergy) data.NextEnergyAt = Now + recoverySeconds;
        data.Energy -= startCost;
        data.Save();
    }
    #endregion

    #region 选关与开局
#if UNITY_EDITOR
    private void OnDestroy() => GameConfig.GmChanged -= OnGmChanged;

    private void OnGmChanged()
    {
        if (home) home.RefreshLevel();
        if (GameConfig.isGm) return;
        var popup = panels.GetPanel(ViewManager.SelectLevel, loadIfMissing: false);
        if (popup) popup.Close();
    }
#endif

    internal void ShowLevels()
    {
        if (GameConfig.isGm && !board && levels.Count > 0) panels.ShowPanel(ViewManager.SelectLevel);
    }

    internal void SelectLevel(int id)
    {
        if (!GameConfig.isGm || board || !maps.ContainsKey(id)) return;
        PlayerData.I.CurLevel = id;
        PlayerData.I.Save();
        home.Refresh();
    }

    internal void StartGame()
    {
        if (board || !home.isActiveAndEnabled || !maps.TryGetValue(SelectedLevel, out var json)) return;
        RefreshEnergy(Now);
        if (Energy < startCost)
        {
            home.Refresh();
            return;
        }

        try
        {
            board = Instantiate(boardTemplate, boardTemplate.transform.parent, false);
            board.gameObject.SetActive(true);
            if (board.TryStartLevel(json))
            {
                panels.CloseAll();
                hub.BeginFight(board, SelectedLevel);
                SpendEnergy();
                return;
            }
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
        ReturnHome(false);
        home.ShowMessage(Langs.LoadFailed);
    }

    internal void ReturnHome(bool completed)
    {
        hub.EndFight(completed);
        if (board)
        {
            board.gameObject.SetActive(false);
            Destroy(board.gameObject);
            board = null;
        }
        panels.ShowPanel(home);
        if (completed) home.ShowMessage(Langs.Escaped);
    }
    #endregion
}
