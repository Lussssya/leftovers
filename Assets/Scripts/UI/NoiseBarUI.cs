using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Leftovers
{
    public class NoiseBarUI : MonoBehaviour
    {
        const float WarningFadeSeconds = 0.3f;
        const float WarningPulseSeconds = 3.2f;
        const float NoticeableWarningVisibility = 0.4f;
        const float SlamFlyoutSeconds = 2.5f;
        const float SlamFadeInSeconds = 0.25f;
        const float SlamFadeOutSeconds = 0.6f;

        [SerializeField] KitchenNoise kitchenNoise;

        GUIStyle labelStyle;
        GUIStyle levelStyle;
        GUIStyle slamFlyoutStyle;
        GUIStyle shadowStyle;
        Texture2D panelTexture;
        Texture2D thumbTexture;
        Texture2D warningTexture;
        Canvas warningCanvas;
        RawImage warningImage;
        float displayedNoise;
        float warningVisibility;
        float warningPulseTime;

        public bool IsFull
        {
            get
            {
                return displayedNoise >= 1f;
            }
        }

        void Update()
        {
            if (kitchenNoise != null)
            {
                displayedNoise = Mathf.MoveTowards(displayedNoise,
                    kitchenNoise.NormalizedNoise, Time.deltaTime * 1.5f);
                UpdateWarning(Time.deltaTime);
            }
        }

        void UpdateWarning(float seconds)
        {
            float targetVisibility = 0f;
            if (kitchenNoise.isActiveAndEnabled && displayedNoise >= KitchenNoise.QuietThreshold)
            {
                targetVisibility = displayedNoise >= KitchenNoise.LoudThreshold
                    ? 1f : NoticeableWarningVisibility;
            }

            warningVisibility = Mathf.MoveTowards(warningVisibility, targetVisibility,
                seconds / WarningFadeSeconds);
            if (warningVisibility == 0f)
            {
                warningPulseTime = 0f;
                return;
            }

            warningPulseTime = Mathf.Repeat(warningPulseTime + seconds, WarningPulseSeconds);
        }

        void OnGUI()
        {
            if (kitchenNoise == null || !kitchenNoise.isActiveAndEnabled || Time.timeScale == 0f)
            {
                return;
            }

            CreateStyles();
            float margin = 16f * KitchenViewport.UiScale;
            float width = 400f * KitchenViewport.UiScale;
            float scale = width / 800f;
            float top = Screen.height - 184f * scale - margin;
            Matrix4x4 originalMatrix = GUI.matrix;
            Color originalColor = GUI.color;
            GUI.matrix = originalMatrix * Matrix4x4.TRS(new Vector3(margin, top, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            GUI.color = Color.white;

            GUI.DrawTexture(new Rect(0f, 0f, 800f, 184f), panelTexture);
            DrawNoiseLevel();
            DrawSlamFlyout();

            GUI.color = originalColor;
            GUI.matrix = originalMatrix;
        }

        void DrawSlamFlyout()
        {
            float age = Time.time - kitchenNoise.FirstSlamTime;
            if (kitchenNoise.LimitReached || age >= SlamFlyoutSeconds) return;

            float fadeIn = Mathf.SmoothStep(0f, 1f, age / SlamFadeInSeconds);
            float fadeOut = Mathf.SmoothStep(0f, 1f, (SlamFlyoutSeconds - age) / SlamFadeOutSeconds);
            GUI.color = new Color(1f, 1f, 1f, fadeIn * fadeOut);
            float rise = 48f * age / SlamFlyoutSeconds;
            DrawLabel(new Rect(0f, -68f - rise, 800f, 60f), "Slam again and you lose!", slamFlyoutStyle);
        }

        void LateUpdate()
        {
            if (warningVisibility == 0f || kitchenNoise == null ||
                !kitchenNoise.isActiveAndEnabled || Time.timeScale == 0f)
            {
                HideWarning();
                return;
            }

            if (warningImage == null)
            {
                CreateWarningOverlay();
            }

            float intensity = Mathf.InverseLerp(KitchenNoise.LoudThreshold, 1f, displayedNoise);
            float baseOpacity = Mathf.Lerp(0.12f, 0.91f, intensity);
            float pulseDepth = Mathf.Lerp(0.08f, 0.26f, intensity);
            float pulseAngle = warningPulseTime / WarningPulseSeconds * 2f * Mathf.PI;
            float pulse = (1f - Mathf.Cos(pulseAngle)) * 0.5f;
            float opacity = baseOpacity + (1f - baseOpacity) * pulseDepth * pulse;
            opacity *= Mathf.SmoothStep(0f, 1f, warningVisibility);

            warningImage.color = new Color(1f, 1f, 1f, opacity);
            warningImage.enabled = true;
        }

        void CreateWarningOverlay()
        {
            GameObject overlay = new GameObject("Noise warning", typeof(Canvas));
            SceneManager.MoveGameObjectToScene(overlay, gameObject.scene);
            warningCanvas = overlay.GetComponent<Canvas>();
            warningCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            warningCanvas.sortingOrder = -100;

            GameObject glow = new GameObject("Edge glow", typeof(RawImage));
            warningImage = glow.GetComponent<RawImage>();
            warningTexture = CreateWarningTexture();
            warningImage.texture = warningTexture;
            warningImage.raycastTarget = false;

            RectTransform rectangle = warningImage.rectTransform;
            rectangle.SetParent(overlay.transform, false);
            rectangle.anchorMin = Vector2.zero;
            rectangle.anchorMax = Vector2.one;
            rectangle.offsetMin = Vector2.zero;
            rectangle.offsetMax = Vector2.zero;
        }

        Texture2D CreateWarningTexture()
        {
            const int size = 256;
            Color32 clear = new Color32(139, 22, 15, 0);
            Color32 inner = new Color32(139, 22, 15, 36);
            Color32 edge = new Color32(169, 20, 23, 168);
            Color32 corner = new Color32(187, 31, 33, 230);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float vertical = 2f * y / (size - 1) - 1f;
                for (int x = 0; x < size; x++)
                {
                    float horizontal = 2f * x / (size - 1) - 1f;
                    float distance = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
                    Color32 color;
                    if (distance < 0.66f)
                    {
                        color = Color32.Lerp(clear, inner, Mathf.InverseLerp(0.46f, 0.66f, distance));
                    }
                    else if (distance < 0.93f)
                    {
                        color = Color32.Lerp(inner, edge, Mathf.InverseLerp(0.66f, 0.93f, distance));
                    }
                    else
                    {
                        color = Color32.Lerp(edge, corner, Mathf.InverseLerp(0.93f, 1.29f, distance));
                    }

                    pixels[y * size + x] = color;
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        void HideWarning()
        {
            if (warningImage != null)
            {
                warningImage.enabled = false;
            }
        }

        void OnDisable()
        {
            HideWarning();
        }

        void OnDestroy()
        {
            if (warningTexture != null)
            {
                Destroy(warningTexture);
            }
            if (warningCanvas != null)
            {
                Destroy(warningCanvas.gameObject);
            }
        }

        void DrawNoiseLevel()
        {
            Color fillColor = new Color32(165, 188, 123, 255);
            string level = "Quiet";
            if (displayedNoise >= KitchenNoise.LoudThreshold)
            {
                fillColor = new Color32(222, 139, 119, 255);
                level = "Loud";
            }
            else if (displayedNoise >= KitchenNoise.QuietThreshold)
            {
                fillColor = new Color32(225, 185, 117, 255);
                level = "Noticeable";
            }

            Rect title = new Rect(136f, 25f, 260f, 55f);
            Rect status = new Rect(398f, 25f, 342f, 55f);
            DrawLabel(title, "Noise", labelStyle);
            levelStyle.normal.textColor = fillColor;
            DrawLabel(status, level, levelStyle);

            Rect track = new Rect(134f, 91f, 610f, 40f);
            DrawRectangle(track, new Color32(37, 24, 20, 255), 20f);
            DrawRectangle(new Rect(139f, 96f, 600f, 30f),
                new Color32(66, 62, 64, 255), 15f);
            DrawRectangle(new Rect(141f, 100f, 596f, 26f),
                new Color32(57, 55, 59, 255), 13f);

            float value = Mathf.Clamp01(displayedNoise);
            float markerPosition = Mathf.Lerp(154f, 724f, value);
            if (value > 0f)
            {
                Rect fill = new Rect(140f, 97f, markerPosition - 140f, 28f);
                DrawRectangle(fill, fillColor, 14f);
                Color highlight = Color.Lerp(fillColor, new Color32(241, 229, 189, 255), 0.25f);
                DrawRectangle(new Rect(fill.x + 3f, fill.y + 2f,
                    Mathf.Max(0f, fill.width - 6f), 7f), highlight, 3f);
            }

            GUI.DrawTexture(new Rect(markerPosition - 32f, 79f, 64f, 68f), thumbTexture);
        }

        void DrawLabel(Rect rectangle, string text, GUIStyle style)
        {
            Rect shadow = rectangle;
            shadow.y = shadow.y + 2f;
            shadowStyle.alignment = style.alignment;
            shadowStyle.fontSize = style.fontSize;
            GUI.Label(shadow, text, shadowStyle);
            GUI.Label(rectangle, text, style);
        }

        void CreateStyles()
        {
            if (labelStyle != null)
            {
                return;
            }

            panelTexture = Resources.Load<Texture2D>("NoiseBar/Panel");
            thumbTexture = Resources.Load<Texture2D>("NoiseBar/Thumb");
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 46;
            labelStyle.fontStyle = FontStyle.Bold;
            labelStyle.alignment = TextAnchor.MiddleLeft;
            labelStyle.padding = new RectOffset(0, 0, 0, 0);
            labelStyle.normal.textColor = new Color32(246, 228, 202, 255);
            levelStyle = new GUIStyle(labelStyle);
            levelStyle.fontSize = 42;
            levelStyle.alignment = TextAnchor.MiddleRight;
            slamFlyoutStyle = new GUIStyle(levelStyle);
            slamFlyoutStyle.alignment = TextAnchor.MiddleCenter;
            slamFlyoutStyle.normal.textColor = new Color32(255, 94, 94, 255);
            shadowStyle = new GUIStyle(labelStyle);
            shadowStyle.normal.textColor = new Color32(28, 20, 17, 190);
        }

        void DrawRectangle(Rect rectangle, Color color, float radius)
        {
            float cornerRadius = Mathf.Min(radius, rectangle.width * 0.5f);
            GUI.DrawTexture(rectangle, Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0f, color, 0f, cornerRadius);
        }
    }
}
