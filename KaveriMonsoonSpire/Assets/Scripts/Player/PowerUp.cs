using UnityEngine;
using Kaveri.Core;
using Kaveri.UI;
using Kaveri.Audio;

namespace Kaveri.Player
{
    /// <summary>
    /// Run-time power-up pickups. Applied to PlayerStats with timers where
    * appropriate. Destroyed on collection.
    /// </summary>
    public class PowerUp : MonoBehaviour
    {
        public enum Type { Heal, RapidFire, SpreadShot, DamageUp, Shield, SpeedUp, Coin }

        public Type powerUpType;
        public int value = 1;
        public float duration = 6f;

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponent<PlayerController>();
            if (player == null) return;

            Apply(player);
            Audio.AudioManager.Instance?.PlayCoin();
            Destroy(gameObject);
        }

        private void Apply(PlayerController player)
        {
            var stats = player.stats;

            switch (powerUpType)
            {
                case Type.Heal:
                    player.Heal(2);
                    UI.UIManager.Instance?.ShowMessage("HEAL +2", 2f);
                    break;
                case Type.RapidFire:
                    stats.rapidFireActive = true;
                    UI.UIManager.Instance?.ShowMessage("RAPID FIRE", 3f);
                    Invoke(nameof(ResetRapid), duration);
                    break;
                case Type.SpreadShot:
                    stats.spreadShotActive = true;
                    UI.UIManager.Instance?.ShowMessage("SPREAD SHOT", 3f);
                    Invoke(nameof(ResetSpread), duration);
                    break;
                case Type.DamageUp:
                    stats.extraDamage += 1;
                    UI.UIManager.Instance?.ShowMessage("POWER UP", 3f);
                    Invoke(nameof(ResetDamage), duration);
                    break;
                case Type.Shield:
                    stats.shieldActive = true;
                    stats.shieldEndTime = Time.time + duration;
                    UI.UIManager.Instance?.ShowMessage("SHIELD", 3f);
                    break;
                case Type.SpeedUp:
                    stats.extraMoveSpeed += 0.4f;
                    UI.UIManager.Instance?.ShowMessage("SPEED UP", 3f);
                    Invoke(nameof(ResetSpeed), duration);
                    break;
                case Type.Coin:
                    GameManager.Instance.AddRaindrops(10);
                    UI.UIManager.Instance?.ShowMessage("RAINDROP +10", 2f);
                    break;
            }

            Audio.AudioManager.Instance?.PlayPowerUp();
        }

        private void ResetRapid() { var p = FindObjectOfType<PlayerController>(); if (p) p.stats.rapidFireActive = false; }
        private void ResetSpread() { var p = FindObjectOfType<PlayerController>(); if (p) p.stats.spreadShotActive = false; }
        private void ResetDamage() { var p = FindObjectOfType<PlayerController>(); if (p) p.stats.extraDamage = Mathf.Max(0, p.stats.extraDamage - 1); }
        private void ResetSpeed() { var p = FindObjectOfType<PlayerController>(); if (p) p.stats.extraMoveSpeed = Mathf.Max(0, p.stats.extraMoveSpeed - 0.4f); }
    }
}
