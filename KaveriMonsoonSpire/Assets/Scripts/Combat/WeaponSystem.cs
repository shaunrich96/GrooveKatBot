using UnityEngine;
using System.Collections.Generic;
using Kaveri.Core;
using Kaveri.Enemies;
using Kaveri.UI;

namespace Kaveri.Combat
{
    /// <summary>
    /// Weapon definitions for the five playstyles.
    /// </summary>
    [System.Serializable]
    public class WeaponData
    {
        public string weaponName;
        public WeaponType type;
        public GameObject bulletPrefab;
        public float damage = 1f;
        public float fireRate = 0.2f; // seconds between shots
        public float bulletSpeed = 10f;
        public int projectileCount = 1;
        public float spreadAngle = 0f; // degrees
        public bool pierces = false;
        public bool isMelee = false;
        public float meleeRange = 1.2f;
        public Color bulletColor = Color.white;
    }

    public enum WeaponType { VeenaBlade, ThunderBow, MonsoonGourd, TempleBell, LotusShuriken }

    /// <summary>
    /// Manages the player's weapon arsenal, firing, and switching.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class WeaponSystem : MonoBehaviour
    {
        [Header("Weapon Arsenal")]
        [SerializeField] private WeaponData[] weapons = new WeaponData[5];
        [SerializeField] private WeaponType currentWeapon = WeaponType.VeenaBlade;

        [Header("References")]
        public Transform firePoint;
        public PlayerController playerController;

        private float nextFireTime;
        private BulletPool bulletPool;

        private void Awake()
        {
            playerController = GetComponent<PlayerController>();
            bulletPool = FindObjectOfType<BulletPool>();
            if (bulletPool == null)
            {
                var go = new GameObject("BulletPool");
                bulletPool = go.AddComponent<BulletPool>();
            }

            // Default weapon loadout if not set
            if (weapons[0] == null)
            {
                SetupDefaultWeapons();
            }
        }

        private void SetupDefaultWeapons()
        {
            weapons[0] = new WeaponData
            {
                weaponName = "Veena Blade",
                type = WeaponType.VeenaBlade,
                damage = 1f,
                fireRate = 0.15f,
                bulletSpeed = 12f,
                projectileCount = 1,
                isMelee = true,
                meleeRange = 1.2f,
                bulletColor = new Color(1f, 0.9f, 0.5f)
            };
            weapons[1] = new WeaponData
            {
                weaponName = "Thunder Bow",
                type = WeaponType.ThunderBow,
                damage = 2f,
                fireRate = 0.35f,
                bulletSpeed = 16f,
                projectileCount = 1,
                pierces = true,
                bulletColor = new Color(0.6f, 0.8f, 1f)
            };
            weapons[2] = new WeaponData
            {
                weaponName = "Monsoon Gourd",
                type = WeaponType.MonsoonGourd,
                damage = 1f,
                fireRate = 0.12f,
                bulletSpeed = 8f,
                projectileCount = 3,
                spreadAngle = 20f,
                bulletColor = new Color(0.2f, 0.8f, 0.7f)
            };
            weapons[3] = new WeaponData
            {
                weaponName = "Temple Bell",
                type = WeaponType.TempleBell,
                damage = 3f,
                fireRate = 0.5f,
                bulletSpeed = 6f,
                projectileCount = 1,
                bulletColor = new Color(1f, 0.7f, 0.2f)
            };
            weapons[4] = new WeaponData
            {
                weaponName = "Lotus Shuriken",
                type = WeaponType.LotusShuriken,
                damage = 1.5f,
                fireRate = 0.08f,
                bulletSpeed = 14f,
                projectileCount = 2,
                spreadAngle = 10f,
                bulletColor = new Color(0.7f, 0.1f, 0.7f)
            };
        }

        private void Update()
        {
            if (playerController == null || playerController.gameManager.currentState != GameManager.GameState.Playing) return;

            var input = InputManager.Instance;

            // Shoot (keyboard Z or controller X/Square / Right Trigger)
            if (input.ShootPressed)
            {
                TryShoot();
            }

            // Weapon switching 1-5 (keyboard)
            for (int i = 0; i < 5; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    if (i < weapons.Length)
                    {
                        var wt = (WeaponType)i;
                        if (CanUnlockWeapon(wt))
                        {
                            currentWeapon = wt;
                            Debug.Log($"Switched to {weapons[i].weaponName}");
                        }
                    }
                }
            }

            // Controller weapon switch via D-pad Left/Right (only when not moving)
            // D-pad on controllers maps to the Horizontal axis in legacy input
            if (input != null && Mathf.Abs(input.MoveInput.x) > 0.8f && Time.time > nextWeaponSwitchTime)
            {
                int dir = input.MoveInput.x > 0 ? 1 : -1;
                SwitchWeapon(dir);
                nextWeaponSwitchTime = Time.time + 0.25f;
            }
        }

