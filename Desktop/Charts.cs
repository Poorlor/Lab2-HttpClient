using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.SKCharts;
using LiveChartsCore.SkiaSharpView.VisualElements;
using LiveChartsCore.SkiaSharpView.WinForms;
using RestAPI.Models;
using SkiaSharp;

namespace Npp
{
    internal static class Charts
    {
        static DrawnLabelVisual Heading(string name) => new() { Label = { Text = name, TextSize = 18, Paint = new SolidColorPaint(SKColors.Black) } };
        public static Control Build(ChartData data, int index)
        {
            if (data.Labels.Length == 0) return new Label { Text = "За выбранный период данных нет.", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            if (index == 1)
            {
                return new PieChart
                {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White,
                    Title = Heading(data.Title),
                    LegendPosition = LegendPosition.Bottom,
                    AnimationsSpeed = TimeSpan.FromMilliseconds(1),
                    Series = data.Values.Select((v, i) => new PieSeries<double>
                    {
                        Name = data.Labels[i] + " (" + v.ToString("0.##") + " %)",
                        Values = new[] { v }
                    }).ToArray()
                };
            }
            ISeries series = index == 2 ?
                new LineSeries<double> { Name = data.Unit, Values = data.Values, LineSmoothness = 0, Fill = null } :
                new ColumnSeries<double> { Name = data.Unit, Values = data.Values, Padding = index == 3 ? 0 : 4, MaxBarWidth = index == 3 ? 1500 : 60 };
            return new CartesianChart
            {
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                AnimationsSpeed = TimeSpan.FromMilliseconds(1),
                Series = [series],
                LegendPosition = LegendPosition.Bottom,
                Title = Heading(data.Title),
                XAxes = [new Axis { Name = data.Axis, Labels = data.Labels, TextSize = 13, LabelsRotation = data.Labels.Length > 6 ? -35 : 0, MinStep = 1 }],
                YAxes = [new Axis { Name = data.Unit, MinLimit = 0, MinStep = 1, TextSize = 13 }]
            };
        }

        public static void Save(Control view, string path)
        {
            if (view is CartesianChart axis)
                new SKCartesianChart(axis) { Width = 1400, Height = 820, Background = SKColors.White }.SaveImage(path, SKEncodedImageFormat.Png, 100);
            else if (view is PieChart pie)
                new SKPieChart(pie) { Width = 1400, Height = 820, Background = SKColors.White }.SaveImage(path, SKEncodedImageFormat.Png, 100);
            else throw new Exception("Нет данных для сохранения.");
        }
    }
}
