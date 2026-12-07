using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public static class ProductSpawnHistory
    {
        static Dictionary<string, string> lastLocations = new Dictionary<string, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHistory()
        {
            lastLocations.Clear();
        }

        public static int ChooseLocation(ProductInteractable product, Transform[] locations)
        {
            string productKey = GetProductKey(product);
            string previousLocation;
            lastLocations.TryGetValue(productKey, out previousLocation);
            List<int> choices = new List<int>();
            for (int i = 0; i < locations.Length; i++)
            {
                if (locations[i] != null && GetLocationPath(locations[i]) != previousLocation)
                {
                    choices.Add(i);
                }
            }

            if (choices.Count == 0)
            {
                for (int i = 0; i < locations.Length; i++)
                {
                    if (locations[i] != null)
                    {
                        choices.Add(i);
                    }
                }
            }

            if (choices.Count == 0)
            {
                return -1;
            }

            int chosenIndex = choices[Random.Range(0, choices.Count)];
            lastLocations[productKey] = GetLocationPath(locations[chosenIndex]);
            return chosenIndex;
        }

        internal static bool WasLastLocation(ProductInteractable product, Transform location)
        {
            string previousLocation;
            return lastLocations.TryGetValue(GetProductKey(product), out previousLocation) &&
                previousLocation == GetLocationPath(location);
        }

        internal static void RememberLocation(ProductInteractable product, Transform location)
        {
            lastLocations[GetProductKey(product)] = GetLocationPath(location);
        }

        static string GetProductKey(ProductInteractable product)
        {
            return product.gameObject.scene.path + "/" + product.DisplayName;
        }

        static string GetLocationPath(Transform location)
        {
            string path = location.name;
            Transform parent = location.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }

            return location.gameObject.scene.path + "/" + path;
        }
    }
}
