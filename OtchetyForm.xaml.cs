using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace AvioCore
{
    public partial class OtchetyForm : UserControl
    {
        // Текущая вкладка и карточка
        private string _currentTable;
        private ITestCard _activeCard;

        // Полный list всех тестов
        private readonly List<TestItem> _allTests = new();

        public OtchetyForm()
        {
            InitializeComponent();

            // Авто-обновление при изменении БД
            DatabaseHelper.DataChanged += (_, _) =>
                Dispatcher.Invoke(LoadAllTests);

            // Сразу "деталь"
            tbDetail.IsChecked = true;
        }

        // При загрузке UserControl — прогружаем полный список
        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            LoadAllTests();
            // И сразу создаём пустую карточку «Деталь»
            CreateActiveCard("DetailTests");
        }

        // Переключение вкладок
        private void Scope_Checked(object sender, RoutedEventArgs e)
        {
            // снимем галочки с остальных
            foreach (var c in CardPanel.Children)
                if (c is ToggleButton tb && tb != sender)
                    tb.IsChecked = false;

            // имя таблицы
            _currentTable = (string)((ToggleButton)sender).Tag;

            // создаём пустую карточку нужного типа
            CreateActiveCard(_currentTable);
        }

        // Создать и показать UserControl-карточку
        private void CreateActiveCard(string table)
        {
            UserControl uc = table switch
            {
                "DetailTests" => new DetailTestCardControl(),
                "ConstructionTests" => new ConstructionTestCardControl(),
                "ModuleTests" => new ModuleTestCardControl(),
                _ => new DetailTestCardControl()
            };
            _activeCard = uc as ITestCard;
            ParameterHost.Content = uc;
        }

        // Загрузить все тесты сразу из трёх таблиц
        private void LoadAllTests()
        {
            _allTests.Clear();
            using var conn = new SQLiteConnection(
                $"Data Source={DatabaseHelper.DbFilePath};Version=3;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TestNumber,
                       COALESCE(Name, '') AS Name,
                       UpdatedAt,
                       'DetailTests'     AS Type
                  FROM DetailTests
                UNION ALL
                SELECT TestNumber,
                       COALESCE(Name, ''),
                       UpdatedAt,
                       'ConstructionTests'
                  FROM ConstructionTests
                UNION ALL
                SELECT TestNumber,
                       COALESCE(Name, ''),
                       UpdatedAt,
                       'ModuleTests'
                  FROM ModuleTests
               ORDER BY Type, TestNumber";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var num = rdr.GetInt32(0);
                var name = rdr.GetString(1).Trim();
                var updated = rdr.GetString(2);
                var type = rdr.GetString(3);

                // парсим дату и форматируем «дд.MM.yyyy»
                var dt = DateTime.Parse(updated, CultureInfo.InvariantCulture);
                var date = dt.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

                _allTests.Add(new TestItem
                {
                    Number = num,
                    Name = string.IsNullOrEmpty(name)
                                 ? "Не указано"
                                 : name,
                    DateOnly = date,
                    Type = type
                });
            }

            FilterAndDisplayTests();
        }

        // Фильтрация по строке поиска
        private void TbSearch_TextChanged(object sender, TextChangedEventArgs e)
            => FilterAndDisplayTests();

        private void FilterAndDisplayTests()
        {
            var f = tbSearch.Text.Trim().ToLowerInvariant();
            var shown = string.IsNullOrEmpty(f)
                ? _allTests
                : _allTests.Where(t =>
                       t.Number.ToString().Contains(f)
                    || t.Name.ToLowerInvariant().Contains(f)
                    || t.DateOnly.Contains(f))
                           .ToList();

            lbTests.ItemsSource = shown;
            lbTests.SelectedIndex = -1;
        }

        // При выборе любого теста из списка
        private void LbTests_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lbTests.SelectedItem is not TestItem ti)
                return;

            // если тест из другой таблицы — переключаем вкладку
            if (ti.Type != _currentTable)
            {
                switch (ti.Type)
                {
                    case "DetailTests":
                        tbDetail.IsChecked = true; break;
                    case "ConstructionTests":
                        tbConstruction.IsChecked = true; break;
                    case "ModuleTests":
                        tbModule.IsChecked = true; break;
                }
                _currentTable = ti.Type;
                CreateActiveCard(_currentTable);
            }

            // и загружаем номер в карточку
            _activeCard?.LoadTestNumber(ti.Number);
        }
    }

    // Модель для списка
    public class TestItem
    {
        public int Number { get; set; }
        public string Name { get; set; }
        public string DateOnly { get; set; }
        public string Type { get; set; }
        public string Display
            => $"{Number} – {Name} ({DateOnly})";
    }

    // Интерфейс карточек
    public interface ITestCard
    {
        void LoadTestNumber(int testNumber);
    }
}
