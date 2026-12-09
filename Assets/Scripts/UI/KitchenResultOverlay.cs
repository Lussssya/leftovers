using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace Leftovers
{
    internal enum KitchenOutcome { Win, NoiseLoss, OutOfPlates, SecretBedroom, SecretParents }

    internal sealed class KitchenResultOverlay : VisualElement
    {
        readonly VisualElement shade;
        readonly VisualElement symbol;
        readonly Label title;
        readonly Label detail;
        readonly VisualElement stats;
        readonly VisualElement actions;
        float elapsed;

        public KitchenResultOverlay(KitchenOutcome outcome, string reason, string runTimeText, string bestTimeText,
            bool newBest, int? peakNoisePercent, Action replay, Action menu)
        {
            bool won = outcome == KitchenOutcome.Win;
            name = "LossOverlay";
            if (won) name = "WinOverlay";
            styleSheets.Add(Resources.Load<StyleSheet>("KitchenResult"));
            AddToClassList("kitchen-result");

            shade = new VisualElement();
            shade.AddToClassList("result-shade");
            Add(shade);

            symbol = new VisualElement();
            symbol.AddToClassList("result-symbol");
            Add(symbol);
            string heading = "Someone’s awake.";
            string replayText = "Try again";
            if (won)
            {
                symbol.name = "Star";
                symbol.generateVisualContent += DrawStar;
                heading = "You got away with it.";
                replayText = "Play again";
            }
            else if (outcome == KitchenOutcome.OutOfPlates)
            {
                symbol.name = "BrokenPlate";
                symbol.generateVisualContent += DrawBrokenPlate;
                heading = "Out of plates.";
            }
            else
            {
                symbol.name = "BedroomDoor";
                symbol.generateVisualContent += DrawBedroomDoor;
            }

            title = AddLabel(this, heading, "result-title");
            if (won)
            {
                stats = new VisualElement();
                stats.name = "ResultStats";
                stats.AddToClassList("result-stats");
                Add(stats);
                AddWinStats(runTimeText, bestTimeText, newBest, peakNoisePercent);
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                detail = AddLabel(this, reason, "result-detail");
            }

            actions = new VisualElement();
            actions.AddToClassList("result-actions");
            Button playAgain = new Button(replay) { text = replayText, name = "Restart" };
            playAgain.AddToClassList("result-replay");
            actions.Add(playAgain);
            actions.Add(new Button(menu) { text = "Main menu", name = "MainMenu" });
            Add(actions);
            actions.SetEnabled(false);
            ShowFrame(0f);
        }

        void AddWinStats(string runTimeText, string bestTimeText, bool newBest, int? peakNoisePercent)
        {
            if (newBest)
            {
                VisualElement best = AddStat("New best", runTimeText, "BestTime");
                best.AddToClassList("result-stat-best");
            }
            else
            {
                AddStat("Time", runTimeText, "RunTime");
                VisualElement best = AddStat("Best time", bestTimeText, "BestTime");
                best.AddToClassList("result-stat-best");
            }

            if (peakNoisePercent.HasValue)
            {
                int percent = Mathf.Clamp(peakNoisePercent.Value, 0, 100);
                VisualElement noise = AddStat("Peak noise", $"{percent}%", "PeakNoise");
                noise.AddToClassList("result-stat-noise");
                AddNoiseMeter(noise, percent);
            }
        }

        VisualElement AddStat(string labelText, string valueText, string valueName)
        {
            VisualElement stat = new VisualElement();
            stat.AddToClassList("result-stat");
            AddLabel(stat, labelText, "result-stat-label");
            Label value = AddLabel(stat, valueText, "result-stat-value");
            value.name = valueName;
            stats.Add(stat);
            return stat;
        }

        static void AddNoiseMeter(VisualElement stat, int percent)
        {
            VisualElement track = new VisualElement();
            track.AddToClassList("result-noise-track");
            VisualElement fill = new VisualElement();
            fill.AddToClassList("result-noise-fill");
            fill.style.width = Length.Percent(percent);
            track.Add(fill);
            stat.Add(track);
        }

        static Label AddLabel(VisualElement parent, string text, string className)
        {
            Label label = new Label(text);
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        public IEnumerator Reveal()
        {
            float start = Time.unscaledTime;
            while (elapsed < 2.4f)
            {
                ShowFrame(Time.unscaledTime - start);
                yield return null;
            }
        }

        static float Progress(float time, float start, float duration)
        {
            return Mathf.SmoothStep(0f, 1f, (time - start) / duration);
        }

        void ShowFrame(float time)
        {
            elapsed = time;
            shade.style.opacity = Progress(time, .25f, .55f);
            symbol.style.opacity = Progress(time, .4f, .23f);
            title.style.opacity = Progress(time, .5f, .5f);
            if (detail != null)
            {
                detail.style.opacity = Progress(time, .64f, .5f);
            }
            if (stats != null)
            {
                stats.style.opacity = Progress(time, 1f, .45f);
            }
            float buttons = Progress(time, 1.42f, .45f);
            actions.style.opacity = buttons;
            if (buttons >= 1f && !actions.enabledSelf) actions.SetEnabled(true);
            symbol.MarkDirtyRepaint();
        }

        void DrawBrokenPlate(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            painter.strokeColor = new Color32(242, 165, 150, 255);
            painter.fillColor = new Color32(55, 43, 49, 255);
            painter.lineWidth = 2.8f;
            painter.lineJoin = LineJoin.Round;
            float split = 1f + 4f * Progress(elapsed, .45f, .35f);
            Vector2 left = symbol.contentRect.center + Vector2.left * split;
            Vector2 right = symbol.contentRect.center + new Vector2(split, split * .6f);
            DrawPlateHalf(painter, left, true);
            DrawPlateHalf(painter, right, false);
        }

        static void DrawPlateHalf(Painter2D painter, Vector2 center, bool left)
        {
            float side = left ? -1f : 1f;
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(0, -25));
            painter.BezierCurveTo(center + new Vector2(side * 33, -25),
                center + new Vector2(side * 33, 25), center + new Vector2(0, 25));
            painter.LineTo(center + new Vector2(4, 7));
            painter.LineTo(center + new Vector2(-5, 2));
            painter.LineTo(center + new Vector2(3, -9));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(side * 9, -15));
            painter.BezierCurveTo(center + new Vector2(side * 22, -8),
                center + new Vector2(side * 22, 8), center + new Vector2(side * 9, 15));
            painter.Stroke();
        }

        void DrawBedroomDoor(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            Vector2 center = symbol.contentRect.center;
            float open = Progress(elapsed, .62f, .8f);
            float edge = Mathf.Lerp(17f, 2f, open);
            float inset = 6f * open;
            Color coral = new Color32(242, 165, 150, 255);
            painter.lineWidth = 2.8f;
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            painter.strokeColor = new Color32(242, 165, 150, 96);
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-31f, 28f));
            painter.LineTo(center + new Vector2(30f, 28f));
            painter.Stroke();

            if (open > 0f)
            {
                Color light = new Color32(252, 201, 171, 255);
                light.a = .85f * open;
                painter.fillColor = light;
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(edge, -24f + inset));
                painter.LineTo(center + new Vector2(17f, -24f));
                painter.LineTo(center + new Vector2(17f, 23f));
                painter.LineTo(center + new Vector2(17f + 12f * open, 24f + 6f * open));
                painter.LineTo(center + new Vector2(edge, 24f));
                painter.ClosePath();
                painter.Fill();
            }

            painter.strokeColor = coral;
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-20f, 25f));
            painter.LineTo(center + new Vector2(-20f, -27f));
            painter.LineTo(center + new Vector2(20f, -27f));
            painter.LineTo(center + new Vector2(20f, 25f));
            painter.Stroke();

            painter.fillColor = new Color32(39, 35, 43, 255);
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-17f, -24f));
            painter.LineTo(center + new Vector2(edge, -24f + inset));
            painter.LineTo(center + new Vector2(edge, 24f - inset));
            painter.LineTo(center + new Vector2(-17f, 24f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();

            painter.BeginPath();
            painter.MoveTo(center + new Vector2(edge - 7f, -1f));
            painter.LineTo(center + new Vector2(edge - 4f, -1f));
            painter.Stroke();
        }

        void DrawStar(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            Vector2 center = symbol.contentRect.center;
            float radius = 19.2f;
            painter.lineWidth = 1.7f;
            painter.lineJoin = LineJoin.Round;
            StarPath(painter, center, radius, 5, .46f);
            painter.strokeColor = new Color32(186, 186, 193, 255);
            painter.Stroke();

            float age = elapsed - .78f;
            if (age <= 0f)
            {
                return;
            }

            float t = Mathf.Clamp01(age / .43f);
            float pop = 1f - Mathf.Pow(1f - t, 3f) + .32f * Mathf.Sin(Mathf.PI * t);
            StarPath(painter, center, radius * pop, 5, .46f);
            painter.fillColor = new Color32(255, 218, 89, 255);
            painter.Fill();
            painter.strokeColor = new Color32(255, 223, 120, 255);
            painter.Stroke();
            DrawSparks(painter, center, age);
        }

        static void StarPath(Painter2D painter, Vector2 center, float radius, int tips, float inset)
        {
            painter.BeginPath();
            painter.MoveTo(center + Vector2.down * radius);
            for (int i = 1; i < tips * 2; i++)
            {
                float angle = Mathf.PI * i / tips - Mathf.PI * .5f;
                float length = radius;
                if (i % 2 == 1) length *= inset;
                painter.LineTo(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length);
            }
            painter.ClosePath();
        }

        static void DrawSparks(Painter2D painter, Vector2 center, float age)
        {
            float t = (age - .06f) / .57f;
            if (t <= 0f || t >= 1f) return;
            int count = 8;
            float size = 3.8f * Mathf.Sin(Mathf.PI * t);
            painter.fillColor = new Color32(255, 230, 143, 255);
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count - 1.85f;
                float radius = Mathf.Lerp(17f, 43f - 8f * (i % 2), 1f - (1f - t) * (1f - t));
                Vector2 position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                StarPath(painter, position, size, 4, .25f);
                painter.Fill();
            }
        }
    }
}
