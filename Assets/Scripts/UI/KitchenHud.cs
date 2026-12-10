using UnityEngine;
using UnityEngine.UIElements;


namespace Leftovers
{
    [DefaultExecutionOrder(30)]
    public partial class KitchenHud : MonoBehaviour
    {
        [SerializeField] float fridgeWarningShakeAmount = 5f;
        CameraFollow viewController;
        FirstPersonController firstPersonController;
        MouseDoorInteractor doorInteractor;
        MouseCabinetInteractor cabinetInteractor;
        MouseFoodInteractor foodInteractor;
        ProductInteractor productInteractor;
        ProductHidingSpots productHidingSpots;
        FridgeDoorAlarm[] fridgeAlarms;
        Microwave microwave;
        ProductInteractable highlightedProduct;
        Renderer highlightedHandle;
        Renderer[] highlightedRenderers;
        MaterialPropertyBlock[] originalColors;
        bool[] rendererWasVisible;
        GUIStyle labelStyle;
        GUIStyle promptStyle;
        GUIStyle promptKeyStyle;
        readonly GUIContent promptContent = new GUIContent();
        static readonly Color PromptInk = new Color(1f, .98f, .94f);
        static readonly Color PromptShadow = new Color(0f, 0f, 0f, .8f);
        const string DoorControl = "LMB";
        const float HintFadeIn = .3f;
        const float HintHold = 3f;
        const float HintFadeOut = 1f;
        const float HintDuration = HintFadeIn + HintHold + HintFadeOut;
        float startupHintTime;
        GUIStyle wrongIngredientStyle;
        GUIStyle requestStyle;
        GUIStyle applianceWarningStyle;
        GUIStyle pauseHintStyle;
        UIDocument pauseDocument;
        PanelSettings pausePanelSettings;
        Texture2D pauseShade;
        VisualElement pauseRoot;
        VisualElement pauseMenu;
        VisualElement optionsPanel;
        float fridgeWarningTime;

        Color highlightColor = new Color(1f, 0.8f, 0.35f, 1f);
        Color productHighlightColor = new Color(1f, 0.72f, 0.2f, 1f);

        void Awake()
        {
            ingredientProgress = new IngredientProgress[RequestedProductCount];
            viewController = GetComponent<CameraFollow>();
            firstPersonController = GetComponentInParent<FirstPersonController>();
            doorInteractor = GetComponent<MouseDoorInteractor>();
            cabinetInteractor = GetComponent<MouseCabinetInteractor>();
            foodInteractor = GetComponent<MouseFoodInteractor>();
            productInteractor = GetComponent<ProductInteractor>();
            productHidingSpots = GetComponent<ProductHidingSpots>();
            microwave = FindObjectOfType<Microwave>();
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
            if (!paused && startupHintTime < HintDuration && firstPersonController != null &&
                firstPersonController.isActiveAndEnabled && firstPersonController.playerCanMove)
            {
                startupHintTime += Time.deltaTime;
            }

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
            if (BedroomSecrets.Instance != null && BedroomSecrets.Instance.Hovered != null)
                return BedroomSecrets.Instance.Hovered;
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
            if (RestartTransition.IsRunning) return;
            if (IsGamePaused())
            {
                return;
            }

            Matrix4x4 previous = GUI.matrix;
            float scale = KitchenViewport.UiScale;
            GUI.matrix = previous * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                DrawHud();
            }
            finally
            {
                GUI.matrix = previous;
            }
        }

