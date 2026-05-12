using ProMos_PB.Pages;
using ProMos_PB.Windows;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
            UpdateNotificationCount();
        }

        public void UpdateUserInfo()
        {
            TbHeaderName.Text = CurrentUser.FullName ?? "Гость";
            string iconPath = "/Resources/раб маленький.png";

            if (CurrentUser.Role == "Администратор")
                iconPath = "/Resources/админ маленький.png";
            else if (CurrentUser.Role == "Бухгалтер")
                iconPath = "/Resources/бухг маленький.png";

            HeaderRoleIcon.Source = new BitmapImage(new Uri(iconPath, UriKind.Relative));
            UpdateNotificationCount();
        }

        public void UpdateNotificationCount()
        {
            int count = 0;
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand(
                        "SELECT COUNT(*) FROM Notifications WHERE UserId = @uid AND IsRead = 0", conn);
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                    count = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
            catch { }

            if (count > 0)
            {
                TbNotificationCount.Text = count > 99 ? "99+" : count.ToString();
                NotificationBadge.Visibility = Visibility.Visible;
            }
            else
            {
                NotificationBadge.Visibility = Visibility.Collapsed;
            }
        }

        // ====================== УЛУЧШЕННАЯ ЛОГИКА ОТКРЫТИЯ ОКОН ======================
        private void CloseOtherMainWindows()
        {
            var windowsToClose = new List<Window>();

            foreach (Window w in Application.Current.Windows)
            {
                // Не закрываем: Login, Notifications, Profile, Edit-окна и текущее окно
                if (w is Login ||
                    w is NotificationsWindow ||
                    w is Profile ||
                    w.GetType().Name.Contains("Edit") ||
                    w == Window.GetWindow(this))
                    continue;

                windowsToClose.Add(w);
            }

            foreach (var w in windowsToClose)
                w.Close();
        }

        private void HideCurrentWindow()
        {
            Window current = Window.GetWindow(this);
            if (current != null)
            {
                current.Opacity = 0;
                current.ShowInTaskbar = false;
                current.Close();
            }
        }

        // ====================== ОБРАБОТЧИКИ КНОПОК ======================

        private void BtnProjects_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new ProjectsWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnIncome_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new IncomeWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnExpenses_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new ExpensesWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnWorkers_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new WorkersWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnMaterials_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new MaterialsWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnStatistics_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new StatisticsWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnSchedule_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new WorkerCalendar();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnWrkprojects_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new WorkerProjectsWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnDocuments_Click(object sender, RoutedEventArgs e)
        {
            CloseOtherMainWindows();
            var window = new CreateDocumentWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void BtnNotifications_Click(object sender, RoutedEventArgs e)
        {
            var window = new NotificationsWindow();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void ProfileArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var window = new Profile();
            window.WindowState = WindowState.Maximized;
            window.Show();
            HideCurrentWindow();
        }

        private void ConfigureMenu()
        {
            BtnSchedule.Visibility = Visibility.Collapsed;
            BtnIncome.Visibility = Visibility.Collapsed;
            BtnDocuments.Visibility = Visibility.Collapsed;
            BtnWorkers.Visibility = Visibility.Collapsed;
            BtnMaterials.Visibility = Visibility.Collapsed;
            BtnExpenses.Visibility = Visibility.Collapsed;
            BtnStatistics.Visibility = Visibility.Collapsed;

            if (CurrentUser.Role == "Рабочий")
            {
                BtnSchedule.Visibility = Visibility.Visible;
                BtnWrkprojects.Visibility = Visibility.Visible;
            }
            else if (CurrentUser.Role == "Бухгалтер")
            {
                BtnIncome.Visibility = Visibility.Visible;
                BtnDocuments.Visibility = Visibility.Visible;
                BtnStatistics.Visibility = Visibility.Visible;
                BtnExpenses.Visibility = Visibility.Visible;
            }
            else if (CurrentUser.Role == "Администратор")
            {
                BtnIncome.Visibility = Visibility.Visible;
                BtnDocuments.Visibility = Visibility.Visible;
                BtnWorkers.Visibility = Visibility.Visible;
                BtnMaterials.Visibility = Visibility.Visible;
                BtnExpenses.Visibility = Visibility.Visible;
                BtnStatistics.Visibility = Visibility.Visible;
            }
        }
    }
}