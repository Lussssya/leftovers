using UnityEngine;
using UnityEngine.UIElements;


namespace Leftovers
{
    [DefaultExecutionOrder(30)]
    public class KitchenHud : MonoBehaviour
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
        [SerializeField] float fridgeWarningShakeAmount = 5f;
        [Header("Product Request Feedback")]
        [SerializeField] float feedbackDuration = 2.5f;
        [SerializeField] TodoListUI todoListUI;

        string feedbackMessage = "";
        float feedbackUntil;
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

        CameraFollow viewController;
        FirstPersonController firstPersonController;
        MouseDoorInteractor doorInteractor;
        MouseCabinetInteractor cabinetInteractor;
        ProductInteractor productInteractor;
        ProductHidingSpots productHidingSpots;
        FridgeDoorAlarm[] fridgeAlarms;
        ProductInteractable highlightedProduct;
        Renderer highlightedHandle;
        Renderer[] highlightedRenderers;
        MaterialPropertyBlock[] originalColors;
        bool[] rendererWasVisible;
        GUIStyle labelStyle;
        GUIStyle productNameStyle;
        GUIStyle productControlStyle;
        GUIStyle wrongIngredientStyle;
        GUIStyle requestStyle;
        GUIStyle fridgeWarningStyle;
        GUIStyle pauseHintStyle;
        UIDocument pauseDocument;
        PanelSettings pausePanelSettings;
        Texture2D pauseShade;
        VisualElement pauseRoot;
        VisualElement pauseMenu;
        VisualElement optionsPanel;
        bool requestActive = true;
        float fridgeWarningTime;

        Color highlightColor = new Color(1f, 0.8f, 0.35f, 1f);
        Color productHighlightColor = new Color(1f, 0.72f, 0.2f, 1f);

        void Awake()
        {
            viewController = GetComponent<CameraFollow>();
            firstPersonController = GetComponentInParent<FirstPersonController>();
            doorInteractor = GetComponent<MouseDoorInteractor>();
            cabinetInteractor = GetComponent<MouseCabinetInteractor>();
            productInteractor = GetComponent<ProductInteractor>();
            productHidingSpots = GetComponent<ProductHidingSpots>();
            fridgeAlarms = FindObjectsOfType<FridgeDoorAlarm>();
            if (productHidingSpots != null)
            {
                productHidingSpots.PlaceProductsForRound(requestedProducts);
            }
        }

        void Start()
        {
            KitchenOptions.ApplySavedVolume();
            if (firstPersonController != null)
            {
                firstPersonController.mouseSensitivity =
                    KitchenOptions.GetSavedSensitivity(firstPersonController.mouseSensitivity);
            }

            UpdateIngredientPrompt();
        }

        void LateUpdate()
        {
            bool paused = IsGamePaused();
            UpdatePauseMenu(paused);

            UpdateFridgeWarningTime();
            UpdateIngredientPrompt();

            ProductInteractable nextProduct = null;
            Renderer nextHandle = null;
            if (!paused)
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
            if (IsGamePaused())
            {
                return;
            }

            CreateStyles();

            if (CanPauseGame())
            {
                DrawPauseHint();
            }
            if (Time.time < feedbackUntil &&
                !string.IsNullOrEmpty(feedbackMessage))
            {
                DrawRequestFeedback();
            }
            if (Time.time < wrongIngredientUntil)
            {
                DrawWrongIngredient();
            }

            if (HasFridgeWarning())
            {
                DrawFridgeWarning();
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
                if (cabinetInteractor != null && (cabinetInteractor.Held != null ||
                    (cabinetInteractor.Hovered != null && cabinetInteractor.Hovered.CanClose)))
                {
                    DrawMouseInteractionPrompt();
                    return;
                }
                DrawProductPrompt(productInteractor.HeldProduct.DisplayName, productInteractor.PrepControl() ?? heldControl);
            }
            else if (productInteractor.TargetedProduct != null)
            {
                DrawProductPrompt(productInteractor.TargetedProduct.DisplayName, "[E] Pick up");
            }
            else
            {
                string hint = productInteractor.PrepHint();
                if (hint != null) DrawProductPrompt("Sandwich", hint);
                else DrawMouseInteractionPrompt();
            }
        }

        void DrawMouseInteractionPrompt()
        {
            if (cabinetInteractor != null && cabinetInteractor.Held != null && cabinetInteractor.Held.slidesOut)
            {
                DrawProductPrompt("Drawer", "Drag to slide");
                return;
            }

            if (doorInteractor != null && doorInteractor.isActiveAndEnabled)
            {
                FridgeDoorHandle handle = doorInteractor.Held;
                if (handle == null)
                {
                    handle = doorInteractor.Hovered;
                }

                if (handle != null && handle.Door != null)
                {
                    string doorName = GetDoorName(handle.Door);
                    string control = "[Hold LMB] Drag";
                    if (doorName == "Microwave")
                    {
                        control = "Click or drag";
                    }
                    DrawProductPrompt(doorName, control);
                    return;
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
                    string partName = part.slidesOut ? "Drawer" : "Cabinet";
                    string control = "Click to open";
                    if (part.CanClose)
                    {
                        control = "Drag to close";
                    }
                    DrawProductPrompt(partName, control);
                }
            }
        }

