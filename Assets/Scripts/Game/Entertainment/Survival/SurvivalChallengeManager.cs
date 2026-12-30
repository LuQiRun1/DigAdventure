using System.Collections.Generic;
using UnityEngine;

// 只负责一局生存挑战。暂停弹窗时由战斗界面停止推进 Tick。
internal sealed class SurvivalChallengeManager
{
    private sealed class Drop
    {
        internal WorldPickup pickup;
        internal ChestCatalog.Item item;
        internal string label;
        internal int remaining;
        internal float expiresAt;
        internal bool temporary;
    }

    private readonly DigAdventureGameBoard board;
    private readonly SurvivalChallengeConfig config;
    private readonly PanelPopupBackage backpack;
    private readonly ChestCatalog catalog;
    private readonly List<Drop> drops = new List<Drop>();
    private readonly List<Vector2Int> reachable = new List<Vector2Int>();
    private static readonly Vector2Int[] directions =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
    private float elapsed;
    private float nextMonster, nextItem, nextCoin;

    internal bool ExitOpen { get; private set; }
    internal float SecondsRemaining => Mathf.Max(0f, config.DurationSeconds - elapsed);

    internal SurvivalChallengeManager(DigAdventureGameBoard board, SurvivalChallengeConfig config,
        PanelPopupBackage backpack, ChestCatalog catalog)
    {
        this.board = board;
        this.config = config;
        this.backpack = backpack;
        this.catalog = catalog;
        nextMonster = config.PreparationSeconds;
        nextItem = config.ItemIntervalSeconds;
        nextCoin = config.CoinIntervalSeconds;
    }

    internal void Tick(float deltaTime)
    {
        if (!board || !board.Adventurer || deltaTime <= 0f) return;
        elapsed = Mathf.Min(config.DurationSeconds, elapsed + deltaTime);
        if (!ExitOpen)
        {
            if (elapsed >= nextMonster && config.MonsterTypes.Count > 0)
            {
                SpawnMonster();
                nextMonster += config.MonsterIntervalSeconds;
            }
            if (elapsed >= nextItem && config.DropItems.Count > 0)
            {
                SpawnItem();
                nextItem += config.ItemIntervalSeconds;
            }
            if (elapsed >= nextCoin)
            {
                SpawnCoin();
                nextCoin += config.CoinIntervalSeconds;
            }
            if (elapsed >= config.DurationSeconds)
            {
                ExitOpen = true;
                board.OpenSurvivalExit();
                board.Panels.Hub.Game.ShowToast("出口已开启，前往出口撤离");
            }
        }
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            var drop = drops[i];
            if (!drop.pickup) { drops.RemoveAt(i); continue; }
            if (board.Adventurer.IsOnCell(drop.pickup.Center))
            {
                int stored = backpack.StoreUpTo(drop.item, drop.label, drop.remaining,
                    board.Adventurer, drop.temporary, drop.temporary);
                drop.remaining -= stored;
            }
            if (drop.remaining > 0 && elapsed < drop.expiresAt) continue;
            Object.Destroy(drop.pickup.gameObject);
            drops.RemoveAt(i);
        }
    }

    private void SpawnMonster()
    {
        CollectReachable();
        var player = board.Adventurer.CurrentCell;
        for (int i = reachable.Count - 1; i >= 0; i--)
        {
            var cell = reachable[i];
            if (Mathf.Abs(cell.x - player.x) + Mathf.Abs(cell.y - player.y) <= 5 ||
                cell == board.Level.Exit || Occupied(cell)) reachable.RemoveAt(i);
        }
        if (reachable.Count == 0) return;
        var type = config.MonsterTypes[Random.Range(0, config.MonsterTypes.Count)];
        board.SpawnSurvivalMonster(type, reachable[Random.Range(0, reachable.Count)]);
    }

    private void SpawnItem()
    {
        var type = config.DropItems[Random.Range(0, config.DropItems.Count)];
        if (type == GameDataConfig.ItemType.Key || type == GameDataConfig.ItemType.TreasureChest ||
            type == GameDataConfig.ItemType.Shovel) return;
        SpawnDrop(type, 1, elapsed + config.ItemLifetimeSeconds, true);
    }

    private void SpawnCoin() => SpawnDrop(GameDataConfig.ItemType.Coin,
        Random.Range(config.MinCoins, config.MaxCoins + 1), float.PositiveInfinity, false);

    private void SpawnDrop(GameDataConfig.ItemType type, int quantity, float expiresAt, bool temporary)
    {
        CollectReachable();
        for (int i = reachable.Count - 1; i >= 0; i--)
            if (reachable[i] == board.Level.Exit || Occupied(reachable[i])) reachable.RemoveAt(i);
        if (reachable.Count == 0) return;
        var item = catalog.GetItem(type);
        string label = new ChestCatalog.Loot { type = type }.Label(catalog);
        var pickup = board.CreatePickup(item, label,
            reachable[Random.Range(0, reachable.Count)], temporary, temporary);
        if (!pickup) return;
        pickup.Automatic = true;
        drops.Add(new Drop { pickup = pickup, item = item, label = label,
            remaining = quantity, expiresAt = expiresAt, temporary = temporary });
    }

    private bool Occupied(Vector2Int cell)
    {
        if (cell == board.Adventurer.CurrentCell || cell == board.Adventurer.StepTarget ||
            board.Level.TryGetSceneElement(cell, out _)) return true;
        foreach (var monster in board.GetComponentsInChildren<MonsterPatrolView>())
            if (monster.CurrentCell == cell || monster.TargetCell == cell) return true;
        foreach (var drop in drops)
            if (drop.pickup && board.Adventurer.WorldCell(drop.pickup.Center) == cell) return true;
        return false;
    }

    private void CollectReachable()
    {
        reachable.Clear();
        var level = board.Level;
        var queue = new Queue<Vector2Int>();
        var visited = new HashSet<Vector2Int>();
        var start = board.Adventurer.CurrentCell;
        queue.Enqueue(start);
        visited.Add(start);
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            reachable.Add(cell);
            foreach (var offset in directions)
            {
                var next = cell + offset;
                if (level.HasPassage(cell, next) && level.IsCellWalkable(next) && visited.Add(next))
                    queue.Enqueue(next);
            }
        }
    }
}
