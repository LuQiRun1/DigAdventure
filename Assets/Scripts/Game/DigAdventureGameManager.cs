using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DigAdventureGameManager : MonoBehaviour
{
    [SerializeField, Tooltip("场景内复用的棋盘，进入关卡时启用，结束时清空并停用。")]
    private DigAdventureGameBoard boardTemplate;
    [SerializeField, Min(1), Tooltip("体力上限及新玩家初始体力。")] private int maxEnergy = 5;
    [SerializeField, Min(1), Tooltip("成功进入关卡后扣除的体力。")] private int startCost = 1;
    [SerializeField, Min(1), Tooltip("自动恢复一点体力需要的秒数。")] private int recoverySeconds = 300;

    private readonly List<int> levels = new List<int>();
    private readonly Dictionary<int, TextAsset> maps = new Dictionary<int, TextAsset>();
    private readonly Dictionary<int, SurvivalChallengeConfig> levelSurvival = new Dictionary<int, SurvivalChallengeConfig>();
    private readonly Dictionary<int, TextAsset> entertainmentMaps = new Dictionary<int, TextAsset>();
    private readonly List<int> entertainmentLevels = new List<int>();
    private fightHub hub;
    private PanelManager panels;
    private PanelHomeUI home;
    private DigAdventureGameBoard board;
    private int activeLevel;
    private float levelStartedAt;
    private bool defeated;
    private bool canRevive;
    private bool activeEntertainment;
    private bool standaloneEntertainment;
    internal IReadOnlyList<int> Levels => levels;
    internal IReadOnlyList<int> EntertainmentLevels => entertainmentLevels;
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
        LoadLevelTable();
        foreach (var json in Resources.LoadAll<TextAsset>("Entertainment/Maps"))
        {
            if (!json.name.StartsWith("Level_", StringComparison.Ordinal) ||
                !int.TryParse(json.name.Substring(6), out int id) || id < 1 ||
                !SurvivalChallengeConfig.Load(id)) continue;
            entertainmentMaps[id] = json;
            entertainmentLevels.Add(id);
        }
        entertainmentLevels.Sort();
        if (levels.Count > 0 && !maps.ContainsKey(SelectedLevel)) PlayerData.I.CurLevel = levels[0];
        home = hub.Home;
        if (!home)
        {
            Debug.LogError("请将 Canvas/GameUI/HomeUI 绑定到 FightUI 的 Home 字段。", hub);
            return;
        }
        // 编辑时主页可见，运行时在绑定完成后再触发首次 OnShow。
        home.gameObject.SetActive(false);
        home.Initialize(panels, false);
        panels.ShowPanel(home);
    }

    private void LoadLevelTable()
    {
        var table = Resources.Load<TextAsset>("LevelSequence");
        if (!table) { Debug.LogError("缺少关卡配表 Resources/LevelSequence.csv。", this); return; }
        var lines = table.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = lines.Length > 1 && lines[1].StartsWith("level,", StringComparison.OrdinalIgnoreCase) ? 2 : 1; i < lines.Length; i++)
        {
            var fields = lines[i].Split(',');
            if (fields.Length != 3 || !int.TryParse(fields[0].Trim(), out int id) || id < 1 || maps.ContainsKey(id))
            { Debug.LogError($"关卡配表第 {i + 1} 行无效或编号重复。", this); continue; }
            string modeText = fields[1].Trim();
            if (modeText == "普通") modeText = "1";
            else if (modeText == "生存挑战") modeText = "2";
            bool validMode = int.TryParse(modeText, out int modeValue) &&
                Enum.IsDefined(typeof(GameDataConfig.LevelMode), modeValue);
            string name = fields[2].Trim();
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 5);
            if (string.IsNullOrEmpty(name) || name.IndexOfAny(new[] { '/', '\\' }) >= 0 ||
                !validMode)
            { Debug.LogError($"关卡配表第 {i + 1} 行的模式或文件名无效。", this); continue; }
            bool survival = (GameDataConfig.LevelMode)modeValue == GameDataConfig.LevelMode.Survival;
            var map = Resources.Load<TextAsset>((survival ? "Entertainment/Maps/" : "Levels/") + name);
            var config = survival ? Resources.Load<SurvivalChallengeConfig>("Entertainment/Survival/" + name) : null;
            if (!map || (survival && !config))
            { Debug.LogError($"关卡配表第 {i + 1} 行找不到地图或生存挑战参数：{name}。", this); continue; }
            maps.Add(id, map);
            if (survival) levelSurvival.Add(id, config);
            levels.Add(id);
        }
        levels.Sort();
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
    internal void ShowLevels()
    {
        if (GameConfig.EnableLevelSelection && !board && levels.Count > 0)
            panels.ShowPanel(ViewManager.SelectLevel);
    }

    internal void SelectLevel(int id)
    {
        if (!GameConfig.EnableLevelSelection || board || !home.isActiveAndEnabled || !maps.ContainsKey(id)) return;
        PlayerData.I.CurLevel = id;
        PlayerData.I.Save();
        home.Refresh();
        StartGame();
    }

    internal void StartGame()
    {
        if (board || !home.isActiveAndEnabled || !maps.TryGetValue(SelectedLevel, out var json)) return;
        levelSurvival.TryGetValue(SelectedLevel, out var config);
        StartRun(SelectedLevel, json, config);
    }

    internal void StartSurvival(int id)
    {
        if (board || !home.isActiveAndEnabled || !entertainmentMaps.TryGetValue(id, out var json)) return;
        var config = SurvivalChallengeConfig.Load(id);
        if (config) StartRun(id, json, config, true);
    }

    private void StartRun(int id, TextAsset json, SurvivalChallengeConfig survival, bool standalone = false)
    {
        RefreshEnergy(Now);
        if (Energy < startCost)
        {
            home.Refresh();
            return;
        }

        try
        {
            var inventory = Warehouse.Load();
            var backpack = panels.GetPanel(ViewManager.Backpack);
            if (!backpack || !backpack.PrepareRun(inventory, survival))
            {
                panels.Release(ViewManager.Backpack);
                return;
            }
            board = boardTemplate;
            board.gameObject.SetActive(true);
            if (board.TryStartLevel(json, survival))
            {
                activeLevel = id;
                activeEntertainment = survival != null;
                standaloneEntertainment = standalone;
                levelStartedAt = Time.time;
                panels.CloseAll();
                hub.BeginFight(board, id);
                if (!activeEntertainment) inventory.CommitPrepared();
                SpendEnergy();
                return;
            }
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }
        FinishRun(false);
        ShowToast(Langs.LoadFailed);
    }

    internal void ReturnHome(bool completed)
    {
        if (!board || defeated) return;
        FinishRun(completed);
    }

    // 战斗逻辑判定失败后调用此入口；先保留棋盘和背包，等玩家决定返回大厅或复活。
    public void FailGame() => ShowDefeat(true);

    private void ShowDefeat(bool allowRevive)
    {
        if (!board || defeated) return;
        defeated = true;
        canRevive = allowRevive;
        panels.CloseAll();
        hub.Adventurer.CancelShovelAction();
        hub.GetDefeatResult(out var consumed, out var lost);
        var defeat = panels.GetPanel(ViewManager.Defeat);
        if (defeat) defeat.ShowResult(consumed, lost, allowRevive);
        else FinishRun(false);
    }

    internal bool TryRevive()
    {
        if (!defeated || !canRevive || !board || !Warehouse.Load().TrySpendCoins(GameConfig.ReviveCoinCost)) return false;
        defeated = false;
        canRevive = false;
        return true;
    }

    internal void LeaveDefeat()
    {
        if (defeated) FinishRun(false);
    }

    private void FinishRun(bool completed)
    {
        defeated = false;
        canRevive = false;

        var gained = completed ? new List<Warehouse.Entry>() : null;
        var consumed = completed ? new List<Warehouse.Entry>() : null;
        hub.EndFight(completed, gained, consumed);
        if (board)
        {
            board.EndLevel();
            board = null;
        }
        if (completed)
        {
            int nextIndex = levels.IndexOf(activeLevel) + 1;
            bool hasNext = !standaloneEntertainment && nextIndex > 0 && nextIndex < levels.Count;
            if (hasNext)
            {
                PlayerData.I.CurLevel = levels[nextIndex];
                PlayerData.I.Save();
            }

            var victory = panels.GetPanel(ViewManager.Victory);
            if (victory)
            {
                victory.ShowResult(Time.time - levelStartedAt, gained, consumed, hasNext);
                ShowToast(Langs.LootStored);
                return;
            }
        }

        panels.ShowPanel(home);
        if (completed) ShowToast(Langs.LootStored);
        activeEntertainment = false;
        standaloneEntertainment = false;
    }

    internal void LeaveVictory(bool startNext)
    {
        panels.ShowPanel(home);
        if (startNext) StartGame();
    }

    public void ShowToast(string message) => panels?.ShowToast(message);
    #endregion
}
