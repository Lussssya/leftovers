using System;
using System.Collections.Generic;
using UnityEngine;


namespace Leftovers
{
    public class KitchenHud : MonoBehaviour
    {
        
        [Header("Product Request Sequence")]
        [SerializeField] string[] requestedProducts =
        {
            "Toast",
            "Cheese",
            "Tomato",
            "Ketchup"
        };
        
        
        private readonly List<string> roundRecipe =
            new List<string>();

        private readonly HashSet<string> collectedProducts =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        [SerializeField] float fridgeWarningShakeAmount = 5f;
        [Header("Product Request Feedback")]
        [SerializeField] float feedbackDuration = 2.5f;
        [SerializeField] TodoListUI todoListUI;

        string feedbackMessage = "";
        float feedbackUntil;

        public bool RoundCompleted { get; private set; }

        CameraFollow viewController;
        MouseDoorInteractor doorInteractor;
        MouseCabinetInteractor cabinetInteractor;
        ProductInteractor productInteractor;
        FridgeDoorAlarm[] fridgeAlarms;
        ProductInteractable highlightedProduct;
        Renderer highlightedHandle;
        Renderer[] highlightedRenderers;
        MaterialPropertyBlock[] originalColors;
        bool[] rendererWasVisible;
        GUIStyle labelStyle;
        GUIStyle titleStyle;
        GUIStyle productNameStyle;
        GUIStyle productControlStyle;
        GUIStyle requestStyle;
        GUIStyle fridgeWarningStyle;
        bool requestActive = true;
        float fridgeWarningTime;

        Color highlightColor = new Color(1f, 0.8f, 0.35f, 1f);
        Color productHighlightColor = new Color(1f, 0.72f, 0.2f, 1f);
        
        
        void GenerateRoundRecipe()
        {
            roundRecipe.Clear();

            List<string> options = new List<string>();

            foreach (string ingredient in requestedProducts)
            {
                if (!string.IsNullOrWhiteSpace(ingredient) &&
                    !options.Exists(x =>
                        string.Equals(
                            x, ingredient.Trim(),
                            StringComparison.OrdinalIgnoreCase)))
                {
                    options.Add(ingredient.Trim());
                }
            }

            // Include bread if it is available.
            string toast = options.Find(x =>
                string.Equals(
                    x, "Toast",
                    StringComparison.OrdinalIgnoreCase));

            if (toast != null)
            {
                roundRecipe.Add(toast);
                options.Remove(toast);
            }

            // Shuffle the optional ingredients.
            for (int i = options.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);

                string temp = options[i];
                options[i] = options[j];
                options[j] = temp;
            }

            // Select one or two optional ingredients.
            int maxExtras = Mathf.Min(2, options.Count);
            int extras = maxExtras > 0
                ? UnityEngine.Random.Range(1, maxExtras + 1)
                : 0;

            for (int i = 0; i < extras; i++)
            {
                roundRecipe.Add(options[i]);
            }

            Debug.Log(
                "Today's recipe: " +
                string.Join(", ", roundRecipe)
            );
        }


        void Awake()
        {
            viewController = GetComponent<CameraFollow>();
            doorInteractor = GetComponent<MouseDoorInteractor>();
            cabinetInteractor = GetComponent<MouseCabinetInteractor>();
            productInteractor = GetComponent<ProductInteractor>();
            fridgeAlarms = FindObjectsOfType<FridgeDoorAlarm>();
            GenerateRoundRecipe();
        }

        void LateUpdate()
        {
            UpdateFridgeWarningTime();

            ProductInteractable nextProduct = null;
            Renderer nextHandle = null;
            if (viewController != null && !viewController.IsPaused)
            {
                if (productInteractor != null)
                {
                    nextProduct = productInteractor.TargetedProduct;
                }

                if (nextProduct == null)
                {
                    nextHandle = FindHandleRenderer();
                }
            }

            if (nextProduct == highlightedProduct && nextHandle == highlightedHandle)
            {
                return;
            }

            ClearHighlight();
            if (nextProduct != null)
            {
                HighlightProduct(nextProduct);
            }
            else if (nextHandle != null)
            {
                HighlightHandle(nextHandle);
            }
        }

        void HighlightProduct(ProductInteractable product)
        {
            highlightedProduct = product;
            Renderer[] renderers = product.GetComponentsInChildren<Renderer>(true);
            Highlight(renderers, productHighlightColor, false);
        }

