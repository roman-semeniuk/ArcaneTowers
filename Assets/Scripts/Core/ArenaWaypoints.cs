using System;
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

        public Transform[] GetWaypoints(Team team, Lane lane)
        {
            Transform[] source = lane == Lane.Left ? leftLaneWaypoints : rightLaneWaypoints;
            if (source == null || source.Length == 0)
            {
                return Array.Empty<Transform>();
            }

            Transform[] result = new Transform[source.Length];
            if (team == Team.Player)
            {
                Array.Copy(source, result, source.Length);
            }
            else
            {
                for (int i = 0; i < source.Length; i++)
                {
                    result[i] = source[source.Length - 1 - i];
                }
            }

            return result;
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
