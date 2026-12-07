using UnityEngine;
using UnityEngine.UIElements;

namespace Leftovers
{
    internal sealed class MicrowaveDoorHint : VisualElement
    {
        const int MaximumDots = 10;
        const float OuterRingRadius = 28f;
        const float DotFadeSeconds = .46f;
        const float DotStaggerSeconds = .09f;
        const float DotPauseSeconds = .10f;

        readonly Camera view;
        readonly FridgeDoor door;
        readonly Vector3 localHandle;
        float shownAt;

        public MicrowaveDoorHint(Camera view, FridgeDoorHandle handle)
        {
            this.view = view;
            door = handle.Door;
            localHandle = door.transform.InverseTransformPoint(handle.transform.position);

            name = "microwave-door-hint";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            style.right = 0;
            style.bottom = 0;
            style.display = DisplayStyle.None;
            generateVisualContent += DrawHint;
        }

        public void Refresh(bool show)
        {
            DisplayStyle display = DisplayStyle.None;
            if (show) display = DisplayStyle.Flex;
            if (style.display.value != display)
            {
                style.display = display;
                shownAt = Time.unscaledTime;
            }
            if (show) MarkDirtyRepaint();
        }

        void DrawHint(MeshGenerationContext context)
        {
            float scale = contentRect.height / 1176f;
            if (scale <= 0f) return;

            Vector2 handlePoint = HandlePoint(door.Angle);
            float elapsed = Time.unscaledTime - shownAt;
            float ringTime = Mathf.Repeat(elapsed, 1f);
            float growth = Mathf.SmoothStep(0f, 1f, ringTime / .86f);
            float innerRadius = Mathf.Lerp(4.5f, OuterRingRadius, growth);
            float innerOpacity = Mathf.Lerp(.9f, .42f, growth);
            Painter2D painter = context.painter2D;
            painter.lineWidth = 4f * scale;
            DrawRing(painter, handlePoint, OuterRingRadius * scale, .45f);
            DrawRing(painter, handlePoint, innerRadius * scale, innerOpacity);
            DrawDots(painter, handlePoint, scale, elapsed);
        }

        void DrawDots(Painter2D painter, Vector2 handlePoint, float scale, float elapsed)
        {
            float distance = Vector2.Distance(handlePoint, HandlePoint(0f));
            int dotCount = Mathf.Min(MaximumDots, Mathf.FloorToInt(distance / (46f * scale)));
            if (dotCount == 0) return;

            float trailDuration = (dotCount - 1) * DotStaggerSeconds + DotFadeSeconds;
            float time = Mathf.Repeat(elapsed, trailDuration + DotPauseSeconds);
            if (time >= trailDuration) return;

            float radius = 5.5f * scale;
            for (int i = 0; i < dotCount; i++)
            {
                float age = time - i * DotStaggerSeconds;
                if (age <= 0f || age >= DotFadeSeconds) continue;

                float fade = Mathf.Sin(Mathf.PI * age / DotFadeSeconds);
                Color color = Color.white;
                color.a = .7f * fade * fade;
                painter.fillColor = color;
                float angle = Mathf.Lerp(door.Angle, 0f, (float)(i + 1) / dotCount);
                CirclePath(painter, HandlePoint(angle), radius);
                painter.Fill();
            }
        }

        Vector2 HandlePoint(float angle)
        {
            Vector3 point = view.WorldToViewportPoint(door.PointAtAngle(localHandle, angle));
            Rect cameraRect = view.rect;
            float screenX = cameraRect.x + point.x * cameraRect.width;
            float screenY = 1f - (cameraRect.y + point.y * cameraRect.height);
            return new Vector2(contentRect.x + screenX * contentRect.width,
                contentRect.y + screenY * contentRect.height);
        }

        void DrawRing(Painter2D painter, Vector2 point, float radius, float opacity)
        {
            Color color = Color.white;
            color.a = opacity;
            painter.strokeColor = color;
            CirclePath(painter, point, radius);
            painter.Stroke();
        }

        void CirclePath(Painter2D painter, Vector2 point, float radius)
        {
            painter.BeginPath();
            painter.Arc(point, radius, 0f, 360f);
            painter.ClosePath();
        }
    }
}
