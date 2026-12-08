using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(25)]
    public class MouseCabinetInteractor : MonoBehaviour
    {
        public Camera interactionCamera;
        public bool useCenterAim;
        public float reach = 5.5f;
        [SerializeField] float drawerDragSensitivity = 1.8f;
        [SerializeField] float cabinetDragSensitivity = 1.2f;
        public Transform interactionOrigin;
        public CabinetPart Hovered { get; private set; }
        public CabinetPart Held { get { return heldPart; } }

        public bool IsFollowingDrawer
        {
            get { return drawerToFollow != null && drawerToFollow.isActiveAndEnabled; }
        }
        public Vector3 DrawerAimPoint
        {
            get { return drawerToFollow.transform.TransformPoint(heldLocalPoint); }
        }

        CabinetPart heldPart;
        CabinetPart drawerToFollow;
        Vector2 dragAxis;
        Vector2 lastPointer;
        Vector2 pendingMovement;
        Vector3 heldLocalPoint;
        bool dragging;
        bool movedSinceGrab;
        ProductInteractor ingredients;
        CabinetPart[] cabinetParts;

        void Awake()
        {
            if (interactionCamera == null)
            {
                interactionCamera = GetComponent<Camera>();
            }
        }

        void Start()
        {
            ingredients = GetComponent<ProductInteractor>();
            cabinetParts = FindObjectsOfType<CabinetPart>();
        }

        void Update()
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

            if (heldPart != null)
            {
                DragPart();
            }
        }

        void LateUpdate()
        {
            Hovered = null;

            if (drawerToFollow != null && heldPart == null &&
                (!drawerToFollow.isActiveAndEnabled || !drawerToFollow.IsSliding))
            {
                StopFollowingDrawer();
            }

            if (interactionCamera == null || heldPart != null || Time.timeScale == 0f ||
                Input.GetKeyDown(KeyCode.Escape))
            {
                return;
            }

            bool pressed = Input.GetMouseButtonDown(0);
            if (ingredients != null && ingredients.HasProductInteractionPriority)
            {
                if (!ingredients.IsCarryingIngredient) return;
                pressed = false;
            }

            FindPart(AimPoint(), pressed);
        }

        Vector2 AimPoint()
        {
            if (useCenterAim) return interactionCamera.pixelRect.center;
            return Input.mousePosition;
        }

        public bool TryCloseWhileCarrying()
        {
            if (!isActiveAndEnabled || interactionCamera == null || heldPart != null) return false;
            FindPart(AimPoint(), true);
            return heldPart != null;
        }

        void FindPart(Vector2 pointer, bool pressed)
        {
            Hovered = null;
            Ray ray = interactionCamera.ScreenPointToRay(pointer);
            RaycastHit hit;
            Physics.SyncTransforms();
            float rayDistance = reach;
            if (interactionOrigin != null)
            {
                rayDistance = rayDistance + Vector3.Distance(interactionCamera.transform.position, interactionOrigin.position);
            }

            if (!Physics.Raycast(ray, out hit, rayDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            if (hit.collider.GetComponentInParent<ProductInteractable>() != null)
            {
                return;
            }

            CabinetPart part = hit.collider.GetComponentInParent<CabinetPart>();
            Vector3 grabPoint = hit.point;
            if (part == null)
            {
                if (ingredients != null && ingredients.TargetedProduct != null && !ingredients.IsCarryingIngredient) return;
                part = OpenDoorBeside(hit.collider.transform, hit.point);
                if (part != null) grabPoint = part.transform.position;
            }
            if (part == null || !part.isActiveAndEnabled || DistanceToObject(hit.point) > reach)
            {
                return;
            }

            Hovered = part;
            if (pressed &&
                (part.ClickCloses || ingredients == null || !ingredients.IsCarryingIngredient))
            {
                GrabPart(part, grabPoint, pointer);
            }
        }

        CabinetPart OpenDoorBeside(Transform surface, Vector3 point)
        {
            Transform cabinet = surface.parent;
            if (cabinet == null) return null;

            CabinetPart nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (CabinetPart part in cabinetParts)
            {
                if (part == null || part.slidesOut || !part.isActiveAndEnabled ||
                    part.transform.parent != cabinet || !part.ClickCloses) continue;

                float distance = (part.transform.position - point).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = part;
                }
            }
            return nearest;
        }

        void GrabPart(CabinetPart part, Vector3 hitPoint, Vector2 pointer)
        {
            heldPart = part;
            heldLocalPoint = part.transform.InverseTransformPoint(hitPoint);
            drawerToFollow = null;
            if (useCenterAim && part.slidesOut)
            {
                drawerToFollow = part;
            }
            lastPointer = pointer;
            pendingMovement = Vector2.zero;
            dragging = false;
            movedSinceGrab = false;
            dragAxis = GetDragAxis(part);
        }

        Vector2 GetDragAxis(CabinetPart part)
        {
            if (part.slidesOut)
            {
                Vector3 closed = part.PointAtOpen(heldLocalPoint, 0f);
                Vector3 open = part.PointAtOpen(heldLocalPoint, part.OpenTravel);
                Vector3 slide = interactionCamera.transform.InverseTransformDirection(open - closed);
                Vector2 pull = new Vector2(slide.x, slide.y);
                if (pull.sqrMagnitude < slide.sqrMagnitude * 0.01f) return Vector2.down;
                return pull.normalized;
            }

            Vector3 localHandle = heldLocalPoint;
            Renderer[] pieces = part.GetComponentsInChildren<Renderer>();
            foreach (Renderer piece in pieces)
            {
                if (piece.name == "Door handle")
                {
                    localHandle = part.transform.InverseTransformPoint(piece.bounds.center);
                    break;
                }
            }

            float travel = part.OpenTravel;
            Vector2 start = interactionCamera.WorldToScreenPoint(part.PointAtOpen(localHandle, travel * 0.1f));
            Vector2 end = interactionCamera.WorldToScreenPoint(part.PointAtOpen(localHandle, travel * 0.85f));
            Vector2 direction = end - start;
            if (direction.sqrMagnitude > 16f)
            {
                return direction.normalized;
            }

            return Vector2.right * Mathf.Sign(part.openingDirection);
        }

        void DragPart()
        {
            Vector3 heldPoint = heldPart.transform.TransformPoint(heldLocalPoint);
            if (!heldPart.isActiveAndEnabled || (dragging && !heldPart.IsHeld) ||
                DistanceToObject(heldPoint) > reach + 0.5f)
            {
                Release(true);
                return;
            }

            UpdateDrag(ReadMouseMovement());
            if (!Input.GetMouseButton(0))
            {
                Release();
            }
        }

        Vector2 ReadMouseMovement()
        {
            Vector2 pointer = Input.mousePosition;
            Vector2 movement = pointer - lastPointer;
            lastPointer = pointer;
            if (useCenterAim || Cursor.lockState == CursorLockMode.Locked)
            {
                movement = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
            }

            return movement;
        }

        void UpdateDrag(Vector2 movement)
        {
            float viewHeight = Mathf.Max(1, interactionCamera.pixelHeight);
            float drag = Vector2.Dot(movement, dragAxis);
            if (!dragging)
            {
                pendingMovement += movement;
                float threshold = Mathf.Clamp(viewHeight * 0.012f, 8f, 18f);
                if (pendingMovement.sqrMagnitude >= threshold * threshold)
                {
                    movedSinceGrab = true;
                }

                if (heldPart.slidesOut && Mathf.Abs(dragAxis.x) > 0.7f &&
                    Mathf.Abs(pendingMovement.y) >= threshold &&
                    Mathf.Abs(pendingMovement.y) > 2f * Mathf.Abs(pendingMovement.x))
                {
                    dragAxis = Vector2.down;
                }

                drag = Vector2.Dot(pendingMovement, dragAxis);
                if (Mathf.Abs(drag) < threshold)
                {
                    return;
                }

                heldPart.BeginHold();
                dragging = true;
            }

            float sensitivity = cabinetDragSensitivity;
            if (heldPart.slidesOut)
            {
                sensitivity = drawerDragSensitivity;
            }

            heldPart.DragBy(drag * heldPart.OpenTravel * 3f * sensitivity / viewHeight);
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

        public void StopFollowingDrawer()
        {
            drawerToFollow = null;
        }

        void Release(bool cancelMomentum = false)
        {
            if (cancelMomentum)
            {
                StopFollowingDrawer();
            }

            if (heldPart == null)
            {
                return;
            }

            if (dragging)
            {
                heldPart.EndHold(cancelMomentum);
            }
            else if (!cancelMomentum && !movedSinceGrab)
            {
                heldPart.Toggle();
            }

            heldPart = null;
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
