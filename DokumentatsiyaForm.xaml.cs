using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using DocumentFormat.OpenXml;

namespace AvioCore
{
    public partial class DokumentatsiyaForm : UserControl
    {
        private DataTable? _currentData;
        private readonly Dictionary<string, string> _tableNames = new()
        {
            ["Детали"] = "DetailTests",
            ["Конструкция"] = "ConstructionTests",
            ["Модули"] = "ModuleTests"
        };

        public DokumentatsiyaForm()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            cmbTables.ItemsSource = _tableNames.Keys;
        }

        private void cmbTables_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbTables.SelectedItem is not string rus) return;
            _currentData = DatabaseHelper.GetTableData(_tableNames[rus]);
            cmbTests.ItemsSource = _currentData?
                .AsEnumerable()
                .Select(r => r["TestNumber"].ToString());
        }

        private void cmbTests_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_currentData == null || cmbTests.SelectedItem is not string num) return;
            var row = _currentData.AsEnumerable()
                                  .First(r => r["TestNumber"].ToString() == num);

            // Заполняем ugFields парами (label,value)
            ugFields.Children.Clear();
            foreach (var kv in Translate(row.Table.Columns))
            {
                ugFields.Children.Add(new TextBlock
                {
                    Text = kv.Value + ":",
                    Margin = new Thickness(1),
                    FontWeight = FontWeights.Bold
                });
                ugFields.Children.Add(new TextBlock
                {
                    Text = row[kv.Key]?.ToString() ?? "",
                    Margin = new Thickness(1)
                });
            }

            // В превью фото (если есть файл)
            var path = row["PhotoPath"]?.ToString();
            imgPreview.Source =
                !string.IsNullOrEmpty(path) && File.Exists(path)
                ? new System.Windows.Media.Imaging.BitmapImage(new Uri(path))
                : null;
        }

        private void BtnSaveReport_Click(object sender, RoutedEventArgs e)
        {
            if (_currentData == null ||
                cmbTables.SelectedItem is not string rus ||
                cmbTests.SelectedItem is not string num)
            {
                MessageBox.Show("Сначала выберите испытание",
                                "Внимание",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                return;
            }

            var row = _currentData.AsEnumerable()
                                  .First(r => r["TestNumber"].ToString() == num);

            var dlg = new SaveFileDialog
            {
                Filter = "Word Document|*.docx",
                FileName = $"Отчет_{rus}_{num}.docx"
            };
            if (dlg.ShowDialog() != true) return;

            GenerateReport(dlg.FileName, rus, num, row);
            MessageBox.Show($"Отчёт сохранён:\n{dlg.FileName}",
                            "Готово", MessageBoxButton.OK,
                            MessageBoxImage.Information);
        }

        private void GenerateReport(
            string filePath,
            string rus,
            string num,
            DataRow row)
        {
            using var doc = WordprocessingDocument.Create(
                filePath,
                WordprocessingDocumentType.Document);

            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;

            // Заголовок
            var titlePara = new Paragraph(
                new Run(
                    new Text($"Технический отчёт по {rus}, №{num}"))
                {
                    RunProperties = new RunProperties(
                        new Bold(),
                        new FontSize { Val = "28" })
                });
            titlePara.ParagraphProperties = new ParagraphProperties(
                new Justification { Val = JustificationValues.Center });
            body.AppendChild(titlePara);

            // Таблица параметров
            var table = new Table(new TableProperties(
                new TableBorders(
                    new TopBorder
                    { Val = BorderValues.Single },
                    new BottomBorder
                    { Val = BorderValues.Single },
                    new LeftBorder
                    { Val = BorderValues.Single },
                    new RightBorder
                    { Val = BorderValues.Single },
                    new InsideHorizontalBorder
                    { Val = BorderValues.Single },
                    new InsideVerticalBorder
                    { Val = BorderValues.Single })));

            foreach (var kv in Translate(row.Table.Columns))
            {
                var val = row[kv.Key]?.ToString() ?? "";
                var tr = new TableRow(
                    new TableCell(new Paragraph(
                        new Run(new Text(kv.Value)))),
                    new TableCell(new Paragraph(
                        new Run(new Text(val)))));
                table.AppendChild(tr);
            }

            body.AppendChild(table);
            main.Document.Save();
        }

        private static Dictionary<string, string> Translate(
            DataColumnCollection cols)
        {
            var map = new Dictionary<string, string>
            {
                ["TestNumber"] = "Номер испытания",
                ["Name"] = "Наименование",
                ["Material"] = "Материал",
                ["Model"] = "Модель",
                ["Weight"] = "Масса, кг",
                ["Dimensions"] = "Габариты",
                ["LoadValue"] = "Нагрузка, Н",
                ["Cycles"] = "Число циклов",
                ["Hardness"] = "Твёрдость",
                ["Speed"] = "Скорость",
                ["Voltage"] = "Напряжение",
                ["Current"] = "Сила тока",
                ["Temperature"] = "Температура",
                ["Vibration"] = "Вибрация",
                ["Stiffness"] = "Жёсткость",
                ["BendAngle"] = "Угол изгиба",
                ["Cost"] = "Стоимость, ₽",
                ["FinalRating"] = "Итоговая оценка"
            };
            return map
                .Where(kv => cols.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value);
        }
    }
}
