using UnityEngine;

namespace Leftovers
{
    public enum NoiseCause
    {
        Unknown,
        ProductDropped,
        ShelfDoorSlam,
        FridgeDoorSlam,
        MicrowaveDoorSlam,
        FridgeBeep,
        MicrowaveBeep,
        FloorCreak,
        DrawerSlam,
        CabinetOpening,
        CabinetCreak,
        CabinetClosing,
        DrawerSliding,
        DrawerClosing
    }

    public class KitchenNoise : MonoBehaviour
    {
        const float FirstSlamWarningLevel = 0.92f;
        const float FirstSlamWarningSeconds = 1.25f;

        [SerializeField] Transform player;
        [SerializeField] AudioSource snoringSource;
        [SerializeField] AudioSource[] kitchenSounds;
        [SerializeField] AudioSource fridgeNoiseSource;
        [SerializeField] AudioSource microwaveCookingNoiseSource;
        [SerializeField] AudioSource microwaveBeepNoiseSource;
        [SerializeField] AudioSource[] floorCreakSources;
        [SerializeField] FridgeDoor[] fridgeDoors;
        [SerializeField] float maximumNoise = 100f;
        [SerializeField] float recoveryPerSecond = 8f;
        [SerializeField] float movementNoisePerMeter = 4f;
        [SerializeField] float itemDropNoise = 18f;
        [SerializeField] float soundNoisePerSecond = 24f;
        [SerializeField] float soundSensitivity = 2f;
        [SerializeField, Range(0f, 1f)] float quietSnoringVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] float loudSnoringVolume = 0.95f;
        [SerializeField, Range(0f, 1f)] float disturbanceStartsAt = 0.25f;
        [SerializeField, Range(0f, 1f)] float disturbedVolumeDip = 0.7f;
        [SerializeField, Range(0f, 0.3f)] float disturbedPitchChange = 0.12f;
        [SerializeField] float volumeFadeSpeed = 0.5f;

        FridgeDoor[] doors;
        Vector3 previousPlayerPosition;
        float noise;
        float breathingTime;
        float firstSlamWarningUntil;
        bool hasSlammedDoor;
        bool snoringPaused;

        public bool LimitReached { get; private set; }
        public NoiseCause LossCause { get; private set; }

        public float NormalizedNoise
        {
            get
            {
                return Mathf.Clamp01(noise / Mathf.Max(1f, maximumNoise));
            }
        }

        void OnEnable()
        {
            doors = FindObjectsOfType<FridgeDoor>();
            foreach (FridgeDoor door in doors)
            {
                if (door.gameObject.scene == gameObject.scene)
                {
                    door.SoundEmitted += OnDoorSound;
                }
            }

            RememberPlayerPosition();
        }

        void Start()
        {
            if (snoringSource != null && snoringSource.clip != null)
            {
                snoringSource.volume = quietSnoringVolume;
                snoringSource.Play();
            }
        }

        void Update()
        {
            if (Time.timeScale == 0f)
            {
                PauseSnoring();
                RememberPlayerPosition();
                return;
            }

            ResumeSnoring();
            UpdateNoise(Time.deltaTime);
            UpdateSnoring(Time.deltaTime);
        }

        void UpdateNoise(float seconds)
        {
            if (LimitReached)
            {
                return;
            }

            noise = Mathf.Max(0f, noise - Mathf.Max(0f, recoveryPerSecond) * seconds);
            AddMovementNoise();
            NoiseCause cause;
            float loudness = MeasureKitchenSounds(out cause);
            AddNoise(loudness * Mathf.Max(0f, soundNoisePerSecond) * seconds, cause);
        }

        void AddMovementNoise()
        {
            if (player == null)
            {
                return;
            }

            Vector3 movement = player.position - previousPlayerPosition;
            movement.y = 0f;
            float distance = movement.magnitude;
            if (distance < 3f)
            {
                AddNoise(distance * Mathf.Max(0f, movementNoisePerMeter));
            }

            RememberPlayerPosition();
        }

        float MeasureKitchenSounds(out NoiseCause cause)
        {
            cause = NoiseCause.Unknown;
            float loudness = 0f;
            if (kitchenSounds == null)
            {
                return loudness;
            }

            foreach (AudioSource source in kitchenSounds)
            {
                if (source == null || source == snoringSource || !source.isPlaying || source.mute)
                {
                    continue;
                }

                CabinetAudio cabinetAudio = source.GetComponentInParent<CabinetAudio>();
                if (cabinetAudio != null && cabinetAudio.IsSlamSound(source))
                {
                    continue;
                }

                if (source.volume > loudness)
                {
                    loudness = source.volume;
                    cause = GetNoiseCause(source);
                }
            }

            return Mathf.Clamp01(loudness * Mathf.Max(0f, soundSensitivity));
        }

        NoiseCause GetNoiseCause(AudioSource source)
        {
            if (source == microwaveCookingNoiseSource)
            {
                return NoiseCause.Unknown;
            }

            if (source == fridgeNoiseSource)
            {
                return NoiseCause.FridgeBeep;
            }

            if (source == microwaveBeepNoiseSource)
            {
                return NoiseCause.MicrowaveBeep;
            }

            if (floorCreakSources != null)
            {
                foreach (AudioSource creakSource in floorCreakSources)
                {
                    if (source == creakSource)
                    {
                        return NoiseCause.FloorCreak;
                    }
                }
            }

            CabinetAudio cabinetAudio = source.GetComponentInParent<CabinetAudio>();
            if (cabinetAudio != null)
            {
                return cabinetAudio.GetNoiseCause(source);
            }

            return NoiseCause.Unknown;
        }

