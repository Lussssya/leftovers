using UnityEngine;

namespace Leftovers
{
    public class AssemblyTable : MonoBehaviour
    {
        [SerializeField] Transform[] placementPoints;
        [SerializeField] float placementReach = 4f;
        [SerializeField] Collider assemblySurface;

        ProductInteractable[] occupants;
        internal Collider ServingPlate { private get; set; }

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
            if (assemblySurface != null)
            {
                return surface == assemblySurface;
            }

            return surface != null && surface.transform.IsChildOf(transform);
        }

        void BindTabletop()
        {
            if (assemblySurface != null)
            {
                return;
            }

            Transform tabletop = transform.Find("Table top");
            if (tabletop == null && transform.parent != null)
            {
                tabletop = transform.parent.Find("Dining tabletop");
            }

            if (tabletop != null)
            {
                assemblySurface = tabletop.GetComponent<Collider>();
            }
        }

        internal static bool TryGetSurfacePoint(Collider surface, Vector3 position, out Vector3 surfacePoint)
        {
            surfacePoint = position;
            if (surface == null)
            {
                return false;
            }

            Bounds bounds = surface.bounds;
            Vector3 rayStart = new Vector3(position.x, bounds.max.y + 0.1f, position.z);
            RaycastHit hit;
            if (surface.Raycast(new Ray(rayStart, Vector3.down), out hit, bounds.size.y + 0.2f))
            {
                surfacePoint = hit.point;
                return true;
            }

            return false;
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
            if (pointIndex < 0)
            {
                return false;
            }

            BindTabletop();
            Transform point = placementPoints[pointIndex];
            Vector3 surfacePoint;
            bool foundSurface = TryGetSurfacePoint(assemblySurface, point.position, out surfacePoint);
            if (!product.PlaceOnTable(this, point, surfacePoint, foundSurface))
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

        int FindNextFreePoint()
        {
            EnsureOccupants();
            if (placementPoints == null)
            {
                return -1;
            }

            for (int i = 0; i < placementPoints.Length; i++)
            {
                if (placementPoints[i] != null && occupants[i] == null &&
                    !TryGetSurfacePoint(ServingPlate, placementPoints[i].position, out _))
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