        void DrawHud()
        {
            CreateStyles();

            if (CanPauseGame())
            {
                DrawPauseHint();
            }
            DrawWrongIngredient();

            if (StartupHintVisible && Event.current.type == EventType.Repaint)
            {
                DrawStartupHint();
            }

            if (microwave != null && microwave.NeedsDoorOpened)
            {
                DrawApplianceWarning("Open the microwave door!", 0f, showBackground: false);
            }
            else if (HasFridgeWarning())
            {
                DrawApplianceWarning("Fridge left open. Close the door!", GetFridgeWarningShake(), showBackground: true);
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            string sandwichPrompt = foodInteractor != null ? foodInteractor.SandwichPrompt() : null;
            if (sandwichPrompt != null)
            {
                DrawInteractionPrompt(sandwichPrompt, "E");
                return;
            }

            if (productInteractor == null) return;
            if (BedroomSecrets.Instance != null && BedroomSecrets.Instance.Hovered != null)
            {
                DrawInteractionPrompt("Open " + BedroomSecrets.Instance.DoorName, "LMB");
                return;
            }
            if (productInteractor.HeldProduct != null)
            {
                if (cabinetInteractor != null && (cabinetInteractor.Held != null ||
                    (cabinetInteractor.Hovered != null && cabinetInteractor.Hovered.CanClose)))
                {
                    DrawMouseInteractionPrompt();
                    return;
                }
                string prep = productInteractor.PrepControl();
                if (!string.IsNullOrEmpty(prep))
                {
                    // PrepControl also returns recipe hints that have no input binding.
                    if (prep.StartsWith("[E] ", System.StringComparison.Ordinal))
                        DrawInteractionPrompt(prep.Substring(4), "E");
                    else
                        DrawInteractionPrompt(prep);
                }
                else if (productInteractor.CanPlaceHeldProduct)
                {
                    DrawInteractionPrompt("Place on table", "E");
                }
                else
                {
                    DrawInteractionPrompt("Drop " + productInteractor.HeldProduct.DisplayName.ToLowerInvariant(), "E");
                }
            }
            else if (productInteractor.TargetedProduct != null)
            {
                DrawInteractionPrompt("Pick up " + productInteractor.TargetedProduct.DisplayName.ToLowerInvariant(), "E");
            }
            else
            {
                string hint = productInteractor.PrepHint();
                if (!string.IsNullOrEmpty(hint)) DrawInteractionPrompt(hint);
                else DrawMouseInteractionPrompt();
            }
        }

        void DrawMouseInteractionPrompt()
        {
            if (cabinetInteractor != null && cabinetInteractor.Held != null && cabinetInteractor.Held.slidesOut)
            {
                DrawInteractionPrompt("Hold to slide drawer", DoorControl);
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
                    DrawDoorPrompt(GetDoorName(handle.Door), handle.Door.ClickCloses);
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
                    string partName = part.slidesOut ? "drawer" : "cabinet";
                    DrawDoorPrompt(partName, part.CanClose);
                }
            }
        }

        void DrawDoorPrompt(string name, bool canClose)
        {
            DrawInteractionPrompt((canClose ? "Hold to close " : "Hold to open ") + name, DoorControl);
        }

        string GetDoorName(FridgeDoor door)
        {
            if (door.GetComponentInParent<Microwave>() != null)
            {
                return "microwave";
            }

            if (door.transform.root.name.Contains("Fridge"))
            {
                return "fridge";
            }

            return "door";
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
            promptStyle = new GUIStyle(labelStyle);
            promptStyle.fontStyle = FontStyle.Bold;
            promptStyle.padding = new RectOffset();
            promptStyle.wordWrap = true;
            promptStyle.normal.textColor = PromptInk;
            promptKeyStyle = new GUIStyle(promptStyle);
            promptKeyStyle.wordWrap = false;
            requestStyle = new GUIStyle(labelStyle);
            requestStyle.alignment = TextAnchor.MiddleLeft;
            requestStyle.fontSize = 20;
            requestStyle.wordWrap = true;
            applianceWarningStyle = new GUIStyle(requestStyle);
            applianceWarningStyle.alignment = TextAnchor.MiddleCenter;
            applianceWarningStyle.normal.textColor = new Color(1f, 0.35f, 0.35f, 1f);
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

        void DrawApplianceWarning(string warningText, float shake, bool showBackground)
        {
            float width = Mathf.Min(420f, KitchenViewport.Width - 32f);
            float textHeight = applianceWarningStyle.CalcHeight(new GUIContent(warningText), width - 32f);
            float height = Mathf.Max(52f, textHeight + 24f);
            float left = (KitchenViewport.Width - width) * 0.5f;
            float top = KitchenViewport.Height - height - 16f;

            if (showBackground)
            {
                Rect panel = new Rect(left, top, width, height);
                Color backgroundColor = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(panel, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                    true, 0f, backgroundColor, 0f, 20f);
            }
            float textLeft = left + 16f + shake;
            GUI.Label(new Rect(textLeft, top + 12f, width - 32f, height - 24f), warningText, applianceWarningStyle);
        }

        bool StartupHintVisible => startupHintTime > 0f && startupHintTime < HintDuration;
        float StartupHintTop => KitchenViewport.Height * .54f + Mathf.Min(KitchenViewport.Width * .03f, KitchenViewport.Height * .06f);

        void DrawStartupHint()
        {
            float fadeIn = Mathf.SmoothStep(0f, 1f, startupHintTime / HintFadeIn);
            float fadeOut = Mathf.SmoothStep(0f, 1f, (HintDuration - startupHintTime) / HintFadeOut);
            Color ink = PromptInk;
            ink.a = .85f * fadeIn * fadeOut;
            float scale = Mathf.Min(KitchenViewport.ReferenceWidth / 736f, KitchenViewport.ReferenceHeight / 414f);
            float key = 22f * scale;
            float space = 2f * scale;
            float gap = 10f * scale;
            float cluster = 3f * key + 2f * space;
            promptStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(17f * scale));
            promptKeyStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(15f * scale));
            promptContent.text = "Move";
            float moveWidth = Mathf.Ceil(promptStyle.CalcSize(promptContent).x);
            float width = cluster + gap + moveWidth;
            float left = Mathf.Round((KitchenViewport.Width - width) * .5f);
            float top = Mathf.Round(StartupHintTop);
            float row = key + space;
            float middle = top + row * .5f;

