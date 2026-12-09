using UnityEngine;

namespace Leftovers
{
    public partial class ProductInteractable : MonoBehaviour
    {
        const float CabinetRevealAngle = 8f;

        [SerializeField] string displayName = "Product";
        [SerializeField] float hoverPadding = 0.20f;
        [SerializeField] BoxCollider hoverArea;
        [SerializeField] bool extraFood;

        [SerializeField] Transform[] spawnSurfaces;
        [SerializeField] float spawnForwardOffset;
        [SerializeField] Vector3 spawnRotation;
        [SerializeField] bool randomSideSpawn;
        [SerializeField] float spawnMargin;
        [SerializeField] float[] spawnHorizontalOffsets;
        [SerializeField] float spawnAvailableHeight;
        [SerializeField] float spawnDepthVariation;
        [SerializeField] float spawnYawVariation;
        [SerializeField] float spawnCabinetOpenAngle;
        Transform originalParent;
        Transform placedSpawnSurface;
        CabinetPart[] spawnCabinetParts;
        Renderer spawnCabinetRenderer;

        Collider[] productColliders;
        bool[] colliderEnabledStates;
        Rigidbody productRigidbody;
        Transform previousParent;
        bool rigidbodyWasKinematic;
        bool rigidbodyUsedGravity;
        bool rigidbodyDetectedCollisions;
        bool hasSavedRigidbodyState;
        AssemblyTable placedTable;
        internal event System.Action<ProductInteractable, Collision> DropContact;
        internal KitchenPlateSupply PlateSupply { get; set; }

        public bool IsHeld { get; private set; }
        internal bool IsExtraFood { get { return extraFood; } }

        public string DisplayName
        {
            get
            {
                if (string.IsNullOrEmpty(displayName))
                {
                    return gameObject.name;
                }

                return displayName;
            }
        }

        void Awake()
        {
            EnsureHoverArea();
            CacheProductComponents();
            UpdateHoverArea();
        }

        void Start()
        {
            originalParent = transform.parent;
            if (spawnSurfaces == null || spawnSurfaces.Length == 0) return;
            if (originalParent != null && originalParent.GetComponent<ProductHidingSpot>() != null) return;

            Transform[] availableSurfaces = spawnSurfaces;
            if (spawnCabinetOpenAngle > 0f)
            {
                availableSurfaces = FindAvailableCabinetSurfaces();
            }

            int surfaceIndex = ProductSpawnHistory.ChooseLocation(this, availableSurfaces);
            if (surfaceIndex >= 0)
            {
                float horizontalOffset = 0f;
                if (spawnHorizontalOffsets != null && surfaceIndex < spawnHorizontalOffsets.Length)
                {
                    horizontalOffset = spawnHorizontalOffsets[surfaceIndex];
                }

                PlaceOnSpawnSurface(availableSurfaces[surfaceIndex], horizontalOffset);
            }
        }

        Transform[] FindAvailableCabinetSurfaces()
        {
            Transform[] availableSurfaces = new Transform[spawnSurfaces.Length];
            bool foundAvailableSurface = false;
            for (int i = 0; i < spawnSurfaces.Length; i++)
            {
                Transform surface = spawnSurfaces[i];
                if (surface == null || HasOtherShelfProduct(surface.parent)) continue;

                availableSurfaces[i] = surface;
                foundAvailableSurface = true;
            }

            if (foundAvailableSurface) return availableSurfaces;
            return spawnSurfaces;
        }

        bool HasOtherShelfProduct(Transform cabinet)
        {
            if (cabinet == null) return false;

            foreach (ProductInteractable product in cabinet.GetComponentsInChildren<ProductInteractable>())
            {
                if (product == this || !product.isActiveAndEnabled) continue;

                CabinetPart part = product.GetComponentInParent<CabinetPart>();
                if (part == null || !part.slidesOut) return true;
            }

            return false;
        }

