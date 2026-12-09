using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(20)]
    public partial class ProductInteractor : MonoBehaviour
    {
        [SerializeField] Camera interactionCamera;
        [SerializeField] Transform interactionOrigin;
        [SerializeField] Transform holdPoint;
        KitchenHud kitchenHud;
        FirstPersonController firstPersonController;
        KitchenNoise kitchenNoise;
        [SerializeField] AssemblyTable assemblyTable;
        [SerializeField] SandwichAssembly sandwichAssembly;
        [SerializeField] bool handleInputDirectly = true;
        [SerializeField] AudioSource itemAudioSource;
        [SerializeField] AudioClip pickupClip;
        [SerializeField] AudioClip placeClip;
        [SerializeField] AudioClip dropClip;
        [SerializeField] [Range(0f, 1f)] float itemVolume = 0.25f;
        [SerializeField] float dropDistance = 1.5f;
        [SerializeField] float dropSurfaceOffset = 0.3f;
        [SerializeField] float dropRayHeight = 1.5f;
        [SerializeField] float dropRayDistance = 3f;
        [SerializeField] float baseHorizontalReach = 4f;
        [SerializeField] float lowProductReachBonus = 1f;
        [SerializeField] float lowProductHeightThreshold = 0.25f;
        [SerializeField] float raycastMaxDistance = 10f;
        [SerializeField] float maxTargetAngle = 12f;
        [SerializeField] float targetGracePeriod = 0.35f;
        [SerializeField] float switchScoreMargin = 1.25f;
        [SerializeField] float horizontalDistanceScoreWeight = 0.15f;
        [SerializeField] LayerMask interactionLayers = ~0;

        public ProductInteractable TargetedProduct { get; private set; }
        public ProductInteractable HeldProduct { get; private set; }

        public bool HasProductInteractionPriority
        {
            get
            {
                return isActiveAndEnabled && (HeldProduct != null || TargetedProduct != null
                    || productInteractionFrame == Time.frameCount);
            }
        }

        public bool HasAssemblyTable
        {
            get
            {
                return assemblyTable != null || sandwichAssembly != null;
            }
        }

        float lastTargetedTime;
        int productInteractionFrame = -1;
        MouseDoorInteractor doors;
        MouseCabinetInteractor cabinets;
        MouseFoodInteractor food;

        public Transform HoldPoint { get { return holdPoint; } }

        public bool IsCarryingIngredient
        {
            get { return isActiveAndEnabled && HeldProduct != null; }
        }

       
        void Awake()
        {
            if (interactionCamera == null)
            {
                interactionCamera = GetComponent<Camera>();
            }

            kitchenHud = GetComponent<KitchenHud>();
            firstPersonController = GetComponentInParent<FirstPersonController>();
            kitchenNoise = FindObjectOfType<KitchenNoise>();
            doors = GetComponent<MouseDoorInteractor>();
            cabinets = GetComponent<MouseCabinetInteractor>();
            food = GetComponent<MouseFoodInteractor>();

            if (kitchenHud == null)
            {
                Debug.LogWarning(
                    "KitchenHud not found on ProductInteractor object."
                );
            }
        }


        void LateUpdate()
        {
            if (interactionCamera == null) return;
            if (food != null && food.InteractionFrame == Time.frameCount) return;

            if (Time.timeScale == 0f || Input.GetKeyDown(KeyCode.Escape))
            {
                if (sandwichAssembly == null || !sandwichAssembly.IsRackPlate(HeldProduct))
                    DropHeldProduct(false);
                ClearTarget();
                return;
            }
            
            if ((doors != null && doors.Held != null) ||
                (cabinets != null && cabinets.Held != null) ||
                (food != null && food.Held != null))
            {
                ClearTarget();
                return;
            }

            if (HeldProduct != null)
            {
                ClearTarget();
                if (handleInputDirectly && Input.GetMouseButtonDown(0) && !Input.GetKeyDown(KeyCode.E) &&
                    cabinets != null && cabinets.TryCloseWhileCarrying()) return;
                if (handleInputDirectly &&
                    (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0)))
                {
                    productInteractionFrame = Time.frameCount;
                    InteractWithHeldProduct();
                }

                return;
            }

            Physics.SyncTransforms();
            UpdateTargetSelection();
            if (handleInputDirectly && Input.GetKeyDown(KeyCode.E))
            {
                TryInteract();
            }
            else if (handleInputDirectly && Input.GetMouseButtonDown(0) &&
                TargetedProduct != null)
            {
                PickUpTargetedProduct();
            }
        }

        public bool TryInteract()
        {
            if (HeldProduct != null)
            {
                productInteractionFrame = Time.frameCount;
                InteractWithHeldProduct();
                return true;
            }

            if (TargetedProduct != null)
            {
                PickUpTargetedProduct();
                return true;
            }

            return false;
        }

        void PickUpTargetedProduct()
        {
            if (HeldProduct != null || TargetedProduct == null)
            {
                return;
            }

            ProductInteractable selectedProduct = TargetedProduct;
            if (!selectedProduct.CanPickUp())
            {
                ClearTarget();
                return;
            }

            productInteractionFrame = Time.frameCount;
            if (holdPoint == null)
            {
                return;
            }

            selectedProduct.PickUp(holdPoint);
            if (!selectedProduct.IsHeld) return;

            if (droppedProduct == selectedProduct) StopWatchingDroppedProduct();
            HeldProduct = selectedProduct;
            ClearTarget();
            if (kitchenHud != null) kitchenHud.NotifyRequestedProductPickedUp(HeldProduct);
            PlayItemSound(pickupClip);
        }

        void PlayItemSound(AudioClip clip)
        {
            if (itemAudioSource != null && clip != null)
            {
                itemAudioSource.PlayOneShot(clip, itemVolume);
            }
        }

        void UpdateTargetSelection()
        {
            if (UsesCenterAim())
            {
                Vector2 center = interactionCamera.pixelRect.center;
                ProductInteractable centerProduct = FindMouseHoverTargetAt(center);

                if (centerProduct == null)
                {
                    ClearTarget();
                }
                else
                {
                    SetTarget(centerProduct);
                }

                return;
            }

            ProductInteractable mouseProduct = FindMouseHoverTargetAt(Input.mousePosition);
            ChooseTarget(mouseProduct);
        }

        bool UsesCenterAim()
        {
            return (firstPersonController != null && firstPersonController.isActiveAndEnabled) ||
                Cursor.lockState == CursorLockMode.Locked;
        }

        void ChooseTarget(ProductInteractable mouseProduct)
        {
            if (HeldProduct != null)
            {
                ClearTarget();
                return;
            }

            if (mouseProduct != null)
            {
                SetTarget(mouseProduct);
                return;
            }

            ProductInteractable exactProduct = FindExactCenterTarget();
            if (exactProduct != null)
            {
                SetTarget(exactProduct);
                return;
            }

            if (TargetedProduct != null && !IsImmediatelyValid(TargetedProduct))
            {
                ClearTarget();
            }

            ProductInteractable bestProduct;
            float bestScore;
            bool currentInsideTolerance;
            float currentScore;
            FindBestProduct(
                out bestProduct,
                out bestScore,
                out currentInsideTolerance,
                out currentScore);

            if (TargetedProduct == null)
            {
                if (bestProduct != null)
                {
                    SetTarget(bestProduct);
                }

                return;
            }

            if (currentInsideTolerance)
            {
                lastTargetedTime = Time.time;
            }

            if (bestProduct == TargetedProduct)
            {
                return;
            }

            if (bestProduct != null)
            {
                bool clearlyBetter = bestScore + switchScoreMargin < currentScore;
                bool graceExpired = !currentInsideTolerance
                    && Time.time - lastTargetedTime > targetGracePeriod;

                if (clearlyBetter || graceExpired)
                {
                    SetTarget(bestProduct);
                }

                return;
            }

            if (!currentInsideTolerance && Time.time - lastTargetedTime > targetGracePeriod)
            {
                ClearTarget();
            }
        }

        ProductInteractable FindMouseHoverTargetAt(Vector2 pointer)
        {
            Ray mouseRay = interactionCamera.ScreenPointToRay(pointer);
            RaycastHit[] hits = Physics.RaycastAll(
                mouseRay,
                raycastMaxDistance,
                interactionLayers,
                QueryTriggerInteraction.Collide);

            ProductInteractable direct = FindDirectTarget(mouseRay, hits, out float closestSolidDistance);
            if (direct != null) return direct;

            ProductInteractable bestProduct = null;
            float bestScreenDistance = float.MaxValue;
            float bestHorizontalDistance = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (!hit.collider.isTrigger || hit.distance > closestSolidDistance)
                {
                    continue;
                }

                ProductInteractable product = hit.collider.GetComponentInParent<ProductInteractable>();
                if (!IsValidMouseProduct(product, hit.collider))
                {
                    continue;
                }

                float screenDistance = ScreenDistanceToProduct(product, pointer);
                float horizontalDistance = HorizontalDistanceToProduct(product);
                if (IsBetterMouseTarget(
                    product,
                    screenDistance,
                    horizontalDistance,
                    bestProduct,
                    bestScreenDistance,
                    bestHorizontalDistance))
                {
                    bestProduct = product;
                    bestScreenDistance = screenDistance;
                    bestHorizontalDistance = horizontalDistance;
                }
            }

            return bestProduct;
        }

        bool IsValidMouseProduct(ProductInteractable product, Collider hitCollider)
        {
            if (product == null || !product.CanPickUp() || !product.IsHoverArea(hitCollider))
            {
                return false;
            }

            if (HorizontalDistanceToProduct(product) > GetHorizontalReach(product))
            {
                return false;
            }

            return HasLineOfSight(product);
        }

        float ScreenDistanceToProduct(ProductInteractable product, Vector2 pointer)
        {
            Vector3 screenPoint = interactionCamera.WorldToScreenPoint(product.GetTargetPoint());
            if (screenPoint.z <= 0f)
            {
                return float.MaxValue;
            }

            Vector2 difference = new Vector2(screenPoint.x, screenPoint.y) - pointer;
            return difference.sqrMagnitude;
        }

        bool IsBetterMouseTarget(
            ProductInteractable product,
            float screenDistance,
            float horizontalDistance,
            ProductInteractable bestProduct,
            float bestScreenDistance,
            float bestHorizontalDistance)
        {
            if (bestProduct == null || screenDistance < bestScreenDistance - 0.01f)
            {
                return true;
            }

            if (Mathf.Abs(screenDistance - bestScreenDistance) > 0.01f)
            {
                return false;
            }

            if (horizontalDistance < bestHorizontalDistance - 0.001f)
            {
                return true;
            }

            if (Mathf.Abs(horizontalDistance - bestHorizontalDistance) > 0.001f)
            {
                return false;
            }

            return product.GetInstanceID() < bestProduct.GetInstanceID();
        }

        ProductInteractable FindExactCenterTarget()
        {
            Ray centerRay = interactionCamera.ScreenPointToRay(interactionCamera.pixelRect.center);
            RaycastHit[] hits = Physics.RaycastAll(centerRay, raycastMaxDistance, interactionLayers,
                QueryTriggerInteraction.Ignore);
            return FindDirectTarget(centerRay, hits, out _);
        }

        ProductInteractable FindDirectTarget(Ray ray, RaycastHit[] hits, out float closestSolidDistance)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            closestSolidDistance = float.MaxValue;
            ProductInteractable firstProduct = null;
            bool overlapping = false;
            float obstructionDistance = raycastMaxDistance;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.isTrigger) continue;
                closestSolidDistance = Mathf.Min(closestSolidDistance, hit.distance);
                ProductInteractable product = hit.collider.GetComponentInParent<ProductInteractable>();
                if (product == null || !product.CanPickUp() || HorizontalDistanceToProduct(product) > GetHorizontalReach(product))
                {
                    obstructionDistance = hit.distance;
                    break;
                }

                if (firstProduct == null) firstProduct = product;
                else if (product != firstProduct) overlapping = true;
            }

            if (!overlapping) return firstProduct;

            // An item's solid box can cover a visible part of the item behind it.
            ProductInteractable nearest = null;
            float nearestDistance = obstructionDistance;
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance >= nearestDistance) break;
                if (hit.collider.isTrigger) continue;
                ProductInteractable product = hit.collider.GetComponentInParent<ProductInteractable>();
                float distance = product.SurfaceDistance(ray, hit.distance);
                if (distance < nearestDistance)
                {
                    nearest = product;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        void FindBestProduct(
            out ProductInteractable bestProduct,
            out float bestScore,
            out bool currentInsideTolerance,
            out float currentScore)
        {
            bestProduct = null;
            bestScore = float.MaxValue;
            currentInsideTolerance = false;
            currentScore = float.MaxValue;

            if (TargetedProduct != null)
            {
                currentScore = GetTargetScore(TargetedProduct);
            }

            ProductInteractable[] products = FindObjectsOfType<ProductInteractable>();
            for (int i = 0; i < products.Length; i++)
            {
                ProductInteractable product = products[i];
                if (!IsCandidate(product))
                {
                    continue;
                }

                float score = GetTargetScore(product);
                if (product == TargetedProduct)
                {
                    currentInsideTolerance = true;
                    currentScore = score;
                }

                if (score < bestScore)
                {
                    bestProduct = product;
                    bestScore = score;
                }
            }
        }

        bool IsCandidate(ProductInteractable product)
        {
            if (product == null || !product.CanPickUp())
            {
                return false;
            }

            if (HorizontalDistanceToProduct(product) > GetHorizontalReach(product))
            {
                return false;
            }

            Vector3 targetDirection = product.GetTargetPoint() - interactionCamera.transform.position;
            if (targetDirection.magnitude > raycastMaxDistance)
            {
                return false;
            }

            float targetAngle = Vector3.Angle(interactionCamera.transform.forward, targetDirection);
            if (targetAngle > maxTargetAngle)
            {
                return false;
            }

            return HasLineOfSight(product);
        }

        bool IsImmediatelyValid(ProductInteractable product)
        {
            if (product == null || !product.CanPickUp())
            {
                return false;
            }

            if (HorizontalDistanceToProduct(product) > GetHorizontalReach(product))
            {
                return false;
            }

            return HasLineOfSight(product);
        }

        bool HasLineOfSight(ProductInteractable product)
        {
            Bounds bounds = product.GetTargetBounds();
            if (HasLineOfSightToPoint(product, bounds.center))
            {
                return true;
            }

            Vector3 extents = bounds.extents * 0.8f;
            for (int x = -1; x <= 1; x += 2)
            {
                for (int y = -1; y <= 1; y += 2)
                {
                    for (int z = -1; z <= 1; z += 2)
                    {
                        Vector3 point = bounds.center + Vector3.Scale(extents, new Vector3(x, y, z));
                        if (HasLineOfSightToPoint(product, point))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        bool HasLineOfSightToPoint(ProductInteractable product, Vector3 targetPoint)
        {
            Vector3 targetDirection = targetPoint - interactionCamera.transform.position;
            float targetDistance = targetDirection.magnitude;
            if (targetDistance <= 0f || targetDistance > raycastMaxDistance)
            {
                return false;
            }

            RaycastHit hit;
            float lineOfSightDistance = Mathf.Min(targetDistance + 0.1f, raycastMaxDistance);
            bool foundHit = Physics.Raycast(
                interactionCamera.transform.position,
                targetDirection.normalized,
                out hit,
                lineOfSightDistance,
                interactionLayers,
                QueryTriggerInteraction.Ignore);

            if (!foundHit)
            {
                return false;
            }

            ProductInteractable hitProduct = hit.collider.GetComponentInParent<ProductInteractable>();
            return hitProduct == product;
        }

        float GetTargetScore(ProductInteractable product)
        {
            Vector3 targetDirection = product.GetTargetPoint() - interactionCamera.transform.position;
            float targetAngle = Vector3.Angle(interactionCamera.transform.forward, targetDirection);
            float horizontalDistance = HorizontalDistanceToProduct(product);
            return targetAngle + horizontalDistance * horizontalDistanceScoreWeight;
        }

        float HorizontalDistanceToProduct(ProductInteractable product)
        {
            Vector3 origin = GetInteractionOriginPosition();

            Vector3 productPosition = product.transform.position;
            origin.y = productPosition.y;
            return Vector3.Distance(origin, productPosition);
        }

        float GetHorizontalReach(ProductInteractable product)
        {
            float reach = baseHorizontalReach;
            float relativeHeight = product.GetTargetPoint().y - GetInteractionOriginPosition().y;
            if (relativeHeight < lowProductHeightThreshold)
            {
                reach += lowProductReachBonus;
            }

            return reach;
        }

        Vector3 GetInteractionOriginPosition()
        {
            if (interactionOrigin != null)
            {
                return interactionOrigin.position;
            }

            return interactionCamera.transform.position;
        }

        void SetTarget(ProductInteractable product)
        {
            TargetedProduct = product;
            lastTargetedTime = Time.time;
        }

        void ClearTarget()
        {
            TargetedProduct = null;
            lastTargetedTime = 0f;
        }

        void OnDisable()
        {
            StopWatchingDroppedProduct();
            ClearTarget();
            if (HeldProduct != null && interactionCamera != null)
            {
                DropHeldProduct(false);
            }
        }
    }
}
