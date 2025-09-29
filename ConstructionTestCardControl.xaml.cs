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
    public partial class ConstructionTestCardControl : UserControl, ITestCard
    {
        private bool _suppress;
        private string Conn => $"Data Source={DatabaseHelper.DbFilePath};Version=3;";

        public ConstructionTestCardControl()
        {
            InitializeComponent();
            cbTestNumber.LostFocus += CbTestNumber_LostFocus;
            LoadTestNumbers();
            LoadMaterials();
        }

        // ITestCard: загрузить/очистить по номеру из отчёта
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

        // Номера испытаний
        private void LoadTestNumbers()
        {
            _suppress = true;
            cbTestNumber.Items.Clear();
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT TestNumber FROM ConstructionTests ORDER BY TestNumber";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
                cbTestNumber.Items.Add(rdr.GetInt32(0).ToString());
            cbTestNumber.Text = "";
            _suppress = false;
        }

        // Динамический список материалов
        private void LoadMaterials()
        {
            var set = new HashSet<string>(StringComparer.InvariantCultureIgnoreCase);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT Material FROM ConstructionTests WHERE Material IS NOT NULL";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
            {
                var m = rdr.GetString(0);
                if (!string.IsNullOrWhiteSpace(m))
                    set.Add(m);
            }
            cbMaterial.Items.Clear();
            foreach (var m in set)
                cbMaterial.Items.Add(m);
        }

        // При потере фокуса – загружаем поля
        private void CbTestNumber_LostFocus(object sender, RoutedEventArgs e)
        {
            if (_suppress) return;
            var txt = cbTestNumber.Text.Trim();
            if (string.IsNullOrEmpty(txt) || !cbTestNumber.Items.Contains(txt))
            {
                ClearFields();
                return;
            }

            int num = int.Parse(txt);
            using var conn = new SQLiteConnection(Conn);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT Name, Material, LoadValue, BendAngle,
                       Temperature, Stiffness, Cost,
                       FinalRating, PhotoPath
                  FROM ConstructionTests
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
            cbMaterial.Text = r.IsDBNull(1) ? "" : r.GetString(1);
            tbLoad.Text = r.IsDBNull(2) ? "" : r.GetDouble(2).ToString("F2");
            tbAngle.Text = r.IsDBNull(3) ? "" : r.GetDouble(3).ToString("F2");
            tbTemp.Text = r.IsDBNull(4) ? "" : r.GetDouble(4).ToString("F2");
            tbStiff.Text = r.IsDBNull(5) ? "" : r.GetDouble(5).ToString("F2");
            tbCost.Text = r.IsDBNull(6) ? "" : r.GetDouble(6).ToString("F2");
            cbFinalRating.SelectedIndex = r.IsDBNull(7) ? -1 : r.GetInt32(7);

            if (!r.IsDBNull(8))
            {
                var path = r.GetString(8);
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
            cbMaterial.Text = "";
            tbLoad.Clear();
            tbAngle.Clear();
            tbTemp.Clear();
            tbStiff.Clear();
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
            ex.CommandText = "SELECT COUNT(1) FROM ConstructionTests WHERE TestNumber = @num";
            ex.Parameters.AddWithValue("@num", num);
            bool exists = Convert.ToInt32(ex.ExecuteScalar()) > 0;

            using var cmd = conn.CreateCommand();
            if (exists)
                cmd.CommandText = @"
                    UPDATE ConstructionTests
                       SET Name        = @nm,
                           Material    = @mat,
                           LoadValue   = @ld,
                           BendAngle   = @ba,
                           Temperature = @tmp,
                           Stiffness   = @st,
                           Cost        = @cost,
                           FinalRating = @fr,
                           PhotoPath   = @pp
                     WHERE TestNumber = @num";
            else
                cmd.CommandText = @"
                    INSERT INTO ConstructionTests
                      (TestNumber,Name,Material,LoadValue,BendAngle,Temperature,Stiffness,Cost,FinalRating,PhotoPath)
                    VALUES
                      (@num,@nm,@mat,@ld,@ba,@tmp,@st,@cost,@fr,@pp)";

            cmd.Parameters.AddWithValue("@num", num);
            cmd.Parameters.AddWithValue("@nm", tbName.Text.Trim());
            cmd.Parameters.AddWithValue("@mat", cbMaterial.Text.Trim());
            cmd.Parameters.AddWithValue("@ld", double.TryParse(tbLoad.Text, out var ld) ? ld : 0);
            cmd.Parameters.AddWithValue("@ba", double.TryParse(tbAngle.Text, out var ba) ? ba : 0);
            cmd.Parameters.AddWithValue("@tmp", double.TryParse(tbTemp.Text, out var tm) ? tm : 0);
            cmd.Parameters.AddWithValue("@st", double.TryParse(tbStiff.Text, out var st) ? st : 0);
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
            cmd.CommandText = "DELETE FROM ConstructionTests WHERE TestNumber = @num";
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