        void HighlightHandle(Renderer handle)
        {
            highlightedHandle = handle;
            Highlight(new Renderer[] { handle }, highlightColor, true);
        }

        Renderer FindHandleRenderer()
        {
            if (doorInteractor != null && doorInteractor.isActiveAndEnabled)
            {
                FridgeDoorHandle handle = doorInteractor.Held;
                if (handle == null)
                {
                    handle = doorInteractor.Hovered;
                }

                if (handle != null)
                {
                    return handle.GetHighlightRenderer();
                }
            }

            if (cabinetInteractor != null && cabinetInteractor.isActiveAndEnabled)
            {
                CabinetPart part = cabinetInteractor.Held;
                if (part == null)
                {
                    part = cabinetInteractor.Hovered;
                }

                if (part != null)
                {
                    Renderer[] pieces = part.GetComponentsInChildren<Renderer>();
                    foreach (Renderer piece in pieces)
                    {
                        if (piece.name == "Door handle" || piece.name == "Drawer handle")
                        {
                            return piece;
                        }
                    }
                }
            }

            return null;
        }

        void Highlight(Renderer[] renderers, Color color, bool showWhileHighlighted)
        {
            highlightedRenderers = renderers;
            originalColors = new MaterialPropertyBlock[renderers.Length];
            rendererWasVisible = new bool[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                rendererWasVisible[i] = renderer.enabled;
                originalColors[i] = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(originalColors[i]);
                MaterialPropertyBlock colors = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(colors);
                colors.SetColor("_Color", color);
                colors.SetColor("_BaseColor", color);
                renderer.SetPropertyBlock(colors);

                if (showWhileHighlighted)
                {
                    renderer.enabled = true;
                }
            }
        }

        void ClearHighlight()
        {
            if (highlightedRenderers != null)
            {
                for (int i = 0; i < highlightedRenderers.Length; i++)
                {
                    Renderer renderer = highlightedRenderers[i];
                    if (renderer != null)
                    {
                        renderer.SetPropertyBlock(originalColors[i]);
                        renderer.enabled = rendererWasVisible[i];
                    }
                }
            }

            highlightedProduct = null;
            highlightedHandle = null;
            highlightedRenderers = null;
            originalColors = null;
            rendererWasVisible = null;
        }

        void OnGUI()
        {
            CreateStyles();

            if (viewController != null && viewController.IsPaused)
            {
                DrawPauseMenu();
            }
            if (requestActive)
            {
                DrawProductRequest();
            }

            if (Time.time < feedbackUntil &&
                !string.IsNullOrEmpty(feedbackMessage))
            {
                DrawRequestFeedback();
            }

            if (HasFridgeWarning())
            {
                DrawFridgeWarning();
            }

            if (viewController != null && viewController.IsPaused)
            {
                return;
            }

            if (productInteractor == null)
            {
                return;
            }

            if (productInteractor.HeldProduct != null)
            {
                string heldControl = productInteractor.CanPlaceHeldProduct
                    ? "[E] Place"
                    : "[E] Drop";
                DrawProductPrompt(productInteractor.HeldProduct.DisplayName, heldControl);
            }
            else if (productInteractor.TargetedProduct != null)
            {
                DrawProductPrompt(productInteractor.TargetedProduct.DisplayName, "[E] Pick up");
            }
        }

