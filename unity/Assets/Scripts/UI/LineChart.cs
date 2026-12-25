using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// A small line chart drawn with UI Toolkit's vector API (Painter2D). Each series is a polyline in
    /// data coordinates; the chart maps them into its content box and draws a light grid. Axis
    /// labels are optional Label children, so they use the panel's font and styles.
    /// </summary>
    public sealed class LineChart : VisualElement
    {
        public sealed class Series
        {
            public Color Color = Color.white;
            public float Width = 2f;
            public readonly List<Vector2> Points = new List<Vector2>();
        }

        private readonly List<Series> _series = new List<Series>();
        private readonly VisualElement _labels;
        private Rect _range = new Rect(0, 0, 1, 1);

        public LineChart()
        {
            AddToClassList("line-chart");
            generateVisualContent += Draw;

            _labels = new VisualElement { pickingMode = PickingMode.Ignore };
            _labels.AddToClassList("line-chart__labels");
            Add(_labels);
            RegisterCallback<GeometryChangedEvent>(_ => RebuildLabels());
        }

        public int XDivisions { get; set; } = 4;
        public int YDivisions { get; set; } = 4;
        public bool ShowAxisLabels { get; set; }
        public Func<float, string> XFormat { get; set; } = v => v.ToString("0", CultureInfo.InvariantCulture);
        public Func<float, string> YFormat { get; set; } = v => v.ToString("0", CultureInfo.InvariantCulture);
        public Color GridColor { get; set; } = new Color(1f, 1f, 1f, 0.08f);

        /// <summary>Space reserved for axis labels when they are shown, in pixels.</summary>
        private float LeftMargin => ShowAxisLabels ? 34f : 2f;
        private float BottomMargin => ShowAxisLabels ? 16f : 2f;

        /// <summary>Replaces all series and the visible range (xMin, yMin, width, height in data units).</summary>
        public void SetData(IEnumerable<Series> series, Rect range)
        {
            _series.Clear();
            _series.AddRange(series);
            _range = range.width > 0 && range.height > 0 ? range : new Rect(0, 0, 1, 1);
            MarkDirtyRepaint();
            RebuildLabels();
        }

        private Rect PlotArea
        {
            get
            {
                var r = contentRect;
                return new Rect(r.x + LeftMargin, r.y + 2f, Mathf.Max(1f, r.width - LeftMargin - 4f), Mathf.Max(1f, r.height - BottomMargin - 4f));
            }
        }

        private Vector2 ToPixels(Vector2 data, Rect plot) => new Vector2(
            plot.x + (data.x - _range.xMin) / _range.width * plot.width,
            plot.yMax - (data.y - _range.yMin) / _range.height * plot.height);

        private void Draw(MeshGenerationContext context)
        {
            var plot = PlotArea;
            var painter = context.painter2D;

            // Grid
            painter.strokeColor = GridColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            for (int i = 0; i <= XDivisions; i++)
            {
                float x = plot.x + plot.width * i / XDivisions;
                painter.MoveTo(new Vector2(x, plot.y));
                painter.LineTo(new Vector2(x, plot.yMax));
            }
            for (int i = 0; i <= YDivisions; i++)
            {
                float y = plot.y + plot.height * i / YDivisions;
                painter.MoveTo(new Vector2(plot.x, y));
                painter.LineTo(new Vector2(plot.xMax, y));
            }
            painter.Stroke();

            // Series
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;
            foreach (var series in _series)
            {
                if (series.Points.Count < 2) continue;
                painter.strokeColor = series.Color;
                painter.lineWidth = series.Width;
                painter.BeginPath();
                painter.MoveTo(ToPixels(series.Points[0], plot));
                for (int i = 1; i < series.Points.Count; i++) painter.LineTo(ToPixels(series.Points[i], plot));
                painter.Stroke();
            }
        }

        private void RebuildLabels()
        {
            _labels.Clear();
            if (!ShowAxisLabels || float.IsNaN(contentRect.width) || contentRect.width <= 0) return;

            var plot = PlotArea;
            for (int i = 0; i <= XDivisions; i++)
            {
                float value = _range.xMin + _range.width * i / XDivisions;
                AddLabel(XFormat(value), plot.x + plot.width * i / XDivisions - 20f, plot.yMax + 2f, "line-chart__label--x");
            }
            for (int i = 0; i <= YDivisions; i++)
            {
                float value = _range.yMin + _range.height * i / YDivisions;
                AddLabel(YFormat(value), 0f, plot.yMax - plot.height * i / YDivisions - 7f, "line-chart__label--y");
            }
        }

        private void AddLabel(string text, float left, float top, string modifier)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("line-chart__label");
            label.AddToClassList(modifier);
            label.style.left = left;
            label.style.top = top;
            _labels.Add(label);
        }
    }

    /// <summary>A horizontal bar split into a front share (left) and rear share (right), with a 50% tick.</summary>
    public sealed class BalanceBar : VisualElement
    {
        private float _fraction = 0.5f;

        public BalanceBar()
        {
            AddToClassList("balance-bar");
            generateVisualContent += Draw;
        }

        public Color FrontColor { get; set; } = new Color(0.91f, 0.45f, 0.12f);
        public Color RearColor { get; set; } = new Color(0.30f, 0.60f, 0.95f);

        /// <summary>Front share, 0-1.</summary>
        public float Fraction
        {
            get => _fraction;
            set
            {
                _fraction = Mathf.Clamp01(value);
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;

            var painter = context.painter2D;
            float split = r.x + r.width * _fraction;
            FillRect(painter, new Rect(r.x, r.y, split - r.x, r.height), FrontColor);
            FillRect(painter, new Rect(split, r.y, r.xMax - split, r.height), RearColor);

            painter.strokeColor = new Color(1f, 1f, 1f, 0.8f);
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            float middle = r.x + r.width * 0.5f;
            painter.MoveTo(new Vector2(middle, r.y - 2f));
            painter.LineTo(new Vector2(middle, r.yMax + 2f));
            painter.Stroke();
        }

        private static void FillRect(Painter2D painter, Rect rect, Color color)
        {
            if (rect.width <= 0) return;
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMin));
            painter.LineTo(new Vector2(rect.xMax, rect.yMax));
            painter.LineTo(new Vector2(rect.xMin, rect.yMax));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
