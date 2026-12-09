using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public partial class ProductInteractor
    {
        readonly HashSet<ProductInteractable> watchedDrops = new HashSet<ProductInteractable>();

        public bool CanPlaceHeldProduct
        {
            get
            {
                if (HeldProduct == null || HeldProduct.IsExtraFood || assemblyTable == null || interactionCamera == null)
                {
                    return false;
                }

                bool holdingKnife = IsHoldingKnife();
                if (holdingKnife && IsNearbyPrepPlate(PrepTarget(out _).collider))
                {
                    return true;
                }

                if (!holdingKnife && !assemblyTable.HasSpace)
                {
                    return false;
                }

                if (assemblyTable.IsInRange(GetInteractionOriginPosition()) &&
                    assemblyTable.IsAimedAt(interactionCamera, UsesCenterAim()))
                {
                    return true;
                }

                Collider dropSurface;
                FindDropPosition(out dropSurface);
                return assemblyTable.IsPlacementSurface(dropSurface) ||
                    (holdingKnife && IsNearbyPrepPlate(dropSurface));
            }
        }

        bool IsHoldingKnife()
        {
            return sandwichAssembly != null && sandwichAssembly.IsKnife(HeldProduct);
        }

        bool IsNearbyPrepPlate(Collider surface)
        {
            return AtPrepStation() && sandwichAssembly.IsPlateSurface(surface);
        }

        bool AtPrepStation()
        {
            return NearPrepStation() && sandwichAssembly.IsPreparing;
        }

        bool NearPrepStation()
        {
            return sandwichAssembly != null && interactionCamera != null &&
                sandwichAssembly.IsInRange(GetInteractionOriginPosition());
        }

        RaycastHit PrepTarget(out Ray aim)
        {
            Vector3 pointer = Input.mousePosition;
            if (UsesCenterAim()) pointer = interactionCamera.pixelRect.center;
            aim = interactionCamera.ScreenPointToRay(pointer);
            RaycastHit hit;
            Physics.Raycast(aim, out hit, raycastMaxDistance, interactionLayers, QueryTriggerInteraction.Ignore);
            return hit;
        }

        public string PrepControl()
        {
            if (HeldProduct == null || HeldProduct.IsExtraFood || !NearPrepStation()) return null;
            Ray aim;
            RaycastHit hit = PrepTarget(out aim);
            return sandwichAssembly.ActionPrompt(HeldProduct, hit, aim);
        }

        public string PrepHint()
        {
            if (!AtPrepStation()) return null;
            return sandwichAssembly.Instruction(HeldProduct).action;
        }

        void InteractWithHeldProduct()
        {
            if (!HeldProduct.IsExtraFood && NearPrepStation())
            {
                Physics.SyncTransforms();
                Ray aim;
                RaycastHit hit = PrepTarget(out aim);
                bool release;
                if (sandwichAssembly.TryUse(HeldProduct, hit, aim, out release))
                {
                    if (release)
                    {
                        HeldProduct = null;
                        ClearTarget();
                        PlayItemSound(placeClip);
                    }
                    return;
                }
            }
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
            if (IsHoldingKnife())
            {
                sandwichAssembly.RestKnife();
            }
            else if (!assemblyTable.TryPlace(product))
            {
                return false;
            }

            HeldProduct = null;
            ClearTarget();

            if (kitchenHud != null)
            {
                kitchenHud.NotifyRequestedProductPlaced(product);
            }

            if (product.PlateSupply == null) PlayItemSound(placeClip);
            return true;
        }

        void DropHeldProduct(bool makeNoise = true)
        {
            if (HeldProduct == null)
            {
                return;
            }

            Vector3 dropPosition = FindDropPosition(out _);
            Quaternion dropRotation = Quaternion.Euler(0f, interactionCamera.transform.eulerAngles.y, 0f);
            ProductInteractable product = HeldProduct;
            product.Drop(dropPosition, dropRotation);
            WatchDroppedProduct(product);
            if (product.PlateSupply == null) PlayItemSound(dropClip);
            if (makeNoise && kitchenNoise != null)
            {
                kitchenNoise.AddItemDropNoise();
            }
            HeldProduct = null;
            ClearTarget();
        }

        void WatchDroppedProduct(ProductInteractable product)
        {
            if (!isActiveAndEnabled || assemblyTable == null || kitchenHud == null ||
                !kitchenHud.HasPendingRequest(product))
            {
                return;
            }

            if (watchedDrops.Add(product))
                product.DropContact += OnDroppedProductContact;
        }

        void StopWatchingDroppedProduct(ProductInteractable product)
        {
            if (watchedDrops.Remove(product))
                product.DropContact -= OnDroppedProductContact;
        }

        void OnDroppedProductContact(ProductInteractable product, Collision collision)
        {
            if (!product.gameObject.activeSelf || assemblyTable == null || kitchenHud == null ||
                !kitchenHud.HasPendingRequest(product))
            {
                StopWatchingDroppedProduct(product);
                return;
            }

            if (assemblyTable.TryReceiveDroppedProduct(product, collision))
            {
                StopWatchingDroppedProduct(product);
                kitchenHud.NotifyRequestedProductPlaced(product);
            }
        }

        Vector3 FindDropPosition(out Collider surface)
        {
            surface = null;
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
            bool droppingPlate = sandwichAssembly != null && sandwichAssembly.IsRackPlate(HeldProduct);
            if (droppingPlate)
            {
                position.y = HeldProduct.transform.position.y;
                rayStart.y = Mathf.Max(rayStart.y, position.y, interactionCamera.transform.position.y);
            }
            RaycastHit hit;
            if (Physics.Raycast(
                rayStart,
                Vector3.down,
                out hit,
                dropRayDistance,
                interactionLayers,
                QueryTriggerInteraction.Ignore))
            {
                position.y = droppingPlate
                    ? Mathf.Max(position.y, hit.point.y + Physics.defaultContactOffset)
                    : hit.point.y + dropSurfaceOffset;
                surface = hit.collider;
            }

            return position;
        }
    }
}