        void PlaceOnSpawnSurface(Transform surface, float horizontalOffset)
        {
            if (surface == null) return;

            Renderer surfaceRenderer = surface.GetComponent<Renderer>();
            Renderer productRenderer = GetComponent<Renderer>();
            if (surfaceRenderer == null || productRenderer == null) return;

            Quaternion rotation = Quaternion.Euler(spawnRotation);
            if (spawnYawVariation > 0f)
            {
                float yaw = Random.Range(-spawnYawVariation, spawnYawVariation);
                rotation = Quaternion.AngleAxis(yaw, surface.up) * rotation;
            }

            transform.rotation = rotation;
            transform.SetParent(surface, true);
            if (spawnCabinetOpenAngle > 0f && surface.parent != null)
            {
                placedSpawnSurface = surface;
                spawnCabinetParts = surface.parent.GetComponentsInChildren<CabinetPart>();
                spawnCabinetRenderer = productRenderer;
                UpdateSpawnVisibility();
            }

            Bounds shelf = GetBoundsOnSurface(surfaceRenderer, surface);
            Bounds product = GetBoundsOnSurface(productRenderer, surface);
            float margin = Mathf.Max(0f, spawnMargin);
            float usableWidth = Mathf.Max(0.001f, shelf.size.x - margin * 2f);
            float usableDepth = Mathf.Max(0.001f, shelf.size.z - margin * 2f);
            float sizeMultiplier = Mathf.Min(1f, usableWidth / product.size.x);
            sizeMultiplier = Mathf.Min(sizeMultiplier, usableDepth / product.size.z);
            if (spawnAvailableHeight > 0f)
            {
                sizeMultiplier = Mathf.Min(sizeMultiplier, spawnAvailableHeight / product.size.y);
            }
            transform.localScale = transform.localScale * sizeMultiplier;
            product = GetBoundsOnSurface(productRenderer, surface);

            float horizontalRoom = Mathf.Max(0f, (usableWidth - product.size.x) * 0.5f);
            float depthRoom = Mathf.Max(0f, (usableDepth - product.size.z) * 0.5f);
            horizontalOffset = Mathf.Clamp(horizontalOffset, -horizontalRoom, horizontalRoom);
            if (randomSideSpawn)
            {
                horizontalOffset = horizontalRoom * Random.Range(0.45f, 0.8f);
                if (Random.Range(0, 2) == 0) horizontalOffset = -horizontalOffset;
            }

            float forwardOffset = spawnForwardOffset;
            if (spawnDepthVariation > 0f)
            {
                forwardOffset += Random.Range(-spawnDepthVariation, spawnDepthVariation);
            }

            Vector3 position = shelf.center;
            position.x += horizontalOffset;
            position.y = shelf.max.y + product.extents.y;
            position.z += Mathf.Clamp(forwardOffset, -depthRoom, depthRoom);
            transform.position += surface.rotation * (position - product.center);
        }

        Bounds GetBoundsOnSurface(Renderer renderer, Transform surface)
        {
            Bounds meshBounds = renderer.localBounds;
            Quaternion inverseRotation = Quaternion.Inverse(surface.rotation);
            Vector3 center = inverseRotation * (renderer.transform.TransformPoint(meshBounds.center) - surface.position);
            Bounds bounds = new Bounds(center, Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = meshBounds.center + Vector3.Scale(meshBounds.extents, new Vector3(x, y, z));
                Vector3 worldPoint = renderer.transform.TransformPoint(corner);
                bounds.Encapsulate(inverseRotation * (worldPoint - surface.position));
            }

            return bounds;
        }

        void Reset()
        {
            EnsureHoverArea();
            UpdateHoverArea();
        }

        void OnValidate()
        {
            FindHoverArea();
            UpdateHoverArea();
        }

        public Vector3 GetTargetPoint()
        {
            return GetTargetBounds().center;
        }

