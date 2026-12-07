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

        CabinetPart heldPart;
        Vector2 dragAxis;
        Vector2 lastPointer;
        Vector2 pendingMovement;
        Vector3 heldLocalPoint;
        bool dragging;
        bool movedSinceGrab;
        ProductInteractor ingredients;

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
        }

        void LateUpdate()
        {
            Hovered = null;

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
                return;
            }

            if (ingredients != null && ingredients.HasProductInteractionPriority)
            {
                return;
            }

            Vector2 pointer = Input.mousePosition;
            if (useCenterAim) pointer = interactionCamera.pixelRect.center;

            FindPart(pointer);
        }

        void FindPart(Vector2 pointer)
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
            if (part == null || !part.isActiveAndEnabled || DistanceToObject(hit.point) > reach)
            {
                return;
            }

            Hovered = part;
            if (Input.GetMouseButtonDown(0) &&
                (ingredients == null || !ingredients.IsCarryingIngredient))
            {
                GrabPart(part, hit.point, pointer);
            }
        }

        void GrabPart(CabinetPart part, Vector3 hitPoint, Vector2 pointer)
        {
            heldPart = part;
            heldLocalPoint = part.transform.InverseTransformPoint(hitPoint);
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
                return Vector2.down;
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
                float threshold = Mathf.Clamp(viewHeight * 0.005f, 3f, 10f);
                if (pendingMovement.sqrMagnitude >= threshold * threshold)
                {
                    movedSinceGrab = true;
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

        void Release(bool cancelMomentum = false)
        {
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
