using System.Collections.Generic;
using UnityEngine;

/// <summary>生存挑战中放置不可穿过障碍物的连通性检查。</summary>
public static class SurvivalObstacleRules
{
    public enum Result { Allowed, InvalidCell, Occupied, WouldEnclose }

    private static readonly Vector2Int[] Directions =
        { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

    /// <summary>
    /// 不修改关卡数据。角色所在格可传入其占据和即将进入的格子。
    /// 检查目标格所在的原有通行区域不会被分割，且玩家不会被困在单格。
    /// </summary>
    public static Result Check(LevelData level, Vector2Int target, Vector2Int playerCell,
        IReadOnlyCollection<Vector2Int> occupiedCells = null)
    {
        if (!level || !level.ContainsCell(target) || !level.IsCellWalkable(target) ||
            target == level.Entrance || target == level.Exit)
            return Result.InvalidCell;
        if (target == playerCell) return Result.Occupied;
        if (occupiedCells != null)
            foreach (var occupied in occupiedCells)
                if (occupied == target) return Result.Occupied;
        if (level.TryGetSceneElement(target, out _)) return Result.Occupied;

        // 仅比较原来通过目标格连通的分支，兼容本来就有多个不相连区域的地图。
        var neighbors = new List<Vector2Int>(4);
        foreach (var offset in Directions)
        {
            var next = target + offset;
            if (level.HasPassage(target, next) && level.IsCellWalkable(next))
                neighbors.Add(next);
        }
        if (neighbors.Count == 0) return Result.InvalidCell;
        if (neighbors.Count > 1)
        {
            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int> { neighbors[0] };
            queue.Enqueue(neighbors[0]);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var offset in Directions)
                {
                    var next = current + offset;
                    if (next == target || !level.HasPassage(current, next) ||
                        !level.IsCellWalkable(next) || !visited.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }
            foreach (var neighbor in neighbors)
                if (!visited.Contains(neighbor)) return Result.WouldEnclose;
        }

        // 禁止把玩家关进一个格子，即使该格本来位于死路的末端。
        if (level.ContainsCell(playerCell))
        {
            bool canLeave = false;
            foreach (var offset in Directions)
            {
                var next = playerCell + offset;
                if (next != target && level.HasPassage(playerCell, next) && level.IsCellWalkable(next))
                { canLeave = true; break; }
            }
            if (!canLeave) return Result.WouldEnclose;
        }
        return Result.Allowed;
    }
}