        public Bounds GetTargetBounds()
        {
            if (productColliders == null)
            {
                productColliders = GetComponentsInChildren<Collider>();
            }

            bool foundCollider = false;
            Bounds productBounds = new Bounds(transform.position, Vector3.zero);

            for (int i = 0; i < productColliders.Length; i++)
            {
                Collider productCollider = productColliders[i];
                if (productCollider == null || !productCollider.enabled || productCollider.isTrigger)
                {
                    continue;
                }

                if (!foundCollider)
                {
                    productBounds = productCollider.bounds;
                    foundCollider = true;
                }
                else
                {
                    productBounds.Encapsulate(productCollider.bounds);
                }
            }

            return productBounds;
        }

        public bool IsHoverArea(Collider candidate)
        {
            return hoverArea != null && candidate == hoverArea;
        }

        internal bool CanPickUp()
        {
            return isActiveAndEnabled && !IsHeld && IsSpawnCabinetOpen(spawnCabinetOpenAngle);
        }

        void LateUpdate()
        {
            UpdateSpawnVisibility();
        }

        void UpdateSpawnVisibility()
        {
            if (spawnCabinetRenderer == null) return;

            float revealAngle = Mathf.Min(CabinetRevealAngle, spawnCabinetOpenAngle);
            spawnCabinetRenderer.forceRenderingOff = !IsSpawnCabinetOpen(revealAngle);
        }

        bool IsSpawnCabinetOpen(float openingAngle)
        {
            if (spawnCabinetParts == null || transform.parent != placedSpawnSurface)
            {
                return true;
            }

            bool hasCabinetDoor = false;
            foreach (CabinetPart part in spawnCabinetParts)
            {
                if (part == null || part.slidesOut) continue;

                hasCabinetDoor = true;
                if (part.OpenAmount >= openingAngle) return true;
            }

            return !hasCabinetDoor;
        }

