using System;
using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public class ProductHidingSpots : MonoBehaviour
    {
        [SerializeField] ProductHidingSpot[] hidingSpots = new ProductHidingSpot[3];
        [SerializeField] ProductHidingSpot fridgeSpot;
        [SerializeField] ProductInteractable[] products = new ProductInteractable[0];
        [SerializeField] Transform extraFoodRoot;
        [SerializeField] ProductHidingSpot[] extraFridgeSpots;
        [SerializeField] ProductHidingSpot[] extraCabinetSpots;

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

            int fridgeIndex = Array.IndexOf(hidingSpots, fridgeSpot);
            if (fridgeSpot == null || !fridgeSpot.isActiveAndEnabled || fridgeIndex < 0)
            {
                Debug.LogError("Assign an active fridge shelf as an ingredient hiding spot.", this);
                return;
            }

            List<ProductInteractable> roundProducts = FindRequestedProducts(requestedNames);
            if (roundProducts.Count == 0)
            {
                Debug.LogError("No requested ingredient is assigned to the kitchen hiding spots.", this);
                return;
            }

            placedRoundProducts = true;
            ProductInteractable fridgeProduct = ChooseFridgeProduct(roundProducts);
            fridgeSpot.PlaceProduct(fridgeProduct);
            ProductSpawnHistory.RememberLocation(fridgeProduct, fridgeSpot.transform);

            Transform[] locations = new Transform[hidingSpots.Length];
            for (int i = 0; i < hidingSpots.Length; i++)
            {
                if (i != fridgeIndex && hidingSpots[i] != null)
                {
                    locations[i] = hidingSpots[i].transform;
                }
            }

            foreach (ProductInteractable product in roundProducts)
            {
                if (product == fridgeProduct) continue;

                int spotIndex = ProductSpawnHistory.ChooseLocation(product, locations);
                if (spotIndex < 0)
                {
                    Debug.LogError("No hiding spot is available for " + product.DisplayName + ".", this);
                    continue;
                }

                hidingSpots[spotIndex].PlaceProduct(product);
                locations[spotIndex] = null;
            }

            PlaceExtraFood();
        }

        void PlaceExtraFood()
        {
            if (extraFoodRoot == null) return;

            var extras = new List<ProductInteractable>(extraFoodRoot.GetComponentsInChildren<ProductInteractable>());
            extras.RemoveAll(product => !product.IsExtraFood);
            var fridge = new List<ProductHidingSpot>(extraFridgeSpots);
            var cabinets = new List<ProductHidingSpot>(extraCabinetSpots);
            // One requested ingredient already occupies its own fridge shelf.
            int minimum = Mathf.Max(Mathf.Min(2, extras.Count), extras.Count - cabinets.Count);
            int maximum = Mathf.Min(3, Mathf.Min(fridge.Count, extras.Count));
            if (minimum > maximum)
            {
                Debug.LogError("Too few shelf spots for the extra ingredients.", this);
                return;
            }

            int fridgeCount = UnityEngine.Random.Range(minimum, maximum + 1);
            int total = extras.Count;
            for (int i = 0; i < total; i++)
            {
                ProductHidingSpot spot = TakeRandom(i < fridgeCount ? fridge : cabinets);
                spot.PlaceProduct(TakeRandom(extras));
            }
        }

        static T TakeRandom<T>(List<T> choices)
        {
            int index = UnityEngine.Random.Range(0, choices.Count);
            T choice = choices[index];
            choices.RemoveAt(index);
            return choice;
        }

        List<ProductInteractable> FindRequestedProducts(string[] requestedNames)
        {
            List<ProductInteractable> requestedProducts = new List<ProductInteractable>();
            for (int i = 0; i < products.Length; i++)
            {
                ProductInteractable product = products[i];
                if (product == null || !IsRequested(product, requestedNames)) continue;

                if (FindProductIndex(product.DisplayName) == i)
                {
                    requestedProducts.Add(product);
                }
                else
                {
                    product.gameObject.SetActive(false);
                }
            }

            return requestedProducts;
        }

        ProductInteractable ChooseFridgeProduct(List<ProductInteractable> requestedProducts)
        {
            List<ProductInteractable> newToFridge = new List<ProductInteractable>();
            foreach (ProductInteractable product in requestedProducts)
            {
                if (!ProductSpawnHistory.WasLastLocation(product, fridgeSpot.transform))
                {
                    newToFridge.Add(product);
                }
            }

            if (newToFridge.Count > 0)
            {
                return newToFridge[UnityEngine.Random.Range(0, newToFridge.Count)];
            }

            return requestedProducts[UnityEngine.Random.Range(0, requestedProducts.Count)];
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
