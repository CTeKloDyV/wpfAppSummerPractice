using System;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Windows.Controls;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.Defaults;
using SkiaSharp;

namespace AvioCore
{
    public partial class StatistikaForm : UserControl, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        // Метрики обзора
        public int TotalTests { get; set; }
        public double AvgLoad { get; set; }
        public double AvgCostThousand { get; set; }

        // PieChart: распределение рейтингов
        public ISeries[] RatingSeries { get; set; } = Array.Empty<ISeries>();

        // По категориям
        public ISeries[] CategorySeries { get; set; } = Array.Empty<ISeries>();
        public Axis[] CategoryXAxes { get; set; } = Array.Empty<Axis>();
        public Axis[] CategoryYAxes { get; set; } = Array.Empty<Axis>();

        // По времени
        public ISeries[] TimeSeries { get; set; } = Array.Empty<ISeries>();
        public Axis[] TimeXAxes { get; set; } = Array.Empty<Axis>();
        public Axis[] TimeYAxes { get; set; } = Array.Empty<Axis>();

        // Полные данные для таблицы
        public DataTable AllTests { get; set; } = new();

        public StatistikaForm()
        {
            InitializeComponent();
            DataContext = this;
            LoadStatistics();
        }

        private void LoadStatistics()
        {
            // 1) Получаем всю таблицу
            AllTests = DatabaseHelper.GetAllTests();
            OnPropertyChanged(nameof(AllTests));

            // 2) МЕТРИКИ ОБЗОРА
            var dt = AllTests;
            TotalTests = dt.Rows.Count;
            OnPropertyChanged(nameof(TotalTests));

            // безопасное вычисление AvgLoad
            var loadValues = dt.AsEnumerable()
                               .Select(r => r.Field<double?>("LoadValue"))
                               .Where(v => v.HasValue)
                               .Select(v => v.Value)
                               .ToList();
            AvgLoad = loadValues.Count > 0
                ? loadValues.Average()
                : 0.0;
            OnPropertyChanged(nameof(AvgLoad));

            // безопасное вычисление AvgCostThousand
            var costValues = dt.AsEnumerable()
                               .Select(r => r.Field<double?>("Cost"))
                               .Where(v => v.HasValue)
                               .Select(v => v.Value)
                               .ToList();
            AvgCostThousand = costValues.Count > 0
                ? costValues.Average() / 1000.0
                : 0.0;
            OnPropertyChanged(nameof(AvgCostThousand));

            // 3) PIE CHART: рейтинг
            var ratings = dt.AsEnumerable()
                            // если FinalRating может быть NULL, то преобразуем к строке "N/A"
                            .GroupBy(r => r.IsNull("FinalRating")
                                          ? "N/A"
                                          : r.Field<object>("FinalRating")!.ToString()!)
                            .Select(g => (key: g.Key, cnt: g.Count()))
                            .ToArray();
            RatingSeries = ratings
              .Select(rc => new PieSeries<int>
              {
                  Name = rc.key,
                  Values = new[] { rc.cnt },
                  Fill = new SolidColorPaint(GetRandomColor())
              })
              .ToArray();
            OnPropertyChanged(nameof(RatingSeries));

            // 4) BAR CHART ПО КАТЕГОРИЯМ
            // исходные ключи:
            var cats = new[] { "DetailTests", "ConstructionTests", "ModuleTests" };
            // русскоязычные подписи
            var rusCats = new Dictionary<string, string>
            {
                ["DetailTests"] = "Основные испытания",
                ["ConstructionTests"] = "Конструкционные",
                ["ModuleTests"] = "Модульные"
            };

            // вычисляем средние
            var loads = cats.Select(c => (
              cat: c,
              avg: AllTests.AsEnumerable()
                           .Where(r => r.Field<string>("Category") == c)
                           .Select(r => r.Field<double?>("LoadValue") ?? 0)
                           .DefaultIfEmpty(0)
                           .Average()
            )).ToArray();

            var costs = cats.Select(c => (
              cat: c,
              avg: AllTests.AsEnumerable()
                           .Where(r => r.Field<string>("Category") == c)
                           .Select(r => r.Field<double?>("Cost") ?? 0)
                           .DefaultIfEmpty(0)
                           .Average() / 1000.0
            )).ToArray();

            // создаём серии с русскими именами
            CategorySeries = new ISeries[]
            {
    new ColumnSeries<double>
    {
      Name      = "Нагрузка, Н",
      Values    = loads.Select(x => x.avg).ToArray(),
      Fill      = new SolidColorPaint(SKColors.CornflowerBlue)
    },
    new ColumnSeries<double>
    {
      Name      = "Стоимость, тыс.₽",
      Values    = costs.Select(x => x.avg).ToArray(),
      Fill      = new SolidColorPaint(SKColors.OrangeRed)
    }
            };

            // ось X с русскими подписями категорий
            CategoryXAxes = new[]
            {
    new Axis
    {
      Name    = "Категория",
      Labels  = cats.Select(c => rusCats[c]).ToArray()
    }
  };

            CategoryYAxes = new[]
            {
    new Axis
    {
      Name    = "Значение",
      Labeler = v => v.ToString("0.##")
    }
  };

            OnPropertyChanged(nameof(CategorySeries));
            OnPropertyChanged(nameof(CategoryXAxes));
            OnPropertyChanged(nameof(CategoryYAxes));

            // 5) LINE CHART ПО ВРЕМЕНИ
            var byMonth = dt.AsEnumerable()
              .Where(r => !r.IsNull("CreatedAt"))
              .GroupBy(r => r.Field<DateTime>("CreatedAt").ToString("yyyy-MM"))
              .OrderBy(g => g.Key)
              .Select(g => (month: g.Key, cnt: g.Count()))
              .ToArray();

            TimeSeries = new ISeries[]
            {
      new LineSeries<int>
      {
        Values         = byMonth.Select(x => x.cnt).ToArray(),
        Fill           = null,
        Stroke         = new SolidColorPaint(SKColors.MediumSeaGreen),
        GeometryStroke = new SolidColorPaint(SKColors.MediumSeaGreen),
        GeometrySize   = 6
      }
            };
            TimeXAxes = new[]
            {
      new Axis
      {
        Labels = byMonth.Select(x => x.month).ToArray(),
        Name   = "Месяц"
      }
    };
            TimeYAxes = new[]
            {
      new Axis
      {
        Name    = "Число испытаний",
        Labeler = v => v.ToString("0")
      }
    };
            OnPropertyChanged(nameof(TimeSeries));
            OnPropertyChanged(nameof(TimeXAxes));
            OnPropertyChanged(nameof(TimeYAxes));
        }


        private static SKColor GetRandomColor()
        {
            var rnd = new Random();
            return new SKColor((byte)rnd.Next(50, 200), (byte)rnd.Next(50, 200), (byte)rnd.Next(50, 200));
        }

        private void OnPropertyChanged(string prop) =>
          PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }
}
