using System.Collections.Generic;
using ArcaneTowers.Combat;
using ArcaneTowers.Core;
using UnityEngine;

namespace ArcaneTowers.Units
{
    public class UnitMovement : MonoBehaviour
    {
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");

        private Team team;
        private Lane lane;
        private Transform[] waypoints;
        private int currentWaypointIndex;
        private float moveSpeed;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private Rigidbody2D rb;
        private CircleCollider2D footCollider;
        private bool isFlying;

        private bool hasMoveIntent;
        private Vector2 desiredTargetPos;
        private bool avoidAllBuildingsOnStep;
        private ArenaWaypoints arenaWaypoints;
        private Vector2 knockbackVelocity;
        private float knockbackTimer;

        public bool IsKnockedBack => knockbackTimer > 0f;

        public void Initialize(
            Team unitTeam,
            Lane unitLane,
            Transform[] laneWaypoints,
            float speed,
            Animator anim,
            SpriteRenderer sr,
            Rigidbody2D rigidbody2D = null,
            CircleCollider2D collider2D = null,
            bool flying = false,
            ArenaWaypoints waypointsRef = null)
        {
            team = unitTeam;
            lane = unitLane;
            waypoints = laneWaypoints;
            moveSpeed = speed;
            animator = anim;
            spriteRenderer = sr;
            rb = rigidbody2D;
            footCollider = collider2D;
            isFlying = flying;
            hasMoveIntent = false;
            knockbackVelocity = Vector2.zero;
            knockbackTimer = 0f;
            arenaWaypoints = waypointsRef != null ? waypointsRef : arenaWaypoints;
            if (arenaWaypoints == null)
            {
                arenaWaypoints = FindAnyObjectByType<ArenaWaypoints>();
            }
            currentWaypointIndex = FindFirstForwardWaypointIndex();
        }

        public void MoveAlongLane()
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                Stop();
                return;
            }

            while (currentWaypointIndex < waypoints.Length - 1 &&
                   (HasReachedOrPassed(waypoints[currentWaypointIndex]) ||
                    ShouldSkipDestroyedSideTower(waypoints[currentWaypointIndex])))
            {
                currentWaypointIndex++;
            }

            Transform targetWp = waypoints[currentWaypointIndex];
            if (targetWp == null)
            {
                Stop();
                return;
            }

