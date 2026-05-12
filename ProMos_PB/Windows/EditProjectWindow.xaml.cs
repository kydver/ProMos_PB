using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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
                    ActualBudgetVisibility = Visibility.Visible,
                    DeleteButtonVisibility = Visibility.Visible
                };
                FillFields();
            }
            else
            {
                Title = "Добавление проекта";
                DataContext = new
                {
                    WindowTitle = "Добавление проекта",
                    ActualBudgetVisibility = Visibility.Collapsed,
                    DeleteButtonVisibility = Visibility.Collapsed
                };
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

                    // Бригады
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
                    CmbBrigade.SelectedIndex = 0;           // "Не назначена"
                   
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
            TxtDescription.Text = GetDescription();
            CmbClient.SelectedValue = GetClientId();
            CmbBrigade.SelectedValue = GetBrigadeId() ?? 0;
            CmbStatus.SelectedValue = GetStatusId();
            CmbSeasonality.SelectedValue = GetSeasonalityId();
            TxtPlannedBudget.Text = _project.PlannedBudget.ToString();

            // Даты в DatePicker
            if (DateTime.TryParse(_project.StartDate, out DateTime start))
                DpStartDate.SelectedDate = start;

            if (DateTime.TryParse(_project.EndDate, out DateTime end))
                DpEndDate.SelectedDate = end;

            TxtActualBudget.Text = _project.ActualBudget.ToString("N0") + " ₽";
        }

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

            // Бригада может быть не выбрана → это допустимо
            // Но тогда brigadeId будет NULL в базе

            if (!decimal.TryParse(TxtPlannedBudget.Text, out decimal plannedBudget) || plannedBudget < 0)
            {
                ShowError("Плановый бюджет должен быть положительным числом");
                return;
            }

            // Валидация дат
            if (!DpStartDate.SelectedDate.HasValue)
            {
                ShowError("Выберите дату начала проекта");
                return;
            }

            DateTime startDate = DpStartDate.SelectedDate.Value;
            DateTime? endDate = DpEndDate.SelectedDate;

            if (endDate.HasValue && startDate > endDate.Value)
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
                    int projectId;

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
                        projectId = _project.Id;
                    }
                    else
                    {
                        sql = @"
                    INSERT INTO Projects
                    (Name, Description, ClientId, BrigadeId, StatusId, SeasonalityId, PlannedBudget, ActualBudget, StartDate, EndDate)
                    VALUES (@name, @desc, @clientId, @brigadeId, @statusId, @seasonId, @planned, 0, @start, @end);
                    SELECT last_insert_rowid();";
                        projectId = 0;
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@name", TxtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@desc", TxtDescription.Text?.Trim() ?? "");
                        cmd.Parameters.AddWithValue("@clientId", CmbClient.SelectedValue);

                        // ─── Самое важное исправление ───────────────────────────────
                        object brigadeParamValue;
                        if (CmbBrigade.SelectedValue == null || Convert.ToInt32(CmbBrigade.SelectedValue) == 0)
                        {
                            brigadeParamValue = DBNull.Value;
                        }
                        else
                        {
                            brigadeParamValue = Convert.ToInt32(CmbBrigade.SelectedValue);
                        }
                        cmd.Parameters.AddWithValue("@brigadeId", brigadeParamValue);
                        // ──────────────────────────────────────────────────────────────

                        cmd.Parameters.AddWithValue("@statusId", CmbStatus.SelectedValue);
                        cmd.Parameters.AddWithValue("@seasonId", CmbSeasonality.SelectedValue);
                        cmd.Parameters.AddWithValue("@planned", plannedBudget);
                        cmd.Parameters.AddWithValue("@start", startDate.ToString("yyyy-MM-dd"));

                        object endParamValue = endDate.HasValue
                            ? (object)endDate.Value.ToString("yyyy-MM-dd")
                            : DBNull.Value;
                        cmd.Parameters.AddWithValue("@end", endParamValue);

                        if (_isEditMode)
                        {
                            cmd.Parameters.AddWithValue("@id", _project.Id);
                            cmd.ExecuteNonQuery();
                            projectId = _project.Id;
                        }
                        else
                        {
                            projectId = Convert.ToInt32(cmd.ExecuteScalar());
                        }
                    }

                    // Уведомление
                    string projectName = TxtName.Text.Trim();
                    string notificationType = _isEditMode ? "Прогресс" : "Новый объект";
                    string message = _isEditMode
                        ? "Изменён проект: " + projectName
                        : "Добавлен новый проект: " + projectName;

                    NotificationService.AddNotification(CurrentUser.Id, message, notificationType, projectId);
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
            var result = MessageBox.Show("Вы уверены, что хотите удалить проект? Это действие нельзя отменить.",
                "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning);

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

                    // Уведомление об удалении
                    string projectName = TxtName.Text.Trim();
                    if (string.IsNullOrEmpty(projectName)) projectName = "[без названия]";
                    NotificationService.AddNotification(CurrentUser.Id,
                        "Удалён проект: " + projectName,
                        "Предупреждение",
                        _project.Id);

                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка удаления: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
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

        // Визуальная валидация дат в реальном времени
        private void DpStartDate_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            ValidateDates();
        }

        private void DpEndDate_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            ValidateDates();
        }

        private void ValidateDates()
        {
            if (DpStartDate.SelectedDate.HasValue && DpEndDate.SelectedDate.HasValue)
            {
                if (DpStartDate.SelectedDate.Value > DpEndDate.SelectedDate.Value)
                {
                    DpEndDate.BorderBrush = System.Windows.Media.Brushes.Red;
                    DpEndDate.ToolTip = "Дата окончания не может быть раньше даты начала";
                }
                else
                {
                    DpEndDate.ClearValue(DatePicker.BorderBrushProperty);
                    DpEndDate.ToolTip = null;
                }
            }
            else
            {
                DpEndDate.ClearValue(DatePicker.BorderBrushProperty);
                DpEndDate.ToolTip = null;
            }
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // Вспомогательные модели для ComboBox
    public class ClientModel
    {
        public int Id { get; set; }
        public string FIO { get; set; }
        public override string ToString() => FIO;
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