        string GetDoorName(FridgeDoor door)
        {
            if (door.GetComponentInParent<Microwave>() != null)
            {
                return "Microwave";
            }

            if (door.transform.root.name.Contains("Fridge"))
            {
                return "Fridge";
            }

            return "Door";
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
            pauseHintStyle = new GUIStyle(labelStyle);
            pauseHintStyle.fontSize = 14;
            pauseHintStyle.normal.textColor = Color.white;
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

        public bool CanPickRequestedProduct(ProductInteractable product)
        {
            if (product == null)
            {
                return false;
            }

            if (product.IsExtraFood || !requestActive)
            {
                return true;
            }

            if (IsCurrentRequestedProduct(product) &&
                (productHidingSpots == null || productHidingSpots.CanCollectProduct(product)))
            {
                return true;
            }

            ShowFeedback("Check the list for the next item.");
            Debug.Log("Wrong product: " + product.DisplayName);
            return false;
        }

        public void NotifyRequestedProductPickedUp(ProductInteractable product)
        {
            feedbackUntil = 0f;
            wrongIngredientUntil = 0f;

            if (product != null && product.IsExtraFood)
            {
                wrongIngredientUntil = Time.time + wrongIngredientDuration;
                return;
            }

            if (!requestActive || !IsCurrentRequestedProduct(product)) return;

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
                System.StringComparison.OrdinalIgnoreCase);
        }


        void ShowFeedback(string message)
        {
            feedbackMessage = message;
            feedbackUntil = Time.time + feedbackDuration;
        }

        void DrawWrongIngredient()
        {
            if (wrongIngredientStyle == null)
            {
                wrongIngredientStyle = new GUIStyle(GUI.skin.label);
                wrongIngredientStyle.alignment = TextAnchor.MiddleCenter;
                wrongIngredientStyle.fontSize = 26;
                wrongIngredientStyle.fontStyle = FontStyle.Bold;
                wrongIngredientStyle.normal.textColor = new Color32(255, 94, 94, 255);
            }

            float remaining = wrongIngredientUntil - Time.time;
            float rise = (1f - remaining / wrongIngredientDuration) * 24f;
            Rect bounds = new Rect(0f, Screen.height * .5f - 62f - rise, Screen.width, 38f);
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
        
        
        
        void DrawRequestFeedback()
        {
            if (string.IsNullOrEmpty(feedbackMessage))
                return;

            Color background = new Color32(98, 40, 45, 245);
            Color accent = new Color32(255, 185, 185, 255);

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

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.alignment = TextAnchor.MiddleCenter;
            titleStyle.fontSize = 32;
            titleStyle.fontStyle = FontStyle.Bold;
            titleStyle.normal.textColor = accent;

            GUIStyle messageStyle = new GUIStyle(GUI.skin.label);
            messageStyle.alignment = TextAnchor.MiddleCenter;
            messageStyle.fontSize = 34;
            messageStyle.fontStyle = FontStyle.Bold;
            messageStyle.wordWrap = true;
            messageStyle.normal.textColor = Color.white;

            GUI.Label(
                new Rect(x + 15f, y + 12f, width - 30f, 45f),
                "WRONG INGREDIENT!",
                titleStyle
            );

            GUI.Label(
                new Rect(x + 25f, y + 60f, width - 50f, 75f),
                feedbackMessage,
                messageStyle
            );
        }


        void DrawPauseHint()
        {
            Rect bounds = new Rect(Screen.width - 116f, 16f, 100f, 30f);
            Color background = new Color(0f, 0f, 0f, .65f);
            GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0f, background, 0f, 6f);
            GUI.Label(bounds, "Esc  Pause", pauseHintStyle);
        }

        bool CanPauseGame()
        {
            return (viewController != null && viewController.isActiveAndEnabled) ||
                (firstPersonController != null && firstPersonController.isActiveAndEnabled);
        }

        void UpdatePauseMenu(bool paused)
        {
            if (!paused || !CanPauseGame())
            {
                HidePauseMenu();
                return;
            }

            if (pauseDocument == null)
            {
                MakePauseDocument();
            }

            VisualElement root = pauseDocument.rootVisualElement;
            if (root == null)
            {
                return;
            }

            if (root != pauseRoot)
            {
                MakePauseViews(root);
            }

            pauseRoot.style.display = DisplayStyle.Flex;
        }

