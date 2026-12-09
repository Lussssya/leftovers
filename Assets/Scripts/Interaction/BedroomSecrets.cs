using System.Collections;
using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(25)]
    public class BedroomSecrets : MonoBehaviour
    {
        public static BedroomSecrets Instance { get; private set; }
        public Renderer Hovered { get; private set; }
        public string DoorName { get; private set; }
        public float interactionReach = 3f;
        public float subtitleSeconds = 2.5f;
        public float finalThoughtDelaySeconds = .35f;
        public float dreamDelaySeconds = 2f;
        public float dreamFadeInSeconds = .6f;
        public float dreamHoldSeconds = 2.5f;
        public float dreamFadeOutSeconds = .8f;
        float dreamStarted;
        bool showingDream;
        Renderer[] handles;
        Bounds[] targets;
        int[] attempts;
        int bedroom;
        Camera view;
        KitchenGameResult result;
        ProductInteractor products;
        MouseFoodInteractor food;
        MouseDoorInteractor doors;
        MouseCabinetInteractor cabinets;
        string thought;
        float thoughtUntil;
        float nextAttempt;
        bool entering;
        public static bool DreamThoughtPending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDreamThought()
        {
            DreamThoughtPending = false;
        }

        void Start()
        {
            Instance = this;
            result = GetComponent<KitchenGameResult>();
            if (DreamThoughtPending)
            {
                DreamThoughtPending = false;
                StartCoroutine(ShowDreamThought());
            }
            FirstPersonController player = FindObjectOfType<FirstPersonController>();
            view = player.GetComponentInChildren<Camera>();
            products = FindObjectOfType<ProductInteractor>();
            food = FindObjectOfType<MouseFoodInteractor>();
            doors = FindObjectOfType<MouseDoorInteractor>();
            cabinets = FindObjectOfType<MouseCabinetInteractor>();
            GameObject first = GameObject.Find("Door lever");
            GameObject second = GameObject.Find("Door lever.001");
            if (first == null || second == null) { enabled = false; return; }
            handles = new Renderer[] { first.GetComponent<Renderer>(), second.GetComponent<Renderer>() };
            targets = new Bounds[2];
            attempts = new int[2];
            for (int i = 0; i < handles.Length; i++)
            {
                targets[i] = handles[i].bounds;
                targets[i].Expand(.06f);
            }
            FridgeHum fridge = FindObjectOfType<FridgeHum>();
            if (fridge != null && Vector3.Distance(handles[1].bounds.center, fridge.transform.position) <
                Vector3.Distance(handles[0].bounds.center, fridge.transform.position)) bedroom = 1;
        }

        void LateUpdate()
        {
            Hovered = null;
            if (view == null || result.Finished || entering || Time.timeScale == 0f) return;
            if (products != null && (products.HeldProduct != null || products.TargetedProduct != null)) return;
            if (food != null && food.Held != null) return;
            if (doors != null && doors.Held != null) return;
            if (cabinets != null && cabinets.Held != null) return;
            Ray ray = view.ScreenPointToRay(view.pixelRect.center);
            RaycastHit obstruction;
            for (int i = 0; i < targets.Length; i++)
            {
                float distance;
                if (!targets[i].IntersectRay(ray, out distance) || distance > interactionReach) continue;
                if (Physics.Raycast(ray, out obstruction, Mathf.Max(0f, distance - .02f), ~0,
                    QueryTriggerInteraction.Ignore)) continue;
                Hovered = handles[i];
                DoorName = "parents' bedroom";
                if (i == bedroom) DoorName = "your bedroom";
                if (Input.GetMouseButtonDown(0) && Time.time >= nextAttempt) TryDoor(i);
                return;
            }
        }

        void TryDoor(int index)
        {
            showingDream = false;
            attempts[index]++;
            int count = attempts[index];
            bool parents = index != bedroom;
            thought = "But I'm hungry!";
            if (parents) thought = "Why would I even go there?";
            if (count == 6)
            {
                thought = "But I'm REALLY hungry.";
                if (parents) thought = "I shouldn't do that.";
            }
            if (count == 7)
            {
                thought = "Am I hungry?";
                if (parents) thought = "I REALLY shouldn't do that.";
            }
            if (count >= 8)
            {
                thought = "Sleep sounds better.";
                if (parents) thought = "What could go wrong?";
                entering = true;
                StartCoroutine(EnterRoom(parents));
            }
            thoughtUntil = Time.time + subtitleSeconds;
            nextAttempt = Time.time + .65f;
        }

        IEnumerator EnterRoom(bool parents)
        {
            yield return new WaitForSeconds(finalThoughtDelaySeconds);
            if (!result.Finished) result.SecretEnding(parents);
        }

        IEnumerator ShowDreamThought()
        {
            while (RestartTransition.IsRunning) yield return null;
            yield return new WaitForSeconds(dreamDelaySeconds);
            if (result.Finished || entering) yield break;
            thought = "Am I dreaming?";
            showingDream = true;
            dreamStarted = Time.time;
            thoughtUntil = Time.time + dreamFadeInSeconds + dreamHoldSeconds + dreamFadeOutSeconds;
        }

        void OnGUI()
        {
            if (result == null || result.Finished || Time.timeScale == 0f || Time.time >= thoughtUntil) return;
            float alpha = 1f;
            if (showingDream)
            {
                float elapsed = Time.time - dreamStarted;
                alpha = Mathf.SmoothStep(0f, 1f, elapsed / Mathf.Max(.001f, dreamFadeInSeconds));
                if (elapsed > dreamFadeInSeconds + dreamHoldSeconds)
                    alpha = Mathf.SmoothStep(0f, 1f, (thoughtUntil - Time.time) / Mathf.Max(.001f, dreamFadeOutSeconds));
            }
            GUIStyle style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.wordWrap = true;
            style.fontStyle = FontStyle.Italic;
            style.fontSize = Mathf.RoundToInt(24f * KitchenViewport.UiScale);
            Rect bounds = new Rect(Screen.width * .15f, Screen.height * .78f, Screen.width * .7f, Screen.height * .12f);
            style.normal.textColor = new Color(0f, 0f, 0f, alpha);
            GUI.Label(new Rect(bounds.x + 2f, bounds.y + 2f, bounds.width, bounds.height), thought, style);
            style.normal.textColor = new Color(1f, .97f, .88f, alpha);
            GUI.Label(bounds, thought, style);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