        private float nextWeaponSwitchTime;

        private void SwitchWeapon(int direction)
        {
            int currentIdx = (int)currentWeapon;
            int nextIdx = currentIdx + direction;
            if (nextIdx < 0) nextIdx = weapons.Length - 1;
            if (nextIdx >= weapons.Length) nextIdx = 0;

            var wt = (WeaponType)nextIdx;
            if (CanUnlockWeapon(wt))
            {
                currentWeapon = wt;
                var wp = GetWeaponData(currentWeapon);
                UI.UIManager.Instance?.ShowMessage($"WEAPON: {wp.weaponName}", 2f);
                // Rumble lightly on weapon switch
                InputManager.Instance?.Rumble(0.2f, 0.1f, 0.05f);
            }
        }

        public void TryShoot()
        {
            if (Time.time < nextFireTime) return;

            var input = InputManager.Instance;
            var wp = GetWeaponData(currentWeapon);
            float rate = wp.fireRate * playerController.stats.GetFireRateMultiplier();
            nextFireTime = Time.time + rate;

            int count = wp.projectileCount + playerController.stats.extraProjectiles;

            // Determine aim direction: controller right stick overrides facing direction
            Vector2 aimDir = Vector2.zero;
            if (input != null && input.AimDirection.sqrMagnitude > 0.01f)
                aimDir = input.AimDirection;

            if (wp.isMelee)
            {
                PerformMeleeAttack(wp, aimDir);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    float angleOffset = 0f;
                    if (count > 1)
                        angleOffset = (i - (count - 1) / 2f) * wp.spreadAngle;
                    FireBullet(wp, angleOffset, aimDir);
                }
            }
        }

        private void FireBullet(WeaponData wp, float angleOffset, Vector2 overrideAimDir = default)
        {
            if (bulletPool == null) return;

            // Determine firing direction
            Vector2 dir;
            if (overrideAimDir.sqrMagnitude > 0.01f)
            {
                dir = overrideAimDir.normalized;
            }
            else
            {
                dir = playerController.facingRight ? Vector2.right : Vector2.left;
            }

            if (angleOffset != 0)
                dir = Quaternion.Euler(0, 0, angleOffset) * dir;

            Vector2 spawnPos = firePoint != null ? firePoint.position : transform.position;
            if (!playerController.facingRight && overrideAimDir.sqrMagnitude <= 0.01f)
                spawnPos.x -= 0.5f;

            var bullet = bulletPool.GetBullet();
            bullet.Initialize(spawnPos, dir, wp.bulletSpeed, wp.damage + playerController.stats.extraDamage,
                wp.pierces || playerController.stats.spreadShotActive, wp.bulletColor, "Player");
        }

        private void PerformMeleeAttack(WeaponData wp, Vector2 overrideAimDir = default)
        {
            Vector2 dir;
            if (overrideAimDir.sqrMagnitude > 0.01f)
            {
                dir = overrideAimDir.normalized;
            }
            else
            {
                dir = playerController.facingRight ? Vector2.right : Vector2.left;
            }
            Vector2 center = transform.position + (Vector3)(dir * (wp.meleeRange * 0.5f));
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, wp.meleeRange * 0.6f);

            foreach (var hit in hits)
            {
                var enemy = hit.GetComponent<Kaveri.Enemies.EnemyBase>();
                if (enemy != null)
                {
                    enemy.TakeDamage((int)(wp.damage + playerController.stats.extraDamage));
                    enemy.ApplyKnockback(dir * 6f);
                }
            }
        }

        public WeaponData GetWeaponData(WeaponType type)
        {
            int idx = (int)type;
            if (idx >= 0 && idx < weapons.Length) return weapons[idx];
            return weapons[0];
        }

        public WeaponType GetCurrentWeapon() => currentWeapon;
        public string GetCurrentWeaponName() => GetWeaponData(currentWeapon).weaponName;

        private bool CanUnlockWeapon(WeaponType type)
        {
            int idx = (int)type;
            var save = SaveSystem.Instance;
            if (save == null) return true;
            return save.GetWeaponFlag(idx);
        }
    }

    /// <summary>
    /// Individual bullet projectile.
    /// </summary>
    public class Bullet : MonoBehaviour
    {
        private Vector2 direction;
        private float speed;
        private float damage;
        private bool pierces;
        private string owner;
        private float lifetime = 2f;
        private float timer;
        private SpriteRenderer sr;

        private void Awake() => sr = GetComponent<SpriteRenderer>();

        private void Update()
        {
            timer += Time.deltaTime;
            if (timer >= lifetime) ReturnToPool();

            transform.position += (Vector3)(direction * speed * Time.deltaTime);
        }

        public void Initialize(Vector2 pos, Vector2 dir, float spd, float dmg, bool pierce, Color col, string own)
        {
            transform.position = pos;
            direction = dir.normalized;
            speed = spd;
            damage = dmg;
            pierces = pierce;
            owner = own;
            timer = 0;
            sr.color = col;
            gameObject.SetActive(true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (owner == "Player")
            {
                var enemy = other.GetComponent<Kaveri.Enemies.EnemyBase>();
                if (enemy != null)
                {
                    enemy.TakeDamage((int)damage);
                    if (!pierces) ReturnToPool();
                }
            }
            else if (owner == "Enemy")
            {
                var player = other.GetComponent<PlayerController>();
                if (player != null)
                {
                    player.TakeDamage(1);
                    ReturnToPool();
                }
            }
        }

        private void ReturnToPool()
        {
            gameObject.SetActive(false);
            var pool = FindObjectOfType<BulletPool>();
            if (pool != null) pool.ReturnBullet(this);
        }
    }

    /// <summary>
    /// Object pool for bullets to avoid GC spikes during bullet rain.
    /// </summary>
    public class BulletPool : MonoBehaviour
    {
        [SerializeField] private GameObject bulletPrefab;
        [SerializeField] private int poolSize = 64;

        private Queue<Bullet> pool = new Queue<Bullet>();

        private void Awake()
        {
            if (bulletPrefab == null)
            {
                // Create a simple pixel square bullet if no prefab assigned
                var go = new GameObject("Bullet");
                var sr = go.AddComponent<SpriteRenderer>();
                var tex = new Texture2D(4, 4);
                Color[] px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tex.SetPixels(px);
                tex.Apply();
                sr.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16f);
                go.AddComponent<CircleCollider2D>().isTrigger = true;
                go.AddComponent<Rigidbody2D>().gravityScale = 0;
                go.AddComponent<Bullet>();
                bulletPrefab = go;
            }

            for (int i = 0; i < poolSize; i++)
            {
                var b = Instantiate(bulletPrefab, transform);
                b.GetComponent<Bullet>();
                b.gameObject.SetActive(false);
                pool.Enqueue(b.GetComponent<Bullet>());
            }
        }

        public Bullet GetBullet()
        {
            if (pool.Count == 0) ExpandPool();
            var b = pool.Dequeue();
            return b;
        }

        public void ReturnBullet(Bullet b)
        {
            b.gameObject.SetActive(false);
            pool.Enqueue(b);
        }

        private void ExpandPool()
        {
            for (int i = 0; i < 16; i++)
            {
                var b = Instantiate(bulletPrefab, transform);
                b.gameObject.SetActive(false);
                pool.Enqueue(b.GetComponent<Bullet>());
            }
        }
    }
}
