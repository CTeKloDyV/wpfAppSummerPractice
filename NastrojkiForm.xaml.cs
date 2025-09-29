using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace AvioCore
{
    public partial class NastrojkiForm : UserControl
    {
        private string? _currentTable;
        private ToggleButton? _selectedTb;

        public NastrojkiForm()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            // получаем все таблицы из БД
            var tables = DatabaseHelper.GetTableNames();

            spTables.Children.Clear();
            foreach (var name in tables)
            {
                var tb = new ToggleButton
                {
                    Content = name,
                    Tag = name,
                    Style = (Style)Application.Current.Resources["CardToggleButtonStyle"]
                };
                tb.Checked += TableButton_Checked;
                spTables.Children.Add(tb);
            }

            // активируем первую
            var first = spTables.Children
                                .OfType<ToggleButton>()
                                .FirstOrDefault();
            if (first != null)
                first.IsChecked = true;
        }

        private void TableButton_Checked(object sender, RoutedEventArgs e)
        {
            var tb = (ToggleButton)sender;

            // сбрасываем старую
            if (_selectedTb != null && _selectedTb != tb)
                _selectedTb.IsChecked = false;

            _selectedTb = tb;
            _currentTable = tb.Tag as string;

            if (!string.IsNullOrEmpty(_currentTable))
                LoadTable(_currentTable);
        }

        private void LoadTable(string tableName)
        {
            try
            {
                using var conn = new SQLiteConnection($"Data Source={DatabaseHelper.DbFilePath};Version=3;");
                conn.Open();
                using var da = new SQLiteDataAdapter($"SELECT * FROM [{tableName}]", conn);
                var dt = new DataTable();
                da.Fill(dt);
                dgTable.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки таблицы '{tableName}': {ex.Message}");
            }
        }

        private void BtnExportTable_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentTable))
            {
                MessageBox.Show("Сначала выберите таблицу.");
                return;
            }

            var dlg = new SaveFileDialog
            {
                Filter = "CSV|*.csv",
                FileName = $"{_currentTable}.csv"
            };
            if (dlg.ShowDialog() == true)
                ExportTableToCsv(_currentTable, dlg.FileName);
        }

        private void ExportTableToCsv(string tableName, string path)
        {
            using var conn = new SQLiteConnection($"Data Source={DatabaseHelper.DbFilePath};Version=3;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT * FROM [{tableName}]";
            using var rdr = cmd.ExecuteReader();
            using var sw = new StreamWriter(path, false);

            // заголовки
            for (int i = 0; i < rdr.FieldCount; i++)
            {
                sw.Write(rdr.GetName(i));
                if (i < rdr.FieldCount - 1) sw.Write(",");
            }
            sw.WriteLine();

            // данные
            while (rdr.Read())
            {
                for (int i = 0; i < rdr.FieldCount; i++)
                {
                    var v = rdr.IsDBNull(i) ? "" : rdr.GetValue(i).ToString();
                    sw.Write($"\"{v?.Replace("\"", "\"\"")}\"");
                    if (i < rdr.FieldCount - 1) sw.Write(",");
                }
                sw.WriteLine();
            }

            MessageBox.Show($"Таблица '{tableName}' экспортирована в {path}");
        }
    }
}
