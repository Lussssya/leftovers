using UnityEngine;

namespace Leftovers
{
    [RequireComponent(typeof(CabinetPart))]
    [DefaultExecutionOrder(100)]
    public class CabinetAudio : MonoBehaviour
    {
        [SerializeField] CabinetPart cabinet;
        [SerializeField] AudioSource oneShotSource;
        [SerializeField] AudioSource movementSource;
        [SerializeField] AudioClip openingClip;
        [SerializeField] AudioClip closingClip;
        [SerializeField] AudioClip movementClip;
        [SerializeField, Range(0f, 1f)] float openingVolume = 0.4f;
        [SerializeField, Range(0f, 1f)] float closingVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] float movementVolume = 0.1f;
        [SerializeField, Min(0f)] float movementGain = 1f;
        [SerializeField] float movementThreshold = 0.002f;
        [SerializeField] float fadeSeconds = 0.06f;

        float previousOpen;
        float movementLoudness;
        bool drawerCloseArmed;
        double movementStartedAt;
        bool oneShotIsSlam;
        NoiseCause oneShotCause;

        public AudioSource OneShotSource
        {
            get { return oneShotSource; }
        }

        public AudioSource MovementSource
        {
            get { return movementSource; }
        }

        public bool IsSlamSound(AudioSource source)
        {
            return source == oneShotSource && oneShotIsSlam;
        }

        public NoiseCause GetNoiseCause(AudioSource source)
        {
            if (source == oneShotSource) return oneShotCause;
            if (source == movementSource && cabinet != null)
            {
                if (cabinet.slidesOut) return NoiseCause.DrawerSliding;
                return NoiseCause.CabinetCreak;
            }

            return NoiseCause.Unknown;
        }

        void Awake()
        {
            if (cabinet == null) cabinet = GetComponent<CabinetPart>();
            if (movementSource != null)
            {
                movementSource.playOnAwake = false;
                movementSource.loop = false;
                movementSource.clip = movementClip;
                movementSource.pitch = 1f;
                StopMovement();
            }
        }

        void OnEnable()
        {
            if (cabinet == null) cabinet = GetComponent<CabinetPart>();
            previousOpen = cabinet.OpenAmount;
            drawerCloseArmed = previousOpen >= cabinet.OpenTravel * 0.02f;
            if (cabinet.hingedDoor != null)
            {
                cabinet.hingedDoor.SoundEmitted += OnDoorSound;
            }
        }

        void LateUpdate()
        {
            if (cabinet == null || !cabinet.isActiveAndEnabled || Time.timeScale == 0f)
            {
                StopSounds();
                if (cabinet != null) previousOpen = cabinet.OpenAmount;
                return;
            }

            if (Time.deltaTime <= 0f) return;
            float amount = cabinet.OpenAmount;
            float travel = Mathf.Max(0.001f, cabinet.OpenTravel);
            float speed = Mathf.Abs(amount - previousOpen) / travel / Time.deltaTime;
            if (cabinet.slidesOut)
            {
                UpdateDrawerClose(amount, travel);
            }

            UpdateMovement(speed > movementThreshold, Time.deltaTime);
            previousOpen = amount;
        }

        void OnDoorSound(FridgeDoor door, DoorSoundKind kind, float noise)
        {
            if (cabinet.slidesOut) return;
            if (kind == DoorSoundKind.Opening)
            {
                PlayOneShot(openingClip, openingVolume, NoiseCause.CabinetOpening);
            }
            else if (kind == DoorSoundKind.GentleClose)
            {
                float force = Mathf.InverseLerp(0f, door.SlamSpeed, door.LastClosingSpeed);
                PlayOneShot(closingClip, closingVolume * Mathf.Lerp(0.25f, 0.75f, force), NoiseCause.CabinetClosing);
            }
            else if (kind == DoorSoundKind.Slam)
            {
                float force = Mathf.InverseLerp(door.SlamSpeed, door.fullImpactSpeed, door.LastClosingSpeed);
                PlayOneShot(closingClip, Mathf.Clamp01(closingVolume * Mathf.Lerp(1.75f, 2.75f, force)), NoiseCause.ShelfDoorSlam, true);
            }
        }

        void UpdateDrawerClose(float amount, float travel)
        {
            if (amount >= travel * 0.02f)
            {
                drawerCloseArmed = true;
            }
            else if (amount == 0f && previousOpen > 0f && drawerCloseArmed)
            {
                drawerCloseArmed = false;
                NoiseCause cause = NoiseCause.DrawerClosing;
                if (cabinet.LastDrawerCloseWasSlam) cause = NoiseCause.DrawerSlam;
                PlayOneShot(closingClip, closingVolume, cause, cabinet.LastDrawerCloseWasSlam);
            }
        }

        void UpdateMovement(bool moving, float seconds)
        {
            if (movementSource == null || movementClip == null) return;
            if (moving && !movementSource.isPlaying)
            {
                movementLoudness = 0f;
                movementSource.volume = 0f;
                movementStartedAt = AudioSettings.dspTime;
                movementSource.PlayOneShot(movementClip, movementGain * movementVolume);
            }

            float targetVolume = 0f;
            if (moving) targetVolume = movementVolume;
            float fade = Mathf.Max(0.01f, fadeSeconds);
            movementLoudness = Mathf.MoveTowards(movementLoudness, targetVolume, movementVolume * seconds / fade);
            float elapsed = (float)(AudioSettings.dspTime - movementStartedAt);
            float remaining = Mathf.Max(0f, movementClip.length - elapsed);
            float endFade = Mathf.Clamp01(remaining / fade);
            float sourceVolume = 0f;
            if (movementVolume > 0f)
            {
                sourceVolume = Mathf.Min(movementLoudness / movementVolume, endFade);
            }

            movementSource.volume = sourceVolume;
            if (!moving && movementLoudness <= 0.0005f)
            {
                StopMovement();
            }
        }

        void PlayOneShot(AudioClip clip, float volume, NoiseCause cause, bool isSlam = false)
        {
            if (!isActiveAndEnabled || Time.timeScale == 0f || oneShotSource == null || clip == null) return;
            oneShotIsSlam = isSlam;
            oneShotCause = cause;
            oneShotSource.Stop();
            oneShotSource.pitch = 1f;
            oneShotSource.PlayOneShot(clip, volume);
        }

        void StopMovement()
        {
            movementLoudness = 0f;
            if (movementSource == null) return;
            movementSource.Stop();
            movementSource.volume = 0f;
        }

        void StopSounds()
        {
            oneShotIsSlam = false;
            oneShotCause = NoiseCause.Unknown;
            StopMovement();
            if (oneShotSource != null) oneShotSource.Stop();
        }

        void OnDisable()
        {
            if (cabinet != null && cabinet.hingedDoor != null)
            {
                cabinet.hingedDoor.SoundEmitted -= OnDoorSound;
            }

            StopSounds();
        }
    }
}
