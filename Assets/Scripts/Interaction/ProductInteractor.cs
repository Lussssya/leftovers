using System;
using UnityEngine;
using System.Collections.Generic;

namespace Leftovers
{
    public class ProductInteractor : MonoBehaviour
    {
        [SerializeField] Camera interactionCamera;
        [SerializeField] Transform interactionOrigin;
        [SerializeField] Transform holdPoint;
        KitchenHud kitchenHud;
        // Invisible inventory for collected ingredients
        private readonly List<ProductInteractable> basket =
            new List<ProductInteractable>();

        public int BasketCount => basket.Count;
        public IReadOnlyList<ProductInteractable> BasketItems => basket;
        [SerializeField] AssemblyTable assemblyTable;
        [SerializeField] SandwichAssembly sandwichAssembly;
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

        public bool CanPlaceHeldProduct
        {
            get
            {
                return HeldProduct != null && assemblyTable != null && assemblyTable.HasSpace
                    && assemblyTable.IsInRange(GetInteractionOriginPosition());
            }
        }

        float lastTargetedTime;

       
        void Awake()
        {
            if (interactionCamera == null)
            {
                interactionCamera = GetComponent<Camera>();
            }

            kitchenHud = GetComponent<KitchenHud>();

            if (kitchenHud == null)
            {
                Debug.LogWarning(
                    "KitchenHud not found on ProductInteractor object."
                );
            }
        }

        void Update()
        {
            if (interactionCamera == null || Time.timeScale == 0f)
            {
                ClearTarget();
                return;
            }

            // Sandwich assembly
            if (sandwichAssembly != null &&
                sandwichAssembly.IsInRange(GetInteractionOriginPosition()))
            {
                sandwichAssembly.SetBasket(BasketItems);

                if (Input.GetKeyDown(KeyCode.E) &&
                    kitchenHud != null &&
                    kitchenHud.RoundCompleted &&
                    sandwichAssembly.TryPlaceSelected())
                {
                    ClearTarget();
                    return;
                }
            }

            // Existing held-product interaction
            if (HeldProduct != null)
            {
                ClearTarget();

                if (Input.GetKeyDown(KeyCode.E))
                {
                    InteractWithHeldProduct();
                }

                return;
            }

            // Existing product targeting and pickup
            Physics.SyncTransforms();
            UpdateTargetSelection();

            if (TargetedProduct != null &&
                Input.GetKeyDown(KeyCode.E))
            {
                PickUpTargetedProduct();
            }
        }

        // void Update()
        // {
            // if (interactionCamera == null || Time.timeScale == 0f)
            // {
            //     ClearTarget();
            //     return;
            // }
            //
            //
            // if (kitchenHud != null &&
            //     kitchenHud.RoundCompleted &&
            //     sandwichAssembly != null &&
            //     sandwichAssembly.IsInRange(
            //         GetInteractionOriginPosition()))
            // {
            //     sandwichAssembly.SetBasket(BasketItems);
            //
            //     // E places the selected ingredient.
            //     
            //     if (sandwichAssembly != null &&
            //         sandwichAssembly.IsInRange(
            //             GetInteractionOriginPosition()))
            //     {
            //         sandwichAssembly.SetBasket(BasketItems);
            //
            //         if (Input.GetKeyDown(KeyCode.E) &&
            //             kitchenHud != null)
            //         {
            //             // First E: confirm chosen ingredients.
            //             if (!kitchenHud.RoundCompleted)
            //             {
            //                 if (BasketCount > 0)
            //                 {
            //                     kitchenHud.CompleteRequest();
            //                     ClearTarget();
            //                     return;
            //                 }
            //             }
            //             // Later E presses: assemble the sandwich.
            //             else if (sandwichAssembly.TryPlaceSelected())
            //             {
            //                 ClearTarget();
            //                 return;
            //             }
            //         }
            //     }
            //
            // }
            //
            //
            //
            // if (HeldProduct != null)
            // {
            //     ClearTarget();
            //     if (Input.GetKeyDown(KeyCode.E))
            //     {
            //         InteractWithHeldProduct();
            //     }
            //
            //     return;
            // }
            //
            // Physics.SyncTransforms();
            // UpdateTargetSelection();
            // if (TargetedProduct != null && Input.GetKeyDown(KeyCode.E))
            // {
            //     PickUpTargetedProduct();
            // }
        // }

        void InteractWithHeldProduct()
        {
            if (!TryPlaceHeldProduct())
            {
                DropHeldProduct();
            }
        }

        bool TryPlaceHeldProduct()
        {
            if (!CanPlaceHeldProduct)
            {
                return false;
            }

            ProductInteractable product = HeldProduct;
            if (!assemblyTable.TryPlace(product))
            {
                return false;
            }

            HeldProduct = null;
            ClearTarget();
            return true;
        }

        
        
