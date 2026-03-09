using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditWorkerWindow : Window
    {
        private WorkerViewModel _worker;
        private bool _isEditMode;
        private List<RoleModel> _roles = new List<RoleModel>();

        public EditWorkerWindow(WorkerViewModel worker)
        {
            InitializeComponent();
            _worker = worker;
            _isEditMode = worker != null;
            LoadData();
            if (_isEditMode)
            {
                Title = "Редактирование работника";
                DataContext = new { WindowTitle = "Редактирование работника", DeleteButtonVisibility = Visibility.Visible };
                FillFields();
            }
            else
            {
                Title = "Добавление работника";
                DataContext = new { WindowTitle = "Добавление работника", DeleteButtonVisibility = Visibility.Collapsed };
            }
            UpdateHeaderSafe();
        }

        private void LoadData()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Roles ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            _roles.Add(new RoleModel { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                    CmbRole.ItemsSource = _roles;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных: " + ex.Message);
                Close();
            }
        }

        private void FillFields()
        {
            TxtFIO.Text = _worker.FIO;
            TxtLogin.Text = _worker.Login;
            TxtSpecialization.Text = _worker.Specialization == "—" ? "" : _worker.Specialization;
            TxtGrade.Text = _worker.Grade == "—" ? "" : _worker.Grade;
            CmbRole.SelectedValue = GetRoleId();
            // Пароль не заполняем — при редактировании оставляем пустым
        }

        private int GetRoleId()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT RoleId FROM Users WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _worker.Id);
                    var result = cmd.ExecuteScalar();
                    return result != null ? Convert.ToInt32(result) : 0;
                }
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Visibility = Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(TxtFIO.Text))
            {
                ShowError("ФИО обязательно");
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtLogin.Text))
            {
                ShowError("Логин обязателен");
                return;
            }

            if (CmbRole.SelectedValue == null)
            {
                ShowError("Выберите роль");
                return;
            }

            // Проверка уникальности логина
            if (!IsLoginUnique(TxtLogin.Text.Trim(), _isEditMode ? _worker.Id : 0))
            {
                ShowError("Работник с таким логином уже существует. Выберите другой логин.");
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql;
                    if (_isEditMode)
                    {
                        sql = @"
                            UPDATE Users SET
                                FIO = @fio,
                                Login = @login,
                                RoleId = @roleId,
                                Specialization = @spec,
                                Grade = @grade";
                        if (!string.IsNullOrWhiteSpace(TxtPassword.Password))
                        {
                            sql += ", Password = @pass";
                        }
                        sql += " WHERE Id = @id";
                    }
                    else
                    {
                        sql = @"
                            INSERT INTO Users (FIO, Login, Password, RoleId, Specialization, Grade)
                            VALUES (@fio, @login, @pass, @roleId, @spec, @grade)";
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@fio", TxtFIO.Text.Trim());
                        cmd.Parameters.AddWithValue("@login", TxtLogin.Text.Trim());
                        cmd.Parameters.AddWithValue("@roleId", CmbRole.SelectedValue);
                        cmd.Parameters.AddWithValue("@spec", string.IsNullOrWhiteSpace(TxtSpecialization.Text) ? (object)DBNull.Value : TxtSpecialization.Text.Trim());
                        cmd.Parameters.AddWithValue("@grade", string.IsNullOrWhiteSpace(TxtGrade.Text) ? (object)DBNull.Value : TxtGrade.Text.Trim());

                        if (!string.IsNullOrWhiteSpace(TxtPassword.Password))
                            cmd.Parameters.AddWithValue("@pass", TxtPassword.Password);

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _worker.Id);

                        cmd.ExecuteNonQuery();
                    }
                }

                Close();
            }
            catch (Exception ex)
            {
                ShowError("Ошибка сохранения: " + ex.Message);
            }
        }

        // Проверка уникальности логина (игнорируем текущего работника при редактировании)
        private bool IsLoginUnique(string login, int excludeId)
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = "SELECT COUNT(*) FROM Users WHERE Login = @login";
                    if (excludeId > 0)
                    {
                        sql += " AND Id != @id";
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@login", login);
                        if (excludeId > 0)
                            cmd.Parameters.AddWithValue("@id", excludeId);

                        long count = Convert.ToInt64(cmd.ExecuteScalar());
                        return count == 0;
                    }
                }
            }
            catch
            {
                // Если ошибка БД — считаем, что логин занят (чтобы не сохранять)
                return false;
            }
        }

        private void Delete_Click(object sender, MouseButtonEventArgs e)
        {
            var result = MessageBox.Show("Вы уверены, что хотите удалить работника? Это действие нельзя отменить.",
                "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    using (var conn = new SQLiteConnection(Database.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("DELETE FROM Users WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _worker.Id);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка удаления: " + ex.Message);
                }
            }
        }

        private void ShowError(string message)
        {
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class RoleModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }
}