        void MakePauseDocument()
        {
            GameObject pauseObject = new GameObject("Gameplay Pause Menu");
            pauseObject.transform.SetParent(transform, false);
            pauseDocument = pauseObject.AddComponent<UIDocument>();
            pausePanelSettings = Instantiate(Resources.Load<PanelSettings>("CrosshairPanel"));
            pausePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            pausePanelSettings.referenceResolution = new Vector2Int(1024, 576);
            pausePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            pausePanelSettings.match = .5f;
            pauseDocument.panelSettings = pausePanelSettings;
            pauseDocument.sortingOrder = 300;
            pauseShade = MakePauseShade();
        }

        void MakePauseViews(VisualElement root)
        {
            pauseRoot = root;
            root.styleSheets.Add(Resources.Load<StyleSheet>("KitchenPause"));
            root.AddToClassList("kitchen-pause");
            root.style.backgroundImage = Background.FromTexture2D(pauseShade);
            pauseMenu = MakePauseActions();
            root.Add(pauseMenu);
            AddPauseOptions(root);
        }

        Texture2D MakePauseShade()
        {
            const int width = 128;
            Texture2D shade = new Texture2D(width, 1, TextureFormat.RGBA32, false);
            shade.wrapMode = TextureWrapMode.Clamp;
            Color32[] colors = new Color32[width];
            for (int index = 0; index < width; index++)
            {
                float position = index / (float)(width - 1);
                float fade = Mathf.InverseLerp(.1f, .82f, position);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.SmoothStep(255f, 0f, fade));
                colors[index] = new Color32(13, 19, 29, alpha);
            }

            shade.SetPixels32(colors);
            shade.Apply(false, true);
            return shade;
        }

        VisualElement MakePauseActions()
        {
            VisualElement actions = new VisualElement();
            actions.name = "Pause actions";
            actions.AddToClassList("kitchen-pause__actions");

            Label title = new Label("Paused");
            title.AddToClassList("kitchen-pause__title");
            actions.Add(title);

            Button resume = new Button(ResumeGame) { text = "Resume", name = "Resume" };
            resume.AddToClassList("kitchen-pause__button");
            resume.AddToClassList("kitchen-pause__resume");
            Label esc = new Label("Esc");
            esc.pickingMode = PickingMode.Ignore;
            esc.AddToClassList("kitchen-pause__key");
            resume.Add(esc);
            actions.Add(resume);

            Button options = new Button(OpenOptions) { text = "Options", name = "Pause options" };
            options.AddToClassList("kitchen-pause__button");
            actions.Add(options);

            if (gameObject.scene.buildIndex >= 0)
            {
                Button restart = new Button(RestartGame) { text = "Restart", name = "Restart" };
                restart.AddToClassList("kitchen-pause__button");
                actions.Add(restart);
            }

            return actions;
        }

        void AddPauseOptions(VisualElement root)
        {
            float sensitivity = 2f;
            if (firstPersonController != null)
            {
                sensitivity = firstPersonController.mouseSensitivity;
            }

            optionsPanel = KitchenOptions.MakePausePanel(sensitivity, ChangeMouseSensitivity, CloseOptions);
            root.Add(optionsPanel);
        }

        void ResumeGame()
        {
            if (viewController != null && viewController.isActiveAndEnabled)
            {
                viewController.SetPaused(false);
            }
            else if (firstPersonController != null && firstPersonController.isActiveAndEnabled)
            {
                firstPersonController.SetPaused(false);
            }

            if (!IsGamePaused())
            {
                HidePauseMenu();
            }
        }

        void OpenOptions()
        {
            pauseMenu.style.display = DisplayStyle.None;
            optionsPanel.style.display = DisplayStyle.Flex;
        }

        void RestartGame()
        {
            pauseMenu.SetEnabled(false);
            KitchenGameResult.RestartScene(gameObject.scene);
        }

        void ChangeMouseSensitivity(float sensitivity)
        {
            if (firstPersonController != null)
            {
                firstPersonController.mouseSensitivity = sensitivity;
            }
        }

        void CloseOptions()
        {
            if (optionsPanel != null && optionsPanel.style.display.value == DisplayStyle.Flex)
            {
                optionsPanel.style.display = DisplayStyle.None;
                pauseMenu.style.display = DisplayStyle.Flex;
                PlayerPrefs.Save();
            }
        }

        void HidePauseMenu()
        {
            if (pauseRoot != null)
            {
                pauseRoot.style.display = DisplayStyle.None;
            }

            CloseOptions();
        }

        void OnDisable()
        {
            ClearHighlight();
            HidePauseMenu();
        }

        void OnDestroy()
        {
            if (pauseDocument != null)
            {
                Destroy(pauseDocument.gameObject);
            }
            if (pausePanelSettings != null)
            {
                Destroy(pausePanelSettings);
            }
            if (pauseShade != null)
            {
                Destroy(pauseShade);
            }
        }

        bool IsGamePaused()
        {
            if (viewController != null && viewController.isActiveAndEnabled)
            {
                return viewController.IsPaused || Time.timeScale == 0f;
            }

            if (firstPersonController != null)
            {
                return firstPersonController.IsPaused || Time.timeScale == 0f;
            }

            return Time.timeScale == 0f;
        }
    }
}
