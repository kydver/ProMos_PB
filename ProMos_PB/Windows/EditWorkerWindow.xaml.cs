using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditWorkerWindow : Window
    {
        private readonly WorkerViewModel _worker;
        private readonly bool _isEditMode;
        private readonly List<RoleModel> _roles = new List<RoleModel>();

        public EditWorkerWindow(WorkerViewModel worker)
        {
            InitializeComponent();
            _worker = worker;
            _isEditMode = worker != null;

            Loaded += EditWorkerWindow_Loaded;
        }

        private void EditWorkerWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadData();

            if (_isEditMode)
            {
                Title = "Редактирование работника";
                WindowTitle.Text = "Редактирование работника";
                DeleteText.Visibility = Visibility.Visible;
                FillFields();
            }
            else
            {
                Title = "Добавление работника";
                WindowTitle.Text = "Добавление работника";
                DeleteText.Visibility = Visibility.Collapsed;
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
            }
        }

        private void FillFields()
        {
            if (_worker == null) return;

            TxtFIO.Text = _worker.FIO;
            TxtLogin.Text = _worker.Login;
            TxtSpecialization.Text = string.IsNullOrEmpty(_worker.Specialization) || _worker.Specialization == "—"
                ? "" : _worker.Specialization;
            TxtGrade.Text = string.IsNullOrEmpty(_worker.Grade) || _worker.Grade == "—"
                ? "" : _worker.Grade;

            CmbRole.SelectedValue = GetRoleId();
        }

        private int GetRoleId()
        {
            try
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
            catch { return 0; }
        }

        // ====================== Показать/Скрыть пароль ======================
        private void ShowPassword_Checked(object sender, RoutedEventArgs e)
        {
            PasswordTextBox.Text = TxtPassword.Password;
            PasswordTextBox.Visibility = Visibility.Visible;
            TxtPassword.Visibility = Visibility.Collapsed;
        }

        private void ShowPassword_Unchecked(object sender, RoutedEventArgs e)
        {
            TxtPassword.Password = PasswordTextBox.Text;
            TxtPassword.Visibility = Visibility.Visible;
            PasswordTextBox.Visibility = Visibility.Collapsed;
        }

        // ====================== Валидация ФИО ======================
        private bool IsValidFIO(string fio)
        {
            if (string.IsNullOrWhiteSpace(fio))
                return false;

            fio = Regex.Replace(fio.Trim(), @"\s+", " ");

            if (fio.Split(' ').Length < 3)
                return false;

            if (Regex.IsMatch(fio, @"\d"))
                return false;

            return true;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Visibility = Visibility.Collapsed;

            if (!IsValidFIO(TxtFIO.Text))
            {
                ShowError("ФИО должно состоять из 1–3 слов и не содержать цифр");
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

            if (!_isEditMode && string.IsNullOrWhiteSpace(TxtPassword.Password))
            {
                ShowError("Пароль обязателен при создании работника");
                return;
            }

            if (!IsLoginUnique(TxtLogin.Text.Trim(), _isEditMode ? _worker.Id : 0))
            {
                ShowError("Работник с таким логином уже существует");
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
                            sql += ", Password = @pass";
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

                        // Исправлено для C# 7.3
                        object specValue = DBNull.Value;
                        if (!string.IsNullOrWhiteSpace(TxtSpecialization.Text))
                            specValue = TxtSpecialization.Text.Trim();

                        object gradeValue = DBNull.Value;
                        if (!string.IsNullOrWhiteSpace(TxtGrade.Text))
                            gradeValue = TxtGrade.Text.Trim();

                        cmd.Parameters.AddWithValue("@spec", specValue);
                        cmd.Parameters.AddWithValue("@grade", gradeValue);

                        if (!string.IsNullOrWhiteSpace(TxtPassword.Password))
                            cmd.Parameters.AddWithValue("@pass", TxtPassword.Password);

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _worker.Id);

                        cmd.ExecuteNonQuery();
                    }
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                ShowError("Ошибка сохранения: " + ex.Message);
            }
        }

        private bool IsLoginUnique(string login, int excludeId)
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = "SELECT COUNT(*) FROM Users WHERE Login = @login";
                    if (excludeId > 0)
                        sql += " AND Id != @id";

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
            catch { return false; }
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
                    DialogResult = true;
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
            try
            {
                if (HeaderFrame?.Content is HeaderPage header)
                    header.UpdateUserInfo();
            }
            catch { }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    public class RoleModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }
}