            DrawStartupKey(new Rect(left + row, top, key, key), "W", ink, scale);
            DrawStartupKey(new Rect(left, top + row, key, key), "A", ink, scale);
            DrawStartupKey(new Rect(left + row, top + row, key, key), "S", ink, scale);
            DrawStartupKey(new Rect(left + 2f * row, top + row, key, key), "D", ink, scale);
            float moveLeft = left + cluster + gap;
            DrawPromptText(new Rect(moveLeft, middle, moveWidth, key), "Move", promptStyle, ink, scale);
        }

        void DrawStartupKey(Rect face, string key, Color ink, float scale)
        {
            Vector4 border = new Vector4(1.5f, 1.5f, 1.5f, 3f) * scale;
            GUI.DrawTexture(face, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0f, ink, border, 4f * scale);
            DrawPromptText(face, key, promptKeyStyle, ink, scale);
        }

        void DrawPromptText(Rect bounds, string text, GUIStyle style, Color ink, float scale)
        {
            promptContent.text = text;
            Rect shadow = bounds;
            shadow.position += new Vector2(scale, 2f * scale);
            Color shadowInk = PromptShadow;
            shadowInk.a *= ink.a;
            style.normal.textColor = shadowInk;
            GUI.Label(shadow, promptContent, style);
            style.normal.textColor = ink;
            GUI.Label(bounds, promptContent, style);
        }

        void DrawInteractionPrompt(string action, string key = null)
        {
            const float scale = KitchenViewport.ReferenceHeight / 900f;
            float keyHeight = Mathf.Round(40f * scale);
            float gap = key == null ? 0f : Mathf.Round(12f * scale);
            promptKeyStyle.fontSize = Mathf.RoundToInt(23f * scale);
            promptStyle.fontSize = Mathf.RoundToInt(24f * scale);

            float keyWidth = 0f;
            if (key != null)
            {
                promptContent.text = key;
                keyWidth = Mathf.Max(keyHeight, Mathf.Ceil(promptKeyStyle.CalcSize(promptContent).x + 14f * scale));
            }

            promptContent.text = action;
            float availableWidth = Mathf.Max(1f, KitchenViewport.Width - 24f - gap - keyWidth);
            float textWidth = Mathf.Min(Mathf.Ceil(promptStyle.CalcSize(promptContent).x), availableWidth);
            float rowHeight = Mathf.Max(keyHeight, promptStyle.CalcHeight(promptContent, textWidth));
            float left = Mathf.Round((KitchenViewport.Width - keyWidth - gap - textWidth) * .5f);
            float top = Mathf.Round(KitchenViewport.Height * .5f + 50f * scale);
            if (StartupHintVisible)
                top = Mathf.Min(top, StartupHintTop - rowHeight - 6f * scale);

            if (key != null)
            {
                Rect face = new Rect(left, top + (rowHeight - keyHeight) * .5f, keyWidth, keyHeight);
                float radius = 7f * scale;
                GUI.DrawTexture(face, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                    true, 0f, new Color(0f, 0f, 0f, .55f), 0f, radius);
                Vector4 border = new Vector4(2f, 2f, 2f, 4f) * scale;
                GUI.DrawTexture(face, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                    true, 0f, PromptInk, border, radius);
                promptKeyStyle.normal.textColor = PromptInk;
                GUI.Label(face, key, promptKeyStyle);
            }

            Rect label = new Rect(left + keyWidth + gap, top, textWidth, rowHeight);
            DrawPromptText(label, action, promptStyle, PromptInk, scale);
        }

        void DrawPauseHint()
        {
            Rect bounds = new Rect(KitchenViewport.Width - 116f, 16f, 100f, 30f);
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
            if (RestartTransition.IsRunning || !paused || !CanPauseGame())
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

            KitchenGameResult gameResult = FindObjectOfType<KitchenGameResult>();
            if (gameResult != null)
            {
                Button menu = new Button(gameResult.MainMenu) { text = "Main menu", name = "MainMenu" };
                menu.AddToClassList("kitchen-pause__button");
                actions.Add(menu);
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
