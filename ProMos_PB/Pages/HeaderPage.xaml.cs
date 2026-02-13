using ProMos_PB.Windows;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace ProMos_PB.Pages
{
    public partial class HeaderPage : Page
    {
        public HeaderPage()
        {
            InitializeComponent();
            ConfigureMenu();
            UpdateUserInfo();
        }

        public void UpdateUserInfo()
        {
            TbHeaderName.Text = CurrentUser.FullName;

            string iconPath = "/Resources/раб маленький.png";
            if (CurrentUser.Role == "Администратор")
                iconPath = "/Resources/админ маленький.png";
            else if (CurrentUser.Role == "Бухгалтер")
                iconPath = "/Resources/бухг маленький.png";

            HeaderRoleIcon.Source = new BitmapImage(new Uri(iconPath, UriKind.Relative));
        }

        private void ConfigureMenu()
        {
            BtnSchedule.Visibility = Visibility.Collapsed;
            BtnIncome.Visibility = Visibility.Collapsed;
            BtnDocuments.Visibility = Visibility.Collapsed;
            BtnWorkers.Visibility = Visibility.Collapsed;
            BtnMaterials.Visibility = Visibility.Collapsed;  // ← новая
            BtnExpenses.Visibility = Visibility.Collapsed;   // ← новая

            if (CurrentUser.Role == "Рабочий")
            {
                BtnSchedule.Visibility = Visibility.Visible;
            }
            else if (CurrentUser.Role == "Бухгалтер")
            {
                BtnIncome.Visibility = Visibility.Visible;
                BtnDocuments.Visibility = Visibility.Visible;
                BtnStatistics.Visibility = Visibility.Visible;
            }
            else if (CurrentUser.Role == "Администратор")
            {
                BtnIncome.Visibility = Visibility.Visible;
                BtnDocuments.Visibility = Visibility.Visible;
                BtnWorkers.Visibility = Visibility.Visible;
                BtnMaterials.Visibility = Visibility.Visible;   // ← показываем админу
                BtnExpenses.Visibility = Visibility.Visible;    // ← показываем админу
            }
        }

        private void BtnStatistics_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new StatisticsWindow().Show();
        }

        // Обработчики для новых кнопок
        private void BtnMaterials_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new MaterialsWindow().Show();
        }

        private void BtnExpenses_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new ExpensesWindow().Show();
        }

        // Вспомогательный метод: закрывает текущее окно
        private void CloseCurrentWindow()
        {
            Window currentWindow = Window.GetWindow(this);
            if (currentWindow != null)
            {
                currentWindow.Close();
            }
        }

        private void BtnProjects_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new ProjectsWindow().Show();
        }

        private void BtnProfile_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new Profile().Show();
        }

        private void BtnSchedule_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new WorkerCalendar().Show();
        }

        private void BtnIncome_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            // new IncomeWindow().Show();
        }

        private void BtnDocuments_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            // new DocumentsWindow().Show();
        }

        private void BtnWorkers_Click(object sender, RoutedEventArgs e)
        {
            CloseCurrentWindow();
            new WorkersWindow().Show();
        }
    }
}