using System.Collections.Generic;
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
        DrawerClosing,
        PlateBroken
    }

    public class KitchenNoise : MonoBehaviour
    {
        public const float LoudThreshold = .7f;
        internal const float QuietThreshold = 0.3f;
        const float RecoveryMultiplierAboveQuiet = 1.25f;
        const float FloorCreakNoiseMultiplier = 0.8f;
        const float CabinetMovementNoiseMultiplier = 0.5f;
        const float MicrowaveBeepNoiseMultiplier = 0.5f;
        const float MicrowaveMotorNoiseMultiplier = 0.85f;
        const float MicrowaveWarningLevel = 0.85f;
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
        [SerializeField, Min(0f)] float plateBreakNoise = 35f;
        [SerializeField] float soundNoisePerSecond = 24f;
        [SerializeField] float soundSensitivity = 2f;
        [SerializeField, Range(0f, 1f)] float quietSnoringVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] float loudSnoringVolume = 0.95f;
        [SerializeField, Range(0f, 1f)] float disturbanceStartsAt = 0.25f;
        [SerializeField, Range(0f, 1f)] float disturbedVolumeDip = 0.7f;
        [SerializeField, Range(0f, 0.3f)] float disturbedPitchChange = 0.12f;
        [SerializeField] float volumeFadeSpeed = 0.5f;

        FridgeDoor[] doors;
        HashSet<Transform> quietCabinets;
        Vector3 previousPlayerPosition;
        float noise;
        float breathingTime;
        float firstSlamWarningUntil;
        bool snoringPaused;

        public float FirstSlamTime { get; private set; } = float.NegativeInfinity;
        public bool LimitReached { get; private set; }
        public NoiseCause LossCause { get; private set; }

        public float PeakNoise { get; private set; }

        public float NormalizedNoise
        {
            get
            {
                return Mathf.Clamp01(noise / Mathf.Max(1f, maximumNoise));
            }
        }

        void OnEnable()
        {
            if (quietCabinets == null) ChooseQuietCabinets();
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

        void ChooseQuietCabinets()
        {
            List<Transform> cabinets = new List<Transform>();
            foreach (CabinetPart part in FindObjectsOfType<CabinetPart>(true))
            {
                if (part.gameObject.scene != gameObject.scene) continue;
                Transform root = part.CabinetRoot;
                if (!cabinets.Contains(root)) cabinets.Add(root);
            }

            quietCabinets = new HashSet<Transform>();
            int quietCount = (cabinets.Count + 1) / 2;
            if (cabinets.Count == 1) quietCount = Random.Range(0, 2);
            for (int i = 0; i < quietCount; i++)
            {
                int index = Random.Range(0, cabinets.Count);
                quietCabinets.Add(cabinets[index]);
                cabinets.RemoveAt(index);
            }
        }

        bool IsQuietCabinet(CabinetPart part)
        {
            return part != null && quietCabinets.Contains(part.CabinetRoot);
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

            RecoverNoise(seconds);
            AddMovementNoise();
            NoiseCause cause;
            float maxSoundIncrease = Mathf.Max(0f, soundNoisePerSecond) * seconds;
            float loudness = MeasureKitchenSounds(maxSoundIncrease, out cause);
            AddNoise(loudness * maxSoundIncrease, cause);
        }

        void RecoverNoise(float seconds)
        {
            float recoveryRate = Mathf.Max(0f, recoveryPerSecond);
            float quietNoise = Mathf.Max(1f, maximumNoise) * QuietThreshold;
            float fasterRecoveryRate = recoveryRate * RecoveryMultiplierAboveQuiet;
            float secondsAboveQuiet = 0f;
            if (noise > quietNoise && fasterRecoveryRate > 0f)
            {
                secondsAboveQuiet = Mathf.Min(seconds, (noise - quietNoise) / fasterRecoveryRate);
            }

            float recoveredNoise = fasterRecoveryRate * secondsAboveQuiet
                + recoveryRate * (seconds - secondsAboveQuiet);
            noise = Mathf.Max(0f, noise - recoveredNoise);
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

        float MeasureKitchenSounds(float maxSoundIncrease, out NoiseCause cause)
        {
            cause = NoiseCause.Unknown;
            float loudness = 0f;
            if (kitchenSounds == null)
            {
                return loudness;
            }

            float sensitivity = Mathf.Max(0f, soundSensitivity);
            foreach (AudioSource source in kitchenSounds)
            {
                if (source == null || source == snoringSource || !source.isPlaying || source.mute)
                {
                    continue;
                }

                if (IsQuietCabinet(source.GetComponentInParent<CabinetPart>())) continue;
                CabinetAudio cabinetAudio = source.GetComponentInParent<CabinetAudio>();
                if (cabinetAudio != null && cabinetAudio.IsSlamSound(source))
                {
                    continue;
                }

                NoiseCause sourceCause = GetNoiseCause(source);
                float sourceLoudness = source.volume * sensitivity;
                if (sourceCause == NoiseCause.FloorCreak)
                {
                    sourceLoudness = Mathf.Clamp01(sourceLoudness) * FloorCreakNoiseMultiplier;
                }
                else if (source == microwaveCookingNoiseSource || sourceCause == NoiseCause.MicrowaveBeep)
                {
                    float multiplier = source == microwaveCookingNoiseSource
                        ? MicrowaveMotorNoiseMultiplier : MicrowaveBeepNoiseMultiplier;
                    sourceLoudness = Mathf.Clamp01(sourceLoudness) * multiplier;
                    // Leave room to open the door, even if the kitchen was already loud.
                    float headroom = Mathf.Max(0f, Mathf.Max(1f, maximumNoise) * MicrowaveWarningLevel - noise);
                    if (maxSoundIncrease > 0f) sourceLoudness = Mathf.Min(sourceLoudness, headroom / maxSoundIncrease);
                }
                else if (sourceCause == NoiseCause.CabinetCreak || sourceCause == NoiseCause.DrawerSliding)
                {
                    sourceLoudness = Mathf.Clamp01(sourceLoudness) * CabinetMovementNoiseMultiplier;
                }

                if (sourceLoudness > loudness)
                {
                    loudness = sourceLoudness;
                    cause = sourceCause;
                }
            }

            return Mathf.Clamp01(loudness);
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
                if (cabinet != null && cabinet.hingedDoor == door)
                {
                    bool movement = kind == DoorSoundKind.Movement;
                    if (IsQuietCabinet(cabinet) || IsCabinetSoundMeasured(cabinet, movement)) return;
                    if (movement) amount *= CabinetMovementNoiseMultiplier;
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
            if (!IsQuietCabinet(cabinet) && !IsCabinetSoundMeasured(cabinet, false))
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
            if (FirstSlamTime >= 0f)
            {
                firstSlamWarningUntil = 0f;
                AddNoise(noiseLimit, cause);
                return;
            }

            FirstSlamTime = Time.time;
            firstSlamWarningUntil = FirstSlamTime + FirstSlamWarningSeconds;
            RecordNoise(Mathf.Max(noise, noiseLimit * FirstSlamWarningLevel));
        }

        public void AddItemDropNoise()
        {
            AddNoise(itemDropNoise, NoiseCause.ProductDropped);
        }

        public void AddPlateBreakNoise()
        {
            AddNoise(plateBreakNoise, NoiseCause.PlateBroken);
        }

        public void MicrowaveAlarmTimedOut()
        {
            firstSlamWarningUntil = 0f;
            AddNoise(Mathf.Max(1f, maximumNoise), NoiseCause.MicrowaveBeep);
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

            RecordNoise(Mathf.Clamp(noise + amount, 0f, noiseLimit));
            if (NormalizedNoise >= 1f)
            {
                LossCause = cause;
                LimitReached = true;
            }
        }

        void RecordNoise(float level)
        {
            noise = level;
            PeakNoise = Mathf.Max(PeakNoise, NormalizedNoise);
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
