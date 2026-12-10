using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Leftovers
{
    public enum SandwichTask
    {
        CollectIngredients,
        DeliverIngredients,
        Assemble,
        PutInMicrowave,
        Heat,
        RemoveFromMicrowave,
        ServeOnTable
    }

    public class TodoListUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text[] taskTexts;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private Image progressFill;

        private const float FrameWidth = 1320f;
        private const float FrameHeight = 400f;
        private const float ScreenMargin = 24f;
        private const float ActionFontSize = 90f;
        private readonly string[] tasks =
        {
            "Collect the ingredients",
            "Bring ingredients to the table",
            "Assemble the sandwich",
            "Put sandwich in microwave",
            "Open the door when the timer hits zero",
            "Take out the sandwich",
            "Put the sandwich on the dining table"
        };

        private bool[] completed;
        private int currentTask;
        private TMP_Text currentTaskText;
        private TMP_Text cardDetail;
        private RawImage cardIcon;
        private Texture2D sandwichIcon;
        private string ingredientIconName;
        private string ingredientName;
        private int ingredientNumber;
        private int ingredientCount;
        private bool isDeliveringIngredient;
        private bool pickedUpIngredient;
        private Canvas canvas;
        private RectTransform card;
        private float lastLayoutScale;

        SandwichAssembly assembly;
        ProductInteractor products;
        Microwave microwave;
        MicrowaveFood sandwich;

        void Awake()
        {
            completed = new bool[tasks.Length];
            SetUpCard();
            RefreshUI();
        }

        void Start()
        {
            microwave = FindObjectOfType<Microwave>();
        }

        public void TrackAssembly(SandwichAssembly station, ProductInteractor interactor)
        {
            assembly = station;
            products = interactor;
            RefreshUI();
        }

        public void TrackSandwich(MicrowaveFood food)
        {
            sandwich = food;
        }

        void LateUpdate()
        {
            UpdateCardLayout();
            if (card != null) UpdateSandwichInstruction();

            if (microwave == null || sandwich == null) return;

            if (microwave.food == sandwich) CompleteTask(SandwichTask.PutInMicrowave);
            if (sandwich.IsCooked) CompleteTask(SandwichTask.Heat);
            if (completed[(int)SandwichTask.PutInMicrowave] && sandwich.IsCooked && microwave.food != sandwich)
                CompleteTask(SandwichTask.RemoveFromMicrowave);
        }

        public void CompleteTask(SandwichTask task)
        {
            int index = (int)task;

            if (index < 0 || index >= tasks.Length || completed[index])
                return;

            completed[index] = true;
            RefreshUI();
        }

        public void CompleteNextTask()
        {
            if (currentTask < tasks.Length)
                CompleteTask((SandwichTask)currentTask);
        }

        public void SetIngredientRequest(string name, int number, int total, bool isHeld, bool wasPickedUp)
        {
            if (name == ingredientName && number == ingredientNumber &&
                total == ingredientCount && isHeld == isDeliveringIngredient && wasPickedUp == pickedUpIngredient)
                return;

            ingredientName = name;
            ingredientNumber = number;
            ingredientCount = total;
            isDeliveringIngredient = isHeld;
            pickedUpIngredient = wasPickedUp;
            RefreshUI();
        }

        [ContextMenu("Test - Complete Next Task")]
        private void TestNextTask()
        {
            if (Application.isPlaying)
                CompleteNextTask();
        }

        private void RefreshUI()
        {
            currentTask = 0;
            while (currentTask < completed.Length && completed[currentTask])
                currentTask++;

            if (card == null) return;

            cardDetail.text = "Make a sandwich";
            if (currentTask == tasks.Length)
            {
                progressText.text = "COMPLETE";
                SetActionText("Sandwich ready");
                SetCardIcon(null);
                return;
            }

            progressText.text = $"STEP {currentTask + 1} / {tasks.Length}";
            bool isIngredientTask = currentTask == (int)SandwichTask.CollectIngredients ||
                currentTask == (int)SandwichTask.DeliverIngredients;
            if (isIngredientTask && !string.IsNullOrEmpty(ingredientName))
            {
                string name = ingredientName.ToLowerInvariant();
                if (isDeliveringIngredient)
                    SetActionText($"Bring the {name} to the table");
                else if (pickedUpIngredient)
                    SetActionText($"Pick up the {name}");
                else if (name == "plate")
                    SetActionText("Take a plate from the dish rack");
                else if (name == "kitchen knife")
                    SetActionText("Find the knife by the stove");
                else if (name == "toast")
                    SetActionText("Find the toast in a cabinet");
                else
                    SetActionText($"Find the {name}");

                cardDetail.text = $"Item {ingredientNumber} of {ingredientCount}";
                SetCardIcon(ingredientName);
                return;
            }

            if (!UpdateSandwichInstruction()) SetActionText(tasks[currentTask]);
            SetCardIcon(null);
        }

        private bool UpdateSandwichInstruction()
        {
            ProductInteractable held = products != null ? products.HeldProduct : null;
            if (currentTask == (int)SandwichTask.Assemble && assembly != null && assembly.IsPreparing)
            {
                var instruction = assembly.Instruction(held);
                SetActionText(instruction.action);
                cardDetail.text = instruction.detail;
                return true;
            }
            if (currentTask == (int)SandwichTask.PutInMicrowave && sandwich != null)
            {
                if (held != null)
                {
                    SetActionText(held.DisplayName == "Ketchup" ? "Set the ketchup down" : "Put the item down");
                    cardDetail.text = "Aim at a clear spot on the table. Press E.";
                }
                else if (!sandwich.IsHeld)
                {
                    SetActionText("Pick up the sandwich");
                    cardDetail.text = "Aim at the plate and press E.";
                }
                else
                {
                    SetActionText(tasks[currentTask]);
                    cardDetail.text = "Aim inside the open microwave and press E.";
                }
                return true;
            }
            if (currentTask == (int)SandwichTask.ServeOnTable && sandwich != null)
            {
                SetActionText(tasks[currentTask]);
                cardDetail.text = sandwich.IsHeld
                    ? "Aim at the tabletop and press E."
                    : "Pick up the sandwich with E.";
                return true;
            }
            return false;
        }

        private void SetActionText(string text)
        {
            if (currentTaskText.text == text) return;

            currentTaskText.fontSize = ActionFontSize;
            float availableWidth = currentTaskText.rectTransform.rect.width - 12f;
            float textWidth = currentTaskText.GetPreferredValues(text).x;
            if (textWidth > availableWidth)
                currentTaskText.fontSize = ActionFontSize * availableWidth / textWidth;

            currentTaskText.text = text;
        }

        private void SetCardIcon(string name)
        {
            if (ingredientIconName == name) return;

            ingredientIconName = name;
            if (name == null)
                cardIcon.texture = sandwichIcon;
            else
                cardIcon.texture = Resources.Load<Texture2D>("RequestPanel/" + name);

            cardIcon.enabled = cardIcon.texture != null;
        }

        private void SetUpCard()
        {
            canvas = GetComponentInParent<Canvas>();
            Image oldBackground = GetComponent<Image>();
            Transform title = transform.Find("TitleText");
            Texture2D frame = Resources.Load<Texture2D>("RequestPanel/Frame");
            sandwichIcon = Resources.Load<Texture2D>("RequestPanel/Sandwich");

            if (canvas == null || oldBackground == null || title == null ||
                taskTexts == null || taskTexts.Length == 0 || taskTexts[0] == null ||
                progressText == null || progressFill == null || frame == null || sandwichIcon == null)
            {
                Debug.LogError("The quest card needs its UI references, frame, and sandwich icon.", this);
                return;
            }

            card = oldBackground.rectTransform;
            Place(card, 0f, 0f, FrameWidth, FrameHeight);
            oldBackground.enabled = false;
            progressFill.transform.parent.gameObject.SetActive(false);

            RawImage frameImage = AddImage("Quest frame", frame, 0f, 0f, FrameWidth, FrameHeight);
            frameImage.transform.SetAsFirstSibling();
            cardIcon = AddImage("Quest icon", sandwichIcon, 1050f, 142f, 216f, 216f);

            currentTaskText = taskTexts[0];
            currentTaskText.transform.SetParent(card, false);
            for (int i = 1; i < taskTexts.Length; i++)
            {
                if (taskTexts[i] != null)
                    taskTexts[i].gameObject.SetActive(false);
            }

            SetUpLabel(progressText, 99f, 27f, 390f, 72f, 49f, FontStyles.Bold, new Color32(45, 25, 14, 255));
            SetUpLabel(currentTaskText, 90f, 127f, 950f, 122f, ActionFontSize, FontStyles.Bold, new Color32(248, 228, 208, 255));

            cardDetail = title.GetComponent<TMP_Text>();
            SetUpLabel(cardDetail, 94f, 260f, 930f, 84f, 44f, FontStyles.Normal, new Color32(233, 211, 187, 255));
            UpdateCardLayout();
        }

        private void UpdateCardLayout()
        {
            if (card == null) return;

            float layoutScale = KitchenViewport.UiScale / canvas.scaleFactor;
            if (layoutScale == lastLayoutScale) return;

            lastLayoutScale = layoutScale;
            card.localScale = Vector3.one * (390f / FrameWidth * layoutScale);
            card.anchoredPosition = new Vector2(ScreenMargin, -ScreenMargin) * layoutScale;
        }

        private RawImage AddImage(string imageName, Texture2D texture, float x, float y, float width, float height)
        {
            GameObject child = new GameObject(imageName, typeof(RawImage));
            RawImage image = child.GetComponent<RawImage>();
            image.rectTransform.SetParent(card, false);
            Place(image.rectTransform, x, y, width, height);
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        private void SetUpLabel(TMP_Text label, float x, float y, float width, float height, float size, FontStyles style, Color color)
        {
            Place(label.rectTransform, x, y, width, height);
            label.alignment = TextAlignmentOptions.Left;
            label.enableWordWrapping = false;
            label.enableAutoSizing = false;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.raycastTarget = false;
        }

        private void Place(RectTransform rect, float x, float y, float width, float height)
        {
            Vector2 topLeft = new Vector2(0f, 1f);
            rect.anchorMin = topLeft;
            rect.anchorMax = topLeft;
            rect.pivot = topLeft;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
