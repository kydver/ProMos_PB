// Login.xaml.cs — убрана singleton-логика, теперь окно всегда создаётся заново
using System;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Media;
using ProMos_PB.Windows;

namespace ProMos_PB.Windows
{
    public partial class Login : Window
    {
        public Login()
        {
            InitializeComponent();
            // Можно добавить, если нужно:
             WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            string login = LoginBox.Text.Trim();
            string password = PasswordBox.Visibility == Visibility.Visible
                ? PasswordBox.Password
                : PasswordTextBox.Text;

            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            {
                ShowStatus("Заполните логин и пароль", true);
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    using (var cmd = new SQLiteCommand(@"
                        SELECT u.Id, u.Login, r.Name, u.FIO, u.Specialization, u.Grade
                        FROM Users u
                        JOIN Roles r ON u.RoleId = r.Id
                        WHERE u.Login = @login AND u.Password = @password
                        LIMIT 1", conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);
                        cmd.Parameters.AddWithValue("@password", password);

                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                CurrentUser.Id = reader.GetInt32(0);
                                CurrentUser.Login = reader.GetString(1);
                                CurrentUser.Role = reader.GetString(2);
                                CurrentUser.FullName = reader.GetString(3);
                                CurrentUser.Specialization = reader.IsDBNull(4) ? "" : reader.GetString(4);
                                CurrentUser.Grade = reader.IsDBNull(5) ? "" : reader.GetString(5);

                                ShowStatus("Вход выполнен!", false);

                                var profile = new Profile();
                                profile.Show();

                                this.Hide();   // ← скрываем, а не закрываем → быстрее вернуться
                            }
                            else
                            {
                                ShowStatus("Неверный логин или пароль", true);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShowStatus("Ошибка подключения к БД", true);
                MessageBox.Show(ex.Message, "Ошибка базы данных", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowStatus(string message, bool isError)
        {
            StatusText.Text = message;
            StatusText.Foreground = new SolidColorBrush(isError
                ? (Color)ColorConverter.ConvertFromString("#cc0605")
                : Colors.Green);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Вы точно хотите выйти из программы?",
                "Подтверждение выхода",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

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

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            // Если закрыли крестиком → считаем, что хотим выйти из программы
            Application.Current.Shutdown();
        }
    }
}