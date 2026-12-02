using ArcaneTowers.Data;
using ArcaneTowers.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArcaneTowers.Core
{
    public class DebugUnitSpawner : MonoBehaviour
    {
        [SerializeField] private ArenaWaypoints arenaWaypoints;
        [SerializeField] private UnitData warriorData;
        [SerializeField] private UnitData archerData;
        [SerializeField] private UnitData golemData;
        [SerializeField] private UnitData droneData;

        private Team currentTeam = Team.Player;
        private Lane currentLane = Lane.Left;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.tKey.wasPressedThisFrame)
            {
                currentTeam = currentTeam == Team.Player ? Team.Enemy : Team.Player;
                Debug.Log($"[DebugUnitSpawner] Team: {currentTeam}");
            }

            if (keyboard.lKey.wasPressedThisFrame)
            {
                currentLane = currentLane == Lane.Left ? Lane.Right : Lane.Left;
                Debug.Log($"[DebugUnitSpawner] Lane: {currentLane}");
            }

            if (keyboard.digit1Key.wasPressedThisFrame)
            {
                SpawnUnit(warriorData);
            }
            else if (keyboard.digit2Key.wasPressedThisFrame)
            {
                SpawnUnit(archerData);
            }
            else if (keyboard.digit3Key.wasPressedThisFrame)
            {
                SpawnUnit(golemData);
            }
            else if (keyboard.digit4Key.wasPressedThisFrame)
            {
                SpawnUnit(droneData);
            }
        }

        private void SpawnUnit(UnitData data)
        {
            if (data == null || data.unitPrefab == null || arenaWaypoints == null)
            {
                Debug.LogWarning("[DebugUnitSpawner] Не заповнені UnitData, unitPrefab або ArenaWaypoints!");
                return;
            }

            float x = currentLane == Lane.Left ? -3.2f : 3.2f;
            float y = currentTeam == Team.Player ? -3.0f : 3.0f;
            Vector3 spawnPos = new Vector3(x, y, 0f);

            GameObject obj = Instantiate(data.unitPrefab, spawnPos, Quaternion.identity);
            if (obj.TryGetComponent(out Unit unit))
            {
                Transform[] waypoints = arenaWaypoints.GetWaypoints(currentTeam, currentLane, data.isFlying);
                unit.Initialize(data, currentTeam, currentLane, waypoints);
            }
        }
    }
}
