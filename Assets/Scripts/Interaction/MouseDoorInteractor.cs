using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(25)]
    public class MouseDoorInteractor : MonoBehaviour
    {
        public Camera interactionCamera;
        public bool useCenterAim;
        public bool followHandleArc;
        public Vector3 HeldPoint { get { return Held.Door.transform.TransformPoint(heldLocalPoint); } }
        public float reach = 4.5f;
        public Transform interactionOrigin;
        public float degreesPerScreenHeight = 210f;
        public LayerMask interactionLayers = ~0;
        public FridgeDoorHandle Hovered { get; private set; }
        public FridgeDoorHandle Held { get; private set; }
        public bool HoldingMicrowave { get { return Held != null && usingMicrowaveControls; } }
        public Vector2 DragAxis { get; private set; } = Vector2.right;
        public Camera InteractionCamera { get { return interactionCamera; } }

        Vector2 lastPointer;
        Vector2 pendingMovement;
        Vector3 hoverPoint;
        Vector3 heldLocalPoint;
        FridgeDoor microwaveToFollow;
        bool usingMicrowaveControls;
        bool dragging;
        FirstPersonController firstPersonController;

        void Awake()
        {
            if (interactionCamera == null)
            {
                interactionCamera = GetComponent<Camera>();
            }

            firstPersonController = GetComponentInParent<FirstPersonController>();
        }

        ProductInteractor ingredients;

        void Start()
        {
            ingredients = GetComponent<ProductInteractor>();
        }

        void LateUpdate()
        {
            if (interactionCamera == null)
            {
                return;
            }

            if (Time.timeScale == 0f || Input.GetKeyDown(KeyCode.Escape))
            {
                Release(true);
                return;
            }

            FollowMicrowave();

            Vector2 pointer = Input.mousePosition;
            if (useCenterAim) pointer = interactionCamera.pixelRect.center;

            if (Held != null)
            {
                DragHandle(pointer);
                return;
            }

            if (ingredients != null && ingredients.HasProductInteractionPriority)
            {
                Hovered = null;
                return;
            }

            FindHandle(pointer);
            if (Hovered != null && Input.GetMouseButtonDown(0) &&
                (ingredients == null || !ingredients.IsCarryingIngredient))
            {
                GrabHandle(pointer);
            }
        }

        void FindHandle(Vector2 pointer)
        {
            Hovered = null;
            Physics.SyncTransforms();
            Ray ray = interactionCamera.ScreenPointToRay(pointer);
            RaycastHit hit = new RaycastHit();
            float rayDistance = reach;
            if (interactionOrigin != null)
            {
                rayDistance = rayDistance + Vector3.Distance(interactionCamera.transform.position, interactionOrigin.position);
            }

            RaycastHit[] hits = Physics.RaycastAll(ray, rayDistance, interactionLayers, QueryTriggerInteraction.Collide);
            bool found = false;
            float closestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider candidate = hits[i].collider;
                if (candidate.isTrigger && candidate.GetComponentInParent<ProductInteractable>() != null)
                {
                    continue;
                }

                if (hits[i].distance < closestDistance)
                {
                    hit = hits[i];
                    closestDistance = hit.distance;
                    found = true;
                }
            }

            if (!found)
            {
                return;
            }

            FridgeDoorHandle handle = hit.collider.GetComponentInParent<FridgeDoorHandle>();
            if (handle == null)
            {
                FridgeDoor door = hit.collider.GetComponentInParent<FridgeDoor>();
                if (door != null)
                {
                    handle = door.GetComponentInChildren<FridgeDoorHandle>();
                }
            }

            if (handle != null && handle.Door != null && handle.Door.isActiveAndEnabled
                && DistanceToObject(hit.point) <= reach)
            {
                Hovered = handle;
                hoverPoint = hit.point;
            }
        }

        void GrabHandle(Vector2 pointer)
        {
            Held = Hovered;
            lastPointer = pointer;
            pendingMovement = Vector2.zero;
            FridgeDoor door = Held.Door;
            usingMicrowaveControls = !followHandleArc && door.GetComponentInParent<Microwave>() != null;
            dragging = !usingMicrowaveControls;
            heldLocalPoint = door.transform.InverseTransformPoint(hoverPoint);
            StopFollowingMicrowave();
            if (usingMicrowaveControls && useCenterAim && firstPersonController != null)
            {
                microwaveToFollow = door;
            }

            Vector3 localHandle = door.transform.InverseTransformPoint(Held.transform.position);
            Vector2 start = interactionCamera.WorldToScreenPoint(door.PointAtAngle(localHandle, 10f));
            Vector2 end = interactionCamera.WorldToScreenPoint(door.PointAtAngle(localHandle, 90f));
            Vector2 direction = end - start;
            DragAxis = Vector2.right;

            if (direction.sqrMagnitude > 16f)
            {
                DragAxis = direction.normalized;
            }

            if (dragging)
            {
                door.BeginHold();
            }
        }

        void FollowMicrowave()
        {
            if (microwaveToFollow == null || !microwaveToFollow.isActiveAndEnabled)
            {
                StopFollowingMicrowave();
                return;
            }

            Vector3 point = microwaveToFollow.transform.TransformPoint(heldLocalPoint);
            if (DistanceToObject(point) > reach + 0.5f)
            {
                StopFollowingMicrowave();
                return;
            }

            firstPersonController.AimAtPoint(point);
            if (Held == null && !microwaveToFollow.IsMoving)
            {
                StopFollowingMicrowave();
            }
        }

        internal void StopFollowingMicrowave()
        {
            microwaveToFollow = null;
        }

        void DragHandle(Vector2 pointer)
        {
            FridgeDoor door = Held.Door;
            if (door == null || !door.isActiveAndEnabled || (dragging && !door.IsHeld))
            {
                Release(true);
                return;
            }

            Vector3 heldPoint = door.transform.TransformPoint(heldLocalPoint);
            if (DistanceToObject(heldPoint) > reach + 0.5f)
            {
                Release(true);
                return;
            }

            bool buttonHeld = Input.GetMouseButton(0);
            if (!buttonHeld && !usingMicrowaveControls)
            {
                Release(false);
                return;
            }

            if (followHandleArc)
            {
                door.HoldAtAngle(FindPointerAngle(door, pointer));
                return;
            }

            bool relativeInput = useCenterAim || (usingMicrowaveControls && Cursor.lockState == CursorLockMode.Locked);
            Vector2 movement = ReadMouseMovement(pointer, relativeInput);
            UpdateDrag(door, movement);
            if (!buttonHeld)
            {
                Release(false);
            }
        }

        void UpdateDrag(FridgeDoor door, Vector2 movement)
        {
            float viewHeight = Mathf.Max(1, interactionCamera.pixelHeight);
            if (!dragging)
            {
                pendingMovement += movement;
                float threshold = Mathf.Clamp(viewHeight * 0.004f, 3f, 8f);
                if (pendingMovement.sqrMagnitude < threshold * threshold)
                {
                    return;
                }

                dragging = true;
                door.BeginHold(0.025f);
                movement = pendingMovement;
            }

            float drag = Vector2.Dot(movement, DragAxis);
            float degrees = drag * degreesPerScreenHeight / Mathf.Max(1, Screen.height);
            if (usingMicrowaveControls)
            {
                degrees = drag * degreesPerScreenHeight * 2f / viewHeight;
            }
            door.DragBy(degrees);
        }

        Vector2 ReadMouseMovement(Vector2 pointer, bool relativeInput)
        {
            Vector2 movement = pointer - lastPointer;
            lastPointer = pointer;
            if (relativeInput)
            {
                movement = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
            }
            return movement;
        }

        float FindPointerAngle(FridgeDoor door, Vector2 pointer)
        {
            float bestAngle = door.Angle;
            float bestDistance = float.MaxValue;
            for (float angle = 0f; angle <= door.MaximumAngle; angle += .25f)
            {
                Vector3 screenPoint = interactionCamera.WorldToScreenPoint(door.PointAtAngle(heldLocalPoint, angle));
                if (screenPoint.z <= 0f) continue;
                float distance = ((Vector2)screenPoint - pointer).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestAngle = angle;
                }
            }
            return bestAngle;
        }

        float DistanceToObject(Vector3 point)
        {
            Vector3 origin = interactionCamera.transform.position;
            if (interactionOrigin != null)
            {
                origin = interactionOrigin.position;
            }

            return Vector3.Distance(origin, point);
        }

        void Release(bool cancelMomentum)
        {
            if (cancelMomentum)
            {
                StopFollowingMicrowave();
            }

            FridgeDoor door = null;
            if (Held != null)
            {
                door = Held.Door;
            }

            Held = null;
            Hovered = null;
            if (door == null || !door.isActiveAndEnabled)
            {
                return;
            }

            if (dragging)
            {
                float closeAssistAngle = 0f;
                if (usingMicrowaveControls)
                {
                    closeAssistAngle = 12f;
                }
                door.EndHold(cancelMomentum, closeAssistAngle);
            }
            else if (!cancelMomentum)
            {
                door.ToggleGently(0.8f);
            }
        }

        void OnDisable()
        {
            Release(true);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                Release(true);
            }
        }
    }
}
