using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AvioCore
{
    public partial class ModuleTestCardControl : UserControl, ITestCard
    {
        private bool _suppress;
        private string Conn => $"Data Source={DatabaseHelper.DbFilePath};Version=3;";

        public ModuleTestCardControl()
        {
            InitializeComponent();
            cbTestNumber.LostFocus += CbTestNumber_LostFocus;
            LoadTestNumbers();
            LoadModels();
        }

        // ITestCard: если testNumber>0 — подгрузить, иначе очистить
        public void LoadTestNumber(int testNumber)
        {
            if (testNumber > 0)
            {
                _suppress = true;
                cbTestNumber.Text = testNumber.ToString();
                _suppress = false;
                CbTestNumber_LostFocus(cbTestNumber, null);
            }
            else
            {
                _suppress = true;
                cbTestNumber.Text = "";
                _suppress = false;
                ClearFields();
            }
        }

        // Заполняем ComboBox номеров
        private void LoadTestNumbers()
        {
            _suppress = true;
            cbTestNumber.Items.Clear();
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT TestNumber FROM ModuleTests ORDER BY TestNumber";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
                cbTestNumber.Items.Add(rdr.GetInt32(0).ToString());
            cbTestNumber.Text = "";
            _suppress = false;
        }

        // Подгружаем distinct-модели из БД
        private void LoadModels()
        {
            var set = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT Model FROM ModuleTests WHERE Model IS NOT NULL";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var m = rdr.GetString(0);
                if (!string.IsNullOrWhiteSpace(m))
                    set.Add(m);
            }
            cbModel.Items.Clear();
            foreach (var m in set)
                cbModel.Items.Add(m);
        }

        // При потере фокуса по номеру — подгружаем поля из БД
        private void CbTestNumber_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;

            var txt = cbTestNumber.Text.Trim();
            if (txt == "" || !cbTestNumber.Items.Contains(txt))
            {
                ClearFields();
                return;
            }

            int num = int.Parse(txt);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Name, Model, Speed, Voltage, Current,
                       Temperature, Vibration, Cost, FinalRating, PhotoPath
                  FROM ModuleTests
                 WHERE TestNumber = @num";
            cmd.Parameters.AddWithValue("@num", num);

            using var rdr = cmd.ExecuteReader();
            if (rdr.Read())
                FillFields(rdr);
            else
                ClearFields();
        }

        private void FillFields(SQLiteDataReader r)
        {
            tbName.Text = r.IsDBNull(0) ? "" : r.GetString(0);
            cbModel.Text = r.IsDBNull(1) ? "" : r.GetString(1);
            tbSpeed.Text = r.IsDBNull(2) ? "" : r.GetDouble(2).ToString("F2");
            tbVolt.Text = r.IsDBNull(3) ? "" : r.GetDouble(3).ToString("F2");
            tbAmp.Text = r.IsDBNull(4) ? "" : r.GetDouble(4).ToString("F2");
            tbTemp.Text = r.IsDBNull(5) ? "" : r.GetDouble(5).ToString("F2");
            tbVib.Text = r.IsDBNull(6) ? "" : r.GetDouble(6).ToString("F2");
            tbCost.Text = r.IsDBNull(7) ? "" : r.GetDouble(7).ToString("F2");
            cbFinalRating.SelectedIndex = r.IsDBNull(8) ? -1 : r.GetInt32(8);

            if (!r.IsDBNull(9))
            {
                var path = r.GetString(9);
                imgPhoto.Source = File.Exists(path)
                    ? new BitmapImage(new Uri(path))
                    : null;
            }
            else
            {
                imgPhoto.Source = null;
            }
        }

        private void ClearFields()
        {
            tbName.Clear();
            cbModel.Text = "";
            tbSpeed.Clear();
            tbVolt.Clear();
            tbAmp.Clear();
            tbTemp.Clear();
            tbVib.Clear();
            tbCost.Clear();
            cbFinalRating.SelectedIndex = -1;
            imgPhoto.Source = null;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(cbTestNumber.Text, out var num))
            {
                MessageBox.Show("Введите номер испытания.");
                return;
            }

            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var existCmd = conn.CreateCommand();
            existCmd.CommandText = "SELECT COUNT(1) FROM ModuleTests WHERE TestNumber = @num";
            existCmd.Parameters.AddWithValue("@num", num);
            bool exists = Convert.ToInt32(existCmd.ExecuteScalar()) > 0;

            using var cmd = conn.CreateCommand();
            if (exists)
                cmd.CommandText = @"
                    UPDATE ModuleTests
                       SET Name        = @nm,
                           Model       = @mdl,
                           Speed       = @spd,
                           Voltage     = @vol,
                           Current     = @amp,
                           Temperature = @tmp,
                           Vibration   = @vib,
                           Cost        = @cost,
                           FinalRating = @fr,
                           PhotoPath   = @pp
                     WHERE TestNumber = @num";
            else
                cmd.CommandText = @"
                    INSERT INTO ModuleTests
                      (TestNumber,Name,Model,Speed,Voltage,Current,Temperature,Vibration,Cost,FinalRating,PhotoPath)
                    VALUES
                      (@num,@nm,@mdl,@spd,@vol,@amp,@tmp,@vib,@cost,@fr,@pp)";

            cmd.Parameters.AddWithValue("@num", num);
            cmd.Parameters.AddWithValue("@nm", tbName.Text.Trim());
            cmd.Parameters.AddWithValue("@mdl", cbModel.Text.Trim());
            cmd.Parameters.AddWithValue("@spd", double.TryParse(tbSpeed.Text, out var spd) ? spd : 0);
            cmd.Parameters.AddWithValue("@vol", double.TryParse(tbVolt.Text, out var vlt) ? vlt : 0);
            cmd.Parameters.AddWithValue("@amp", double.TryParse(tbAmp.Text, out var amp) ? amp : 0);
            cmd.Parameters.AddWithValue("@tmp", double.TryParse(tbTemp.Text, out var tmp) ? tmp : 0);
            cmd.Parameters.AddWithValue("@vib", double.TryParse(tbVib.Text, out var vib) ? vib : 0);
            cmd.Parameters.AddWithValue("@cost", double.TryParse(tbCost.Text, out var c) ? c : 0);
            cmd.Parameters.AddWithValue("@fr", cbFinalRating.SelectedIndex >= 0
                                              ? cbFinalRating.SelectedIndex
                                              : DBNull.Value);
            cmd.Parameters.AddWithValue("@pp", imgPhoto.Source is BitmapImage bmp
                                              ? bmp.UriSource.LocalPath
                                              : DBNull.Value);

            cmd.ExecuteNonQuery();
            MessageBox.Show("Сохранено");

            // оповестить форму отчётов и обновить локальные списки
            DatabaseHelper.RaiseDataChanged();
            LoadModels();
            LoadTestNumbers();
            ClearFields();
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
            => Save_Click(sender, e);

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(cbTestNumber.Text, out var num)) return;

            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM ModuleTests WHERE TestNumber = @num";
            cmd.Parameters.AddWithValue("@num", num);
            cmd.ExecuteNonQuery();
            MessageBox.Show("Удалено");

            DatabaseHelper.RaiseDataChanged();
            LoadTestNumbers();
            ClearFields();
        }

        private void AttachPhoto_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp" };
            if (dlg.ShowDialog() == true)
                imgPhoto.Source = new BitmapImage(new Uri(dlg.FileName));
        }
    }
}
