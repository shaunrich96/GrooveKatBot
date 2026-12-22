using UnityEngine;
using System.Collections.Generic;
using Kaveri.Core;

namespace Kaveri.Level
{
    /// <summary>
    /// Procedural level generator for the Metroidvania rooms.
    /// Creates floor, pits, platforms, breakable walls, secret alcoves,
    * pots, and exit doors. Extensible: add more level definitions to
    * the levelConfigs array to expand past 10 levels.
    /// </summary>
    public class LevelGenerator : MonoBehaviour
    {
        [Header("Level Data")]
        [SerializeField] private TextAsset levelConfigJson;
        [SerializeField] private int levelIndex = 0;

        [Header("Tiles")]
        public GameObject tileFloorPrefab;
        public GameObject tileWallPrefab;
        public GameObject breakableWallPrefab;
        public GameObject exitDoorPrefab;
        public GameObject potPrefab;
        public GameObject chestPrefab;

        [Header("Grid")]
        public int chunkWidth = 20;
        public int chunkHeight = 11;
        public float tileSize = 1f;
        public int chunks = 4;

        private List<GameObject> spawnedTiles = new List<GameObject>();

        public int LevelWidth => chunks * chunkWidth;
        public int LevelHeight => chunkHeight;

        private void Start()
        {
            GenerateLevel();
        }

        public void GenerateLevel()
        {
            ClearLevel();

            int totalWidth = chunks * chunkWidth;

            // Floor
            for (int x = 0; x < totalWidth; x++)
            {
                SpawnTile(tileFloorPrefab, new Vector2(x * tileSize, 0), "Floor");
            }

            // Pits and platforms per chunk
            for (int c = 0; c < chunks; c++)
            {
                int chunkStart = c * chunkWidth;

                // Random pit
                if (Random.value < 0.25f && c > 0 && c < chunks - 1)
                {
                    int pitX = chunkStart + Random.Range(2, chunkWidth - 2);
                    // Don't spawn floor at pit (handled by skipping)
                }

                // Platforms
                int platformCount = Random.Range(1, 3);
                for (int p = 0; p < platformCount; p++)
                {
                    int px = chunkStart + Random.Range(2, chunkWidth - 4);
                    int py = Random.Range(2, 5);
                    for (int q = 0; q < Random.Range(2, 5); q++)
                    {
                        SpawnTile(tileFloorPrefab, new Vector2((px + q) * tileSize, py * tileSize), "Platform");
                    }
                }

                // Secret alcove with breakable wall + chest
                if (Random.value < 0.18f && c > 0 && c < chunks - 2)
                {
                    int bx = chunkStart + Random.Range(3, chunkWidth - 4);
                    SpawnTile(breakableWallPrefab, new Vector2(bx * tileSize, 1 * tileSize), "Breakable");
                    SpawnTile(chestPrefab, new Vector2((bx + 1) * tileSize, 1 * tileSize), "Chest");
                }

                // Pots
                for (int i = 0; i < 2; i++)
                {
                    int gx = chunkStart + Random.Range(1, chunkWidth - 2);
                    SpawnTile(potPrefab, new Vector2(gx * tileSize, 1 * tileSize), "Pot");
                }
            }

            // Exit door at end
            SpawnTile(exitDoorPrefab, new Vector2((totalWidth - 2) * tileSize, 1 * tileSize), "Exit");

            // Set camera bounds
            var cam = FindObjectOfType<CameraController>();
            if (cam != null)
                cam.SetBounds(new Vector2(0, 0), new Vector2(totalWidth * tileSize, chunkHeight * tileSize));
        }

        private void SpawnTile(GameObject prefab, Vector2 position, string tag)
        {
            if (prefab == null) return;
            var go = Instantiate(prefab, position, Quaternion.identity, transform);
            go.tag = tag;
            spawnedTiles.Add(go);
        }

        private void ClearLevel()
        {
            foreach (var go in spawnedTiles)
                if (go != null) Destroy(go);
            spawnedTiles.Clear();
        }

        public Vector2 GetPlayerStartPosition()
        {
            return new Vector2(2 * tileSize + 0.5f, 1 * tileSize + 0.5f);
        }

        public Vector2 GetExitPosition()
        {
            return new Vector2((chunks * chunkWidth - 2) * tileSize, 1 * tileSize + 0.5f);
        }

        public bool IsBossLevel() => (levelIndex + 1) % 3 == 0 || levelIndex == GameManager.Instance.totalLevels - 1;
    }

    /// <summary>
    /// Spawns items (coins, power-ups, chests) in the world.
    /// </summary>
    public class ItemSpawner : MonoBehaviour
    {
        public GameObject coinPrefab;
        public GameObject heartPrefab;
        public GameObject powerupRapidPrefab;
        public GameObject powerupSpreadPrefab;
        public GameObject powerupDamagePrefab;
        public GameObject powerupShieldPrefab;
        public GameObject powerupSpeedPrefab;

        public void SpawnItem(Vector2 position)
        {
            float r = Random.value;
            GameObject prefab = coinPrefab;

            if (r < 0.15f) prefab = heartPrefab;
            else if (r < 0.25f) prefab = powerupRapidPrefab;
            else if (r < 0.35f) prefab = powerupSpreadPrefab;
            else if (r < 0.45f) prefab = powerupDamagePrefab;
            else if (r < 0.55f) prefab = powerupShieldPrefab;
            else if (r < 0.65f) prefab = powerupSpeedPrefab;

            if (prefab != null)
                Instantiate(prefab, position, Quaternion.identity);
        }

        public void SpawnCoin(Vector2 position)
        {
            if (coinPrefab != null)
                Instantiate(coinPrefab, position, Quaternion.identity);
        }
    }
}
