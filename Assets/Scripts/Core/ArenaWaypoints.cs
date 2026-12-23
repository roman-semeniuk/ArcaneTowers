using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers.Core
{
    public class ArenaWaypoints : MonoBehaviour
    {
        [SerializeField] private Rect arenaRect = new Rect(-5.75f, -8.3f, 11.5f, 16.6f);
        [SerializeField] private float riverY = 0f;
        [SerializeField] private Transform[] leftLaneWaypoints;
        [SerializeField] private Transform[] rightLaneWaypoints;

        [Header("River Barriers (2.5D Inset)")]
        [SerializeField] private bool createRiverColliders = true;
        [SerializeField] private float bridgeCenterX = 3.75f;
        [SerializeField] private float bridgeHalfWidth = 0.72f;
        [SerializeField] private float riverWallHeight = 0.60f;
        [SerializeField] private float riverWallOuterX = 7.0f;

        [Header("Pocket Placement Bounds")]
        [SerializeField] private float playerPocketMaxY = 3.7f;
        [SerializeField] private float enemyPocketMinY = -4.7f;

        public Rect ArenaRect => arenaRect;
        public float RiverY => riverY;
        public float BridgeCenterX => bridgeCenterX;
        public float BridgeHalfWidth => bridgeHalfWidth;
        public float RiverWallHeight => riverWallHeight;
        public float PlayerPocketMaxY => playerPocketMaxY;
        public float EnemyPocketMinY => enemyPocketMinY;

        public bool IsOnBridgeX(float worldX, float extraMargin = 0.23f)
        {
            return Mathf.Abs(Mathf.Abs(worldX) - bridgeCenterX) <= bridgeHalfWidth + extraMargin;
        }

        public bool IsInRiverWater(Vector2 worldPos)
        {
            return Mathf.Abs(worldPos.y - riverY) < 0.45f && !IsOnBridgeX(worldPos.x);
        }

        public bool IsBridgeWaypoint(Transform wp)
        {
            return wp != null && Mathf.Abs(wp.position.y - riverY) <= 0.6f;
        }

        private void Awake()
        {
            if (createRiverColliders)
            {
                BuildRiverColliders();
            }
        }

        private void BuildRiverColliders()
        {
            Transform existing = transform.Find("RiverBarriers");
            if (existing != null)
            {
                return;
            }

            var container = new GameObject("RiverBarriers");
            container.transform.SetParent(transform, false);
            container.transform.position = Vector3.zero;

            var rb = container.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            rb.simulated = true;

            float leftBridgeMin = -bridgeCenterX - bridgeHalfWidth;
            float leftBridgeMax = -bridgeCenterX + bridgeHalfWidth;
            float rightBridgeMin = bridgeCenterX - bridgeHalfWidth;
            float rightBridgeMax = bridgeCenterX + bridgeHalfWidth;

            CreateRiverWallSegment(container.transform, "RiverWall_Left", -riverWallOuterX, leftBridgeMin);
            CreateRiverWallSegment(container.transform, "RiverWall_Center", leftBridgeMax, rightBridgeMin);
            CreateRiverWallSegment(container.transform, "RiverWall_Right", rightBridgeMax, riverWallOuterX);
        }

        private void CreateRiverWallSegment(Transform parent, string segName, float minX, float maxX)
        {
            float width = maxX - minX;
            if (width <= 0.05f)
            {
                return;
            }

            var seg = new GameObject(segName);
            seg.transform.SetParent(parent, false);
            seg.transform.position = new Vector3((minX + maxX) * 0.5f, riverY, 0f);

            var col = seg.AddComponent<BoxCollider2D>();
            col.size = new Vector2(width, riverWallHeight);
            col.isTrigger = false;
        }

        public float GetNearestBridgeX(float worldX)
        {
            return worldX < 0f ? -bridgeCenterX : bridgeCenterX;
        }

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

                if (isFlying && IsBridgeWaypoint(wp))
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

            if (createRiverColliders)
            {
                Gizmos.color = new Color(0.15f, 0.9f, 1f, 0.35f);
                float leftMin = -bridgeCenterX - bridgeHalfWidth;
                float leftMax = -bridgeCenterX + bridgeHalfWidth;
                float rightMin = bridgeCenterX - bridgeHalfWidth;
                float rightMax = bridgeCenterX + bridgeHalfWidth;

                DrawWallGizmo(-riverWallOuterX, leftMin);
                DrawWallGizmo(leftMax, rightMin);
                DrawWallGizmo(rightMax, riverWallOuterX);
            }

            DrawLaneGizmos(leftLaneWaypoints, new Color(0.3f, 0.85f, 1f));
            DrawLaneGizmos(rightLaneWaypoints, Color.yellow);
        }

        private void DrawWallGizmo(float minX, float maxX)
        {
            float width = maxX - minX;
            if (width <= 0.05f)
            {
                return;
            }

            Vector3 c = new Vector3((minX + maxX) * 0.5f, riverY, 0f);
            Vector3 s = new Vector3(width, riverWallHeight, 0.05f);
            Gizmos.DrawCube(c, s);
            Gizmos.color = new Color(0.15f, 0.9f, 1f, 0.85f);
            Gizmos.DrawWireCube(c, s);
            Gizmos.color = new Color(0.15f, 0.9f, 1f, 0.35f);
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
