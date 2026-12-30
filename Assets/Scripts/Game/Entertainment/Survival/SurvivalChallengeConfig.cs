using System;
using System.Collections.Generic;
using UnityEngine;

// 每个生存关卡独立配置。资源名与关卡编号对应，供管理器按需加载。
[CreateAssetMenu(menuName = "冒险/娱乐玩法/生存挑战", fileName = "Level_1")]
public sealed class SurvivalChallengeConfig : ScriptableObject
{
    public static SurvivalChallengeConfig Load(int level) =>
        Resources.Load<SurvivalChallengeConfig>($"Entertainment/Survival/Level_{level}");
    [Serializable]
    public struct Supply
    {
        public GameDataConfig.ItemType item;
        [Min(1)] public int quantity;
    }

    [Header("挑战时间")]
    [SerializeField, Min(1), Tooltip("生存到此时间后，出口开启。")] private float durationSeconds = 300f;
    [SerializeField, Min(0), Tooltip("准备阶段结束前不生成怪物。")] private float preparationSeconds = 30f;
    [SerializeField, Min(0.1f), Tooltip("准备阶段后每次生成怪物的间隔。")] private float monsterIntervalSeconds = 60f;
    [SerializeField, Tooltip("每次生成时从列表中随机选择。")] private List<GameDataConfig.MonsterType> monsterTypes = new List<GameDataConfig.MonsterType> { GameDataConfig.MonsterType.Slime };

    [Header("补给")]
    [SerializeField, Tooltip("开局提供的关内临时物品。")] private List<Supply> startingItems = new List<Supply>();
    [SerializeField, Tooltip("周期性掉落时随机选择的物品。")] private List<GameDataConfig.ItemType> dropItems = new List<GameDataConfig.ItemType>();
    [SerializeField, Min(0.1f)] private float itemIntervalSeconds = 10f;
    [SerializeField, Min(0.1f)] private float itemLifetimeSeconds = 10f;

    [Header("金币")]
    [SerializeField, Min(0.1f)] private float coinIntervalSeconds = 5f;
    [SerializeField, Min(1)] private int minCoins = 1;
    [SerializeField, Min(1)] private int maxCoins = 10;

    public float DurationSeconds => Mathf.Max(1f, durationSeconds);
    public float PreparationSeconds => Mathf.Max(0f, preparationSeconds);
    public float MonsterIntervalSeconds => Mathf.Max(0.1f, monsterIntervalSeconds);
    public IReadOnlyList<GameDataConfig.MonsterType> MonsterTypes => monsterTypes;
    public IReadOnlyList<Supply> StartingItems => startingItems;
    public IReadOnlyList<GameDataConfig.ItemType> DropItems => dropItems;
    public float ItemIntervalSeconds => Mathf.Max(0.1f, itemIntervalSeconds);
    public float ItemLifetimeSeconds => Mathf.Max(0.1f, itemLifetimeSeconds);
    public float CoinIntervalSeconds => Mathf.Max(0.1f, coinIntervalSeconds);
    public int MinCoins => Mathf.Max(1, minCoins);
    public int MaxCoins => Mathf.Max(MinCoins, maxCoins);
}