        public void PickUp(Transform holdPoint)
        {
            if (holdPoint == null || !CanPickUp())
            {
                return;
            }

            bool wasPlaced = placedTable != null;
            if (wasPlaced)
            {
                placedTable.ReleaseProduct(this);
                placedTable = null;
            }
            else
            {
                previousParent = transform.parent;
                if (spawnSurfaces != null && spawnSurfaces.Length > 0)
                    previousParent = originalParent;
            }

            CacheProductComponents();
            SaveAndDisableColliders();
            DisableRigidbody(!wasPlaced);
            IsHeld = true;
            transform.SetParent(holdPoint, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void Drop(Vector3 position, Quaternion rotation)
        {
            if (!IsHeld)
            {
                return;
            }

            transform.SetParent(previousParent, true);
            transform.SetPositionAndRotation(position, rotation);
            RestoreColliders();
            if (productRigidbody == null) productRigidbody = gameObject.AddComponent<Rigidbody>();
            productRigidbody.isKinematic = false;
            productRigidbody.useGravity = true;
            productRigidbody.detectCollisions = true;
            productRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            PlateSupply?.WatchForLanding(this);
            hasSavedRigidbodyState = false;
            IsHeld = false;
        }

        void OnCollisionEnter(Collision collision)
        {
            DropContact?.Invoke(this, collision);
        }

        void OnCollisionStay(Collision collision)
        {
            DropContact?.Invoke(this, collision);
        }

        internal bool PlaceOnTable(AssemblyTable table, Transform placementPoint, Vector3 surfacePoint, bool foundSurface)
        {
            if (placedTable != null || table == null || placementPoint == null)
            {
                return false;
            }

            transform.SetParent(placementPoint, true);
            if (foundSurface)
            {
                RestOnSurface(surfacePoint, placementPoint.rotation);
            }
            else
            {
                transform.SetPositionAndRotation(placementPoint.position, placementPoint.rotation);
            }
            if (IsHeld)
            {
                RestoreColliders();
            }
            else if (productRigidbody != null)
            {
                rigidbodyDetectedCollisions = productRigidbody.detectCollisions;
            }

            KeepRigidbodyFixed();
            placedTable = table;
            bool wasHeld = IsHeld;
            IsHeld = false;
            PlateSupply?.PlayPlacement(this, fromDrop: !wasHeld);
            return true;
        }

        public void NamePiece(string pieceName)
        {
            displayName = pieceName;
        }

        public bool IsOnTable(AssemblyTable table)
        {
            return table != null && placedTable == table;
        }

        public void UseForRecipe()
        {
            if (placedTable != null) placedTable.ReleaseProduct(this);
            placedTable = null;
            IsHeld = false;
            gameObject.SetActive(false);
            transform.SetParent(null, true);
        }

        public void AttachToLayer(Transform layer)
        {
            if (placedTable != null) placedTable.ReleaseProduct(this);
            placedTable = null;
            DisableProductColliders();
            if (productRigidbody != null)
            {
                DisableRigidbody(false);
                Destroy(productRigidbody);
            }
            IsHeld = false;
            SnapToPoint(layer);
            enabled = false;
        }

        void SnapToPoint(Transform point)
        {
            Vector3 size = transform.lossyScale;
            Vector3 parentSize = point.lossyScale;
            transform.SetParent(point, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(size.x / parentSize.x, size.y / parentSize.y, size.z / parentSize.z);
        }

        public void PutOnCounter(Vector3 surfacePoint, Quaternion rotation)
        {
            if (placedTable != null) placedTable.ReleaseProduct(this);
            placedTable = null;
            transform.SetParent(null, true);
            RestOnSurface(surfacePoint, rotation);
            RestoreColliders();
            KeepRigidbodyFixed();
            IsHeld = false;
        }

        void RestOnSurface(Vector3 surfacePoint, Quaternion rotation)
        {
            transform.SetPositionAndRotation(surfacePoint, rotation);
            Renderer model = GetComponentInChildren<Renderer>();
            if (model != null)
            {
                transform.position += Vector3.up * (surfacePoint.y - model.bounds.min.y);
            }
        }

        void CacheProductComponents()
        {
            productColliders = GetComponentsInChildren<Collider>(true);
            colliderEnabledStates = new bool[productColliders.Length];
            productRigidbody = GetComponent<Rigidbody>();
        }

        void SaveAndDisableColliders()
        {
            for (int i = 0; i < productColliders.Length; i++)
            {
                Collider productCollider = productColliders[i];
                if (productCollider == null)
                {
                    continue;
                }

                colliderEnabledStates[i] = productCollider.enabled;
                productCollider.enabled = false;
            }
        }

        void RestoreColliders()
        {
            for (int i = 0; i < productColliders.Length; i++)
            {
                Collider productCollider = productColliders[i];
                if (productCollider != null)
                {
                    productCollider.enabled = colliderEnabledStates[i];
                }
            }
        }

        void DisableProductColliders()
        {
            if (productColliders == null)
            {
                productColliders = GetComponentsInChildren<Collider>(true);
            }

            for (int i = 0; i < productColliders.Length; i++)
            {
                if (productColliders[i] != null)
                {
                    productColliders[i].enabled = false;
                }
            }
        }

        void DisableRigidbody(bool saveState)
        {
            if (productRigidbody == null)
            {
                return;
            }

            if (saveState || !hasSavedRigidbodyState)
            {
                rigidbodyWasKinematic = productRigidbody.isKinematic;
                rigidbodyUsedGravity = productRigidbody.useGravity;
                rigidbodyDetectedCollisions = productRigidbody.detectCollisions;
                hasSavedRigidbodyState = true;
            }

            if (!productRigidbody.isKinematic)
            {
                productRigidbody.velocity = Vector3.zero;
                productRigidbody.angularVelocity = Vector3.zero;
            }

            productRigidbody.useGravity = false;
            productRigidbody.detectCollisions = false;
            productRigidbody.isKinematic = true;
        }

        void RestoreRigidbody()
        {
            if (productRigidbody == null)
            {
                return;
            }

            productRigidbody.isKinematic = rigidbodyWasKinematic;
            productRigidbody.useGravity = rigidbodyUsedGravity;
            productRigidbody.detectCollisions = rigidbodyDetectedCollisions;
            if (!productRigidbody.isKinematic)
            {
                productRigidbody.velocity = Vector3.zero;
                productRigidbody.angularVelocity = Vector3.zero;
            }
        }

        void KeepRigidbodyFixed()
        {
            if (productRigidbody == null)
            {
                return;
            }

            productRigidbody.isKinematic = true;
            productRigidbody.useGravity = false;
            productRigidbody.detectCollisions = rigidbodyDetectedCollisions;
        }

        void EnsureHoverArea()
        {
            FindHoverArea();
            if (hoverArea != null)
            {
                return;
            }

            GameObject hoverObject = new GameObject("HoverArea");
            hoverObject.transform.SetParent(transform, false);
            hoverArea = hoverObject.AddComponent<BoxCollider>();
            hoverArea.isTrigger = true;
        }

        void FindHoverArea()
        {
            if (hoverArea != null)
            {
                return;
            }

            Transform hoverTransform = transform.Find("HoverArea");
            if (hoverTransform != null)
            {
                hoverArea = hoverTransform.GetComponent<BoxCollider>();
            }
        }

        void UpdateHoverArea()
        {
            if (hoverArea == null)
            {
                return;
            }

            Bounds localBounds;
            if (!TryGetLocalProductBounds(out localBounds))
            {
                localBounds = new Bounds(Vector3.zero, Vector3.one);
            }

            Vector3 scale = transform.lossyScale;
            Vector3 localPadding = new Vector3(
                GetLocalPadding(scale.x),
                GetLocalPadding(scale.y),
                GetLocalPadding(scale.z));

            hoverArea.transform.localPosition = Vector3.zero;
            hoverArea.transform.localRotation = Quaternion.identity;
            hoverArea.transform.localScale = Vector3.one;
            hoverArea.center = localBounds.center;
            hoverArea.size = localBounds.size + localPadding * 2f;
            hoverArea.isTrigger = true;
        }

        bool TryGetLocalProductBounds(out Bounds localBounds)
        {
            Collider[] colliders = GetComponentsInChildren<Collider>();
            localBounds = new Bounds();
            bool foundCollider = false;

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider productCollider = colliders[i];
                if (productCollider == null || !productCollider.enabled || productCollider.isTrigger)
                {
                    continue;
                }

                AddColliderBounds(productCollider.bounds, ref localBounds, ref foundCollider);
            }

            return foundCollider;
        }

        void AddColliderBounds(Bounds worldBounds, ref Bounds localBounds, ref bool foundPoint)
        {
            Vector3 minimum = worldBounds.min;
            Vector3 maximum = worldBounds.max;

            for (int x = 0; x < 2; x++)
            {
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 2; z++)
                    {
                        Vector3 worldPoint = new Vector3(
                            x == 0 ? minimum.x : maximum.x,
                            y == 0 ? minimum.y : maximum.y,
                            z == 0 ? minimum.z : maximum.z);
                        Vector3 localPoint = transform.InverseTransformPoint(worldPoint);

                        if (!foundPoint)
                        {
                            localBounds = new Bounds(localPoint, Vector3.zero);
                            foundPoint = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localPoint);
                        }
                    }
                }
            }
        }

        float GetLocalPadding(float scale)
        {
            return hoverPadding / Mathf.Max(Mathf.Abs(scale), 0.0001f);
        }

        void OnDrawGizmosSelected()
        {
            FindHoverArea();
            if (hoverArea == null)
            {
                return;
            }

            Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.8f);
            Gizmos.matrix = hoverArea.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(hoverArea.center, hoverArea.size);
        }
    }
}
