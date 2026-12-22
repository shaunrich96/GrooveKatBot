using UnityEngine;
using UnityEngine.SceneManagement;
using Kaveri.Core;
using Kaveri.Audio;

namespace Kaveri.Level
{
    /// <summary>
    /// Loads levels and handles level transitions. Hooks into GameManager
    * for state changes and boss detection.
    /// </summary>
    public class LevelLoader : MonoBehaviour
    {
        [Header("Scenes")]
        [SerializeField] private string hubSceneName = "Hub";
        [SerializeField] private string levelSceneName = "Level";

        private void Start()
        {
            // If we're in the hub scene, nothing to load
            if (SceneManager.GetActiveScene().name == hubSceneName) return;

            int startLevel = GameManager.Instance.currentLevelIndex;
            LoadLevel(startLevel);
        }

        public void LoadLevel(int index)
        {
            GameManager.Instance.currentLevelIndex = index;
            bool isBoss = (index + 1) % 3 == 0 || index == GameManager.Instance.totalLevels - 1;

            if (isBoss)
            {
                // Play boss alert
                FindObjectOfType<Audio.AudioManager>()?.PlayBossAlert();
            }

            // In a real Unity project you'd use SceneManager.LoadSceneAsync
            // with additive level scenes. For this template, we instantiate
            // the level generator at runtime.
            var generator = FindObjectOfType<LevelGenerator>();
            if (generator != null)
            {
                generator.levelIndex = index;
                generator.GenerateLevel();

                // Position player
                var player = FindObjectOfType<PlayerController>();
                if (player != null)
                    player.transform.position = generator.GetPlayerStartPosition();

                GameManager.Instance.SetState(GameManager.GameState.Playing);
            }
        }

        public void LoadHub()
        {
            SceneManager.LoadScene(hubSceneName);
        }

        public void NextLevel()
        {
            GameManager.Instance.currentLevelIndex++;
            LoadLevel(GameManager.Instance.currentLevelIndex);
        }

        public void RestartLevel()
        {
            LoadLevel(GameManager.Instance.currentLevelIndex);
        }
    }
}
