using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(26)] // Read this frame's input from MouseDoorInteractor.
    public class Microwave : MonoBehaviour
    {
        public FridgeDoor door;
        public MicrowaveVibration vibration;
        public Transform turntable;
        public Light insideLight;
        public Light interiorFill;
        public Renderer lamp;
        public Material lampOn;
        public Material lampOff;
        public MicrowaveDisplay display;
        public ParticleSystem chamberSteam;
        public AudioSource cookingSound;
        public AudioSource beepSource;
        public AudioClip beep;
        public AudioClip startBeep;
        public float startDelay = 0.22f;
        public float cookingSeconds = 5f;
        public float lightDelay = 0.12f;
        public float plateSpeed = 38f;
        public float steamSeconds = 1.5f;
        public float steamRate = 110f;
        public MicrowaveFood food;

        public float RemainingSeconds { get; private set; } = 5f;
        public bool IsCooking { get; private set; }
        public bool IsOpen { get; private set; }
        public bool IsFinished { get; private set; }
        public bool NeedsDoorOpened { get; private set; }

        const float DoorWarningSeconds = 2f;
        float secondsSinceFinished;
        float lightWait;
        float steamTime;
        float trappedSteam;
        float motorVolume;
        ParticleSystem.Particle[] steamPuffs = new ParticleSystem.Particle[400];
        float steamParticles;
        bool lightIsOn;
        float closedWait;
        bool alarmPlaying;
        float[] beepLevels;

        void Awake()
        {
            SetupSteamFlow(chamberSteam);
            if (food != null) SetupSteamFlow(food.steam);
            if (Camera.main != null) Camera.main.depthTextureMode |= DepthTextureMode.Depth;
            if (cookingSound != null)
            {
                motorVolume = cookingSound.volume;
                cookingSound.volume = 0f;
            }
        }

        void SetupSteamFlow(ParticleSystem steam)
        {
            if (steam == null) return;
            MicrowaveSteamFlow flow = steam.GetComponent<MicrowaveSteamFlow>();
            if (flow == null) flow = steam.gameObject.AddComponent<MicrowaveSteamFlow>();
            flow.microwave = this;
        }

        void LateUpdate()
        {
            Step(Time.deltaTime);
        }

        public void Step(float seconds)
        {
            if (door == null || seconds <= 0f)
            {
                return;
            }

            bool opened = door.Angle > 0f || door.IsOpeningFromClosed;
            if (opened != IsOpen)
            {
                IsOpen = opened;
                if (IsOpen)
                {
                    OpenDoor();
                }
                else
                {
                    SetLight(false);
                    if (food != null) food.HideSteam();
                    if (chamberSteam != null) chamberSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (IsOpen)
            {
                lightWait += seconds;
                if (lightWait >= lightDelay)
                {
                    SetLight(true);
                }
            }

            if (NeedsDoorOpened)
            {
                if (secondsSinceFinished == 0f) SoundFinishAlarm();
                secondsSinceFinished += seconds;
                if (secondsSinceFinished >= DoorWarningSeconds)
                {
                    NeedsDoorOpened = false;
                    KitchenNoise noise = FindObjectOfType<KitchenNoise>();
                    if (noise != null) noise.MicrowaveAlarmTimedOut();
                }
            }

            bool wasCooking = IsCooking;
            float previousWait = closedWait;
            if (IsOpen || food == null || food.IsHeld || food.IsCooked)
            {
                closedWait = 0f;
            }
            else
            {
                closedWait += seconds;
            }
            IsCooking = !IsOpen && food != null && !food.IsHeld && !food.IsCooked && !IsFinished && closedWait >= startDelay;
            if (IsCooking && !wasCooking && beepSource != null && startBeep != null)
            {
                beepSource.PlayOneShot(startBeep, 0.55f);
            }
            if (IsCooking)
            {
                float cookingTime = seconds;
                if (previousWait < startDelay)
                {
                    cookingTime = Mathf.Max(0f, closedWait - startDelay);
                }
                food.heatedSeconds = Mathf.Min(cookingSeconds, food.heatedSeconds + cookingTime);
                RemainingSeconds = Mathf.Max(0f, cookingSeconds - food.heatedSeconds);
                turntable.Rotate(Vector3.up, plateSpeed * cookingTime, Space.Self);
                if (RemainingSeconds == 0f)
                {
                    IsCooking = false;
                    IsFinished = true;
                    food.Cook();
                    SetLight(true);
                    secondsSinceFinished = 0f;
                    NeedsDoorOpened = true;
                }
            }
            else if (food == null)
            {
                RemainingSeconds = cookingSeconds;
            }

            if (cookingSound != null)
            {
                if (IsCooking && !cookingSound.isPlaying)
                {
                    cookingSound.Play();
                }
                float targetVolume = 0f;
                if (IsCooking) targetVolume = motorVolume;
                cookingSound.volume = Mathf.MoveTowards(cookingSound.volume, targetVolume, motorVolume * seconds / 0.25f);
                if (!IsCooking && cookingSound.volume <= 0.001f)
                {
                    cookingSound.Stop();
                }
            }

            if (display != null)
            {
                display.Show(RemainingSeconds);
            }
            UpdateAlarm();
            UpdateSteam(seconds);
        }

        void OpenDoor()
        {
            NeedsDoorOpened = false;
            if (alarmPlaying && beepSource != null) beepSource.Stop();
            lightWait = 0f;
            SetLight(false);
            if (food == null)
            {
                return;
            }

            if (!food.IsCooked)
            {
                trappedSteam = 0f;
                return;
            }
            food.ShowSteam();
            steamTime = steamSeconds;
            steamParticles = 0f;
            if (chamberSteam != null)
            {
                chamberSteam.transform.position = food.SteamPosition();
                chamberSteam.Play();
                int count = chamberSteam.GetParticles(steamPuffs);
                for (int i = 0; i < count; i++)
                {
                    steamPuffs[i].velocity = transform.forward * 0.32f;
                }
                chamberSteam.SetParticles(steamPuffs, count);
            }
        }

        void ResetUnfinishedCycle()
        {
            closedWait = 0f;
            food.heatedSeconds = 0f;
            RemainingSeconds = cookingSeconds;
            trappedSteam = 0f;
        }

        void SoundFinishAlarm()
        {
            if (beepSource != null && beep != null)
            {
                PrepareAlarm();
                beepSource.clip = beep;
                beepSource.loop = false;
                beepSource.Play();
                alarmPlaying = true;
            }
        }

        void PrepareAlarm()
        {
            beep.LoadAudioData();
            float[] samples = new float[beep.samples * beep.channels];
            if (!beep.GetData(samples, 0)) return;
            int blockSize = Mathf.Max(1, beep.frequency / 100) * beep.channels;
            beepLevels = new float[Mathf.CeilToInt((float)samples.Length / blockSize)];
            float loudest = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                int block = i / blockSize;
                beepLevels[block] = Mathf.Max(beepLevels[block], Mathf.Abs(samples[i]));
                loudest = Mathf.Max(loudest, Mathf.Abs(samples[i]));
            }
            for (int i = 0; i < beepLevels.Length; i++)
            {
                beepLevels[i] /= Mathf.Max(0.001f, loudest);
            }
        }

        void UpdateAlarm()
        {
            bool beeping = false;
            if (alarmPlaying)
            {
                alarmPlaying = beepSource != null && beepSource.isPlaying;
                if (alarmPlaying && beepLevels != null)
                {
                    int block = Mathf.Clamp(Mathf.FloorToInt(beepSource.time * 100f), 0, beepLevels.Length - 1);
                    beeping = beepLevels[block] > 0.12f;
                }
            }
            if (vibration != null) vibration.SetTimerBeep(beeping);
            if (display != null) display.SetDigitsVisible(!alarmPlaying || beeping);
        }

        void UpdateSteam(float seconds)
        {
            if (chamberSteam == null) return;
            if (!IsOpen)
            {
                if (food == null || food.heatedSeconds < 1f) return;
                trappedSteam = Mathf.Min(1f, trappedSteam + seconds * 0.2f);
                return;
            }
            else
            {
                if (trappedSteam <= 0f || door.Angle < 8f || food == null || !food.IsCooked) return;
                float released = Mathf.Min(trappedSteam, seconds * 0.5f);
                trappedSteam -= released;
                steamParticles += released * 34f;
            }
            if (!chamberSteam.isPlaying) chamberSteam.Play();
            int count = Mathf.FloorToInt(steamParticles);
            steamParticles -= count;
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmitParams puff = new ParticleSystem.EmitParams();
                Vector3 position = new Vector3(Random.Range(-0.12f, 0.20f), Random.Range(0.22f, 0.30f), 0.02f);
                puff.velocity = Vector3.zero;
                if (IsOpen)
                {
                    position.z = 0.16f;
                    position.x = Mathf.Lerp(-0.12f, position.x, Mathf.Clamp01(door.Angle / 75f));
                    puff.velocity = transform.forward * 0.32f;
                }
                puff.position = transform.TransformPoint(position);
                chamberSteam.Emit(puff, 1);
            }
        }

        void SetLight(bool on)
        {
            if (insideLight != null)
            {
                insideLight.enabled = on;
                if (interiorFill != null) interiorFill.enabled = on;
            }
            if (lamp != null && lightIsOn != on)
            {
                if (on)
                {
                    lamp.sharedMaterial = lampOn;
                }
                else
                {
                    lamp.sharedMaterial = lampOff;
                }
            }
            lightIsOn = on;
        }

        internal bool IsInteriorHit(RaycastHit hit)
        {
            Transform surface = hit.collider.transform;
            if (!surface.IsChildOf(transform) || surface.IsChildOf(door.transform)) return false;

            // The inner faces of the casing point toward the space above the turntable.
            Vector3 center = turntable.position + Vector3.Project(door.transform.position - turntable.position, transform.up);
            return Vector3.Dot(hit.normal, center - hit.point) > 0f;
        }

        bool DoorIsAjar => door != null && door.Angle > 0f;

        internal bool CanPutFood(MicrowaveFood item) => DoorIsAjar && item != null && food == null;
        internal bool CanTakeFood(MicrowaveFood item) => DoorIsAjar && item != null && food == item;

        public bool PutFood(MicrowaveFood item)
        {
            if (!CanPutFood(item))
            {
                return false;
            }
            food = item;
            SetupSteamFlow(food.steam);
            item.StopCooling();
            food.Place();
            food.transform.SetParent(turntable, true);
            food.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            food.transform.localRotation = Quaternion.identity;
            IsFinished = food.IsCooked;
            RemainingSeconds = Mathf.Max(0f, cookingSeconds - food.heatedSeconds);
            return true;
        }

        public bool TakeFood(MicrowaveFood item)
        {
            if (!CanTakeFood(item))
            {
                return false;
            }

            item.StartCooling();
            if (!item.IsCooked) ResetUnfinishedCycle();
            food = null;
            item.transform.SetParent(null, true);
            IsFinished = false;
            steamTime = 0f;
            return true;
        }

        void OnDisable()
        {
            NeedsDoorOpened = false;
            IsCooking = false;
            if (food != null && !food.IsCooked) ResetUnfinishedCycle();
            alarmPlaying = false;
            if (beepSource != null) beepSource.Stop();
            UpdateAlarm();
            if (cookingSound != null)
            {
                cookingSound.Stop();
            }
        }
    }
}
