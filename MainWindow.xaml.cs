using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace AvioCore
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            this.Loaded += Window_Loaded;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            // инициализируем файл БД и структуру
            DatabaseHelper.InitializeDatabase();

            // показываем форму
            ShowForm("Главная");
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Close();  // мгновенное закрытие без анимации
        }

        private void MenuToggleButton_Checked(object sender, RoutedEventArgs e)
        {
            var clicked = (ToggleButton)sender;
            // Сброс остальных кнопок
            foreach (var child in LeftMenuPanel.Children)
                if (child is ToggleButton tb && tb != clicked)
                    tb.IsChecked = false;

            // Берём Tag (например "Главная"), если Tag вдруг пуст — fallback на Content
            string key = clicked.Tag as string ?? clicked.Content.ToString();
            ShowForm(key);
        }


        private void ShowForm(string formName)
        {
            if (RightContentHost == null)
                return;

            // выбираем новый контрол
            UserControl newUc = formName switch
            {
                "Главная" => new MainForm(),
                "Отчёты" => new OtchetyForm(),
                "Настройки" => new NastrojkiForm(),
                "Статистика" => new StatistikaForm(),
                "Документация" => new DokumentatsiyaForm(),
                "Помощь" => new PomoshForm(),
                _ => new MainForm(),
            };

            // fade-out старого
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
            fadeOut.Completed += (_, __) =>
            {
                RightContentHost.Content = newUc;
                // fade-in нового
                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200));
                RightContentHost.BeginAnimation(OpacityProperty, fadeIn);
            };
            RightContentHost.BeginAnimation(OpacityProperty, fadeOut);
        }
    }
}
