using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ProMos_PB.Windows
{
    public partial class EditProjectWindow : Window
    {
        private ProjectViewModel _project; // null для добавления
        private bool _isEditMode;
        private List<ClientModel> _clients = new List<ClientModel>();
        private List<BrigadeModel> _brigades = new List<BrigadeModel>();
        private List<StatusModel> _statuses = new List<StatusModel>();
        private List<SeasonalityModel> _seasonalities = new List<SeasonalityModel>();

        public EditProjectWindow(ProjectViewModel project)
        {
            InitializeComponent();
            _project = project;
            _isEditMode = project != null;

            LoadData();

            if (_isEditMode)
            {
                Title = "Редактирование проекта";
                DataContext = new
                {
                    WindowTitle = "Редактирование проекта",
                    ActualBudgetVisibility = Visibility.Visible
                };
                DeleteText.Visibility = Visibility.Visible;     // ← показываем удаление
                FillFields();
            }
            else
            {
                Title = "Добавление проекта";
                DataContext = new
                {
                    WindowTitle = "Добавление проекта",
                    ActualBudgetVisibility = Visibility.Collapsed
                };
                DeleteText.Visibility = Visibility.Collapsed;   // ← явно скрываем (на всякий случай)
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

                    // Клиенты
                    using (var cmd = new SQLiteCommand("SELECT Id, FIO FROM Clients ORDER BY FIO", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            _clients.Add(new ClientModel { Id = reader.GetInt32(0), FIO = reader.GetString(1) });
                    }
                    CmbClient.ItemsSource = _clients;

                    // Бригады (добавляем пустой для null)
                    _brigades.Add(new BrigadeModel { Id = 0, Name = "Не назначена" });
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Brigades ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            _brigades.Add(new BrigadeModel { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                    CmbBrigade.ItemsSource = _brigades;

                    // Статусы
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM ProjectStatuses ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            _statuses.Add(new StatusModel { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                    CmbStatus.ItemsSource = _statuses;

                    // Сезонность
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM ProjectSeasonality ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            _seasonalities.Add(new SeasonalityModel { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                    CmbSeasonality.ItemsSource = _seasonalities;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        private void FillFields()
        {
            TxtName.Text = _project.Name;
            TxtDescription.Text = GetDescription(); // Нужно добавить запрос для Description
            CmbClient.SelectedValue = GetClientId();
            CmbBrigade.SelectedValue = GetBrigadeId() ?? 0;
            CmbStatus.SelectedValue = GetStatusId();
            CmbSeasonality.SelectedValue = GetSeasonalityId();
            TxtPlannedBudget.Text = _project.PlannedBudget.ToString();
            TxtActualBudget.Text = _project.ActualBudget.ToString("N0") + " ₽";
            TxtStartDate.Text = _project.StartDate;
            TxtEndDate.Text = _project.EndDate;
        }

        // Вспомогательные методы для загрузки дополнительных данных проекта (Description, Id'ы)
        private string GetDescription()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT Description FROM Projects WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _project.Id);
                    return cmd.ExecuteScalar() as string ?? "";
                }
            }
        }

        private int GetClientId()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT ClientId FROM Projects WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _project.Id);
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        private int? GetBrigadeId()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT BrigadeId FROM Projects WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _project.Id);
                    var value = cmd.ExecuteScalar();
                    return value == DBNull.Value ? (int?)null : Convert.ToInt32(value);
                }
            }
        }

        private int GetStatusId()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT StatusId FROM Projects WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _project.Id);
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        private int GetSeasonalityId()
        {
            using (var conn = new SQLiteConnection(Database.ConnectionString))
            {
                conn.Open();
                using (var cmd = new SQLiteCommand("SELECT SeasonalityId FROM Projects WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", _project.Id);
                    return Convert.ToInt32(cmd.ExecuteScalar());
                }
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Visibility = Visibility.Collapsed;

            // Валидация
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                ShowError("Название проекта обязательно");
                return;
            }
            if (CmbClient.SelectedValue == null)
            {
                ShowError("Выберите заказчика");
                return;
            }
            if (CmbStatus.SelectedValue == null)
            {
                ShowError("Выберите статус");
                return;
            }
            if (CmbSeasonality.SelectedValue == null)
            {
                ShowError("Выберите сезонность");
                return;
            }
            if (!decimal.TryParse(TxtPlannedBudget.Text, out decimal plannedBudget) || plannedBudget < 0)
            {
                ShowError("Плановый бюджет должен быть положительным числом");
                return;
            }
            DateTime? startDate = ParseDate(TxtStartDate.Text);
            DateTime? endDate = ParseDate(TxtEndDate.Text);
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                ShowError("Дата начала не может быть позже даты окончания");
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
                            UPDATE Projects SET 
                                Name = @name, 
                                Description = @desc, 
                                ClientId = @clientId, 
                                BrigadeId = @brigadeId, 
                                StatusId = @statusId, 
                                SeasonalityId = @seasonId, 
                                PlannedBudget = @planned, 
                                StartDate = @start, 
                                EndDate = @end 
                            WHERE Id = @id";
                    }
                    else
                    {
                        sql = @"
                            INSERT INTO Projects (Name, Description, ClientId, BrigadeId, StatusId, SeasonalityId, PlannedBudget, ActualBudget, StartDate, EndDate)
                            VALUES (@name, @desc, @clientId, @brigadeId, @statusId, @seasonId, @planned, 0, @start, @end)";
                    }
                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@name", TxtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@desc", TxtDescription.Text.Trim());
                        cmd.Parameters.AddWithValue("@clientId", CmbClient.SelectedValue);
                        var brigadeId = (int)CmbBrigade.SelectedValue;
                        cmd.Parameters.AddWithValue("@brigadeId", brigadeId == 0 ? (object)DBNull.Value : brigadeId);
                        cmd.Parameters.AddWithValue("@statusId", CmbStatus.SelectedValue);
                        cmd.Parameters.AddWithValue("@seasonId", CmbSeasonality.SelectedValue);
                        cmd.Parameters.AddWithValue("@planned", plannedBudget);
                        cmd.Parameters.AddWithValue("@start", startDate?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@end", endDate?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _project.Id);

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

        private void Delete_Click(object sender, MouseButtonEventArgs e)
        {
            var result = MessageBox.Show("Вы уверены, что хотите удалить проект? Это действие нельзя отменить.", "Подтверждение удаления",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    using (var conn = new SQLiteConnection(Database.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("DELETE FROM Projects WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _project.Id);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка удаления: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private DateTime? ParseDate(string dateStr)
        {
            if (string.IsNullOrWhiteSpace(dateStr)) return null;
            if (DateTime.TryParseExact(dateStr, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime date))
                return date;
            ShowError("Неверный формат даты: используйте YYYY-MM-DD");
            return null;
        }

        private void ShowError(string message)
        {
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame != null && HeaderFrame.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    // Вспомогательные модели для ComboBox

    public class ClientModel
    {
        public int Id { get; set; }
        public string FIO { get; set; }
        public override string ToString() => FIO;  // На всякий случай
    }

    public class BrigadeModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }

    public class StatusModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }

    public class SeasonalityModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name;
    }
}