using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Leftovers
{
    public class KitchenGameResult : MonoBehaviour
    {
        const string BestTimePreference = "Leftovers.BestSandwichCentiseconds";

        public string menuScene = "Intro";
        public float secretEndingFadeSeconds = .4f;
        public float tableSettleSeconds = .25f;
        public bool Finished { get; private set; }
        public bool Won { get; private set; }
        public float ElapsedSeconds { get; private set; }
        Microwave[] microwaves;
        MicrowaveFood[] foods;
        KitchenNoise kitchenNoise;
        NoiseBarUI noiseBar;
        KitchenPlateSupply plateSupply;
        KitchenHud kitchenHud;
        bool sandwichServed;
        Collider table;
        float settled;
        bool ready;
        PanelSettings panel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterScenes()
        {
            SceneManager.sceneLoaded -= AddToGame;
            SceneManager.sceneLoaded += AddToGame;
        }

        static void AddToGame(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Environment") return;
            if (FindObjectOfType<KitchenGameResult>() != null) return;
            new GameObject("Win and lose").AddComponent<KitchenGameResult>();
        }

        IEnumerator Start()
        {
            while (FindObjectOfType<KitchenIntro>() != null) yield return null;
            microwaves = FindObjectsOfType<Microwave>();
            foods = FindObjectsOfType<MicrowaveFood>(true);
            kitchenHud = FindObjectOfType<KitchenHud>();
            kitchenNoise = FindObjectOfType<KitchenNoise>();
            if (kitchenNoise != null)
            {
                noiseBar = kitchenNoise.GetComponent<NoiseBarUI>();
            }
            GameObject tabletop = GameObject.Find("Dining tabletop");
            if (tabletop != null) table = tabletop.GetComponent<Collider>();
            plateSupply = FindObjectOfType<KitchenPlateSupply>();
            if (plateSupply != null) plateSupply.OutOfPlates += OnOutOfPlates;
            gameObject.AddComponent<BedroomSecrets>();
            FridgeHum fridge = FindObjectOfType<FridgeHum>();
            if (fridge != null && fridge.lowerDoor != null)
                fridge.lowerDoor.gameObject.AddComponent<FridgeRestartNote>();
            while (RestartTransition.IsRunning) yield return null;
            ready = true;
        }

        void LateUpdate()
        {
            if (!ready || Finished || Time.timeScale == 0f) return;
            ElapsedSeconds += Time.deltaTime;
            if (kitchenNoise != null && kitchenNoise.LimitReached)
            {
                if (noiseBar == null || !noiseBar.isActiveAndEnabled || noiseBar.IsFull)
                {
                    EndGame(KitchenOutcome.NoiseLoss, GetNoiseLossReason());
                }
                return;
            }
            if (sandwichServed)
            {
                TryFinishMeal();
                return;
            }
            bool served = false;
            foreach (MicrowaveFood food in foods)
            {
                if (FoodOnTable(food)) served = true;
            }
            if (served) settled += Time.deltaTime;
            else settled = 0f;
            if (served && settled >= tableSettleSeconds) RecordServing();
        }

        string GetNoiseLossReason()
        {
            if (kitchenNoise.LossCause == NoiseCause.CabinetOpening)
            {
                return "The cabinet made too much noise when you opened it.";
            }

            if (kitchenNoise.LossCause == NoiseCause.CabinetCreak)
            {
                return "The cabinet creaked.";
            }

            if (kitchenNoise.LossCause == NoiseCause.CabinetClosing)
            {
                return "The cabinet made too much noise when you closed it.";
            }

            if (kitchenNoise.LossCause == NoiseCause.DrawerSliding)
            {
                return "The drawer made too much noise as it slid.";
            }

            if (kitchenNoise.LossCause == NoiseCause.DrawerClosing)
            {
                return "The drawer made too much noise when you closed it.";
            }

            if (kitchenNoise.LossCause == NoiseCause.ProductDropped)
            {
                return "You dropped an item.";
            }

            if (kitchenNoise.LossCause == NoiseCause.PlateBroken)
            {
                return "A plate shattered.";
            }

            if (kitchenNoise.LossCause == NoiseCause.ShelfDoorSlam)
            {
                return "The cabinet door slammed shut.";
            }

            if (kitchenNoise.LossCause == NoiseCause.DrawerSlam)
            {
                return "The drawer slammed shut.";
            }

            if (kitchenNoise.LossCause == NoiseCause.FridgeDoorSlam)
            {
                return "The fridge door slammed shut.";
            }

            if (kitchenNoise.LossCause == NoiseCause.MicrowaveDoorSlam)
            {
                return "The microwave door slammed shut.";
            }

            if (kitchenNoise.LossCause == NoiseCause.FridgeBeep)
            {
                return "The fridge beeped.";
            }

            if (kitchenNoise.LossCause == NoiseCause.MicrowaveBeep)
            {
                return "The microwave beeped.";
            }

            if (kitchenNoise.LossCause == NoiseCause.FloorCreak)
            {
                return "A floorboard creaked.";
            }

            return "The kitchen got too loud.";
        }

        bool FoodOnTable(MicrowaveFood food)
        {
            if (food == null || !food.isActiveAndEnabled || table == null || food.IsHeld || !food.IsCooked || food.heatedSeconds <= 0f) return false;
            foreach (Microwave microwave in microwaves)
            {
                if (microwave.food == food) return false;
            }
            Rigidbody body = food.GetComponent<Rigidbody>();
            if (body != null && body.velocity.sqrMagnitude > .04f) return false;
            Bounds bounds = new Bounds();
            bool found = false;
            foreach (BoxCollider part in food.GetComponentsInChildren<BoxCollider>())
            {
                if (!part.enabled || part.isTrigger) continue;
                if (!found) { bounds = part.bounds; found = true; }
                else bounds.Encapsulate(part.bounds);
            }
            if (!found) return false;
            Bounds surface = table.bounds;
            if (bounds.center.x < surface.min.x || bounds.center.x > surface.max.x) return false;
            if (bounds.center.z < surface.min.z || bounds.center.z > surface.max.z) return false;
            return Mathf.Abs(bounds.min.y - surface.max.y) < .12f;
        }

        public void ServeFood(MicrowaveFood food)
        {
            if (kitchenNoise != null && kitchenNoise.LimitReached)
            {
                return;
            }

            if (ready && !Finished && FoodOnTable(food))
                RecordServing();
        }

        void RecordServing()
        {
            sandwichServed = true;
            TodoListUI todoList = FindObjectOfType<TodoListUI>();
            if (todoList != null) todoList.CompleteTask(SandwichTask.ServeOnTable);
            TryFinishMeal();
        }

        void TryFinishMeal()
        {
            if (kitchenHud == null || kitchenHud.RoundCompleted) EndGame(KitchenOutcome.Win, null);
        }

        void OnOutOfPlates()
        {
            EndGame(KitchenOutcome.OutOfPlates, null);
        }

        public void SecretEnding(bool parents)
        {
            if (parents) EndGame(KitchenOutcome.SecretParents, null);
            else EndGame(KitchenOutcome.SecretBedroom, null);
        }

        void EndGame(KitchenOutcome outcome, string reason)
        {
            if (Finished) return;
            Finished = true;
            Won = outcome == KitchenOutcome.Win;
            foreach (FirstPersonController player in FindObjectsOfType<FirstPersonController>())
            {
                player.SetPaused(true);
                player.enabled = false;
            }
            foreach (MouseDoorInteractor input in FindObjectsOfType<MouseDoorInteractor>()) input.enabled = false;
            foreach (MouseFoodInteractor input in FindObjectsOfType<MouseFoodInteractor>()) input.enabled = false;
            foreach (MouseCabinetInteractor input in FindObjectsOfType<MouseCabinetInteractor>()) input.enabled = false;
            foreach (ProductInteractor products in FindObjectsOfType<ProductInteractor>()) products.enabled = false;
            foreach (KitchenHud hud in FindObjectsOfType<KitchenHud>()) hud.enabled = false;
            foreach (SandwichAssembly assembly in FindObjectsOfType<SandwichAssembly>()) assembly.enabled = false;
            foreach (Canvas canvas in FindObjectsOfType<Canvas>()) canvas.enabled = false;
            Time.timeScale = 0f;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
            MakeScreen(outcome, reason);
        }

        void MakeScreen(KitchenOutcome outcome, string reason)
        {
            if (outcome == KitchenOutcome.SecretBedroom || outcome == KitchenOutcome.SecretParents)
            {
                StartCoroutine(ShowSecretEnding(outcome == KitchenOutcome.SecretParents));
                return;
            }
            int runTime = Mathf.RoundToInt(ElapsedSeconds * 100f);
            bool newBest = false;
            string bestTimeText = null;
            int? peakNoisePercent = null;
            if (Won)
            {
                int bestTime = UpdateBestTime(runTime, out newBest);
                bestTimeText = FormatTime(bestTime);
                if (kitchenNoise != null)
                {
                    peakNoisePercent = Mathf.FloorToInt(kitchenNoise.PeakNoise * 100f);
                }
            }

            UIDocument document = gameObject.AddComponent<UIDocument>();
            panel = Instantiate(Resources.Load<PanelSettings>("CrosshairPanel"));
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1152, 648);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            document.panelSettings = panel;
            document.sortingOrder = 500;
            VisualElement root = document.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;

            KitchenResultOverlay overlay = new KitchenResultOverlay(outcome, reason, FormatTime(runTime),
                bestTimeText, newBest, peakNoisePercent, Restart, MainMenu);
            root.Add(overlay);
            StartCoroutine(overlay.Reveal());
        }

        IEnumerator ShowSecretEnding(bool parents)
        {
            UIDocument document = gameObject.AddComponent<UIDocument>();
            panel = Instantiate(Resources.Load<PanelSettings>("CrosshairPanel"));
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1152, 648);
            document.panelSettings = panel;
            document.sortingOrder = 1000;
            VisualElement root = document.rootVisualElement;
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;
            root.style.backgroundColor = Color.black;
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.Center;
            for (float time = 0f; time < secretEndingFadeSeconds; time += Time.unscaledDeltaTime)
            {
                root.style.opacity = Mathf.SmoothStep(0f, 1f, time / secretEndingFadeSeconds);
                yield return null;
            }
            root.style.opacity = 1f;
            yield return new WaitForSecondsRealtime(.6f);
            string message = "You went to bed hungry.\nTomorrow is another day, right?";
            string number = "SECRET ENDING 1/2";
            if (parents)
            {
                message = "You woke your parents.\nYou heard a belt buckle.\nSuddenly, you weren't hungry anymore.";
                number = "SECRET ENDING 2/2";
            }
            Label title = new Label(number);
            title.style.fontSize = 32;
            title.style.color = new Color(1f, .85f, .55f);
            title.style.marginBottom = 28;
            root.Add(title);
            Label detail = new Label(message);
            detail.style.fontSize = 24;
            detail.style.color = Color.white;
            detail.style.unityTextAlign = TextAnchor.MiddleCenter;
            detail.style.whiteSpace = WhiteSpace.Normal;
            detail.style.maxWidth = Length.Percent(85);
            detail.style.marginBottom = 36;
            root.Add(detail);
            Button menu = new Button(MainMenu) { text = "Main menu" };
            menu.style.width = 240;
            menu.style.height = 48;
            menu.style.fontSize = 22;
            root.Add(menu);
        }

        int UpdateBestTime(int runTime, out bool newBest)
        {
            int bestTime = PlayerPrefs.GetInt(BestTimePreference, int.MaxValue);
            newBest = runTime < bestTime;
            if (newBest)
            {
                PlayerPrefs.SetInt(BestTimePreference, runTime);
                PlayerPrefs.Save();
                return runTime;
            }

            return bestTime;
        }

        string FormatTime(int totalCentiseconds)
        {
            int minutes = totalCentiseconds / 6000;
            int seconds = totalCentiseconds / 100 % 60;
            int centiseconds = totalCentiseconds % 100;
            return $"{minutes:00}:{seconds:00}.{centiseconds:00}";
        }

        void Restart()
        {
            RestartScene(gameObject.scene);
        }

        internal static void RestartScene(Scene scene)
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene.buildIndex);
        }

        internal void MainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(menuScene);
        }

        void OnDestroy()
        {
            if (plateSupply != null) plateSupply.OutOfPlates -= OnOutOfPlates;
            if (panel != null) Destroy(panel);
        }
    }
}


