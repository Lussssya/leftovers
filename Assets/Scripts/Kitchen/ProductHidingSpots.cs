using System;
using UnityEngine;

namespace Leftovers
{
    public class ProductHidingSpots : MonoBehaviour
    {
        [SerializeField] ProductHidingSpot[] hidingSpots = new ProductHidingSpot[3];
        [SerializeField] ProductInteractable[] products = new ProductInteractable[0];

        Transform[] originalParents;
        Vector3[] originalScales;
        bool placedRoundProducts;

        void Awake()
        {
            originalParents = new Transform[products.Length];
            originalScales = new Vector3[products.Length];

            for (int i = 0; i < products.Length; i++)
            {
                if (products[i] != null)
                {
                    originalParents[i] = products[i].transform.parent;
                    originalScales[i] = products[i].transform.localScale;
                }
            }
        }

        public void PlaceProductsForRound(string[] requestedNames)
        {
            if (placedRoundProducts || requestedNames == null || requestedNames.Length == 0) return;
            if (hidingSpots == null || hidingSpots.Length == 0)
            {
                Debug.LogError("No ingredient hiding spots are assigned.", this);
                return;
            }

            placedRoundProducts = true;
            Transform[] locations = new Transform[hidingSpots.Length];
            for (int i = 0; i < hidingSpots.Length; i++)
            {
                if (hidingSpots[i] != null)
                {
                    locations[i] = hidingSpots[i].transform;
                }
            }

            for (int i = 0; i < products.Length; i++)
            {
                ProductInteractable product = products[i];
                if (product == null || !IsRequested(product, requestedNames)) continue;

                if (FindProductIndex(product.DisplayName) != i)
                {
                    product.gameObject.SetActive(false);
                    continue;
                }

                int spotIndex = ProductSpawnHistory.ChooseLocation(product, locations);
                if (spotIndex < 0)
                {
                    Debug.LogError("No hiding spot is available for " + product.DisplayName + ".", this);
                    continue;
                }

                hidingSpots[spotIndex].PlaceProduct(product);
                locations[spotIndex] = null;
            }
        }

        public bool CanCollectProduct(ProductInteractable product)
        {
            int productIndex = FindProductIndex(product.DisplayName);
            return productIndex < 0 || products[productIndex] == product;
        }

        public void StoreProduct(ProductInteractable product)
        {
            for (int i = 0; i < products.Length; i++)
            {
                if (products[i] == product)
                {
                    product.gameObject.SetActive(false);
                    product.transform.SetParent(originalParents[i], true);
                    product.transform.localScale = originalScales[i];
                    return;
                }
            }
        }

        bool IsRequested(ProductInteractable product, string[] requestedNames)
        {
            foreach (string requestedName in requestedNames)
            {
                if (MatchesRequest(product, requestedName)) return true;
            }

            return false;
        }

        int FindProductIndex(string requestedName)
        {
            for (int i = 0; i < products.Length; i++)
            {
                if (products[i] != null && MatchesRequest(products[i], requestedName))
                {
                    return i;
                }
            }

            return -1;
        }

        bool MatchesRequest(ProductInteractable product, string requestedName)
        {
            return string.Equals(product.DisplayName.Trim(), (requestedName ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
