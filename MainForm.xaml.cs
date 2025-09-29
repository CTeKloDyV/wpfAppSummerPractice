using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace AvioCore
{
    public partial class MainForm : UserControl, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private enum ChartType { Tests, Loads, Costs }
        private ChartType _current = ChartType.Tests;

        private readonly List<TestPoint> _testsData = new();
        private readonly List<KeyValuePair<string, double>> _loadsData = new();
        private readonly List<KeyValuePair<string, double>> _costsData = new();

        private ISeries[] _series = Array.Empty<ISeries>();
        public ISeries[] Series
        {
            get => _series;
            set { _series = value; OnPropertyChanged(nameof(Series)); }
        }

        private Axis[] _xAxes = Array.Empty<Axis>();
        public Axis[] XAxes
        {
            get => _xAxes;
            set { _xAxes = value; OnPropertyChanged(nameof(XAxes)); }
        }

        private Axis[] _yAxes = Array.Empty<Axis>();
        public Axis[] YAxes
        {
            get => _yAxes;
            set { _yAxes = value; OnPropertyChanged(nameof(YAxes)); }
        }

        public MainForm()
        {
            InitializeComponent();
            DataContext = this;
            UpdateChart();
        }

        private void OnModeChecked(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleButton tb && tb.Tag is string tag)
            {
                _current = tag switch
                {
                    "Loads" => ChartType.Loads,
                    "Costs" => ChartType.Costs,
                    _ => ChartType.Tests
                };
                UpdateChart();
            }
        }

        private void UpdateChart()
        {
            LoadData();
            if (_current == ChartType.Tests) BuildTestsChart();
            else BuildBarChart();
        }

        private void BuildBarChart()
        {
            bool isLoad = _current == ChartType.Loads;
            var data = isLoad ? _loadsData : _costsData;

            // 1) ColumnSeries: числа сверху + тултип с полным именем испытания
            Series = new ISeries[]
            {
        new ColumnSeries<double>
        {
            Name                  = isLoad ? "Нагрузки" : "Затраты",
            Values                = data.Select(p => p.Value).ToArray(),
            Fill                  = new SolidColorPaint(SKColors.SteelBlue),
            DataLabelsFormatter   = ctx => ctx.PrimaryValue.ToString("0.##"),
            DataLabelsPaint       = new SolidColorPaint(SKColors.Black),
            DataLabelsSize        = 12,
            DataLabelsPosition    = DataLabelsPosition.Top,
            TooltipLabelFormatter = ctx =>
                $"{data[ctx.Context.Index].Key}: {ctx.PrimaryValue:0.##}"
        }
            };

            // 2) Функция переноса длинных строк на две части
            static string BreakLabel(string s)
            {
                const int limit = 15;
                if (s.Length <= limit) return s;
                int mid = s.Length / 2;
                int idx = s.LastIndexOf(' ', mid);
                if (idx < 0) idx = s.IndexOf(' ', mid);
                if (idx < 0) idx = mid;
                return s[..idx].TrimEnd() + "\n" + s[(idx + 1)..].TrimStart();
            }

            // 3) Применяем перенос к экспериментальным именам
            var xLabels = data.Select(p => BreakLabel(p.Key)).ToArray();

            // 4) Ось X: горизонтальные двухстрочные подписи
            XAxes = new[]
            {
        new Axis
        {
            Name           = isLoad ? "Испытание [Материал]" : "Испытание",
            Labels         = xLabels,
            LabelsRotation = 0
        }
    };

            // 5) Ось Y: суффиксы для нагрузок и затрат
            YAxes = new[]
            {
        new Axis
        {
            Name    = isLoad ? "Нагрузка, Н" : "Стоимость, ₽",
            Labeler = isLoad
                      ? (Func<double,string>)FormatSuffixLoad
                      : FormatSuffixCost
        }
    };
        }



        private void BuildTestsChart()
        {
            var groups = _testsData
                .GroupBy(p => p.Date.Date)
                .OrderBy(g => g.Key)
                .ToList();

            var names = new[] { "Пройдено", "Доработка", "Провалено" };
            var colors = new[] { SKColors.Green, SKColors.Orange, SKColors.Red };
            var list = new List<ISeries>();

            double diameter = 14;
            double spacing = 0.4;

            for (int s = 0; s < 3; s++)
            {
                var pts = new List<ObservablePoint>();
                for (int i = 0; i < groups.Count; i++)
                {
                    var bucket = groups[i].Where(p => p.Rating == s).ToList();
                    for (int k = 0; k < bucket.Count; k++)
                    {
                        double x = i + (k - (bucket.Count - 1) / 2.0) * spacing;
                        pts.Add(new ObservablePoint(x, bucket[k].Number));
                    }
                }

                list.Add(new ScatterSeries<ObservablePoint>
                {
                    Name = names[s],
                    Values = pts,
                    Fill = new SolidColorPaint(colors[s]),
                    GeometrySize = diameter,
                    DataLabelsFormatter = p => ((int)p.SecondaryValue).ToString(),
                    DataLabelsPaint = new SolidColorPaint(SKColors.White),
                    DataLabelsSize = 12,
                    DataLabelsPosition = DataLabelsPosition.Middle
                });
            }

            Series = list.ToArray();
            XAxes = new[]
            {
                new Axis
                {
                    Name           = "Дата",
                    Labels         = groups.Select(g => g.Key.ToString("dd.MM")).ToArray(),
                    LabelsRotation = 0
                }
            };
            YAxes = new[]
            {
                new Axis { Name = "№ Испытания" }
            };
        }

        private static string FormatSuffixCost(double v)
        {
            if (Math.Abs(v) >= 1_000_000) return (v / 1_000_000D).ToString("0.#") + " млн";
            if (Math.Abs(v) >= 1_000) return (v / 1_000D).ToString("0.#") + " тыс.";
            return v.ToString("0.##");
        }

        private static string FormatSuffixLoad(double v)
        {
            if (Math.Abs(v) >= 1_000_000_000) return (v / 1_000_000_000D).ToString("0.#") + " Г";
            if (Math.Abs(v) >= 1_000_000) return (v / 1_000_000D).ToString("0.#") + " М";
            if (Math.Abs(v) >= 1_000) return (v / 1_000D).ToString("0.#") + " к";
            return v.ToString("0.##");
        }

        private void LoadData()
        {
            _testsData.Clear();
            _loadsData.Clear();
            _costsData.Clear();

            using var conn = new SQLiteConnection(
                $"Data Source={DatabaseHelper.DbFilePath};Version=3;");
            conn.Open();

            // Tests
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
SELECT TestNumber, UpdatedAt, FinalRating FROM DetailTests
UNION ALL
SELECT TestNumber, UpdatedAt, FinalRating FROM ConstructionTests
UNION ALL
SELECT TestNumber, UpdatedAt, FinalRating FROM ModuleTests
ORDER BY UpdatedAt;";
                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    _testsData.Add(new TestPoint
                    {
                        Number = rdr.GetInt32(0),
                        Date = DateTime.Parse(rdr.GetString(1), CultureInfo.InvariantCulture),
                        Rating = rdr.IsDBNull(2) ? -1 : rdr.GetInt32(2)
                    });
            }

            // Loads
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
SELECT COALESCE(Name,'Не указано') || ' ['||COALESCE(Material,'')||']',
       LoadValue
  FROM DetailTests WHERE LoadValue IS NOT NULL
UNION ALL
SELECT COALESCE(Name,'Не указано') || ' ['||COALESCE(Material,'')||']',
       LoadValue
  FROM ConstructionTests WHERE LoadValue IS NOT NULL
ORDER BY 2;";
                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    _loadsData.Add(new(rdr.GetString(0), rdr.GetDouble(1)));
            }

            // Costs
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
SELECT COALESCE(Name,'Не указано'), COALESCE(Cost,0) FROM DetailTests
UNION ALL
SELECT COALESCE(Name,'Не указано'), COALESCE(Cost,0) FROM ConstructionTests
UNION ALL
SELECT COALESCE(Name,'Не указано'), COALESCE(Cost,0) FROM ModuleTests
ORDER BY 2;";
                using var rdr = cmd.ExecuteReader();
                while (rdr.Read())
                    _costsData.Add(new(rdr.GetString(0), rdr.GetDouble(1)));
            }
        }

        private void OnPropertyChanged(string propName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));

        private class TestPoint
        {
            public DateTime Date;
            public int Number;
            public int Rating;
        }
    }
}
