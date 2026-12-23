using System.Collections;
using System.Collections.Generic;
using ArcaneTowers.Cards;
using ArcaneTowers.Core;
using ArcaneTowers.Data;
using UnityEngine;

namespace ArcaneTowers.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Systems")]
        [SerializeField] private GameManager gameManager;
        [SerializeField] private BattleSpawner battleSpawner;
        [SerializeField] private CardPlacementController placementController;

        [Header("Audio Sources")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioSource droneLoopSource;
        [SerializeField] private AudioSource ambientSource;

        [Header("Music Clips")]
        [SerializeField] private AudioClip normalBattleMusic;
        [SerializeField] private AudioClip lastMinuteMusic;
        [SerializeField] private float musicCrossfadeDuration = 1.2f;

        [Header("Ambience & Loops")]
        [SerializeField] private AudioClip riverAmbienceSfx;
        [SerializeField] private AudioClip droneLoopSfx;

        [Header("SFX Clips")]
        [SerializeField] private AudioClip cardSelectSfx;
        [SerializeField] private AudioClip invalidPlacementSfx;
        [SerializeField] private AudioClip unitSpawnSfx;
        [SerializeField] private AudioClip swordHitSfx;
        [SerializeField] private AudioClip[] swordHitSfxVariants;
        [SerializeField] private AudioClip bowShootSfx;
        [SerializeField] private AudioClip magicShootSfx;
        [SerializeField] private AudioClip projectileHitSfx;
        [SerializeField] private AudioClip fireballCastSfx;
        [SerializeField] private AudioClip fireballBoomSfx;
        [SerializeField] private AudioClip healChimeSfx;
        [SerializeField] private AudioClip unitDeathSfx;
        [SerializeField] private AudioClip towerDestroySfx;
        [SerializeField] private AudioClip victorySfx;
        [SerializeField] private AudioClip defeatSfx;

        [Header("Master Volume")]
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.35f;
        [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.9f;

        [Header("Loop & Ambience Volume")]
        [Range(0f, 1f)] [SerializeField] private float riverAmbienceVolume = 0.16f;
        [Range(0f, 1f)] [SerializeField] private float riverLastMinuteMultiplier = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float droneLoopBaseVolume = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float droneLoopPerExtraDrone = 0.1f;
        [Range(0f, 1f)] [SerializeField] private float droneLoopMaxVolume = 1f;
        [SerializeField] private float loopFadeSpeed = 3.5f;

        [Header("SFX Volume Scales")]
        [Range(0f, 1f)] [SerializeField] private float cardSelectScale = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float invalidPlacementScale = 0.6f;
        [Range(0f, 3f)] [SerializeField] private float unitSpawnScale = 2f;
        [Range(0f, 1f)] [SerializeField] private float enemySpawnMultiplier = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float swordHitScale = 0.65f;
        [Range(0f, 1f)] [SerializeField] private float bowShootScale = 0.6f;
        [Range(0f, 1f)] [SerializeField] private float magicShootScale = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float projectileHitScale = 0.45f;
        [Range(0f, 1f)] [SerializeField] private float fireballCastScale = 0.75f;
        [Range(0f, 1f)] [SerializeField] private float fireballBoomScale = 0.95f;
        [Range(0f, 1f)] [SerializeField] private float healChimeScale = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float unitDeathScale = 0.55f;
        [Range(0f, 1f)] [SerializeField] private float towerDestroyScale = 1f;
        [Range(0f, 1f)] [SerializeField] private float endMatchScale = 1f;

        [Header("SFX Variation")]
        [SerializeField] private int sfxPoolSize = 8;
        [SerializeField] private Vector2 swordHitPitchRange = new Vector2(0.92f, 1.08f);
        [SerializeField] private Vector2 defaultHitPitchRange = new Vector2(0.95f, 1.05f);
        [SerializeField] private float swordHitCooldown = 0.055f;
        [SerializeField] private float defaultSfxCooldown = 0.045f;

        public bool IsMuted { get; private set; }

        private readonly Dictionary<AudioClip, float> lastPlayTimes = new Dictionary<AudioClip, float>();
        private readonly List<AudioSource> sfxPool = new List<AudioSource>();
        private AudioSource secondaryMusicSource;
        private AudioSource activeMusicSource;
        private Coroutine musicFadeCoroutine;
        private int nextPoolIndex;
        private int activeDroneCount;
        private float lastSwordHitTime = -10f;
        private float lastDeathTime = -10f;
        private float lastProjectileHitTime = -10f;
        private bool isMatchPlaying;
        private bool isLastMinute;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureAudioSources();
            ApplyAudioSettings();
        }

        private void OnEnable()
        {
            if (gameManager != null)
            {
                gameManager.OnMatchStateChanged += HandleMatchStateChanged;
                gameManager.OnLastMinuteStarted += HandleLastMinuteStarted;
                gameManager.OnMatchEnded += HandleMatchEnded;
            }

            if (battleSpawner != null)
            {
                battleSpawner.OnCardPlayed += HandleCardPlayed;
            }

            if (placementController != null)
            {
                placementController.OnSlotSelectionChanged += HandleSlotSelectionChanged;
            }
        }

        private void OnDisable()
        {
            if (gameManager != null)
            {
                gameManager.OnMatchStateChanged -= HandleMatchStateChanged;
                gameManager.OnLastMinuteStarted -= HandleLastMinuteStarted;
                gameManager.OnMatchEnded -= HandleMatchEnded;
            }

            if (battleSpawner != null)
            {
                battleSpawner.OnCardPlayed -= HandleCardPlayed;
            }

            if (placementController != null)
            {
                placementController.OnSlotSelectionChanged -= HandleSlotSelectionChanged;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            UpdateDroneLoop();
            UpdateRiverAmbience();
        }

        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            ApplyAudioSettings();
        }

        public void RegisterDrone()
        {
            activeDroneCount++;
        }

        public void UnregisterDrone()
        {
            activeDroneCount = Mathf.Max(0, activeDroneCount - 1);
        }

        public void PlayCardSelect() => PlaySfx(cardSelectSfx, cardSelectScale);
        public void PlayInvalidPlacement() => PlaySfx(invalidPlacementSfx, invalidPlacementScale);
        public void PlayUnitSpawn() => PlayUnitSpawn(Team.Player);

        public void PlayUnitSpawn(Team team)
        {
            float scale = team == Team.Enemy ? unitSpawnScale * enemySpawnMultiplier : unitSpawnScale;
            PlaySfx(unitSpawnSfx, scale);
        }

        public void PlaySwordHit()
        {
            float now = Time.unscaledTime;
            if (now - lastSwordHitTime < swordHitCooldown)
            {
                return;
            }

            AudioClip clip = PickSwordHitClip();
            if (clip == null)
            {
                return;
            }

            lastSwordHitTime = now;
            float pitch = Random.Range(swordHitPitchRange.x, swordHitPitchRange.y);
            PlaySfxWithPitch(clip, swordHitScale, pitch);
        }

        public void PlayBowShoot()
        {
            float pitch = Random.Range(defaultHitPitchRange.x, defaultHitPitchRange.y);
            PlaySfxWithPitch(bowShootSfx, bowShootScale, pitch);
        }

        public void PlayMagicShoot()
        {
            AudioClip clip = magicShootSfx != null ? magicShootSfx : bowShootSfx;
            float pitch = Random.Range(defaultHitPitchRange.x, defaultHitPitchRange.y);
            PlaySfxWithPitch(clip, magicShootScale, pitch);
        }

        public void PlayProjectileHit()
        {
            float now = Time.unscaledTime;
            if (now - lastProjectileHitTime < 0.06f)
            {
                return;
            }

            lastProjectileHitTime = now;
            float pitch = Random.Range(defaultHitPitchRange.x, defaultHitPitchRange.y);
            PlaySfxWithPitch(projectileHitSfx, projectileHitScale, pitch);
        }

        public void PlayFireballCast() => PlaySfx(fireballCastSfx, fireballCastScale);
        public void PlayFireballBoom() => PlaySfx(fireballBoomSfx, fireballBoomScale);
        public void PlayHealChime() => PlaySfx(healChimeSfx, healChimeScale);

        public void PlayUnitDeath()
        {
            float now = Time.unscaledTime;
            if (now - lastDeathTime < 0.08f)
            {
                return;
            }

            lastDeathTime = now;
            float pitch = Random.Range(0.9f, 1.08f);
            PlaySfxWithPitch(unitDeathSfx, unitDeathScale, pitch);
        }

        public void PlayTowerDestroy() => PlaySfx(towerDestroySfx, towerDestroyScale);

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || IsMuted)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (lastPlayTimes.TryGetValue(clip, out float lastTime) && now - lastTime < defaultSfxCooldown)
            {
                return;
            }

            lastPlayTimes[clip] = now;
            PlaySfxInternal(clip, volumeScale, 1f);
        }

        private void PlaySfxWithPitch(AudioClip clip, float volumeScale, float pitch)
        {
            if (clip == null || IsMuted)
            {
                return;
            }

            PlaySfxInternal(clip, volumeScale, pitch);
        }

        private void PlaySfxInternal(AudioClip clip, float volumeScale, float pitch)
        {
            float finalVolume = Mathf.Max(0f, sfxVolume * Mathf.Max(0f, volumeScale));

            if (finalVolume > 1f && sfxSource != null)
            {
                sfxSource.volume = 1f;
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(clip, finalVolume);
                return;
            }

            if (sfxPool.Count > 0)
            {
                AudioSource voice = GetAvailablePoolVoice();
                voice.clip = clip;
                voice.volume = Mathf.Clamp01(finalVolume);
                voice.pitch = pitch;
                voice.mute = IsMuted;
                voice.Play();
                return;
            }

            if (sfxSource != null)
            {
                sfxSource.volume = 1f;
                sfxSource.pitch = pitch;
                sfxSource.PlayOneShot(clip, finalVolume);
            }
        }

        private AudioSource GetAvailablePoolVoice()
        {
            for (int i = 0; i < sfxPool.Count; i++)
            {
                int idx = (nextPoolIndex + i) % sfxPool.Count;
                if (!sfxPool[idx].isPlaying)
                {
                    nextPoolIndex = (idx + 1) % sfxPool.Count;
                    return sfxPool[idx];
                }
            }

            AudioSource fallback = sfxPool[nextPoolIndex];
            nextPoolIndex = (nextPoolIndex + 1) % sfxPool.Count;
            return fallback;
        }

        private AudioClip PickSwordHitClip()
        {
            if (swordHitSfxVariants != null && swordHitSfxVariants.Length > 0)
            {
                int validCount = 0;
                for (int i = 0; i < swordHitSfxVariants.Length; i++)
                {
                    if (swordHitSfxVariants[i] != null)
                    {
                        validCount++;
                    }
                }

                if (validCount > 0)
                {
                    int targetIndex = Random.Range(0, validCount);
                    for (int i = 0; i < swordHitSfxVariants.Length; i++)
                    {
                        if (swordHitSfxVariants[i] == null)
                        {
                            continue;
                        }

                        if (targetIndex == 0)
                        {
                            return swordHitSfxVariants[i];
                        }

                        targetIndex--;
                    }
                }
            }

            return swordHitSfx;
        }

        private void PlayMusic(AudioClip clip, bool crossfade)
        {
            if (musicSource == null)
            {
                return;
            }

            if (clip == null)
            {
                StopMusic();
                return;
            }

            if (activeMusicSource != null && activeMusicSource.clip == clip && activeMusicSource.isPlaying)
            {
                return;
            }

            if (musicFadeCoroutine != null)
            {
                StopCoroutine(musicFadeCoroutine);
                musicFadeCoroutine = null;
            }

            if (!crossfade || activeMusicSource == null || !activeMusicSource.isPlaying || secondaryMusicSource == null || musicCrossfadeDuration <= 0.05f)
            {
                if (secondaryMusicSource != null)
                {
                    secondaryMusicSource.Stop();
                    secondaryMusicSource.volume = 0f;
                }

                activeMusicSource = musicSource;
                activeMusicSource.clip = clip;
                activeMusicSource.loop = true;
                activeMusicSource.volume = musicVolume;
                activeMusicSource.mute = IsMuted;
                activeMusicSource.Play();
                return;
            }

            AudioSource fromSource = activeMusicSource;
            AudioSource toSource = activeMusicSource == musicSource ? secondaryMusicSource : musicSource;

            toSource.clip = clip;
            toSource.loop = true;
            toSource.volume = 0f;
            toSource.mute = IsMuted;
            toSource.Play();

            activeMusicSource = toSource;
            musicFadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(fromSource, toSource, musicCrossfadeDuration));
        }

        private IEnumerator CrossfadeMusicRoutine(AudioSource fromSource, AudioSource toSource, float duration)
        {
            float elapsed = 0f;
            float fromStartVol = fromSource.volume;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                fromSource.volume = Mathf.Lerp(fromStartVol, 0f, t);
                toSource.volume = Mathf.Lerp(0f, musicVolume, t);
                yield return null;
            }

            fromSource.volume = 0f;
            fromSource.Stop();
            toSource.volume = musicVolume;
            musicFadeCoroutine = null;
        }

        private void StopMusic()
        {
            if (musicFadeCoroutine != null)
            {
                StopCoroutine(musicFadeCoroutine);
                musicFadeCoroutine = null;
            }

            if (musicSource != null)
            {
                musicSource.Stop();
                musicSource.volume = 0f;
            }

            if (secondaryMusicSource != null)
            {
                secondaryMusicSource.Stop();
                secondaryMusicSource.volume = 0f;
            }
        }

        private void UpdateDroneLoop()
        {
            if (droneLoopSource == null || droneLoopSfx == null)
            {
                return;
            }

            float targetVolume = 0f;
            if (isMatchPlaying && !IsMuted && activeDroneCount > 0)
            {
                float rawTarget = droneLoopBaseVolume + Mathf.Max(0, activeDroneCount - 1) * droneLoopPerExtraDrone;
                targetVolume = Mathf.Min(rawTarget, droneLoopMaxVolume) * sfxVolume;
            }

            if (targetVolume > 0f && !droneLoopSource.isPlaying)
            {
                droneLoopSource.clip = droneLoopSfx;
                droneLoopSource.loop = true;
                droneLoopSource.volume = 0f;
                droneLoopSource.mute = IsMuted;
                droneLoopSource.Play();
            }

            if (droneLoopSource.isPlaying)
            {
                droneLoopSource.volume = Mathf.MoveTowards(droneLoopSource.volume, targetVolume, loopFadeSpeed * Time.unscaledDeltaTime);
                if (targetVolume <= 0f && droneLoopSource.volume <= 0.001f)
                {
                    droneLoopSource.Stop();
                }
            }
        }

        private void UpdateRiverAmbience()
        {
            if (ambientSource == null || riverAmbienceSfx == null)
            {
                return;
            }

            float targetVolume = 0f;
            if (isMatchPlaying && !IsMuted)
            {
                float multiplier = isLastMinute ? riverLastMinuteMultiplier : 1f;
                targetVolume = riverAmbienceVolume * multiplier;
            }

            if (targetVolume > 0f && !ambientSource.isPlaying)
            {
                ambientSource.clip = riverAmbienceSfx;
                ambientSource.loop = true;
                ambientSource.volume = 0f;
                ambientSource.mute = IsMuted;
                ambientSource.Play();
            }

            if (ambientSource.isPlaying)
            {
                ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, targetVolume, loopFadeSpeed * 0.6f * Time.unscaledDeltaTime);
                if (targetVolume <= 0f && ambientSource.volume <= 0.001f)
                {
                    ambientSource.Stop();
                }
            }
        }

        private void EnsureAudioSources()
        {
            musicSource = GetOrCreateChildSource(musicSource, "MusicSource", true);
            secondaryMusicSource = GetOrCreateChildSource(secondaryMusicSource, "MusicFadeSource", true);
            sfxSource = GetOrCreateChildSource(sfxSource, "SFXSource", false);
            droneLoopSource = GetOrCreateChildSource(droneLoopSource, "DroneLoopSource", true);
            ambientSource = GetOrCreateChildSource(ambientSource, "AmbientSource", true);

            sfxSource.volume = 1f;
            activeMusicSource = musicSource;

            if (sfxPool.Count == 0 && sfxPoolSize > 0)
            {
                Transform poolRoot = transform.Find("SFXPool");
                if (poolRoot == null)
                {
                    var rootGo = new GameObject("SFXPool");
                    rootGo.transform.SetParent(transform, false);
                    poolRoot = rootGo.transform;
                }

                for (int i = 0; i < sfxPoolSize; i++)
                {
                    string voiceName = $"Voice_{i}";
                    Transform voiceTr = poolRoot.Find(voiceName);
                    AudioSource voice = voiceTr != null ? voiceTr.GetComponent<AudioSource>() : null;
                    if (voice == null)
                    {
                        var go = new GameObject(voiceName);
                        go.transform.SetParent(poolRoot, false);
                        voice = go.AddComponent<AudioSource>();
                    }

                    voice.playOnAwake = false;
                    voice.loop = false;
                    voice.spatialBlend = 0f;
                    sfxPool.Add(voice);
                }
            }
        }

        private AudioSource GetOrCreateChildSource(AudioSource current, string childName, bool loop)
        {
            if (current == null)
            {
                Transform child = transform.Find(childName);
                if (child != null)
                {
                    current = child.GetComponent<AudioSource>();
                }

                if (current == null)
                {
                    var go = new GameObject(childName);
                    go.transform.SetParent(transform, false);
                    current = go.AddComponent<AudioSource>();
                }
            }

            current.playOnAwake = false;
            current.loop = loop;
            current.spatialBlend = 0f;
            return current;
        }

        private void ApplyAudioSettings()
        {
            if (musicSource != null)
            {
                musicSource.mute = IsMuted;
                if (musicFadeCoroutine == null && musicSource == activeMusicSource)
                {
                    musicSource.volume = musicVolume;
                }
            }

            if (secondaryMusicSource != null)
            {
                secondaryMusicSource.mute = IsMuted;
                if (musicFadeCoroutine == null && secondaryMusicSource == activeMusicSource)
                {
                    secondaryMusicSource.volume = musicVolume;
                }
            }

            if (sfxSource != null)
            {
                sfxSource.volume = 1f;
                sfxSource.mute = IsMuted;
            }

            for (int i = 0; i < sfxPool.Count; i++)
            {
                if (sfxPool[i] != null)
                {
                    sfxPool[i].mute = IsMuted;
                }
            }

            if (droneLoopSource != null)
            {
                droneLoopSource.mute = IsMuted;
            }

            if (ambientSource != null)
            {
                ambientSource.mute = IsMuted;
            }
        }

        private void HandleMatchStateChanged(MatchState state)
        {
            if (state == MatchState.Playing)
            {
                isMatchPlaying = true;
                isLastMinute = false;
                PlayMusic(normalBattleMusic, false);
            }
            else if (state == MatchState.Finished)
            {
                isMatchPlaying = false;
                isLastMinute = false;
                StopMusic();
            }
        }

        private void HandleLastMinuteStarted()
        {
            isLastMinute = true;
            if (lastMinuteMusic != null)
            {
                PlayMusic(lastMinuteMusic, true);
            }
        }

        private void HandleMatchEnded(MatchResult result)
        {
            AudioClip clip = result == MatchResult.Victory ? victorySfx : defeatSfx;
            PlaySfx(clip, endMatchScale);
        }

        private void HandleCardPlayed(CardData card, Team team)
        {
            if (card != null && card.cardType == CardType.Troop)
            {
                PlayUnitSpawn(team);
            }
        }

        private void HandleSlotSelectionChanged(int selectedSlot)
        {
            if (selectedSlot >= 0)
            {
                PlayCardSelect();
            }
        }
    }
}
