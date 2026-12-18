using UnityEngine;

namespace ARFurniture
{
    /// <summary>
    /// Управляет звуковыми эффектами AR-взаимодействий и фоновой музыкой.
    /// Сохраняется между сценами (DontDestroyOnLoad).
    /// </summary>
    public class ARAudioManager : MonoBehaviour
    {
        public static ARAudioManager Instance { get; private set; }

        [Header("Источники звука")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource bgmSource;

        [Header("Звуковые клипы")]
        [SerializeField] private AudioClip placeClip;
        [SerializeField] private AudioClip markerDetectedClip;
        [SerializeField] private AudioClip selectClip;
        [SerializeField] private AudioClip transformClip;
        [SerializeField] private AudioClip deleteClip;
        [SerializeField] private AudioClip errorClip;
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip ambientMusicClip;

        [Header("Настройки")]
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.25f;

        public bool IsSfxMuted { get; private set; }
        public bool IsMusicEnabled { get; private set; } = true;

        private float _lastTransformSoundTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
            }

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
                bgmSource.playOnAwake = false;
            }

            if (ambientMusicClip != null)
            {
                bgmSource.clip = ambientMusicClip;
                bgmSource.volume = bgmVolume;
                if (IsMusicEnabled)
                    bgmSource.Play();
            }
        }

        public void PlayPlace() => PlayOneShot(placeClip, 1.0f);
        public void PlayMarkerDetected() => PlayOneShot(markerDetectedClip, 0.95f);
        public void PlaySelect() => PlayOneShot(selectClip, 0.8f);
        public void PlayDelete() => PlayOneShot(deleteClip, 0.9f);
        public void PlayError() => PlayOneShot(errorClip, 0.85f);
        public void PlayUIClick() => PlayOneShot(uiClickClip, 0.7f);

        public void PlayTransformTick()
        {
            if (Time.unscaledTime - _lastTransformSoundTime < 0.14f) return;
            _lastTransformSoundTime = Time.unscaledTime;
            PlayOneShot(transformClip, 0.55f);
        }

        public bool ToggleSfxMute()
        {
            IsSfxMuted = !IsSfxMuted;
            return !IsSfxMuted;
        }

        public bool ToggleMusic()
        {
            IsMusicEnabled = !IsMusicEnabled;
            if (bgmSource != null)
            {
                if (IsMusicEnabled && bgmSource.clip != null)
                {
                    if (!bgmSource.isPlaying) bgmSource.Play();
                }
                else
                {
                    bgmSource.Pause();
                }
            }
            return IsMusicEnabled;
        }

        private void PlayOneShot(AudioClip clip, float volumeScale)
        {
            if (IsSfxMuted || clip == null || sfxSource == null) return;
            sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
        }
    }
}
