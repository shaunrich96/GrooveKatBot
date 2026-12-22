using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using Kaveri.Core;
using Kaveri.Combat;

/// <summary>
/// Central UI controller. Manages HUD, main menu, level end, game over,
* victory overlays, and delegates to SkillTreeUI.
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Panels")]
    public GameObject hudPanel;
    public GameObject mainMenuPanel;
    public GameObject skillTreePanel;
    public GameObject pausePanel;
    public GameObject levelEndPanel;
    public GameObject gameOverPanel;
    public GameObject victoryPanel;

    [Header("HUD Text")]
    public TextMeshProUGUI levelText;
    public TextMeshProUGUI hpText;
    public TextMeshProUGUI raindropsText;
    public TextMeshProUGUI weaponText;
    public Image hpBarFill;

    [Header("Overlay Text")]
    public TextMeshProUGUI overlayTitle;
    public TextMeshProUGUI overlayBody;
    public Button overlayButton1;
    public TextMeshProUGUI overlayButton1Text;
    public Button overlayButton2;
    public TextMeshProUGUI overlayButton2Text;

    [Header("Messages")]
    public TextMeshProUGUI messageText;
    private float messageTimer;

    private SkillTreeUI skillTreeUI;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        skillTreeUI = GetComponent<SkillTreeUI>();
    }

    private void Start()
    {
        ShowMainMenu();
        GameManager.Instance.OnStateChanged += OnGameStateChanged;
        GameManager.Instance.OnRaindropsChanged += OnRaindropsChanged;
        RefreshHUD();
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStateChanged -= OnGameStateChanged;
            GameManager.Instance.OnRaindropsChanged -= OnRaindropsChanged;
        }
    }

    private void Update()
    {
        if (messageTimer > 0)
        {
            messageTimer -= Time.unscaledDeltaTime;
            if (messageTimer <= 0) messageText.text = "";
        }

        var input = InputManager.Instance;

        // Controller pause (Start / Options button)
        if (input != null && input.PausePressed &&
            GameManager.Instance.currentState == GameManager.GameState.Playing)
        {
            GameManager.Instance.SetState(GameState.Paused);
            pausePanel.SetActive(true);
            input.Rumble(0.3f, 0.1f, 0.1f);
        }

        // Keyboard pause
        if (Input.GetKeyDown(KeyCode.Escape) && GameManager.Instance.currentState == GameState.Playing)
        {
            GameManager.Instance.SetState(GameState.Paused);
            pausePanel.SetActive(true);
        }

        // Controller menu navigation (only when a menu overlay is active)
        if (input != null &&
            (GameManager.Instance.currentState == GameState.Menu ||
             GameManager.Instance.currentState == GameState.LevelEnd ||
             GameManager.Instance.currentState == GameState.GameOver ||
             GameManager.Instance.currentState == GameState.Victory ||
             GameManager.Instance.currentState == GameState.Paused))
        {
            HandleControllerMenuNavigation(input);
        }
    }

    private void HandleControllerMenuNavigation(InputManager input)
    {
        // D-pad / left stick vertical for menu selection
        if (Mathf.Abs(input.MoveInput.y) > 0.7f && Time.time > nextMenuNavTime)
        {
            nextMenuNavTime = Time.time + 0.15f;
            input.Rumble(0.1f, 0.05f, 0.05f);

            // Cycle between button 1 and button 2
            bool button2Active = overlayButton2 != null && overlayButton2.gameObject.activeInHierarchy;
            if (button2Active)
            {
                // Simple toggle focus - visual only; both buttons still work via A button
                // (Unity's EventSystem handles actual button focus with controller)
            }
        }

        // A / Cross button = confirm / select primary action
        if (input.ShootPressed || input.JumpPressed)
        {
            if (overlayButton1 != null && overlayButton1.gameObject.activeInHierarchy)
            {
                overlayButton1.onClick.Invoke();
                input.Rumble(0.3f, 0.1f, 0.1f);
            }
        }

        // B / Circle button = back / secondary action
        if (input.DashPressed)
        {
            if (overlayButton2 != null && overlayButton2.gameObject.activeInHierarchy)
            {
                overlayButton2.onClick.Invoke();
                input.Rumble(0.2f, 0.1f, 0.1f);
            }
            else
            {
                // No second button - treat as back/close
                HideOverlay();
                input.Rumble(0.2f, 0.1f, 0.1f);
            }
        }
    }

    private float nextMenuNavTime;

    private void OnGameStateChanged(GameState state)
    {
        hudPanel.SetActive(state == GameState.Playing);
        mainMenuPanel.SetActive(state == GameState.Menu);
        skillTreePanel.SetActive(state == GameState.SkillTree);
        pausePanel.SetActive(state == GameState.Paused);
        levelEndPanel.SetActive(state == GameState.LevelEnd);
        gameOverPanel.SetActive(state == GameState.GameOver);
        victoryPanel.SetActive(state == GameState.Victory);

        if (state == GameState.Playing) RefreshHUD();
        if (state == GameState.SkillTree && skillTreeUI != null) skillTreeUI.Refresh();
    }

    private void OnRaindropsChanged(int amount) => RefreshHUD();

    public void RefreshHUD()
    {
        if (levelText != null)
            levelText.text = $"LV {GameManager.Instance.currentLevelIndex + 1} / {GameManager.Instance.totalLevels}";
        if (hpText != null)
        {
            var player = FindObjectOfType<PlayerController>();
            hpText.text = player != null ? $"HP {player.stats.currentHp}/{player.stats.maxHp}" : "HP 0/0";
        }
        if (raindropsText != null)
            raindropsText.text = $"R {GameManager.Instance.raindrops}";
        if (weaponText != null)
        {
            var weapon = FindObjectOfType<Combat.WeaponSystem>();
            weaponText.text = weapon != null ? weapon.GetCurrentWeaponName() : "Veena Blade";
        }
    }

    public void ShowMessage(string text, float duration = 3f)
    {
        messageText.text = text;
        messageTimer = duration;
    }

    public void ShowOverlay(string title, string body, string btn1Text, System.Action btn1Action,
                            string btn2Text = null, System.Action btn2Action = null)
    {
        overlayTitle.text = title;
        overlayBody.text = body;
        overlayButton1Text.text = btn1Text;
        overlayButton1.onClick.RemoveAllListeners();
        overlayButton1.onClick.AddListener(() => { btn1Action?.Invoke(); HideOverlay(); });

        if (!string.IsNullOrEmpty(btn2Text))
        {
            overlayButton2.gameObject.SetActive(true);
            overlayButton2Text.text = btn2Text;
            overlayButton2.onClick.RemoveAllListeners();
            overlayButton2.onClick.AddListener(() => { btn2Action?.Invoke(); HideOverlay(); });
        }
        else
        {
            overlayButton2.gameObject.SetActive(false);
        }

        // Generic overlay panel - activate a suitable one
        levelEndPanel.SetActive(true);
    }

    public void HideOverlay() => levelEndPanel.SetActive(false);

    // Button callbacks
    public void OnNewRun() => StartNewRun();
    public void OnHub() => ShowMainMenu();
    public void OnSkillTree()
    {
        GameManager.Instance.SetState(GameState.SkillTree);
    }
    public void OnCloseSkillTree()
    {
        GameManager.Instance.SetState(GameState.Hub);
    }
    public void OnResume()
    {
        GameManager.Instance.SetState(GameState.Playing);
        pausePanel.SetActive(false);
    }
    public void OnRestart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    public void OnQuit() => Application.Quit();

    private void StartNewRun()
    {
        GameManager.Instance.ResetRun();
        GameManager.Instance.currentLevelIndex = 0;
        GameManager.Instance.SetState(GameState.Playing);
        mainMenuPanel.SetActive(false);
        // Load level scene via LevelLoader
        var loader = FindObjectOfType<LevelLoader>();
        if (loader != null) loader.LoadLevel(0);
    }

    private void ShowMainMenu()
    {
        GameManager.Instance.SetState(GameState.Menu);
        hudPanel.SetActive(false);
        skillTreePanel.SetActive(false);
        pausePanel.SetActive(false);
        levelEndPanel.SetActive(false);
        gameOverPanel.SetActive(false);
        victoryPanel.SetActive(false);
        mainMenuPanel.SetActive(true);
        RefreshHUD();
    }
}