        void CreateStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(labelStyle);
            titleStyle.fontSize = 24;
            productNameStyle = new GUIStyle(labelStyle);
            productNameStyle.fontSize = 32;
            productNameStyle.fontStyle = FontStyle.Bold;
            productNameStyle.normal.textColor = Color.white;
            productControlStyle = new GUIStyle(labelStyle);
            productControlStyle.fontSize = 20;
            requestStyle = new GUIStyle(labelStyle);
            requestStyle.alignment = TextAnchor.MiddleLeft;
            requestStyle.fontSize = 20;
            requestStyle.wordWrap = true;
            fridgeWarningStyle = new GUIStyle(requestStyle);
            fridgeWarningStyle.alignment = TextAnchor.MiddleCenter;
            fridgeWarningStyle.normal.textColor = new Color(1f, 0.35f, 0.35f, 1f);
        }

        void UpdateFridgeWarningTime()
        {
            if (!HasFridgeWarning())
            {
                fridgeWarningTime = 0f;
                return;
            }

            fridgeWarningTime = fridgeWarningTime + Time.deltaTime;
        }

        float GetFridgeWarningShake()
        {
            float shakeTime = fridgeWarningTime % 3f;
            if (Time.timeScale == 0f || shakeTime >= 0.45f)
            {
                return 0f;
            }

            float strength = 1f - shakeTime / 0.45f;
            float movement = Mathf.Sin(shakeTime * Mathf.PI * 18f);
            return movement * Mathf.Max(0f, fridgeWarningShakeAmount) * strength;
        }

        bool HasFridgeWarning()
        {
            foreach (FridgeDoorAlarm alarm in fridgeAlarms)
            {
                if (alarm != null && alarm.IsWarningActive)
                {
                    return true;
                }
            }

            return false;
        }

        void DrawFridgeWarning()
        {
            string warningText = "Fridge left open. Close the door!";
            float width = Mathf.Min(420f, Screen.width - 32f);
            float textHeight = fridgeWarningStyle.CalcHeight(new GUIContent(warningText), width - 32f);
            float height = Mathf.Max(52f, textHeight + 24f);
            float left = (Screen.width - width) * 0.5f;
            float top = Screen.height - height - 16f;

            Rect panel = new Rect(left, top, width, height);
            Color backgroundColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0f, backgroundColor, 0f, 20f);
            float textLeft = left + 16f + GetFridgeWarningShake();
            GUI.Label(new Rect(textLeft, top + 12f, width - 32f, height - 24f), warningText, fridgeWarningStyle);
        }

        void DrawProductPrompt(string productName, string controlText)
        {
            float width = 360f;
            float height = 105f;
            float left = Screen.width * 0.5f - width * 0.5f;
            float top = Screen.height * 0.5f + 55f;
            Rect panel = new Rect(left, top, width, height);

            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.32f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previousColor;

            GUI.Label(new Rect(left, top + 8f, width, 44f), productName, productNameStyle);
            GUI.Label(new Rect(left, top + 57f, width, 32f), controlText, productControlStyle);
        }
        

        [ContextMenu("Complete Request")]
        public void CompleteRequest()
        {
            requestActive = false;
            RoundCompleted = true;

            if (todoListUI != null)
            {
                todoListUI.CompleteTask(2);
            }
        }
        

        

        public bool TryAcceptProduct(ProductInteractable product)
        {
            if (product == null || !requestActive ||
                requestedProducts == null ||
                requestedProducts.Length == 0)
            {
                return false;
            }

            string selectedName = product.DisplayName.Trim();

            
            bool isAvailable = roundRecipe.Exists(
                name => string.Equals(
                    name,
                    selectedName,
                    StringComparison.OrdinalIgnoreCase
                )
            );


         
            if (!isAvailable)
            {
                ShowFeedback("Not for this sandwich!");
                return false;
            }

            if (collectedProducts.Contains(selectedName))
            {
                ShowFeedback("Already collected!");
                return false;
            }

            
            collectedProducts.Add(selectedName);

            Debug.Log("Collected: " + selectedName);

// Check whether every ingredient in today's recipe
// has been collected.
            bool allCollected =
                roundRecipe.Count > 0 &&
                roundRecipe.TrueForAll(ingredient =>
                    collectedProducts.Contains(ingredient));

// Automatically complete Task 2 when all ingredients
// from today's recipe have been collected.
            if (allCollected)
            {
                CompleteRequest();

                ShowFeedback(
                    "All today's ingredients collected! Go to the assembly table."
                );
            }
            else
            {
                ShowFeedback(selectedName + " added to basket!");
            }

            return true;

        }




        void ShowFeedback(string message)
        {
            feedbackMessage = message;
            feedbackUntil = Time.time + feedbackDuration;
        }
        
        [ContextMenu("Fail Request")]
        public void FailRequest()
        {
            requestActive = false;
        }
        
        
        
        
        void DrawProductRequest()
        {
            if (requestedProducts == null ||
                requestedProducts.Length == 0)
                return;

            List<string> remaining = new List<string>();

            foreach (string ingredient in roundRecipe)
            {
                if (!collectedProducts.Contains(ingredient.Trim()))
                    remaining.Add(ingredient);
            }

            float width = Mathf.Min(650f, Screen.width - 40f);
            float height = 150f;
            float x = Screen.width - width - 24f;
            float y = 24f;

            GUI.DrawTexture(
                new Rect(x, y, width, height),
                Texture2D.whiteTexture,
                ScaleMode.StretchToFill,
                true, 0f,
                new Color32(35, 40, 49, 245),
                0f, 18f
            );

            GUIStyle header = new GUIStyle(GUI.skin.label);
            header.fontSize = 26;
            header.fontStyle = FontStyle.Bold;
            header.normal.textColor =
                new Color32(235, 190, 120, 255);

            GUIStyle title = new GUIStyle(GUI.skin.label);
            title.fontSize = 38;
            title.fontStyle = FontStyle.Bold;
            title.normal.textColor = Color.white;

            GUIStyle hint = new GUIStyle(GUI.skin.label);
            hint.fontSize = 20;
            hint.wordWrap = true;
            hint.normal.textColor =
                new Color32(205, 210, 220, 255);

            GUI.Label(
                new Rect(x + 25, y + 10, width - 45, 35),
                $"INGREDIENTS CHOSEN: {collectedProducts.Count}",
                header
            );

            GUI.Label(
                new Rect(x + 25, y + 48, width - 45, 50),
                "Today's sandwich",
                title
            );

            GUI.Label(
                new Rect(x + 25, y + 108, width - 45, 38),
                "Available: " + string.Join(", ", remaining),
                hint
            );
        }


        
        
 
