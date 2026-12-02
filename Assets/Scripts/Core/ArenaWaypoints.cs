using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers.Core
{
    public class ArenaWaypoints : MonoBehaviour
    {
        [SerializeField] private Rect arenaRect = new Rect(-5.5f, -8.2f, 11f, 16.4f);
        [SerializeField] private float riverY = 0f;
        [SerializeField] private Transform[] leftLaneWaypoints;
        [SerializeField] private Transform[] rightLaneWaypoints;

        public Rect ArenaRect => arenaRect;
        public float RiverY => riverY;

        public void SetWaypoints(Transform[] leftWaypoints, Transform[] rightWaypoints)
        {
            leftLaneWaypoints = leftWaypoints;
            rightLaneWaypoints = rightWaypoints;
        }

        public Lane GetLaneForPosition(Vector2 worldPos)
        {
            return worldPos.x < 0f ? Lane.Left : Lane.Right;
        }

        public Transform[] GetWaypoints(Team team, Lane lane, bool isFlying = false)
        {
            Transform[] source = lane == Lane.Left ? leftLaneWaypoints : rightLaneWaypoints;
            if (source == null || source.Length == 0)
            {
                return Array.Empty<Transform>();
            }

            var filtered = new List<Transform>(source.Length);
            int count = source.Length;

            for (int step = 0; step < count; step++)
            {
                int idx = team == Team.Player ? step : (count - 1 - step);
                Transform wp = source[idx];
                if (wp == null)
                {
                    continue;
                }

                float y = wp.position.y;
                bool isOwnSide = team == Team.Player
                    ? y < riverY - 0.25f
                    : y > riverY + 0.25f;

                if (isOwnSide)
                {
                    continue;
                }

                bool isBridge = Mathf.Abs(y - riverY) <= 0.5f;
                if (isFlying && isBridge)
                {
                    continue;
                }

                filtered.Add(wp);
            }

            return filtered.ToArray();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.white;
            Vector3 center = new Vector3(arenaRect.center.x, arenaRect.center.y, 0f);
            Vector3 size = new Vector3(arenaRect.width, arenaRect.height, 0f);
            Gizmos.DrawWireCube(center, size);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(arenaRect.xMin, riverY, 0f), new Vector3(arenaRect.xMax, riverY, 0f));

            DrawLaneGizmos(leftLaneWaypoints, new Color(0.3f, 0.85f, 1f));
            DrawLaneGizmos(rightLaneWaypoints, Color.yellow);
        }

        private void DrawLaneGizmos(Transform[] waypoints, Color color)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                return;
            }

            Gizmos.color = color;
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null)
                {
                    continue;
                }

                Gizmos.DrawSphere(waypoints[i].position, 0.2f);
                if (i + 1 < waypoints.Length && waypoints[i + 1] != null)
                {
                    Gizmos.DrawLine(waypoints[i].position, waypoints[i + 1].position);
                }
            }
        }
    }
}
