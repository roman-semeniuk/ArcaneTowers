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

        public void Initialize(
            Team unitTeam,
            Lane unitLane,
            Transform[] laneWaypoints,
            float speed,
            Animator anim,
            SpriteRenderer sr)
        {
            team = unitTeam;
            lane = unitLane;
            waypoints = laneWaypoints;
            moveSpeed = speed;
            animator = anim;
            spriteRenderer = sr;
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

            MoveTowardsPoint(targetWp.position);
        }

        public void MoveTowardsPoint(Vector2 targetPos)
        {
            Vector2 currentPos = transform.position;
            Vector2 direction = targetPos - currentPos;

            if (direction.sqrMagnitude < 0.0001f)
            {
                Stop();
                return;
            }

            Vector2 nextPos = Vector2.MoveTowards(currentPos, targetPos, moveSpeed * Time.deltaTime);
            transform.position = new Vector3(nextPos.x, nextPos.y, transform.position.z);

            UpdateFacing(direction.x);
            SetMovingAnimation(true);
        }

        public void Stop()
        {
            SetMovingAnimation(false);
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

            bool isBridge = Mathf.Abs(wp.position.y) <= 0.5f;
            if (isBridge)
            {
                return false;
            }

            Team opponentTeam = team == Team.Player ? Team.Enemy : Team.Player;
            return BattleRegistry.IsSideTowerDestroyed(opponentTeam, lane);
        }

        private bool HasReachedOrPassed(Transform wp)
        {
            if (wp == null)
            {
                return true;
            }

            if (Vector2.Distance(transform.position, wp.position) <= 0.25f)
            {
                return true;
            }

            if (team == Team.Player)
            {
                return transform.position.y > wp.position.y + 0.15f;
            }

            return transform.position.y < wp.position.y - 0.15f;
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
