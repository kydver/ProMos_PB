using System;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Media;
namespace ProMos_PB.Windows
{
    public partial class Login : Window
    {
        private static bool isLoginWindowOpen = false;
        public Login()
        {
            if (isLoginWindowOpen)
            {
                this.Close();
                return;
            }
            isLoginWindowOpen = true;
            InitializeComponent();
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginBox.Text.Trim();
            string password = PasswordBox.Visibility == Visibility.Visible
                ? PasswordBox.Password
                : PasswordTextBox.Text;

            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                StatusText.Text = "Заполните логин и пароль";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cc0605"));
                return;
            }

            try
            {
                using (SQLiteConnection conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (SQLiteCommand cmd = new SQLiteCommand(@"
                        SELECT u.Id, u.Login, r.Name, u.FIO, u.Specialization, u.Grade
                        FROM Users u
                        JOIN Roles r ON u.RoleId = r.Id
                        WHERE u.Login = @login AND u.Password = @password
                        LIMIT 1;", conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);
                        cmd.Parameters.AddWithValue("@password", password);
                        using (SQLiteDataReader reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                CurrentUser.Id = reader.GetInt32(0);
                                CurrentUser.Login = reader.GetString(1);
                                CurrentUser.Role = reader.GetString(2);
                                CurrentUser.FullName = reader.GetString(3);
                                CurrentUser.Specialization = reader.IsDBNull(4) ? "" : reader.GetString(4);
                                CurrentUser.Grade = reader.IsDBNull(5) ? "" : reader.GetString(5);

                                StatusText.Text = "Вход выполнен!";
                                StatusText.Foreground = new SolidColorBrush(Colors.Green);

                                Window nextWindow = new Profile();
                                nextWindow.Show();
                                Hide();
                            }
                            else
                            {
                                StatusText.Text = "Неверный логин или пароль";
                                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cc0605"));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "Ошибка подключения к БД";
                MessageBox.Show("Ошибка: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Вы точно хотите выйти из программы?", "Подтверждение выхода",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                CurrentUser.Clear();
                Application.Current.Shutdown();
            }
        }

        private void ShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            PasswordTextBox.Text = PasswordBox.Password;
            PasswordTextBox.Visibility = Visibility.Visible;
            PasswordBox.Visibility = Visibility.Collapsed;
        }

        private void ShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            PasswordBox.Password = PasswordTextBox.Text;
            PasswordBox.Visibility = Visibility.Visible;
            PasswordTextBox.Visibility = Visibility.Collapsed;
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            isLoginWindowOpen = false;
        }
    }

    public static class CurrentUser
    {
        public static int Id { get; set; }
        public static string Login { get; set; }
        public static string Role { get; set; }
        public static string FullName { get; set; }
        public static string Specialization { get; set; }
        public static string Grade { get; set; }

        public static void Clear()
        {
            Id = 0;
            Login = Role = FullName = Specialization = Grade = "";
        }
    }
}