            IssueMove(targetWp.position, true);
        }

        public void MoveTowardsPoint(Vector2 targetPos)
        {
            IssueMove(targetPos, false);
        }

        private void IssueMove(Vector2 targetPos, bool isLaneNavigation)
        {
            Vector2 origin = GetMoveOrigin();
            Vector2 direction = targetPos - origin;

            if (direction.sqrMagnitude < 0.0001f)
            {
                Stop();
                return;
            }

            UpdateFacing(direction.x);
            SetMovingAnimation(true);

            if (rb == null || !rb.simulated)
            {
                hasMoveIntent = false;
                Vector2 currentPos = transform.position;
                Vector2 nextPos = Vector2.MoveTowards(currentPos, targetPos, moveSpeed * Time.deltaTime);
                transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);
                return;
            }

            hasMoveIntent = true;
            desiredTargetPos = targetPos;
            avoidAllBuildingsOnStep = !isFlying && isLaneNavigation;
        }

        public void ApplyKnockback(Vector2 velocity, float duration)
        {
            if (duration <= 0f || velocity.sqrMagnitude < 0.0001f)
            {
                return;
            }

            knockbackVelocity = velocity;
            knockbackTimer = Mathf.Max(knockbackTimer, duration);
            hasMoveIntent = false;
            SetMovingAnimation(false);
        }

        public void Stop()
        {
            hasMoveIntent = false;
            if (rb != null && rb.simulated)
            {
                rb.linearVelocity = Vector2.zero;
            }

            SetMovingAnimation(false);
        }

        private void FixedUpdate()
        {
            if (rb == null || !rb.simulated)
            {
                return;
            }

            rb.linearVelocity = Vector2.zero;

            if (knockbackTimer > 0f)
            {
                float dt = Time.fixedDeltaTime;
                knockbackTimer = Mathf.Max(0f, knockbackTimer - dt);
                rb.MovePosition(rb.position + knockbackVelocity * dt);
                return;
            }

            if (!hasMoveIntent)
            {
                return;
            }

            Vector2 scaledFootOffset = (!isFlying && footCollider != null)
                ? Vector2.Scale(footCollider.offset, transform.lossyScale)
                : Vector2.zero;
            Vector2 currentRbPos = rb.position;
            Vector2 currentFootPos = currentRbPos + scaledFootOffset;
            Vector2 navTargetPos = isFlying
                ? desiredTargetPos
                : ResolveRiverTarget(currentFootPos, desiredTargetPos);
            Vector2 toTarget = navTargetPos - currentFootPos;
            float dist = toTarget.magnitude;

            if (dist < 0.005f)
            {
                return;
            }

            Vector2 moveDir = toTarget / dist;
            if (!isFlying)
            {
                moveDir = ApplyBuildingAvoidance(currentFootPos, moveDir);
            }

            float step = Mathf.Min(dist, moveSpeed * Time.fixedDeltaTime);
            rb.MovePosition(currentRbPos + moveDir * step);
        }

        private Vector2 ResolveRiverTarget(Vector2 footPos, Vector2 rawTargetPos)
        {
            float riverY = arenaWaypoints != null ? arenaWaypoints.RiverY : 0f;
            float riverHalf = (arenaWaypoints != null ? arenaWaypoints.RiverWallHeight : 0.6f) * 0.5f;
            float bridgeHalf = arenaWaypoints != null ? arenaWaypoints.BridgeHalfWidth : 0.72f;
            float unitRadius = footCollider != null ? footCollider.radius : 0.24f;

            bool unitSouth = footPos.y < riverY;
            bool targetSouth = rawTargetPos.y < riverY;

            if (unitSouth == targetSouth)
            {
                return rawTargetPos;
            }

            float bridgeX;
            if (arenaWaypoints != null)
            {
                bridgeX = avoidAllBuildingsOnStep
                    ? (lane == Lane.Left ? -arenaWaypoints.BridgeCenterX : arenaWaypoints.BridgeCenterX)
                    : arenaWaypoints.GetNearestBridgeX(footPos.x);
            }
            else
            {
                bridgeX = footPos.x < 0f ? -3.75f : 3.75f;
            }

            float safeHalf = Mathf.Max(0.2f, bridgeHalf - unitRadius - 0.05f);
            float sideSign = unitSouth ? -1f : 1f;

            if (Mathf.Abs(footPos.x - bridgeX) > safeHalf)
            {
                float approachY = riverY + sideSign * (riverHalf + unitRadius + 0.14f);
                return new Vector2(bridgeX, approachY);
            }

            float crossY = riverY - sideSign * (riverHalf + 0.15f);
            return new Vector2(bridgeX, crossY);
        }

        private Vector2 GetMoveOrigin()
        {
            if (!isFlying && footCollider != null && footCollider.enabled)
            {
                return footCollider.transform.TransformPoint(footCollider.offset);
            }

            return transform.position;
        }

        private Vector2 ApplyBuildingAvoidance(Vector2 footPos, Vector2 desiredDir)
        {
            float unitRadius = footCollider != null ? footCollider.radius : 0.25f;
            float checkDist = unitRadius + 0.55f;

            Tower closestBlocker = null;
            float bestSurfaceDist = float.MaxValue;
            Vector2 bestClosestWall = Vector2.zero;

            IReadOnlyList<Tower> towers = BattleRegistry.GetAllTowers();
            for (int i = 0; i < towers.Count; i++)
            {
                Tower tower = towers[i];
                if (tower == null || tower.IsDestroyed || tower.FoundationCollider == null || !tower.FoundationCollider.enabled)
                {
                    continue;
                }

                if (!avoidAllBuildingsOnStep && tower.Team != team)
                {
                    float targetToTower = Vector2.Distance(desiredTargetPos, tower.FoundationCollider.ClosestPoint(desiredTargetPos));
                    if (targetToTower < 0.15f)
                    {
                        continue;
                    }
                }

                Vector2 closestOnWall = tower.FoundationCollider.ClosestPoint(footPos);
                float surfaceDist = Vector2.Distance(footPos, closestOnWall);
                if (surfaceDist > checkDist || surfaceDist >= bestSurfaceDist)
                {
                    continue;
                }

                Vector2 toWall = closestOnWall - footPos;
                if (toWall.sqrMagnitude > 0.0001f && Vector2.Dot(toWall.normalized, desiredDir) < 0.08f)
                {
                    continue;
                }

                bestSurfaceDist = surfaceDist;
                bestClosestWall = closestOnWall;
                closestBlocker = tower;
            }

            if (closestBlocker == null)
            {
                return desiredDir;
            }

            Vector2 colCenter = closestBlocker.FoundationCollider.transform.TransformPoint(closestBlocker.FoundationCollider.offset);
            Vector2 normalOut = bestSurfaceDist > 0.001f
                ? (footPos - bestClosestWall).normalized
                : (footPos - colCenter).normalized;

            if (normalOut.sqrMagnitude < 0.001f)
            {
                normalOut = -desiredDir;
            }

            Vector2 t1 = new Vector2(-normalOut.y, normalOut.x);
            Vector2 t2 = -t1;
            float dot1 = Vector2.Dot(t1, desiredDir);
            float dot2 = Vector2.Dot(t2, desiredDir);

            Vector2 tangent;
            if (Mathf.Abs(dot1 - dot2) > 0.1f)
            {
                tangent = dot1 >= dot2 ? t1 : t2;
            }
            else
            {
                float sideSign;
                float dx = footPos.x - colCenter.x;
                if (Mathf.Abs(dx) > 0.08f)
                {
                    sideSign = Mathf.Sign(dx);
                }
                else if (closestBlocker.IsMainFortress)
                {
                    sideSign = lane == Lane.Left ? -1f : 1f;
                }
                else
                {
                    sideSign = colCenter.x < 0f ? 1f : -1f;
                }

                tangent = (t1.x * sideSign >= t2.x * sideSign) ? t1 : t2;
            }

            Vector2 slideDir = (tangent + normalOut * 0.22f).normalized;
            float penetrationT = Mathf.Clamp01(1f - (bestSurfaceDist - unitRadius) / 0.55f);
            float weight = Mathf.Lerp(0.45f, 1f, penetrationT);
            return Vector2.Lerp(desiredDir, slideDir, weight).normalized;
        }

        private int FindFirstForwardWaypointIndex()
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                return 0;
            }

            float spawnY = transform.position.y;
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform wp = waypoints[i];
                if (wp == null)
                {
                    continue;
                }

                if (i < waypoints.Length - 1 && ShouldSkipDestroyedSideTower(wp))
                {
                    continue;
                }

                float wpY = wp.position.y;
                if (team == Team.Player && wpY >= spawnY - 0.1f)
                {
                    return i;
                }

                if (team == Team.Enemy && wpY <= spawnY + 0.1f)
                {
                    return i;
                }
            }

            return waypoints.Length - 1;
        }

        private bool ShouldSkipDestroyedSideTower(Transform wp)
        {
            if (wp == null)
            {
                return true;
            }

            if (IsBridgeWaypoint(wp))
            {
                return false;
            }

            Team opponentTeam = team == Team.Player ? Team.Enemy : Team.Player;
            return BattleRegistry.IsSideTowerDestroyed(opponentTeam, lane);
        }

        private bool IsBridgeWaypoint(Transform wp)
        {
            if (arenaWaypoints != null)
            {
                return arenaWaypoints.IsBridgeWaypoint(wp);
            }

            return wp != null && Mathf.Abs(wp.position.y) <= 0.6f;
        }

        private bool HasReachedOrPassed(Transform wp)
        {
            if (wp == null)
            {
                return true;
            }

            Vector2 origin = GetMoveOrigin();
            float dist = Vector2.Distance(origin, wp.position);

            if (IsBridgeWaypoint(wp) && !isFlying)
            {
                bool alignedWithBridge = Mathf.Abs(origin.x - wp.position.x) <= 0.85f;
                if (!alignedWithBridge)
                {
                    return false;
                }

                if (dist <= 0.35f)
                {
                    return true;
                }

                return team == Team.Player
                    ? origin.y > wp.position.y + 0.2f
                    : origin.y < wp.position.y - 0.2f;
            }

            if (dist <= 0.35f)
            {
                return true;
            }

            if (team == Team.Player)
            {
                return origin.y > wp.position.y + 0.15f;
            }

            return origin.y < wp.position.y - 0.15f;
        }

        private void UpdateFacing(float deltaX)
        {
            if (spriteRenderer == null || Mathf.Abs(deltaX) < 0.05f)
            {
                return;
            }

            spriteRenderer.flipX = deltaX < 0f;
        }

        private void SetMovingAnimation(bool moving)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetBool(IsMovingHash, moving);
            }
        }
    }
}
