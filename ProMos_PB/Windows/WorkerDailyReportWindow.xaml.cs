using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ProMos_PB.Windows
{
    public partial class WorkerDailyReportWindow : Window
    {
        private DateTime _reportDate;
        private int _projectId = -1;

        private List<MaterialRow> materialRows = new List<MaterialRow>();

        private class MaterialRow
        {
            public ComboBox MaterialCombo { get; set; }
            public TextBox QuantityText { get; set; }
        }

        public WorkerDailyReportWindow(DateTime reportDate)
        {
            InitializeComponent();

            _reportDate = reportDate;

            LoadData();
        }

        private void LoadData()
        {
            DateTitle.Text = "Отчёт за " +
                             _reportDate.ToString("dd MMMM yyyy (dddd)",
                             new CultureInfo("ru-RU"));

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlProject = @"
                    SELECT p.Id, p.Name, c.FIO AS ClientName
                    FROM WorkCalendar wc
                    JOIN Projects p ON wc.ProjectId = p.Id
                    JOIN Clients c ON p.ClientId = c.Id
                    WHERE wc.UserId = @uid
                    AND wc.WorkDate = @dt";

                using (SQLiteCommand cmd = new SQLiteCommand(sqlProject, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            _projectId = reader.GetInt32(0);

                            ProjectInfo.Text =
                                "Проект: " +
                                reader.GetString(1) +
                                " • " +
                                reader.GetString(2);
                        }
                        else
                        {
                            ProjectInfo.Text = "Смена не найдена в календаре";
                            SaveReport.IsEnabled = false;
                            return;
                        }
                    }
                }

                LoadProjectStatuses(conn);

                LoadExistingReport(conn);

                LoadSavedMaterials(conn);
            }
            catch (Exception ex)
            {
                ShowError("Ошибка загрузки данных отчёта:\n" + ex.Message);
            }
            finally
            {
                conn?.Dispose();
            }
        }

        private void LoadProjectStatuses(SQLiteConnection conn)
        {
            ProjectStatusCombo.Items.Clear();

            using (SQLiteCommand cmd =
                   new SQLiteCommand("SELECT Name FROM ProjectStatuses ORDER BY Id", conn))
            {
                using (SQLiteDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        ProjectStatusCombo.Items.Add(reader.GetString(0));
                    }
                }
            }

            if (_projectId > 0)
            {
                using (SQLiteCommand cmd = new SQLiteCommand(@"
                    SELECT ps.Name
                    FROM Projects p
                    JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                    WHERE p.Id = @pid", conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);

                    object statusObj = cmd.ExecuteScalar();

                    if (statusObj != null)
                    {
                        ProjectStatusCombo.SelectedItem = statusObj.ToString();
                    }
                }
            }
        }

        // =========================
        // ЗАГРУЗКА СОХРАНЁННОГО ОТЧЁТА
        // =========================
        private void LoadExistingReport(SQLiteConnection conn)
        {
            try
            {
                using (SQLiteCommand cmd = new SQLiteCommand(@"
                    SELECT ActualHours, Comment
                    FROM WorkOrders
                    WHERE UserId = @uid
                    AND ProjectId = @pid
                    AND WorkDate = @dt", conn))
                {
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            if (!reader.IsDBNull(0))
                            {
                                ActualHoursText.Text =
                                    Convert.ToDouble(reader["ActualHours"])
                                    .ToString("0.0");
                            }

                            WorkDoneText.Text =
                                reader.IsDBNull(1)
                                ? ""
                                : reader.GetString(1);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        // =========================
        // ЗАГРУЗКА СОХРАНЁННЫХ МАТЕРИАЛОВ
        // =========================
        private void LoadSavedMaterials(SQLiteConnection conn)
        {
            try
            {
                string sql = @"
                    SELECT m.Name, mm.Quantity
                    FROM MaterialMovements mm
                    JOIN Materials m ON mm.MaterialId = m.Id
                    WHERE mm.ProjectId = @pid
                    AND mm.MovementDate = @dt
                    AND mm.AccountantId = @uid
                    AND mm.MovementType = 'Consumption'";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string materialName = reader.GetString(0);
                            double quantity = Convert.ToDouble(reader["Quantity"]);

                            AddMaterialRow(materialName, quantity);
                        }
                    }
                }
            }
            catch
            {
            }
        }

        // =========================
        // ДОБАВЛЕНИЕ СТРОКИ МАТЕРИАЛА
        // =========================
        private void AddMaterialRow(
            string selectedMaterial = null,
            double quantity = 0)
        {
            StackPanel rowPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 12)
            };

            ComboBox materialCombo = new ComboBox
            {
                Width = 280,
                Margin = new Thickness(0, 0, 12, 0),
                Style = FindResource("ModernComboBox") as Style,
                Height = 44
            };

            LoadMaterialsIntoCombo(materialCombo);

            if (!string.IsNullOrWhiteSpace(selectedMaterial))
            {
                materialCombo.SelectedItem = selectedMaterial;
            }

            TextBox quantityText = new TextBox
            {
                Width = 120,
                Height = 44,
                Style = FindResource("ModernTextBox") as Style,
                Text = quantity > 0
                    ? quantity.ToString("0.##")
                    : "0",
                VerticalContentAlignment = VerticalAlignment.Center
            };

            Button removeBtn = new Button
            {
                Content = "X",
                FontSize = 22,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(216, 54, 54)),
                Width = 32,
                Height = 32,
                Padding = new Thickness(2),
                Margin = new Thickness(8, 0, 0, 0),
                Style = FindResource("ModernButton") as Style
            };

            removeBtn.Click += (s, ev) =>
            {
                MaterialsPanel.Children.Remove(rowPanel);

                materialRows.RemoveAll(m =>
                    m.MaterialCombo == materialCombo);
            };

            rowPanel.Children.Add(materialCombo);
            rowPanel.Children.Add(quantityText);
            rowPanel.Children.Add(removeBtn);

            MaterialsPanel.Children.Add(rowPanel);

            materialRows.Add(new MaterialRow
            {
                MaterialCombo = materialCombo,
                QuantityText = quantityText
            });
        }

        private void AddMaterialRow_Click(object sender, RoutedEventArgs e)
        {
            AddMaterialRow();
        }

        private void LoadMaterialsIntoCombo(ComboBox combo)
        {
            combo.Items.Clear();

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = "SELECT Name FROM Materials ORDER BY Name";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                using (SQLiteDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        combo.Items.Add(reader.GetString(0));
                    }
                }
            }
            catch (Exception ex)
            {
                ShowError("Ошибка загрузки материалов:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed)
                        conn.Close();

                    conn.Dispose();
                }
            }
        }

        private void SaveReport_Click(object sender, RoutedEventArgs e)
        {
            StatusText.Visibility = Visibility.Collapsed;

            // =========================
            // ПРОВЕРКИ
            // =========================
            if (string.IsNullOrWhiteSpace(WorkDoneText.Text))
            {
                ShowError("Пожалуйста, опишите выполненные работы.");
                WorkDoneText.Focus();
                return;
            }

            if (ProjectStatusCombo.SelectedItem == null)
            {
                ShowError("Выберите статус проекта.");
                ProjectStatusCombo.Focus();
                return;
            }

            if (!double.TryParse(
                ActualHoursText.Text.Replace(".", ","),
                out double actualHours)
                || actualHours <= 0)
            {
                ShowError("Введите корректное количество часов.");
                ActualHoursText.Focus();
                return;
            }

            foreach (var row in materialRows)
            {
                if (row.MaterialCombo.SelectedItem != null)
                {
                    if (!double.TryParse(
                        row.QuantityText.Text.Replace(".", ","),
                        out double qty)
                        || qty <= 0)
                    {
                        ShowError("Некорректное количество материала.");
                        row.QuantityText.Focus();
                        return;
                    }
                }
            }

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string newStatus =
                    ProjectStatusCombo.SelectedItem.ToString();

                // =========================
                // СОХРАНЕНИЕ WORK ORDERS
                // =========================
                using (SQLiteCommand cmd = new SQLiteCommand(@"
                    INSERT OR REPLACE INTO WorkOrders
                    (
                        ProjectId,
                        UserId,
                        WorkDate,
                        PlannedHours,
                        ActualHours,
                        Comment,
                        Status
                    )
                    VALUES
                    (
                        @pid,
                        @uid,
                        @dt,
                        @planned,
                        @actual,
                        @comment,
                        @status
                    )", conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@planned", actualHours);
                    cmd.Parameters.AddWithValue("@actual", actualHours);
                    cmd.Parameters.AddWithValue("@comment", WorkDoneText.Text.Trim());
                    cmd.Parameters.AddWithValue("@status", newStatus);

                    cmd.ExecuteNonQuery();
                }

                // =========================
                // ОБНОВЛЕНИЕ СТАТУСА ПРОЕКТА
                // =========================
                using (SQLiteCommand cmd = new SQLiteCommand(@"
                    UPDATE Projects
                    SET StatusId =
                    (
                        SELECT Id
                        FROM ProjectStatuses
                        WHERE Name = @statusName
                    )
                    WHERE Id = @pid", conn))
                {
                    cmd.Parameters.AddWithValue("@statusName", newStatus);
                    cmd.Parameters.AddWithValue("@pid", _projectId);

                    cmd.ExecuteNonQuery();
                }

                // =========================
                // УДАЛЯЕМ СТАРЫЕ МАТЕРИАЛЫ
                // =========================
                using (SQLiteCommand deleteCmd = new SQLiteCommand(@"
                    DELETE FROM MaterialMovements
                    WHERE ProjectId = @pid
                    AND MovementDate = @dt
                    AND AccountantId = @uid
                    AND MovementType = 'Consumption'", conn))
                {
                    deleteCmd.Parameters.AddWithValue("@pid", _projectId);
                    deleteCmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));
                    deleteCmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    deleteCmd.ExecuteNonQuery();
                }

                // =========================
                // СОХРАНЕНИЕ МАТЕРИАЛОВ
                // =========================
                SaveUsedMaterials(conn);

                MessageBox.Show(
                    "Отчёт успешно сохранён.",
                    "Готово",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                DialogResult = true;

                Close();
            }
            catch (Exception ex)
            {
                ShowError("Ошибка сохранения отчёта:\n" + ex.Message);
            }
            finally
            {
                conn?.Dispose();
            }
        }

        private void SaveUsedMaterials(SQLiteConnection conn)
        {
            foreach (var row in materialRows)
            {
                if (row.MaterialCombo.SelectedItem == null)
                    continue;

                string materialName =
                    row.MaterialCombo.SelectedItem.ToString();

                if (!double.TryParse(
                    row.QuantityText.Text.Replace(".", ","),
                    out double quantity)
                    || quantity <= 0)
                    continue;

                using (SQLiteCommand cmd =
                       new SQLiteCommand(
                       "SELECT Id, Price FROM Materials WHERE Name = @name",
                       conn))
                {
                    cmd.Parameters.AddWithValue("@name", materialName);

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            int materialId = reader.GetInt32(0);

                            decimal price =
                                Convert.ToDecimal(reader["Price"]);

                            reader.Close();

                            using (SQLiteCommand insertCmd =
                                   new SQLiteCommand(@"
                                INSERT INTO MaterialMovements
                                (
                                    MaterialId,
                                    MovementType,
                                    Quantity,
                                    Price,
                                    ProjectId,
                                    MovementDate,
                                    AccountantId
                                )
                                VALUES
                                (
                                    @matId,
                                    'Consumption',
                                    @qty,
                                    @price,
                                    @projId,
                                    @date,
                                    @userId
                                )", conn))
                            {
                                insertCmd.Parameters.AddWithValue("@matId", materialId);
                                insertCmd.Parameters.AddWithValue("@qty", quantity);
                                insertCmd.Parameters.AddWithValue("@price", price);
                                insertCmd.Parameters.AddWithValue("@projId", _projectId);
                                insertCmd.Parameters.AddWithValue("@date", _reportDate.ToString("yyyy-MM-dd"));
                                insertCmd.Parameters.AddWithValue("@userId", CurrentUser.Id);

                                insertCmd.ExecuteNonQuery();
                            }
                        }
                    }
                }
            }
        }

        private void ShowError(string message)
        {
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}