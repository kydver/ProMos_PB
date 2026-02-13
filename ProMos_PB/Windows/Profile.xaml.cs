using ProMos_PB.Pages;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace ProMos_PB.Windows
{
    public partial class Profile : Window
    {
        public Profile()
        {
            InitializeComponent();
            LoadUserInfo();
        }

        private void LoadUserInfo()
        {
            TxtFullName.Text = CurrentUser.FullName;
            TxtLogin.Text = CurrentUser.Login;
            TxtRole.Text = CurrentUser.Role;
            TxtId.Text = CurrentUser.Id.ToString();
            TxtSpecialization.Text = string.IsNullOrEmpty(CurrentUser.Specialization) ? "—" : CurrentUser.Specialization;
            TxtGrade.Text = string.IsNullOrEmpty(CurrentUser.Grade) ? "—" : CurrentUser.Grade;

            string iconPath = GetRoleIconPath();
            RoleIcon.Source = new BitmapImage(new Uri(iconPath, UriKind.Relative));

            var frame = (Frame)this.FindName("HeaderFrame");
            if (frame?.Content is HeaderPage headerPage)
            {
                headerPage.UpdateUserInfo();
            }
        }

        private string GetRoleIconPath()
        {
            if (CurrentUser.Role == "Администратор")
                return "/Resources/админ.png";
            if (CurrentUser.Role == "Бухгалтер")
                return "/Resources/бухгалтер.png";
            return "/Resources/рабочий.png";
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Вы точно хотите выйти?",
                "Подтверждение выхода",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {

                CurrentUser.Clear();

                // Сначала закрываем текущее окно
                this.Close();

                // Потом открываем Login (уже после закрытия)
                Login loginWindow = new Login();
                loginWindow.Show();
            }
        }
    }
}