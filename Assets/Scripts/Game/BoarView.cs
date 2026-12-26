using UnityEngine;

public sealed class BoarView : MonsterPatrolView
{
    [SerializeField, Min(0f)] private float lockSeconds = 2f;
    [SerializeField, Min(0.1f)] private float chargeSpeed = 10f;
    private enum Phase { Patrol, Lock, Charge }
    private Phase phase;
    private Vector2Int chargeDirection;
    private float launchTime;

    protected override string AnimationPrefix => "Boar";
    protected override float ChaseSpeed => phase == Phase.Charge ? chargeSpeed : 1f;
    protected override bool PerceptionEnabled => phase == Phase.Patrol;
    protected override void OnBaitFound() => phase = Phase.Patrol;

    protected override bool ChooseTarget()
    {
        if (phase == Phase.Patrol)
        {
            if (!base.ChooseTarget()) return false;
            if (!chasing) return true;
            chargeDirection = target - cell;
            if (DetectedCell.HasValue)
            {
                var delta = DetectedCell.Value - cell;
                var aim = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
                if (aim.x != 0 && aim.y != 0 && CanCharge(aim))
                    chargeDirection = aim;
            }
            facing = chargeDirection;
            target = cell;
            launchTime = Time.time + lockSeconds;
            phase = Phase.Lock;
        }
        if (Time.time < launchTime) return false;
        phase = Phase.Charge;
        var next = cell + chargeDirection;
        if (CanCharge(chargeDirection))
        {
            target = next;
            return true;
        }
        phase = Phase.Patrol;
        EndChase();
        return false;
    }

    private bool CanCharge(Vector2Int direction)
    {
        if (!CanEnterDuringChase(cell + direction)) return false;
        var next = cell + direction;
        if (direction.x == 0 || direction.y == 0) return HasPassage(cell, next);
        var sideX = cell + new Vector2Int(direction.x, 0);
        var sideY = cell + new Vector2Int(0, direction.y);
        return CanEnterDuringChase(sideX) && CanEnterDuringChase(sideY) &&
            HasPassage(cell, sideX) && HasPassage(cell, sideY) && HasPassage(sideX, next) && HasPassage(sideY, next);
    }

    protected override void PlayAnimation(string action, Vector2Int direction)
    {
        bool chargePose = phase != Phase.Patrol;
        GetComponent<Animator>().speed = action == "Idle" ? 0f : 1f;
        base.PlayAnimation(chargePose ? "Charge" : "Move", direction);
    }
}
