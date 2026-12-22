using UnityEngine;
using System.Collections.Generic;
using Kaveri.Combat;

namespace Kaveri.Enemies
{
    /// <summary>
    /// Enemy AI behaviors: Imp (ground patrol + projectile), Guard (patrol + turn),
    * Spirit (floating + radial burst), Cultist (stationary + burst fire).
    /// </summary>
    [RequireComponent(typeof(EnemyBase))]
    public class EnemyAI : MonoBehaviour
    {
        [Header("Movement")]
        public float moveSpeed = 0.8f;
        public float patrolDistance = 3f;
        public bool flipAtEdge = true;

        [Header("Shooting")]
        public float shootInterval = 1.5f;
        public GameObject enemyBulletPrefab;
        public float bulletSpeed = 3f;
        public float bulletDamage = 1f;

        [Header("References")]
        public Transform player;
        public Transform firePoint;

        private EnemyBase enemy;
    #pragma warning disable 0649
        [SerializeField] private SpriteRenderer spriteRenderer;
    #pragma warning restore 0649

        private Vector2 startPosition;
        private float shootTimer;
        private int direction = 1;

        private void Awake()
        {
            enemy = GetComponent<EnemyBase>();
            spriteRenderer = enemy.spriteRenderer;
            startPosition = transform.position;
            if (player == null)
            {
                var p = FindObjectOfType<PlayerController>();
                if (p != null) player = p.transform;
            }
            if (firePoint == null) firePoint = transform;
        }

        private void Update()
        {
            if (enemy.isDead) return;
            shootTimer += Time.deltaTime;
            RunBehavior();
        }

        protected virtual void RunBehavior()
        {
            switch (enemy.enemyType)
            {
                case EnemyType.Imp: ImpBehavior(); break;
                case EnemyType.Guard: GuardBehavior(); break;
                case EnemyType.Spirit: SpiritBehavior(); break;
                case EnemyType.Cultist: CultistBehavior(); break;
            }
        }

        private void ImpBehavior()
        {
            // Patrol back and forth
            transform.position += Vector3.right * moveSpeed * direction * Time.deltaTime;

            if (Mathf.Abs(transform.position.x - startPosition.x) > patrolDistance)
            {
                direction *= -1;
                FlipSprite();
            }

            if (shootTimer >= shootInterval && player != null)
            {
                ShootAtPlayer();
                shootTimer = 0;
            }
        }

        private void GuardBehavior()
        {
            transform.position += Vector3.right * moveSpeed * direction * Time.deltaTime;

            // Simple wall/edge turn
            if (Mathf.Abs(transform.position.x - startPosition.x) > patrolDistance)
            {
                direction *= -1;
                FlipSprite();
            }

            if (shootTimer >= shootInterval && player != null)
            {
                ShootAtPlayer();
                shootTimer = 0;
            }
        }

        private void SpiritBehavior()
        {
            // Float in a small circle
            float t = Time.time;
            Vector2 offset = new Vector2(Mathf.Sin(t * 2f) * 0.8f, Mathf.Cos(t * 1.5f) * 0.4f);
            transform.position = startPosition + offset;

            if (shootTimer >= shootInterval)
            {
                ShootRadial(8);
                shootTimer = 0;
            }
        }

        private void CultistBehavior()
        {
            // Stationary, burst fire at player
            if (shootTimer >= shootInterval && player != null)
            {
                ShootBurst(3);
                shootTimer = 0;
            }
        }

        private void ShootAtPlayer()
        {
            if (enemyBulletPrefab == null || firePoint == null || player == null) return;
            Vector2 dir = (player.position - firePoint.position).normalized;
            SpawnBullet(dir);
        }

        private void ShootRadial(int count)
        {
            if (firePoint == null || enemyBulletPrefab == null) return;
            for (int i = 0; i < count; i++)
            {
                float angle = (360f / count) * i;
                Vector2 dir = Quaternion.Euler(0, 0, angle) * Vector2.right;
                SpawnBullet(dir);
            }
        }

        private void ShootBurst(int count)
        {
            if (firePoint == null || enemyBulletPrefab == null || player == null) return;
            Vector2 baseDir = (player.position - firePoint.position).normalized;
            float baseAngle = Mathf.Atan2(baseDir.y, baseDir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < count; i++)
            {
                float angle = baseAngle + (i - 1) * 12f;
                Vector2 dir = Quaternion.Euler(0, 0, angle) * Vector2.right;
                SpawnBullet(dir);
            }
        }

        private void SpawnBullet(Vector2 dir)
        {
            var go = Instantiate(enemyBulletPrefab, firePoint.position, Quaternion.identity);
            var rb = go.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = dir * bulletSpeed;

            var bullet = go.AddComponent<Kaveri.Combat.Bullet>();
            bullet.Initialize(firePoint.position, dir, bulletSpeed, bulletDamage, false, Color.red, "Enemy");
        }

        private void FlipSprite()
        {
            if (spriteRenderer != null)
                spriteRenderer.flipX = direction < 0;
        }
    }
}
