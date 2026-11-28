
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public class SandwichAssembly : MonoBehaviour
    {
        [Header("Required Ingredients - Any Order")]
        [SerializeField] string[] recipeOrder =
        {
            "Toast",
            "Cheese",
            "Tomato",
            "Ketchup"
        };

        [Header("Placement")]
        [SerializeField] Transform[] layerSlots;
        [SerializeField] float assemblyReach = 3f;

        [Header("References")]
        [SerializeField] KitchenHud kitchenHud;
        [SerializeField] TodoListUI todoList;

        private IReadOnlyList<ProductInteractable> basket;

        private int nextLayerIndex = 0;

        private readonly HashSet<ProductInteractable> placed =
            new HashSet<ProductInteractable>();

        public bool IsFinished =>
            basket != null &&
            basket.Count > 0 &&
            placed.Count >= basket.Count;

        public bool IsInRange(Vector3 playerPosition)
        {
            Vector3 stationPosition = transform.position;
            playerPosition.y = stationPosition.y;

            return Vector3.Distance(
                playerPosition, stationPosition
            ) <= assemblyReach;
        }

        public void SetBasket(
            IReadOnlyList<ProductInteractable> items)
        {
            basket = items;
        }

        bool IsRequired(string ingredientName)
        {
            foreach (string required in recipeOrder)
            {
                if (string.Equals(
                    required.Trim(),
                    ingredientName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        bool AlreadyPlaced(string ingredientName)
        {
            foreach (ProductInteractable item in placed)
            {
                if (string.Equals(
                    item.DisplayName.Trim(),
                    ingredientName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        List<ProductInteractable> GetAvailable()
        {
            List<ProductInteractable> available =
                new List<ProductInteractable>();

            if (basket == null || recipeOrder == null)
                return available;

            foreach (ProductInteractable item in basket)
            {
                if (item != null &&
                    !placed.Contains(item) &&
                    IsRequired(item.DisplayName) &&
                    !AlreadyPlaced(item.DisplayName))
                {
                    available.Add(item);
                }
            }

            return available;
        }
        

        public bool TryPlaceSelected()
        {
            if (kitchenHud == null ||
                !kitchenHud.RoundCompleted ||
                IsFinished)
            {
                return false;
            }

            List<ProductInteractable> available = GetAvailable();

            if (available.Count == 0)
                return false;

            if (layerSlots == null ||
                nextLayerIndex >= layerSlots.Length ||
                layerSlots[nextLayerIndex] == null)
            {
                Debug.LogWarning(
                    "Assembly slots are not configured."
                );
                return false;
            }

            // Automatically select the next ingredient
// in the order it was collected.
            ProductInteractable ingredient = available[0];

            PlaceIngredient(
                ingredient,
                layerSlots[nextLayerIndex]
            );

            placed.Add(ingredient);

            // Player has reached the assembly table.
            if (nextLayerIndex == 0 && todoList != null)
            {
                todoList.CompleteTask(3);
            }

            nextLayerIndex++;

            Debug.Log(
                "Added to sandwich: " + ingredient.DisplayName
            );

            

            if (IsFinished)
            {
                Debug.Log(
                    "Sandwich assembled successfully!"
                );

                if (todoList != null)
                    todoList.CompleteTask(4);
            }

            return true;
        }

        void PlaceIngredient(
            ProductInteractable ingredient,
            Transform slot)
        {
            Rigidbody rb =
                ingredient.GetComponent<Rigidbody>();

            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                rb.isKinematic = true;
                rb.useGravity = false;
                rb.detectCollisions = false;
            }

            ingredient.transform.SetParent(slot, false);
            ingredient.transform.localPosition = Vector3.zero;
            ingredient.transform.localRotation =
                Quaternion.identity;

            foreach (Collider col in
                ingredient.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            ingredient.gameObject.SetActive(true);
        }

        
        void OnGUI()
        {
            if (kitchenHud == null ||
                Camera.main == null ||
                !IsInRange(Camera.main.transform.position))
            {
                return;
            }

            string message;

            if (!kitchenHud.RoundCompleted)
            {
                if (basket == null || basket.Count == 0)
                    return;

                message =
                    "[E] Finish collecting (" +
                    basket.Count + " chosen)";
            }
            else if (IsFinished)
            {
                message =
                    "Sandwich complete! Next: microwave.";
            }
            else
            {
                List<ProductInteractable> available =
                    GetAvailable();

                if (available.Count == 0)
                    return;

                message =
                    "[E] Add " +
                    available[0].DisplayName +
                    " to sandwich (" +
                    placed.Count + "/" +
                    basket.Count + ")";
            }

            GUIStyle style = new GUIStyle(GUI.skin.box);
            style.fontSize = 23;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = Color.white;

            float width = Mathf.Min(
                680f, Screen.width - 24f
            );

            GUI.Box(
                new Rect(
                    (Screen.width - width) / 2f,
                    Screen.height - 110f,
                    width,
                    65f
                ),
                message,
                style
            );
        }

    }
}
