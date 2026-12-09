using UnityEngine;

namespace Leftovers
{
    public partial class KitchenHud
    {
        [Header("Product Request Sequence")]
        [SerializeField] string[] requestedProducts =
        {
            "Toast",
            "Cheese",
            "Tomato",
            "Ketchup",
            "Kitchen knife",
            "Plate"
        };

        int currentRequestIndex = 0;
        bool pickedUpCurrentIngredient;
        [Header("Product Request Feedback")]
        [SerializeField] TodoListUI todoListUI;

        const float wrongIngredientDuration = 1.4f;
        float wrongIngredientUntil;

        public bool RoundCompleted { get; private set; }
        public event System.Action IngredientsDelivered;

        public int RequestedProductCount
        {
            get
            {
                if (requestedProducts == null)
                {
                    return 0;
                }

                return requestedProducts.Length;
            }
        }

        bool requestActive = true;

        [ContextMenu("Complete Request")]
        public void CompleteRequest()
        {
            if (RoundCompleted) return;
            requestActive = false;
            RoundCompleted = true;

            if (todoListUI != null)
            {
                todoListUI.CompleteTask(SandwichTask.CollectIngredients);
                todoListUI.CompleteTask(SandwichTask.DeliverIngredients);
            }

            IngredientsDelivered?.Invoke();
        }

        bool IsWrongIngredient(ProductInteractable product)
        {
            return product != null && (product.IsExtraFood || (requestActive && !IsCurrentRequestedProduct(product)));
        }

        public void NotifyRequestedProductPickedUp(ProductInteractable product)
        {
            if (IsWrongIngredient(product))
            {
                wrongIngredientUntil = Time.time + wrongIngredientDuration;
                return;
            }

            wrongIngredientUntil = 0f;
            if (!requestActive || product == null) return;

            pickedUpCurrentIngredient = true;
            if (todoListUI != null && currentRequestIndex == RequestedProductCount - 1)
                todoListUI.CompleteTask(SandwichTask.CollectIngredients);
        }

        public bool NotifyRequestedProductPlaced(ProductInteractable product)
        {
            if (!requestActive || !IsCurrentRequestedProduct(product))
            {
                return false;
            }

            currentRequestIndex++;
            pickedUpCurrentIngredient = false;

            if (currentRequestIndex < RequestedProductCount)
            {
                string nextProduct = GetRequestedProductName(currentRequestIndex);

                Debug.Log("Next requested product: " + nextProduct);
            }
            else
            {
                CompleteRequest();

                Debug.Log(
                    "Ingredient delivery complete! Ready for sandwich assembly."
                );
            }

            return true;
        }

        void UpdateIngredientPrompt()
        {
            if (todoListUI == null) return;

            if (!requestActive || currentRequestIndex >= RequestedProductCount)
            {
                todoListUI.SetIngredientRequest(null, 0, 0, false, false);
                return;
            }

            bool isHeld = productInteractor != null && IsCurrentRequestedProduct(productInteractor.HeldProduct);
            todoListUI.SetIngredientRequest(GetRequestedProductName(currentRequestIndex),
                currentRequestIndex + 1, RequestedProductCount, isHeld, pickedUpCurrentIngredient);
        }

        public string GetRequestedProductName(int index)
        {
            if (requestedProducts == null || index < 0 ||
                index >= requestedProducts.Length)
            {
                return "";
            }

            return (requestedProducts[index] ?? "").Trim();
        }

        internal bool IsCurrentRequestedProduct(ProductInteractable product)
        {
            if (!requestActive || product == null || product.IsExtraFood || currentRequestIndex < 0 ||
                currentRequestIndex >= RequestedProductCount)
            {
                return false;
            }

            string requestedName = GetRequestedProductName(currentRequestIndex);
            string selectedName = product.DisplayName.Trim();
            return string.Equals(
                selectedName,
                requestedName,
                System.StringComparison.OrdinalIgnoreCase) &&
                (product.PlateSupply != null || productHidingSpots == null || productHidingSpots.CanCollectProduct(product));
        }

        void DrawWrongIngredient()
        {
            bool holdingWrongIngredient = productInteractor != null && IsWrongIngredient(productInteractor.HeldProduct);
            float remaining = holdingWrongIngredient ? wrongIngredientDuration : wrongIngredientUntil - Time.time;
            if (remaining <= 0f) return;

            if (wrongIngredientStyle == null)
            {
                wrongIngredientStyle = new GUIStyle(GUI.skin.label);
                wrongIngredientStyle.alignment = TextAnchor.MiddleCenter;
                wrongIngredientStyle.fontSize = 20;
                wrongIngredientStyle.fontStyle = FontStyle.Bold;
                wrongIngredientStyle.normal.textColor = new Color32(255, 94, 94, 255);
            }

            float rise = (1f - remaining / wrongIngredientDuration) * 40f;
            Rect bounds = new Rect(0f, KitchenViewport.Height * .5f - 62f - rise, KitchenViewport.Width, 38f);
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(remaining / .35f));
            GUI.Label(bounds, "Wrong ingredient", wrongIngredientStyle);
            GUI.color = previousColor;
        }

        [ContextMenu("Fail Request")]
        public void FailRequest()
        {
            requestActive = false;
        }
    }
}