        NoiseCause GetDoorSlamCause(FridgeDoor door)
        {
            if (door == null)
            {
                return NoiseCause.Unknown;
            }

            Microwave microwave = door.GetComponentInParent<Microwave>();
            if (microwave != null && microwave.door == door)
            {
                return NoiseCause.MicrowaveDoorSlam;
            }

            CabinetPart cabinet = door.GetComponentInParent<CabinetPart>();
            if (cabinet != null && cabinet.hingedDoor == door)
            {
                return NoiseCause.ShelfDoorSlam;
            }

            if (fridgeDoors != null)
            {
                foreach (FridgeDoor fridgeDoor in fridgeDoors)
                {
                    if (door == fridgeDoor)
                    {
                        return NoiseCause.FridgeDoorSlam;
                    }
                }
            }

            return NoiseCause.Unknown;
        }

        void OnDoorSound(FridgeDoor door, DoorSoundKind kind, float amount)
        {
            if (kind != DoorSoundKind.Slam)
            {
                CabinetPart cabinet = door.GetComponent<CabinetPart>();
                if (cabinet != null && cabinet.hingedDoor == door &&
                    IsCabinetSoundMeasured(cabinet, kind == DoorSoundKind.Movement))
                {
                    return;
                }

                AddNoise(amount);
                return;
            }

            AddSlamNoise(GetDoorSlamCause(door));
        }

        public void AddDrawerSlamNoise()
        {
            AddSlamNoise(NoiseCause.DrawerSlam);
        }

        public void AddDrawerCloseNoise(CabinetPart cabinet)
        {
            if (!IsCabinetSoundMeasured(cabinet, false))
            {
                AddNoise(1.2f);
            }
        }

        bool IsCabinetSoundMeasured(CabinetPart cabinet, bool movement)
        {
            CabinetAudio audio = cabinet.GetComponent<CabinetAudio>();
            if (audio == null || !audio.isActiveAndEnabled || kitchenSounds == null)
            {
                return false;
            }

            AudioSource source = audio.OneShotSource;
            if (movement) source = audio.MovementSource;
            if (source == null) return false;
            foreach (AudioSource measured in kitchenSounds)
            {
                if (measured == source) return true;
            }

            return false;
        }

        void AddSlamNoise(NoiseCause cause)
        {
            if (!isActiveAndEnabled || Time.timeScale == 0f || LimitReached)
            {
                return;
            }

            float noiseLimit = Mathf.Max(1f, maximumNoise);
            if (hasSlammedDoor)
            {
                firstSlamWarningUntil = 0f;
                AddNoise(noiseLimit, cause);
                return;
            }

            hasSlammedDoor = true;
            firstSlamWarningUntil = Time.time + FirstSlamWarningSeconds;
            noise = Mathf.Max(noise, noiseLimit * FirstSlamWarningLevel);
        }

        public void AddItemDropNoise()
        {
            AddNoise(itemDropNoise, NoiseCause.ProductDropped);
        }

        public void AddNoise(float amount)
        {
            AddNoise(amount, NoiseCause.Unknown);
        }

        void AddNoise(float amount, NoiseCause cause)
        {
            if (!isActiveAndEnabled || Time.timeScale == 0f || amount <= 0f || LimitReached)
            {
                return;
            }

            float noiseLimit = Mathf.Max(1f, maximumNoise);
            if (Time.time < firstSlamWarningUntil)
            {
                noiseLimit = Mathf.Max(noise, noiseLimit * FirstSlamWarningLevel);
            }

            noise = Mathf.Clamp(noise + amount, 0f, noiseLimit);
            if (NormalizedNoise >= 1f)
            {
                LossCause = cause;
                LimitReached = true;
            }
        }

        void UpdateSnoring(float seconds)
        {
            if (snoringSource == null || snoringSource.clip == null)
            {
                return;
            }

            if (!snoringSource.isPlaying)
            {
                snoringSource.Play();
            }

            breathingTime = breathingTime + seconds;
            float disturbance = Mathf.InverseLerp(disturbanceStartsAt, 1f, NormalizedNoise);
            float breathing = Mathf.PerlinNoise(breathingTime * 1.7f, 0.6f);
            float dip = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.65f, breathing));
            float volume = Mathf.Lerp(quietSnoringVolume, loudSnoringVolume, NormalizedNoise);
            volume = Mathf.Lerp(volume, quietSnoringVolume,
                dip * disturbance * disturbedVolumeDip);
            snoringSource.volume = Mathf.MoveTowards(snoringSource.volume, volume,
                Mathf.Max(0f, volumeFadeSpeed) * seconds);

            float pitchChange = Mathf.PerlinNoise(breathingTime * 1.3f, 8f) * 2f - 1f;
            float pitch = 1f + pitchChange * disturbance * disturbedPitchChange;
            snoringSource.pitch = Mathf.MoveTowards(snoringSource.pitch, pitch, seconds * 0.25f);
        }

        void PauseSnoring()
        {
            if (snoringSource != null && snoringSource.isPlaying)
            {
                snoringSource.Pause();
                snoringPaused = true;
            }
        }

        void ResumeSnoring()
        {
            if (snoringSource != null && snoringPaused)
            {
                snoringSource.UnPause();
                snoringPaused = false;
            }
        }

        void RememberPlayerPosition()
        {
            if (player != null)
            {
                previousPlayerPosition = player.position;
            }
        }

        void OnDisable()
        {
            if (doors != null)
            {
                foreach (FridgeDoor door in doors)
                {
                    if (door != null)
                    {
                        door.SoundEmitted -= OnDoorSound;
                    }
                }
            }

            if (snoringSource != null)
            {
                snoringSource.Stop();
            }

            snoringPaused = false;
        }
    }
}
