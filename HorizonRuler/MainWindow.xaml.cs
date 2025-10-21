using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HorizonRuler;

public partial class MainWindow : Window
{
    private const double EarthRadiusMeters = 6_371_000.0;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => RenderPlot();
    }

    private void BtnRender_Click(object sender, RoutedEventArgs e)
    {
        RenderPlot();
    }

    private void RenderPlot()
    {
        CanvasPlot.Children.Clear();

        if (!double.TryParse(TbHeight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double heightMeters) || heightMeters <= 0)
        {
            MessageBox.Show(this, "Введіть додатну висоту в метрах.", "Помилка даних", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        bool useRefraction = CbRefraction.IsChecked == true;
        double theta0 = GetSelectedTheta0();
        List<double> markerAngles = ParseAngles(TbAngles.Text);

        if (!double.TryParse(TbTickKm.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double tickStepKm) || tickStepKm <= 0)
        {
            MessageBox.Show(this, "Крок підписів має бути додатним числом.", "Помилка даних", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        double rmaxNoRefKm = ComputeHorizonDistance(heightMeters, 1.0);
        double rmaxRefKm = useRefraction ? ComputeHorizonDistance(heightMeters, 7.0 / 6.0) : rmaxNoRefKm;
        double maxRadiusKm = Math.Max(rmaxNoRefKm, rmaxRefKm);
        if (maxRadiusKm <= 0)
        {
            return;
        }

        const double leftMargin = 80;
        const double topMargin = 80;
        const double rightMargin = 60;
        const double bottomMargin = 160;

        double chartWidth = CanvasPlot.Width - leftMargin - rightMargin;
        double chartHeight = CanvasPlot.Height - topMargin - bottomMargin;
        if (chartWidth <= 0 || chartHeight <= 0)
        {
            return;
        }

        DrawGrid(leftMargin, topMargin, chartWidth, chartHeight, maxRadiusKm, tickStepKm);
        DrawAxes(leftMargin, topMargin, chartWidth, chartHeight);
        DrawAxisLabels(leftMargin, topMargin, chartWidth, chartHeight);
        DrawSummary(leftMargin, topMargin, heightMeters, rmaxNoRefKm, useRefraction ? rmaxRefKm : (double?)null);

        DrawCurve(leftMargin, topMargin, chartWidth, chartHeight, rmaxNoRefKm, maxRadiusKm, theta0, Brushes.SteelBlue, isDashed: false);

        if (useRefraction)
        {
            DrawCurve(leftMargin, topMargin, chartWidth, chartHeight, rmaxRefKm, maxRadiusKm, theta0, Brushes.OrangeRed, isDashed: true);
        }

        DrawAngleMarkers(leftMargin, topMargin, chartWidth, chartHeight, markerAngles, theta0, rmaxNoRefKm, useRefraction ? rmaxRefKm : (double?)null, maxRadiusKm);
        DrawLegend(leftMargin + chartWidth - 200, topMargin + 10, useRefraction);
    }

    private static double ComputeHorizonDistance(double heightMeters, double refractionFactor)
    {
        double effectiveRadius = EarthRadiusMeters * refractionFactor;
        double distanceMeters = Math.Sqrt(2 * effectiveRadius * heightMeters + heightMeters * heightMeters);
        return distanceMeters / 1000.0;
    }

    private double GetSelectedTheta0()
    {
        if (CbTheta0.SelectedItem is ComboBoxItem item && item.Content is string text &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double result))
        {
            return result;
        }

        return 0.0;
    }

    private static List<double> ParseAngles(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return new List<double>();
        }

        var parts = raw.Split(new[] { ',', ';', '\n', '\r', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var result = new List<double>();

        foreach (string part in parts)
        {
            if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double angle))
            {
                double normalized = NormalizeAngle(angle);
                if (!result.Contains(normalized))
                {
                    result.Add(normalized);
                }
            }
        }

        result.Sort();
        return result;
    }

    private static double NormalizeAngle(double angle)
    {
        double normalized = angle % 360.0;
        return normalized < 0 ? normalized + 360.0 : normalized;
    }

    private void DrawGrid(double left, double top, double width, double height, double maxRadiusKm, double tickStepKm)
    {
        var gridStroke = new SolidColorBrush(Color.FromRgb(220, 220, 220));
        int tickCount = Math.Max(1, (int)Math.Ceiling(maxRadiusKm / tickStepKm));

        for (int i = 0; i <= tickCount; i++)
        {
            double tickValue = i * tickStepKm;
            if (tickValue > maxRadiusKm + 1e-6)
            {
                break;
            }

            double y = top + height - (tickValue / maxRadiusKm) * height;
            var line = new Line
            {
                X1 = left,
                X2 = left + width,
                Y1 = y,
                Y2 = y,
                Stroke = gridStroke,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 5 }
            };
            CanvasPlot.Children.Add(line);

            var label = new TextBlock
            {
                Text = tickValue.ToString("0.##", CultureInfo.InvariantCulture) + " км",
                FontSize = 12,
                Foreground = Brushes.Gray
            };
            Canvas.SetLeft(label, left - 70);
            Canvas.SetTop(label, y - 10);
            CanvasPlot.Children.Add(label);
        }

        for (int deg = 0; deg <= 360; deg += 30)
        {
            double x = left + (deg / 360.0) * width;
            var line = new Line
            {
                X1 = x,
                X2 = x,
                Y1 = top,
                Y2 = top + height,
                Stroke = gridStroke,
                StrokeThickness = 1,
                StrokeDashArray = new DoubleCollection { 3, 5 }
            };
            CanvasPlot.Children.Add(line);

            var label = new TextBlock
            {
                Text = $"{deg}°",
                FontSize = 12,
                Foreground = Brushes.Gray
            };
            Canvas.SetLeft(label, x - 12);
            Canvas.SetTop(label, top + height + 8);
            CanvasPlot.Children.Add(label);
        }
    }

    private void DrawAxes(double left, double top, double width, double height)
    {
        var axisBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60));

        var vertical = new Line
        {
            X1 = left,
            X2 = left,
            Y1 = top,
            Y2 = top + height,
            Stroke = axisBrush,
            StrokeThickness = 2
        };
        CanvasPlot.Children.Add(vertical);

        var horizontal = new Line
        {
            X1 = left,
            X2 = left + width,
            Y1 = top + height,
            Y2 = top + height,
            Stroke = axisBrush,
            StrokeThickness = 2
        };
        CanvasPlot.Children.Add(horizontal);
    }

    private void DrawAxisLabels(double left, double top, double width, double height)
    {
        var distanceLabel = new TextBlock
        {
            Text = "s(θ), км",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold
        };
        Canvas.SetLeft(distanceLabel, left - 70);
        Canvas.SetTop(distanceLabel, top - 40);
        CanvasPlot.Children.Add(distanceLabel);

        var angleLabel = new TextBlock
        {
            Text = "θ, градуси",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold
        };
        Canvas.SetLeft(angleLabel, left + width / 2 - 50);
        Canvas.SetTop(angleLabel, top + height + 80);
        CanvasPlot.Children.Add(angleLabel);
    }

    private void DrawSummary(double left, double top, double heightMeters, double rmaxNoRefKm, double? rmaxRefKm)
    {
        string summary = $"h = {heightMeters:0} м\nRₘₐₓ (без рефракції) = {rmaxNoRefKm:0.##} км";
        if (rmaxRefKm is double refKm)
        {
            summary += $"\nRₘₐₓ (стандартна рефракція) = {refKm:0.##} км";
        }

        var textBlock = new TextBlock
        {
            Text = summary,
            FontSize = 13,
            FontWeight = FontWeights.Medium
        };
        Canvas.SetLeft(textBlock, left);
        Canvas.SetTop(textBlock, top - 60);
        CanvasPlot.Children.Add(textBlock);
    }

    private void DrawCurve(double left, double top, double width, double height, double rmaxKm, double maxRadiusKm, double theta0, Brush color, bool isDashed)
    {
        var polyline = new Polyline
        {
            Stroke = color,
            StrokeThickness = 3,
            StrokeLineJoin = PenLineJoin.Round
        };

        if (isDashed)
        {
            polyline.StrokeDashArray = new DoubleCollection { 6, 4 };
        }

        for (int degree = 0; degree <= 360; degree++)
        {
            double distanceKm = EvaluateDistance(rmaxKm, theta0, degree);
            double x = left + (degree / 360.0) * width;
            double y = top + height - (distanceKm / maxRadiusKm) * height;
            polyline.Points.Add(new Point(x, y));
        }

        CanvasPlot.Children.Add(polyline);
    }

    private void DrawAngleMarkers(double left, double top, double width, double height, IEnumerable<double> markerAngles, double theta0, double rmaxNoRefKm, double? rmaxRefKm, double maxRadiusKm)
    {
        var markerBrush = new SolidColorBrush(Color.FromRgb(90, 90, 90));

        foreach (double angle in markerAngles)
        {
            double x = left + (angle / 360.0) * width;
            var line = new Line
            {
                X1 = x,
                X2 = x,
                Y1 = top,
                Y2 = top + height,
                Stroke = markerBrush,
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 2, 6 }
            };
            CanvasPlot.Children.Add(line);

            double distanceNoRef = EvaluateDistance(rmaxNoRefKm, theta0, angle);
            double? distanceRef = rmaxRefKm.HasValue ? EvaluateDistance(rmaxRefKm.Value, theta0, angle) : null;

            string labelText = distanceRef is double refVal
                ? $"{angle:0.#}°\n{distanceNoRef:0.##} / {refVal:0.##} км"
                : $"{angle:0.#}°\n{distanceNoRef:0.##} км";

            var label = new TextBlock
            {
                Text = labelText,
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
                Background = Brushes.White,
                Padding = new Thickness(4, 2, 4, 2)
            };

            double labelWidth = 80;
            Canvas.SetLeft(label, x - labelWidth / 2);
            Canvas.SetTop(label, top + height + 12);
            CanvasPlot.Children.Add(label);
        }
    }

    private void DrawLegend(double left, double top, bool includeRefraction)
    {
        double y = top;
        DrawLegendEntry(left, ref y, Brushes.SteelBlue, isDashed: false, "Без рефракції");
        if (includeRefraction)
        {
            DrawLegendEntry(left, ref y, Brushes.OrangeRed, isDashed: true, "Стандартна рефракція (k=7/6)");
        }
    }

    private void DrawLegendEntry(double left, ref double top, Brush color, bool isDashed, string text)
    {
        var line = new Line
        {
            X1 = left,
            X2 = left + 40,
            Y1 = top + 8,
            Y2 = top + 8,
            Stroke = color,
            StrokeThickness = 3,
            StrokeLineJoin = PenLineJoin.Round
        };

        if (isDashed)
        {
            line.StrokeDashArray = new DoubleCollection { 6, 4 };
        }

        CanvasPlot.Children.Add(line);

        var label = new TextBlock
        {
            Text = text,
            FontSize = 13
        };
        Canvas.SetLeft(label, left + 50);
        Canvas.SetTop(label, top);
        CanvasPlot.Children.Add(label);

        top += 28;
    }

    private static double EvaluateDistance(double rmaxKm, double theta0Deg, double thetaDeg)
    {
        double radians = (Math.PI / 180.0) * (thetaDeg - theta0Deg);
        double distance = rmaxKm * (1 + Math.Cos(radians)) / 2.0;
        return Math.Max(0, distance);
    }
}
