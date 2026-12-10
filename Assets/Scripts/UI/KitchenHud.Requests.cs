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

        enum IngredientProgress { Needed, PickedUp, Delivered }

        IngredientProgress[] ingredientProgress;
        int currentRequestIndex;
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
            if (product == null) return false;
            return product.IsExtraFood || (requestActive && product.DisplayName != SandwichAssembly.TomatoSliceName &&
                FindRequest(product, pendingOnly: false) < 0);
        }

        public void NotifyRequestedProductPickedUp(ProductInteractable product)
        {
            int index = FindRequest(product);
            if (index < 0)
            {
                wrongIngredientUntil = IsWrongIngredient(product) ? Time.time + wrongIngredientDuration : 0f;
                return;
            }

            wrongIngredientUntil = 0f;
            ingredientProgress[index] = IngredientProgress.PickedUp;
            if (todoListUI != null && System.Array.IndexOf(ingredientProgress, IngredientProgress.Needed) < 0)
                todoListUI.CompleteTask(SandwichTask.CollectIngredients);
        }

        public bool NotifyRequestedProductPlaced(ProductInteractable product)
        {
            int index = FindRequest(product);
            if (index < 0) return false;

            ingredientProgress[index] = IngredientProgress.Delivered;
            if (index != currentRequestIndex) return true;

            while (currentRequestIndex < RequestedProductCount &&
                ingredientProgress[currentRequestIndex] == IngredientProgress.Delivered)
                currentRequestIndex++;

            if (currentRequestIndex < RequestedProductCount)
            {
                string nextProduct = GetRequestedProductName(currentRequestIndex);

                Debug.Log("Next requested product: " + nextProduct);
            }
            else
            {
                CompleteRequest();

                Debug.Log("Ingredient delivery complete.");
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

            bool isHeld = productInteractor != null && FindRequest(productInteractor.HeldProduct) == currentRequestIndex;
            todoListUI.SetIngredientRequest(GetRequestedProductName(currentRequestIndex),
                currentRequestIndex + 1, RequestedProductCount, isHeld,
                ingredientProgress[currentRequestIndex] == IngredientProgress.PickedUp);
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

        internal bool HasPendingRequest(ProductInteractable product)
        {
            return FindRequest(product) >= 0;
        }

        int FindRequest(ProductInteractable product, bool pendingOnly = true)
        {
            if (!requestActive || product == null || product.IsExtraFood) return -1;
            if (product.PlateSupply == null && productHidingSpots != null && !productHidingSpots.CanCollectProduct(product))
                return -1;

            string name = product.DisplayName.Trim();
            for (int i = pendingOnly ? currentRequestIndex : 0; i < RequestedProductCount; i++)
            {
                if ((!pendingOnly || ingredientProgress[i] != IngredientProgress.Delivered) &&
                    string.Equals(name, GetRequestedProductName(i), System.StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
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
