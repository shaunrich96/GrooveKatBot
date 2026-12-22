using UnityEngine;
using Kaveri.Core;

namespace Kaveri.Player
{
    /// <summary>
    /// Player stats modified by skill tree and run-time power-ups.
    /// </summary>
    [System.Serializable]
    public class PlayerStats
    {
        [Header("Base")]
        public int maxHp = 4;
        public int currentHp;
        public float moveSpeed = 1.6f;
        public float jumpForce = 4.6f;
        public float damage = 1f;
        public float fireRate = 1f; // multiplier (lower = faster)
        public float dashSpeed = 4f;
        public float dashDuration = 0.3f;

        [Header("Run-time modifiers (cleared between runs)")]
        public float extraMoveSpeed;
        public float extraDamage;
        public int extraProjectiles;
        public bool rapidFireActive;
        public bool spreadShotActive;
        public bool shieldActive;
        public float shieldEndTime;

        public void ResetRunModifiers()
        {
            extraMoveSpeed = 0;
            extraDamage = 0;
            extraProjectiles = 0;
            rapidFireActive = false;
            spreadShotActive = false;
            shieldActive = false;
        }

        public float GetMoveSpeed() => moveSpeed + extraMoveSpeed;
        public float GetEffectiveDamage() => damage + extraDamage;
        public float GetFireRateMultiplier()
        {
            float m = 1f;
            if (rapidFireActive) m *= 0.6f; // 40% faster
            return m;
        }
    }

    /// <summary>
    /// Handles player movement, jumping, dashing, facing direction, and
    * collision with world geometry. Uses InputManager so Xbox / PS5
    * controllers work alongside keyboard.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        public PlayerStats stats;
        public GameManager gameManager;
        public CameraController cameraController;

        [Header("Ground Check")]
        public LayerMask groundLayer;
        public Transform groundCheck;
        public float groundCheckRadius = 0.4f;

        [HideInInspector] public Rigidbody2D rb;
        [HideInInspector] public SpriteRenderer spriteRenderer;
        [HideInInspector] public bool facingRight = true;
        [HideInInspector] public bool isGrounded;
        [HideInInspector] public bool isDashing;
        [HideInInspector] public float invulnTimer;

        [Header("Dash")]
        public float dashCooldown = 1f;
        private float dashCooldownTimer;

        private bool jumpPressed;
        private bool dashPressed;
        private float dashStartTime;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            stats.currentHp = stats.maxHp;

            if (gameManager == null) gameManager = GameManager.Instance;
            if (cameraController == null) cameraController = FindObjectOfType<CameraController>();
            if (cameraController != null && cameraController.target == null)
                cameraController.target = transform;
        }

        private void Update()
        {
            if (gameManager.currentState != GameManager.GameState.Playing) return;

            var input = InputManager.Instance;

            // Read unified input (keyboard or controller)
            float moveX = input.MoveInput.x;
            jumpPressed = input.JumpPressed;
            dashPressed = input.DashPressed;

            // Shoot handled by WeaponSystem via input.ShootPressed

            if (invulnTimer > 0) invulnTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0) dashCooldownTimer -= Time.deltaTime;
        }

        private void FixedUpdate()
        {
            if (gameManager.currentState != GameManager.GameState.Playing) return;

            var input = InputManager.Instance;
            float moveX = input.MoveInput.x;

            HandleDash();
            HandleMovement(moveX);
            HandleJump();

            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);

            // Flip sprite
            if (moveX > 0 && !facingRight) Flip();
            else if (moveX < 0 && facingRight) Flip();
        }

        private void HandleMovement(float moveX)
        {
            if (isDashing) return;

            float targetSpeed = stats.GetMoveSpeed() * moveX;
            rb.velocity = new Vector2(targetSpeed, rb.velocity.y);
        }

        private void HandleJump()
        {
            if (jumpPressed && isGrounded)
            {
                rb.velocity = new Vector2(rb.velocity.x, stats.jumpForce);
                jumpPressed = false;

                // Controller rumble on jump (light)
                InputManager.Instance?.Rumble(0.1f, 0.05f, 0.05f);
            }
        }

        private void HandleDash()
        {
            if (dashPressed && dashCooldownTimer <= 0 && !isDashing)
            {
                StartDash();
                dashPressed = false;
            }

            if (isDashing && Time.time - dashStartTime > stats.dashDuration)
            {
                EndDash();
            }
        }

        private void StartDash()
        {
            isDashing = true;
            dashStartTime = Time.time;
            dashCooldownTimer = dashCooldown;
            rb.velocity = new Vector2(facingRight ? stats.dashSpeed : -stats.dashSpeed, 0);
            invulnTimer = stats.dashDuration;

            // Controller rumble on dash
            InputManager.Instance?.Rumble(0.5f, 0.3f, 0.15f);
        }

        private void EndDash()
        {
            isDashing = false;
            rb.velocity = new Vector2(0, rb.velocity.y);
        }

        private void Flip()
        {
            facingRight = !facingRight;
            spriteRenderer.flipX = !facingRight;
        }

        public void TakeDamage(int amount)
        {
            if (invulnTimer > 0) return;

            // Shield blocks one hit
            if (stats.shieldActive && Time.time < stats.shieldEndTime)
            {
                stats.shieldActive = false;
                invulnTimer = 1f;
                // Light rumble for shield block
                InputManager.Instance?.Rumble(0.3f, 0.1f, 0.1f);
                return;
            }

            stats.currentHp -= amount;
            invulnTimer = 1.5f;
            rb.velocity = new Vector2(facingRight ? -3f : 3f, 3f);

            // Controller rumble on hit
            InputManager.Instance?.Rumble(0.8f, 0.4f, 0.2f);

            if (stats.currentHp <= 0)
            {
                stats.currentHp = 0;
                gameManager.SetState(GameManager.GameState.GameOver);
            }
        }

        public void Heal(int amount)
        {
            stats.currentHp = Mathf.Min(stats.maxHp, stats.currentHp + amount);
        }

        private void OnDrawGizmosSelected()
        {
            if (groundCheck != null)
                Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
