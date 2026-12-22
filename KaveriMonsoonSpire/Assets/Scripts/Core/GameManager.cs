using UnityEngine;

namespace Kaveri.Core
{
    public enum GameState { Menu, Hub, Playing, Paused, SkillTree, LevelEnd, GameOver, Victory }

    /// <summary>
    /// Central game manager. Singleton. Handles game state, level progression,
    /// raindrop currency, and run lifecycle.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Level Settings")]
        public int currentLevelIndex = 0;
        public int maxLevelUnlocked = 1;
        public int totalLevels = 10;

        [Header("Currency")]
        public int raindrops;
        public int raindropsBankedThisRun;

        [Header("State")]
        public GameState currentState = GameState.Menu;
        public bool isPaused => currentState == GameState.Paused;

        public bool isBossAlive { get; private set; }

        public event System.Action<GameState> OnStateChanged;
        public event System.Action<int> OnRaindropsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            // Ensure save system initializes
            SaveSystem.Instance.Load();
            raindrops = SaveSystem.Instance.saveData.raindrops;
            maxLevelUnlocked = SaveSystem.Instance.saveData.maxLevelUnlocked;
        }

        public void SetState(GameState newState)
        {
            currentState = newState;
            OnStateChanged?.Invoke(newState);

            if (newState == GameState.Playing)
                Time.timeScale = 1f;
            else if (newState == GameState.Paused || newState == GameState.Menu ||
                     newState == GameState.SkillTree || newState == GameState.LevelEnd ||
                     newState == GameState.GameOver || newState == GameState.Victory)
                Time.timeScale = 0f;
        }

        public void AddRaindrops(int amount)
        {
            raindrops += amount;
            raindropsBankedThisRun += amount;
            OnRaindropsChanged?.Invoke(raindrops);
            SaveSystem.Instance.saveData.raindrops = raindrops;
            SaveSystem.Instance.Save();
        }

        public void SpendRaindrops(int amount)
        {
            raindrops -= amount;
            OnRaindropsChanged?.Invoke(raindrops);
            SaveSystem.Instance.saveData.raindrops = raindrops;
            SaveSystem.Instance.Save();
        }

        public bool CanAfford(int cost) => raindrops >= cost;

        public void SetBossAlive(bool alive) => isBossAlive = alive;

        public void UnlockNextLevel()
        {
            if (currentLevelIndex + 1 > maxLevelUnlocked)
            {
                maxLevelUnlocked = currentLevelIndex + 1;
                if (maxLevelUnlocked > totalLevels) maxLevelUnlocked = totalLevels;
                SaveSystem.Instance.saveData.maxLevelUnlocked = maxLevelUnlocked;
                SaveSystem.Instance.Save();
            }
        }

        public void BankRunRaindrops()
        {
            SaveSystem.Instance.saveData.raindrops = raindrops;
            SaveSystem.Instance.Save();
            raindropsBankedThisRun = 0;
        }

        public void ResetRun()
        {
            currentLevelIndex = 0;
            raindropsBankedThisRun = 0;
            isBossAlive = false;
        }
    }
}
