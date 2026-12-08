using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(-60)]
    public class CabinetPart : MonoBehaviour
    {
        [SerializeField] Transform cabinetRoot;
        public Transform CabinetRoot
        {
            get
            {
                if (cabinetRoot != null) return cabinetRoot;
                if (transform.parent != null) return transform.parent;
                return transform;
            }
        }

        public bool slidesOut;
        public float openingDirection = -1f;
        public float maximumOpen = 100f;
        public float moveSpeed = 360f;
        public FridgeDoor hingedDoor;
        [SerializeField] AudioClip drawerCloseClip;
        [SerializeField] AudioClip drawerSlamClip;

        public bool LastDrawerCloseWasSlam { get; private set; }

        public float OpenTravel
        {
            get
            {
                if (hingedDoor != null) return hingedDoor.MaximumAngle;
                return maximumOpen;
            }
        }

        public float OpenAmount
        {
            get
            {
                if (hingedDoor != null) return hingedDoor.Angle;
                return currentOpen;
            }
        }

        public bool IsSliding
        {
            get { return slidesOut && currentOpen != targetOpen; }
        }

        public bool IsHeld
        {
            get
            {
                if (hingedDoor != null)
                {
                    return hingedDoor.IsHeld;
                }

                return isHeld;
            }
        }

        public bool IsOpen
        {
            get
            {
                if (hingedDoor != null)
                {
                    return hingedDoor.IsOpen;
                }

                if (!isHeld && Mathf.Abs(targetOpen - currentOpen) > 0.001f)
                {
                    return targetOpen > maximumOpen * 0.5f;
                }

                return currentOpen > maximumOpen * 0.5f;
            }
        }

        public bool ClickCloses
        {
            get
            {
                if (hingedDoor != null) return hingedDoor.ClickCloses;
                if (!isHeld && targetOpen != currentOpen) return targetOpen > 0f;
                return currentOpen > 0f;
            }
        }

        bool closingDrag;
        bool isHeld;
        Vector3 closedPosition;
        Quaternion closedRotation;
        float currentOpen;
        float targetOpen;
        bool initialized;
        bool drawerCloseFeedback;
        bool drawerWasOpen;
        bool drawerWillSlam;
        float drawerVelocity;
        float drawerClosingSpeed;
        KitchenNoise kitchenNoise;

        void Awake()
        {
            Initialize();
        }

        void Initialize()
        {
            if (initialized)
            {
                return;
            }

            closedPosition = transform.localPosition;
            closedRotation = transform.localRotation;
            initialized = true;
        }

        void Start()
        {
            if (slidesOut)
            {
                kitchenNoise = FindObjectOfType<KitchenNoise>();
            }
        }

        public void BeginHold()
        {
            closingDrag = false;
            if (hingedDoor != null)
            {
                hingedDoor.BeginHold();
                return;
            }

            Initialize();
            isHeld = true;
            targetOpen = currentOpen;
            ResetDrawerMotion();
        }

        public void DragBy(float amount)
        {
            if (amount != 0f) closingDrag = amount < 0f;
            if (hingedDoor != null)
            {
                hingedDoor.DragBy(amount);
                return;
            }

            if (!isHeld)
            {
                return;
            }

            float nextOpen = Mathf.Clamp(targetOpen + amount, 0f, maximumOpen);
            if (slidesOut)
            {
                UpdateDrawerImpact(amount, nextOpen);
            }

            targetOpen = nextOpen;
        }

        void UpdateDrawerImpact(float amount, float nextOpen)
        {
            drawerCloseFeedback = true;
            if (amount > 0f)
            {
                drawerClosingSpeed = 0f;
            }
            else if (amount < 0f)
            {
                float speed = Mathf.Min(moveSpeed, -amount / Mathf.Max(0.008f, Time.deltaTime));
                drawerClosingSpeed = Mathf.Max(drawerClosingSpeed, speed);
            }

            if (nextOpen > 0f)
            {
                drawerWillSlam = false;
            }
            else if (targetOpen > 0f)
            {
                drawerWillSlam = IsFastDrawerClose();
            }
        }

        bool IsFastDrawerClose()
        {
            return drawerClosingSpeed > moveSpeed * 0.55f;
        }

        public void HoldAtOpen(float amount)
        {
            if (hingedDoor != null) { hingedDoor.HoldAtAngle(amount); return; }
            if (IsHeld) targetOpen = Mathf.Clamp(amount,0f,maximumOpen);
        }

        public void EndHold(bool cancelMomentum = false)
        {
            if (hingedDoor != null)
            {
                bool finishClose = hingedDoor.IsHeld && !cancelMomentum && closingDrag &&
                    OpenAmount > 0f && OpenAmount <= OpenTravel * 0.15f &&
                    hingedDoor.AngularSpeed < hingedDoor.SlamSpeed;
                hingedDoor.EndHold(cancelMomentum);
                if (finishClose) hingedDoor.CloseGently();
                return;
            }

            isHeld = false;
            bool nearClosed = closingDrag && targetOpen <= maximumOpen * 0.15f;
            if (slidesOut && drawerCloseFeedback && !cancelMomentum)
            {
                if (targetOpen > 0f && IsFastDrawerClose())
                {
                    targetOpen = Mathf.Max(0f, targetOpen - drawerClosingSpeed * 0.11f);
                    drawerWillSlam = targetOpen == 0f;
                }

                if (nearClosed) targetOpen = 0f;
                return;
            }

            if (!cancelMomentum && nearClosed)
            {
                targetOpen = 0f;
                return;
            }
            targetOpen = currentOpen;
            ResetDrawerMotion();
        }

        void ResetDrawerMotion()
        {
            LastDrawerCloseWasSlam = false;
            drawerVelocity = 0f;
            drawerClosingSpeed = 0f;
            drawerWillSlam = false;
            drawerCloseFeedback = false;
        }

        public void Toggle()
        {
            if (hingedDoor != null)
            {
                if (ClickCloses) hingedDoor.CloseGently();
                else hingedDoor.ToggleGently();
                return;
            }

            Initialize();
            isHeld = false;
            ResetDrawerMotion();
            drawerCloseFeedback = slidesOut;
            if (ClickCloses)
            {
                targetOpen = 0f;
            }
            else
            {
                targetOpen = maximumOpen;
            }
        }

        public Vector3 PointAtOpen(Vector3 localPoint, float amount)
        {
            if (hingedDoor != null)
            {
                return hingedDoor.PointAtAngle(localPoint, amount);
            }

            Initialize();

            Vector3 position = closedPosition;
            Quaternion rotation = closedRotation;
            if (slidesOut)
            {
                position += Vector3.forward * amount;
            }
            else
            {
                rotation *= Quaternion.AngleAxis(openingDirection * amount, Vector3.up);
            }

            Vector3 point = position + rotation * Vector3.Scale(localPoint, transform.localScale);
            if (transform.parent != null)
            {
                return transform.parent.TransformPoint(point);
            }

            return point;
        }

        void LateUpdate()
        {
            if (hingedDoor != null || Time.deltaTime <= 0f)
            {
                return;
            }

            if (slidesOut)
            {
                MoveDrawer(Time.deltaTime);
                return;
            }

            currentOpen = Mathf.MoveTowards(currentOpen, targetOpen, moveSpeed * Time.deltaTime);
            transform.localRotation = closedRotation * Quaternion.AngleAxis(openingDirection * currentOpen, Vector3.up);
        }

        void MoveDrawer(float seconds)
        {
            drawerClosingSpeed *= Mathf.Exp(-seconds / 0.1f);
            if (drawerWillSlam)
            {
                currentOpen = Mathf.MoveTowards(currentOpen, 0f, moveSpeed * seconds);
                drawerVelocity = 0f;
            }
            else if (drawerCloseFeedback)
            {
                currentOpen = Mathf.SmoothDamp(currentOpen, targetOpen, ref drawerVelocity, 0.035f, moveSpeed, seconds);
                if (Mathf.Abs(currentOpen - targetOpen) <= maximumOpen * 0.001f)
                {
                    currentOpen = targetOpen;
                    drawerVelocity = 0f;
                }
            }
            else
            {
                currentOpen = Mathf.MoveTowards(currentOpen, targetOpen, moveSpeed * seconds);
            }

            transform.localPosition = closedPosition + Vector3.forward * currentOpen;
            if (currentOpen >= maximumOpen * 0.02f)
            {
                drawerWasOpen = true;
            }
            else if (currentOpen == 0f && drawerWasOpen)
            {
                drawerWasOpen = false;
                if (drawerCloseFeedback)
                {
                    PlayDrawerClose();
                }
            }
        }

        void PlayDrawerClose()
        {
            LastDrawerCloseWasSlam = drawerWillSlam;
            if (drawerWillSlam)
            {
                if (drawerSlamClip != null)
                {
                    AudioSource.PlayClipAtPoint(drawerSlamClip, transform.position, 0.8f);
                }

                if (kitchenNoise != null)
                {
                    kitchenNoise.AddDrawerSlamNoise();
                }
            }
            else
            {
                if (drawerCloseClip != null)
                {
                    AudioSource.PlayClipAtPoint(drawerCloseClip, transform.position, 0.3f);
                }

                if (kitchenNoise != null)
                {
                    kitchenNoise.AddDrawerCloseNoise(this);
                }
            }
        }

        void OnDisable()
        {
            EndHold(true);
        }
    }
}
