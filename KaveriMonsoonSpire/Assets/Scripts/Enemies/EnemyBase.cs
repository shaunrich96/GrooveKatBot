using UnityEngine;
using Kaveri.Core;
using Kaveri.Level;

namespace Kaveri.Enemies
{
    public enum EnemyType { Imp, Guard, Spirit, Cultist, Boss }

    /// <summary>
    /// Base enemy class. Handles health, knockback, death, and raindrop drop.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
    public class EnemyBase : MonoBehaviour
    {
        [Header("Stats")]
        public EnemyType enemyType;
        public int maxHp = 1;
        public int currentHp;
        public int raindropValue = 1;
        public float knockbackResistance = 0.5f;

        [Header("Combat")]
        public int contactDamage = 1;
        public float contactKnockback = 4f;

        [HideInInspector] public Rigidbody2D rb;
        [HideInInspector] public SpriteRenderer spriteRenderer;
        [HideInInspector] public bool isDead;

        protected virtual void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            currentHp = maxHp;
        }

        protected virtual void Update()
        {
            if (isDead) return;
            UpdateAI();
        }

        protected virtual void UpdateAI() { }

        public virtual void TakeDamage(int amount)
        {
            if (isDead) return;
            currentHp -= amount;

            // Controller rumble on hit
            InputManager.Instance?.Rumble(0.6f, 0.3f, 0.15f);

            // Hit flash
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
                // Reset handled by AI or coroutine
            }

            if (currentHp <= 0) Die();
        }

        public virtual void ApplyKnockback(Vector2 force)
        {
            if (rb != null)
                rb.AddForce(force * (1f - knockbackResistance), ForceMode2D.Impulse);
        }

        protected virtual void Die()
        {
            isDead = true;
            GameManager.Instance.AddRaindrops(raindropValue);

            // Drop item chance
            if (Random.value < 0.12f)
            {
                var itemSpawner = FindObjectOfType<Level.ItemSpawner>();
                if (itemSpawner != null)
                    itemSpawner.SpawnItem(transform.position);
            }

            // Notify boss if this is a boss
            var boss = GetComponent<BossBase>();
            if (boss != null)
            {
                GameManager.Instance.SetBossAlive(false);
                GameManager.Instance.UnlockNextLevel();
                GameManager.Instance.SetState(GameManager.GameState.LevelEnd);
            }

            gameObject.SetActive(false);
        }

        protected void OnCollisionEnter2D(Collision2D collision)
        {
            if (isDead) return;
            var player = collision.gameObject.GetComponent<PlayerController>();
            if (player != null)
            {
                Vector2 dir = (player.transform.position - transform.position).normalized;
                player.TakeDamage(contactDamage);
                player.rb.AddForce(dir * contactKnockback, ForceMode2D.Impulse);
            }
        }
    }
}
