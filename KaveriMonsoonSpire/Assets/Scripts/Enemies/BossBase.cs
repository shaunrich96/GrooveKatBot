using UnityEngine;
using Kaveri.Core;

namespace Kaveri.Enemies
{
    /// <summary>
    /// Boss base class. Handles boss phases, health bar, and victory defeat flow.
    /// Major boss every 3 levels, final boss on level 10.
    /// </summary>
    [RequireComponent(typeof(EnemyBase))]
    public class BossBase : MonoBehaviour
    {
        [Header("Boss Settings")]
        public int bossNumber; // 1, 2, 3, or 4 (final)
        public int maxHp = 40;
        public float phaseTransitionHealth = 0.5f;
        public int currentPhase = 1;

        [Header("Arena")]
        public Transform arenaLeft;
        public Transform arenaRight;

        private EnemyBase enemy;
        private float startHp;

        private void Awake()
        {
            enemy = GetComponent<EnemyBase>();
            startHp = maxHp;
            enemy.maxHp = maxHp;
            enemy.currentHp = maxHp;
            GameManager.Instance.SetBossAlive(true);
        }

        public void TakeBossDamage(int amount)
        {
            enemy.TakeDamage(amount);

            // Phase transition
            float hpPercent = (float)enemy.currentHp / startHp;
            if (hpPercent <= phaseTransitionHealth && currentPhase == 1)
            {
                currentPhase = 2;
                OnPhaseTransition();
            }
        }

        protected virtual void OnPhaseTransition()
        {
            // Override in derived boss classes for new attack patterns
        }

        public override string ToString() => $"Boss {bossNumber} (Phase {currentPhase})";
    }
}
