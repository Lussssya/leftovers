using UnityEngine;

namespace Leftovers
{
    public class AssemblyTable : MonoBehaviour
    {
        [SerializeField] Transform[] placementPoints;
        [SerializeField] float placementReach = 4f;
        [SerializeField] Collider assemblySurface;

        ProductInteractable[] occupants;

        public bool HasSpace
        {
            get
            {
                return FindNextFreePoint() >= 0;
            }
        }

        void Awake()
        {
            EnsureOccupants();
            BindTabletop();
        }

        public bool IsInRange(Vector3 playerPosition)
        {
            Vector3 tablePosition = transform.position;
            playerPosition.y = tablePosition.y;
            return Vector3.Distance(playerPosition, tablePosition) <= placementReach;
        }

        public bool IsAimedAt(Camera camera, bool useCenterAim)
        {
            if (camera == null)
            {
                return false;
            }

            Vector2 pointer = Input.mousePosition;
            if (useCenterAim)
            {
                pointer = camera.pixelRect.center;
            }

            Ray ray = camera.ScreenPointToRay(pointer);
            RaycastHit hit;
            return Physics.Raycast(ray, out hit, 10f, ~0, QueryTriggerInteraction.Ignore) &&
                IsPlacementSurface(hit.collider);
        }

        public bool IsPlacementSurface(Collider surface)
        {
            BindTabletop();
            return surface != null && (surface == assemblySurface || surface.transform.IsChildOf(transform));
        }

        void BindTabletop()
        {
            if (assemblySurface != null || transform.parent == null)
            {
                return;
            }

            Transform tabletop = transform.parent.Find("Dining tabletop");
            if (tabletop != null)
            {
                assemblySurface = tabletop.GetComponent<Collider>();
            }
        }

        public bool TryPlace(ProductInteractable product)
        {
            if (product == null || !product.IsHeld)
            {
                return false;
            }

            return TryPlaceInSlot(product);
        }

        internal bool TryReceiveDroppedProduct(ProductInteractable product, Collision collision)
        {
            if (product.IsHeld || !IsPlacementSurface(collision.collider))
            {
                return false;
            }

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > 0.5f)
                {
                    return TryPlaceInSlot(product);
                }
            }

            return false;
        }

        bool TryPlaceInSlot(ProductInteractable product)
        {
            int pointIndex = FindNextFreePoint();
            if (pointIndex < 0 || !product.PlaceOnTable(this, placementPoints[pointIndex]))
            {
                return false;
            }

            occupants[pointIndex] = product;
            return true;
        }

        public void ReleaseProduct(ProductInteractable product)
        {
            EnsureOccupants();
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] == product)
                {
                    occupants[i] = null;
                    return;
                }
            }
        }

        public ProductInteractable FindPlacedProductByName(string displayName)
        {
            EnsureOccupants();
            for (int i = 0; i < occupants.Length; i++)
            {
                ProductInteractable product = occupants[i];
                if (product != null && string.Equals(
                    product.DisplayName.Trim(),
                    displayName.Trim(),
                    System.StringComparison.OrdinalIgnoreCase))
                {
                    return product;
                }
            }

            return null;
        }

        public bool TryMoveToSandwich(
            ProductInteractable product,
            Transform layerPoint)
        {
            if (product == null || layerPoint == null)
            {
                return false;
            }

            EnsureOccupants();
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] == product &&
                    product.PlaceInSandwich(this, layerPoint))
                {
                    occupants[i] = null;
                    return true;
                }
            }

            return false;
        }

        int FindNextFreePoint()
        {
            EnsureOccupants();
            if (placementPoints == null)
            {
                return -1;
            }

            for (int i = 0; i < placementPoints.Length; i++)
            {
                if (placementPoints[i] != null && occupants[i] == null)
                {
                    return i;
                }
            }

            return -1;
        }

        void EnsureOccupants()
        {
            int pointCount = placementPoints == null ? 0 : placementPoints.Length;
            if (occupants == null || occupants.Length != pointCount)
            {
                occupants = new ProductInteractable[pointCount];
            }
        }
    }
}
