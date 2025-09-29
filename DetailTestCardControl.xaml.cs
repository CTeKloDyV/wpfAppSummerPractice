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
    public partial class DetailTestCardControl : UserControl, ITestCard
    {
        private bool _suppress;
        private string Conn => $"Data Source={DatabaseHelper.DbFilePath};Version=3;";

        public DetailTestCardControl()
        {
            InitializeComponent();
            cbTestNumber.LostFocus += CbTestNumber_LostFocus;
            LoadTestNumbers();
            LoadMaterials();
        }

        // ITestCard: загрузить или очистить поля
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

        // Загрузка номеров
        private void LoadTestNumbers()
        {
            _suppress = true;
            cbTestNumber.Items.Clear();
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT TestNumber FROM DetailTests ORDER BY TestNumber";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                cbTestNumber.Items.Add(r.GetInt32(0).ToString());
            cbTestNumber.Text = "";
            _suppress = false;
        }

        // Динамическая подгрузка материалов
        private void LoadMaterials()
        {
            var set = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT DISTINCT Material 
                  FROM DetailTests 
                 WHERE Material IS NOT NULL";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var m = r.GetString(0);
                if (!string.IsNullOrWhiteSpace(m))
                    set.Add(m);
            }
            cbMaterial.Items.Clear();
            foreach (var m in set)
                cbMaterial.Items.Add(m);
        }

        private void CbTestNumber_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;
            var key = cbTestNumber.Text.Trim();
            if (string.IsNullOrEmpty(key) || !cbTestNumber.Items.Contains(key))
            {
                ClearFields();
                return;
            }

            int num = int.Parse(key);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Name, Material, Weight, Dimensions,
                       LoadValue, Cycles, Hardness, Cost,
                       FinalRating, PhotoPath
                  FROM DetailTests
                 WHERE TestNumber = @num";
            cmd.Parameters.AddWithValue("@num", num);

            using var r = cmd.ExecuteReader();
            if (r.Read())
                FillFields(r);
            else
                ClearFields();
        }

        private void FillFields(SQLiteDataReader r)
        {
            tbName.Text = r.IsDBNull(0) ? "" : r.GetString(0);
            cbMaterial.Text = r.IsDBNull(1) ? "" : r.GetString(1);
            tbWeight.Text = r.IsDBNull(2) ? "" : r.GetDouble(2).ToString("F2");
            tbDimensions.Text = r.IsDBNull(3) ? "" : r.GetString(3);
            tbLoad.Text = r.IsDBNull(4) ? "" : r.GetDouble(4).ToString("F2");
            tbCycles.Text = r.IsDBNull(5) ? "" : r.GetInt32(5).ToString();
            cbHardness.SelectedIndex = r.IsDBNull(6) ? 0 : Convert.ToInt32(r.GetValue(6));
            tbCost.Text = r.IsDBNull(7) ? "" : r.GetDouble(7).ToString("F2");
            cbFinalRating.SelectedIndex = r.IsDBNull(8) ? -1 : Convert.ToInt32(r.GetValue(8));

            if (!r.IsDBNull(9))
            {
                var p = r.GetString(9);
                imgPhoto.Source = File.Exists(p)
                    ? new BitmapImage(new Uri(p))
                    : null;
            }
            else imgPhoto.Source = null;
        }

        private void ClearFields()
        {
            tbName.Clear();
            cbMaterial.Text = "";
            tbWeight.Clear();
            tbDimensions.Clear();
            tbLoad.Clear();
            tbCycles.Clear();
            cbHardness.SelectedIndex = 0;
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
            using var ex = conn.CreateCommand();
            ex.CommandText = "SELECT COUNT(1) FROM DetailTests WHERE TestNumber = @num";
            ex.Parameters.AddWithValue("@num", num);
            bool exists = Convert.ToInt32(ex.ExecuteScalar()) > 0;

            using var cmd = conn.CreateCommand();
            if (exists)
                cmd.CommandText = @"
                    UPDATE DetailTests
                       SET Name        = @nm,
                           Material    = @mat,
                           Weight      = @w,
                           Dimensions  = @dim,
                           LoadValue   = @ld,
                           Cycles      = @cyc,
                           Hardness    = @hr,
                           Cost        = @cost,
                           FinalRating = @fr,
                           PhotoPath   = @pp
                     WHERE TestNumber = @num";
            else
                cmd.CommandText = @"
                    INSERT INTO DetailTests
                      (TestNumber,Name,Material,Weight,Dimensions,
                       LoadValue,Cycles,Hardness,Cost,FinalRating,PhotoPath)
                    VALUES
                      (@num,@nm,@mat,@w,@dim,@ld,@cyc,@hr,@cost,@fr,@pp)";

            cmd.Parameters.AddWithValue("@num", num);
            cmd.Parameters.AddWithValue("@nm", tbName.Text.Trim());
            cmd.Parameters.AddWithValue("@mat", cbMaterial.Text.Trim());
            cmd.Parameters.AddWithValue("@w", double.TryParse(tbWeight.Text, out var w) ? w : 0);
            cmd.Parameters.AddWithValue("@dim", tbDimensions.Text.Trim());
            cmd.Parameters.AddWithValue("@ld", double.TryParse(tbLoad.Text, out var ld) ? ld : 0);
            cmd.Parameters.AddWithValue("@cyc", int.TryParse(tbCycles.Text, out var cyc) ? cyc : 0);
            cmd.Parameters.AddWithValue("@hr", cbHardness.SelectedIndex);
            cmd.Parameters.AddWithValue("@cost", double.TryParse(tbCost.Text, out var c) ? c : 0);
            cmd.Parameters.AddWithValue("@fr", cbFinalRating.SelectedIndex >= 0
                                                     ? cbFinalRating.SelectedIndex
                                                     : DBNull.Value);
            cmd.Parameters.AddWithValue("@pp", imgPhoto.Source is BitmapImage bmp
                                                     ? bmp.UriSource.LocalPath
                                                     : DBNull.Value);

            cmd.ExecuteNonQuery();
            MessageBox.Show("Сохранено");

            // Оповещаем форму отчётов, что данные изменились
            DatabaseHelper.RaiseDataChanged();

            LoadMaterials();
            LoadTestNumbers();
            ClearFields();
        }

        private void Edit_Click(object sender, RoutedEventArgs e) => Save_Click(sender, e);
        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(cbTestNumber.Text, out var num)) return;
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM DetailTests WHERE TestNumber = @num";
            cmd.Parameters.AddWithValue("@num", num);
            cmd.ExecuteNonQuery();
            MessageBox.Show("Удалено");

            // Оповещаем форму отчётов
            DatabaseHelper.RaiseDataChanged();

            LoadTestNumbers();
            ClearFields();
        }

        private void AttachPhoto_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog { Filter = "Image Files|*.jpg;*.png;*.bmp" };
            if (dlg.ShowDialog() == true)
                imgPhoto.Source = new BitmapImage(new Uri(dlg.FileName));
        }
    }
}
