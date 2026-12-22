using UnityEngine;
using UnityEngine.Audio;

namespace Kaveri.Audio
{
    /// <summary>
    /// Chiptune audio manager. Plays one-shot SFX and procedural music tones
    * via AudioSource. Designed for the Game Boy / NES chiptune aesthetic.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Mixer")]
        public AudioMixerGroup sfxMixer;
        public AudioMixerGroup musicMixer;

        [Header("SFX Clips")]
        public AudioClip shoot;
        public AudioClip shoot2;
        public AudioClip jump;
        public AudioClip dash;
        public AudioClip hit;
        public AudioClip enemyHit;
        public AudioClip die;
        public AudioClip coin;
        public AudioClip powerUp;
        public AudioClip chestOpen;
        public AudioClip bossAlert;

        private AudioSource sfxSource;
        private AudioSource musicSource;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.outputAudioMixerGroup = sfxMixer;
            sfxSource.playOnAwake = false;

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.outputAudioMixerGroup = musicMixer;
            musicSource.loop = true;
            musicSource.playOnAwake = false;
        }

        public void PlaySfx(AudioClip clip, float volume = 0.5f, float pitch = 1f)
        {
            if (clip == null) return;
            sfxSource.PlayOneShot(clip, volume);
            sfxSource.pitch = pitch;
        }

        public void PlayShoot() => PlaySfx(shoot, 0.4f, 1f);
        public void PlayShoot2() => PlaySfx(shoot2, 0.3f, 1.2f);
        public void PlayJump() => PlaySfx(jump, 0.3f, 1f);
        public void PlayDash() => PlaySfx(dash, 0.5f, 0.8f);
        public void PlayHit() => PlaySfx(hit, 0.4f, 1f);
        public void PlayEnemyHit() => PlaySfx(enemyHit, 0.3f, 0.8f);
        public void PlayDie() => PlaySfx(die, 0.6f, 0.7f);
        public void PlayCoin() => PlaySfx(coin, 0.3f, 1.5f);
        public void PlayPowerUp() => PlaySfx(powerUp, 0.4f, 1.2f);
        public void PlayChestOpen() => PlaySfx(chestOpen, 0.5f, 1f);
        public void PlayBossAlert() => PlaySfx(bossAlert, 0.7f, 1f);

        public void PlayMusic(AudioClip clip)
        {
            if (clip == null) return;
            musicSource.clip = clip;
            musicSource.Play();
        }

        public void StopMusic() => musicSource.Stop();

        public void SetMusicVolume(float v) => musicSource.volume = v;
        public void SetSfxVolume(float v) => sfxSource.volume = v;
    }
}