        void PickUpTargetedProduct()
        {
            if (HeldProduct != null || TargetedProduct == null)
            {
                return;
            }

            ProductInteractable selectedProduct = TargetedProduct;

            // Kitchen ingredient collection system
            if (kitchenHud != null)
            {
                // Do not collect extra ingredients after the
                // request sequence has finished.
                if (kitchenHud.RoundCompleted)
                {
                    return;
                }

                // Check whether this ingredient matches the request.
                bool accepted =
                    kitchenHud.TryAcceptProduct(selectedProduct);

                if (!accepted)
                {
                    // Wrong ingredient: leave it in its original position.
                    return;
                }

                // Correct ingredient: save it in the basket.
                StoreInBasket(selectedProduct);
                return;
            }

            // Preserve normal pickup behavior in other scenes
            // that do not use the KitchenHud request system.
            if (holdPoint == null)
            {
                return;
            }

            HeldProduct = selectedProduct;
            ClearTarget();
            HeldProduct.PickUp(holdPoint);
        }
        
        void StoreInBasket(ProductInteractable ingredient)
        {
            if (ingredient == null || basket.Contains(ingredient))
            {
                return;
            }

            // Remember the collected ingredient.
            basket.Add(ingredient);

            // Clear the current target.
            ClearTarget();

            // Hide the ingredient from the kitchen.
            // Do not destroy it: we need it for assembly later.
            ingredient.gameObject.SetActive(false);

            Debug.Log(
                "Added to basket: " + ingredient.DisplayName
            );

            Debug.Log(
                "Basket contains " + basket.Count + " ingredients."
            );
        }



        void DropHeldProduct()
        {
            if (HeldProduct == null)
            {
                return;
            }

            Vector3 dropPosition = FindDropPosition();
            float cameraYaw = interactionCamera.transform.eulerAngles.y;
            Quaternion dropRotation = Quaternion.Euler(0f, cameraYaw, 0f);
            HeldProduct.Drop(dropPosition, dropRotation);
            HeldProduct = null;
            ClearTarget();
        }

        Vector3 FindDropPosition()
        {
            Vector3 origin = GetInteractionOriginPosition();
            Vector3 forward = Vector3.ProjectOnPlane(interactionCamera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.ProjectOnPlane(interactionCamera.transform.up, Vector3.up);
            }

            forward.Normalize();
            Vector3 position = origin + forward * dropDistance;
            position.y = origin.y + dropSurfaceOffset;

            Vector3 rayStart = position + Vector3.up * dropRayHeight;
            RaycastHit hit;
            if (Physics.Raycast(
                rayStart,
                Vector3.down,
                out hit,
                dropRayDistance,
                interactionLayers,
                QueryTriggerInteraction.Ignore))
            {
                position = hit.point + Vector3.up * dropSurfaceOffset;
            }

            return position;
        }

        void UpdateTargetSelection()
        {
            ProductInteractable mouseProduct = FindMouseHoverTarget();
            ChooseTarget(mouseProduct);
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

        ProductInteractable FindMouseHoverTarget()
        {
            return FindMouseHoverTargetAt(Input.mousePosition);
        }

        ProductInteractable FindMouseHoverTargetAt(Vector2 pointer)
        {
            Ray mouseRay = interactionCamera.ScreenPointToRay(pointer);
            RaycastHit[] hits = Physics.RaycastAll(
                mouseRay,
                raycastMaxDistance,
                interactionLayers,
                QueryTriggerInteraction.Collide);

            float closestSolidDistance = FindClosestSolidDistance(hits);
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

        float FindClosestSolidDistance(RaycastHit[] hits)
        {
            float closestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (!hits[i].collider.isTrigger && hits[i].distance < closestDistance)
                {
                    closestDistance = hits[i].distance;
                }
            }

            return closestDistance;
        }

        bool IsValidMouseProduct(ProductInteractable product, Collider hitCollider)
        {
            if (product == null || !product.isActiveAndEnabled || product.IsHeld
                || !product.IsHoverArea(hitCollider))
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
            Ray centerRay = interactionCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            return FindDirectTarget(centerRay);
        }

        ProductInteractable FindDirectTarget(Ray ray)
        {
            RaycastHit hit;
            bool foundHit = Physics.Raycast(
                ray,
                out hit,
                raycastMaxDistance,
                interactionLayers,
                QueryTriggerInteraction.Ignore);

            if (!foundHit)
            {
                return null;
            }

            ProductInteractable product = hit.collider.GetComponentInParent<ProductInteractable>();
            if (product == null || !product.isActiveAndEnabled || product.IsHeld)
            {
                return null;
            }

            if (HorizontalDistanceToProduct(product) > GetHorizontalReach(product))
            {
                return null;
            }

            return product;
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
            if (product == null || !product.isActiveAndEnabled || product.IsHeld)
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
            if (product == null || !product.isActiveAndEnabled || product.IsHeld)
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
            Vector3 targetPoint = product.GetTargetPoint();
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
            ClearTarget();
            if (HeldProduct != null && interactionCamera != null)
            {
                DropHeldProduct();
            }
        }
    }
}
