using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Leftovers
{
    public class RestartTransition : MonoBehaviour
    {
        public static bool IsRunning { get; private set; }
        PanelSettings panel;
        VisualElement screen;
        List<Behaviour> controls = new List<Behaviour>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTransition()
        {
            IsRunning = false;
        }

        public static void Begin(string scene, float fadeOut, float hold, float fadeIn)
        {
            if (IsRunning) return;
            IsRunning = true;
            GameObject overlay = new GameObject("Restart fade");
            DontDestroyOnLoad(overlay);
            RestartTransition transition = overlay.AddComponent<RestartTransition>();
            transition.StartCoroutine(transition.Reload(scene, fadeOut, hold, fadeIn));
        }

        IEnumerator Reload(string scene, float fadeOut, float hold, float fadeIn)
        {
            UIDocument document = gameObject.AddComponent<UIDocument>();
            panel = Instantiate(Resources.Load<PanelSettings>("CrosshairPanel"));
            panel.sortingOrder = 10000;
            document.panelSettings = panel;
            document.sortingOrder = 10000;
            screen = document.rootVisualElement;
            screen.style.position = Position.Absolute;
            screen.style.left = 0;
            screen.style.right = 0;
            screen.style.top = 0;
            screen.style.bottom = 0;
            screen.style.backgroundColor = Color.black;
            screen.style.opacity = 0f;

            FreezeControls();
            yield return Fade(0f, 1f, fadeOut);
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, hold));
            yield return SceneManager.LoadSceneAsync(scene);
            controls.Clear();
            yield return null;
            FreezeControls();
            yield return Fade(1f, 0f, fadeIn);

            foreach (Behaviour control in controls)
            {
                if (control != null) control.enabled = true;
            }
            Time.timeScale = 1f;
            IsRunning = false;
            Destroy(gameObject);
        }

        void FreezeControls()
        {
            List<Behaviour> inputs = new List<Behaviour>();
            inputs.AddRange(FindObjectsOfType<FirstPersonController>());
            inputs.AddRange(FindObjectsOfType<MouseDoorInteractor>());
            inputs.AddRange(FindObjectsOfType<MouseFoodInteractor>());
            inputs.AddRange(FindObjectsOfType<MouseCabinetInteractor>());
            inputs.AddRange(FindObjectsOfType<ProductInteractor>());
            inputs.AddRange(FindObjectsOfType<KitchenHud>());
            inputs.AddRange(FindObjectsOfType<SandwichAssembly>());
            foreach (Behaviour input in inputs)
            {
                if (!input.enabled) continue;
                controls.Add(input);
                input.enabled = false;
            }
            Time.timeScale = 0f;
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime)
            {
                float progress = Mathf.SmoothStep(0f, 1f, time / seconds);
                screen.style.opacity = Mathf.Lerp(from, to, progress);
                yield return null;
            }
            screen.style.opacity = to;
        }

        void OnDestroy()
        {
            if (panel != null) Destroy(panel);
        }
    }
}