void DrawRequestFeedback()
{
    if (string.IsNullOrEmpty(feedbackMessage))
        return;

    bool isRejected =
        feedbackMessage.StartsWith(
            "Not for this sandwich",
            StringComparison.OrdinalIgnoreCase);

    bool needsIngredient =
        feedbackMessage.StartsWith(
            "Choose at least one",
            StringComparison.OrdinalIgnoreCase);

    bool alreadyCollected =
        feedbackMessage.StartsWith(
            "Already collected",
            StringComparison.OrdinalIgnoreCase);

    bool isConfirmed =
        feedbackMessage.StartsWith(
            "Ingredients confirmed",
            StringComparison.OrdinalIgnoreCase);

    bool isWarning =
        isRejected || needsIngredient || alreadyCollected;

    string title = isRejected
        ? "NOT FOR THIS SANDWICH"
        : needsIngredient
            ? "CHOOSE AN INGREDIENT"
            : alreadyCollected
                ? "ALREADY COLLECTED"
                : isConfirmed
                    ? "SELECTION CONFIRMED"
                    : "ADDED TO BASKET";

    Color background = isWarning
        ? new Color32(105, 75, 40, 245)
        : new Color32(35, 40, 49, 245);

    Color accent = isWarning
        ? new Color32(255, 211, 145, 255)
        : new Color32(170, 220, 180, 255);

    float width = Mathf.Min(850f, Screen.width - 40f);
    float height = 145f;
    float x = (Screen.width - width) / 2f;
    float y = Screen.height - height - 75f;

    Rect panel = new Rect(x, y, width, height);

    GUI.DrawTexture(
        panel,
        Texture2D.whiteTexture,
        ScaleMode.StretchToFill,
        true,
        0f,
        background,
        0f,
        18f
    );

    GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
    headerStyle.alignment = TextAnchor.MiddleCenter;
    headerStyle.fontSize = 32;
    headerStyle.fontStyle = FontStyle.Bold;
    headerStyle.normal.textColor = accent;

    GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
    messageStyle.alignment = TextAnchor.MiddleCenter;
    messageStyle.fontSize = 34;
    messageStyle.fontStyle = FontStyle.Bold;
    messageStyle.wordWrap = true;
    messageStyle.normal.textColor = Color.white;

    GUI.Label(
        new Rect(x + 15f, y + 12f, width - 30f, 45f),
        title,
        headerStyle
    );

    GUI.Label(
        new Rect(x + 25f, y + 60f, width - 50f, 75f),
        feedbackMessage,
        messageStyle
    );
}



        void DrawPauseMenu()
        {
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previousColor;

            float left = Screen.width * 0.5f - 150f;
            float top = Screen.height * 0.5f - 90f;
            GUI.Box(new Rect(left, top, 300f, 180f), "");
            GUI.Label(new Rect(left, top + 20f, 300f, 40f), "Paused", titleStyle);
            if (GUI.Button(new Rect(left + 40f, top + 80f, 220f, 42f), "Resume"))
            {
                viewController.SetPaused(false);
            }

            GUI.Label(new Rect(left, top + 132f, 300f, 28f), "Press Escape to resume", labelStyle);
        }

        void OnDisable()
        {
            ClearHighlight();
        }
    }
}
