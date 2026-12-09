using UnityEngine;

namespace Leftovers
{
    public class ProductHidingSpot : MonoBehaviour
    {
        [SerializeField] Vector3 availableSpace = new Vector3(0.8f, 0.6f, 0.5f);
        [SerializeField] Vector3 productRotation;
        [SerializeField] Vector3 placementOffset;
        [SerializeField] bool randomSidePlacement;
        [SerializeField] bool randomShelfPlacement;
        [SerializeField] float placementMargin;

        public void PlaceProduct(ProductInteractable product)
        {
            BoxCollider productCollider = product.GetComponent<BoxCollider>();
            product.transform.SetParent(transform, true);
            product.transform.localRotation = Quaternion.Euler(productRotation);

            Vector3 colliderSize = Vector3.Scale(productCollider.size, product.transform.localScale);
            Vector3 productSize = GetRotatedSize(colliderSize, product.transform.localRotation);
            Vector3 usableSpace = availableSpace;
            float margin = Mathf.Max(0f, placementMargin);
            usableSpace.x = Mathf.Max(0.001f, usableSpace.x - margin * 2f);
            usableSpace.z = Mathf.Max(0.001f, usableSpace.z - margin * 2f);
            float sizeMultiplier = Mathf.Min(1f, usableSpace.x / productSize.x);
            sizeMultiplier = Mathf.Min(sizeMultiplier, usableSpace.y / productSize.y);
            sizeMultiplier = Mathf.Min(sizeMultiplier, usableSpace.z / productSize.z);
            product.transform.localScale = product.transform.localScale * sizeMultiplier;
            productSize = productSize * sizeMultiplier;

            Vector3 center = product.transform.localRotation * Vector3.Scale(productCollider.center, product.transform.localScale);
            product.transform.localPosition = GetPlacementPosition(productSize, usableSpace) - center;
            product.gameObject.SetActive(true);
        }

        Vector3 GetPlacementPosition(Vector3 productSize, Vector3 usableSpace)
        {
            float horizontalRoom = Mathf.Max(0f, (usableSpace.x - productSize.x) * 0.5f);
            float depthRoom = Mathf.Max(0f, (usableSpace.z - productSize.z) * 0.5f);
            if (randomShelfPlacement)
            {
                return new Vector3(Random.Range(-horizontalRoom, horizontalRoom), productSize.y * 0.5f,
                    Random.Range(-depthRoom, depthRoom));
            }

            float horizontalPosition = Mathf.Clamp(placementOffset.x, -horizontalRoom, horizontalRoom);
            if (randomSidePlacement)
            {
                horizontalPosition = horizontalRoom;
                if (Random.Range(0, 2) == 0)
                {
                    horizontalPosition = -horizontalRoom;
                }
            }

            float heightOffset = Mathf.Clamp(placementOffset.y, 0f,
                Mathf.Max(0f, usableSpace.y - productSize.y));
            float depthPosition = Mathf.Clamp(placementOffset.z, -depthRoom, depthRoom);
            return new Vector3(horizontalPosition, productSize.y * 0.5f + heightOffset, depthPosition);
        }

        Vector3 GetRotatedSize(Vector3 size, Quaternion rotation)
        {
            Vector3 width = rotation * new Vector3(size.x, 0f, 0f);
            Vector3 height = rotation * new Vector3(0f, size.y, 0f);
            Vector3 depth = rotation * new Vector3(0f, 0f, size.z);
            return new Vector3(
                Mathf.Abs(width.x) + Mathf.Abs(height.x) + Mathf.Abs(depth.x),
                Mathf.Abs(width.y) + Mathf.Abs(height.y) + Mathf.Abs(depth.y),
                Mathf.Abs(width.z) + Mathf.Abs(height.z) + Mathf.Abs(depth.z));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * availableSpace.y * 0.5f, availableSpace);
        }
    }
}
