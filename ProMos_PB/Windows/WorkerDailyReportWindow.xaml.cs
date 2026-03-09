using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ProMos_PB.Windows
{
    public partial class WorkerDailyReportWindow : Window
    {
        private DateTime _reportDate;
        private int _projectId = -1;

        // Список для хранения всех строк материалов (чтобы собрать их при сохранении)
        private List<MaterialRow> materialRows = new List<MaterialRow>();

        // Класс для хранения одной строки материала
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
            DateTitle.Text = "Отчёт за " + _reportDate.ToString("dd MMMM yyyy (dddd)", new System.Globalization.CultureInfo("ru-RU"));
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
                    WHERE wc.UserId = @uid AND wc.WorkDate = @dt";
                SQLiteCommand cmd = new SQLiteCommand(sqlProject, conn);
                cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                cmd.Parameters.AddWithValue("@dt", _reportDate.ToString("yyyy-MM-dd"));
                SQLiteDataReader reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    _projectId = reader.GetInt32(0);
                    ProjectInfo.Text = "Проект: " + reader.GetString(1) + " • " + reader.GetString(2);
                }
                else
                {
                    ProjectInfo.Text = "Смена не найдена в календаре";
                    SaveReport.IsEnabled = false;
                }
                reader.Close();
                string sqlStatuses = "SELECT Name FROM ProjectStatuses ORDER BY Id";
                cmd = new SQLiteCommand(sqlStatuses, conn);
                reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    ProjectStatusCombo.Items.Add(reader.GetString(0));
                }
                reader.Close();
                if (_projectId > 0)
                {
                    string sqlCurrentStatus = @"
                        SELECT ps.Name
                        FROM Projects p
                        JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                        WHERE p.Id = @pid";
                    cmd = new SQLiteCommand(sqlCurrentStatus, conn);
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    object statusObj = cmd.ExecuteScalar();
                    if (statusObj != null)
                    {
                        ProjectStatusCombo.SelectedItem = statusObj.ToString();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных отчёта:\n" + ex.Message);
                Close();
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

        // Добавление новой строки материала
        private void AddMaterialRow_Click(object sender, RoutedEventArgs e)
        {
            // Создаём горизонтальную панель для строки
            StackPanel rowPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 12)
            };

            // ComboBox с материалами
            ComboBox materialCombo = new ComboBox
            {
                Width = 280,
                Margin = new Thickness(0, 0, 12, 0),
                Style = FindResource("ModernComboBox") as Style,
                Height = 44
            };
            LoadMaterialsIntoCombo(materialCombo); // Загружаем список материалов

            // TextBox для количества
            TextBox quantityText = new TextBox
            {
                Width = 120,
                Height = 44,
                Style = FindResource("ModernTextBox") as Style,
                Text = "0",
                VerticalContentAlignment = VerticalAlignment.Center
            };

            // Кнопка удаления строки
            Button removeBtn = new Button
            {
                Content = "X",
                FontSize = 22,                     // большой крестик
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(216, 54, 54)),
                Width = 32,
                Height = 32,
                Padding = new Thickness(2),        // минимальный отступ
                Margin = new Thickness(8, 0, 0, 0),
                Style = FindResource("ModernButton") as Style
            };

            removeBtn.Click += (s, ev) =>
            {
                MaterialsPanel.Children.Remove(rowPanel);
                materialRows.RemoveAll(m => m.MaterialCombo == materialCombo);
            };

            // Добавляем элементы в строку
            rowPanel.Children.Add(materialCombo);
            rowPanel.Children.Add(quantityText);
            rowPanel.Children.Add(removeBtn);

            // Добавляем строку в панель материалов
            MaterialsPanel.Children.Add(rowPanel);

            // Сохраняем ссылки
            materialRows.Add(new MaterialRow
            {
                MaterialCombo = materialCombo,
                QuantityText = quantityText
            });
        }

        // Загрузка списка материалов в ComboBox (адаптируй под свою таблицу)
        private void LoadMaterialsIntoCombo(ComboBox combo)
        {
            combo.Items.Clear();
            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                // Предполагаем таблицу Materials с колонкой Name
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
                MessageBox.Show("Ошибка загрузки материалов:\n" + ex.Message);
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
            if (string.IsNullOrWhiteSpace(WorkDoneText.Text))
                return;
            if (ProjectStatusCombo.SelectedItem == null)
                return;
            double actualHours = 0;
            string hoursInput = ActualHoursText.Text.Replace(".", ",");
            if (!double.TryParse(hoursInput, out actualHours) || actualHours <= 0)
                return;

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();
                string newStatus = ProjectStatusCombo.SelectedItem.ToString();
                string updateProject = @"
                    UPDATE Projects
                    SET StatusId = (SELECT Id FROM ProjectStatuses WHERE Name = @statusName)
                    WHERE Id = @pid";
                SQLiteCommand cmdUpdate = new SQLiteCommand(updateProject, conn);
                cmdUpdate.Parameters.AddWithValue("@statusName", newStatus);
                cmdUpdate.Parameters.AddWithValue("@pid", _projectId);
                cmdUpdate.ExecuteNonQuery();

                // Собираем все материалы в строку
                string materialsSummary = "";
                foreach (var row in materialRows)
                {
                    if (row.MaterialCombo.SelectedItem != null && !string.IsNullOrWhiteSpace(row.QuantityText.Text))
                    {
                        string material = row.MaterialCombo.SelectedItem.ToString();
                        string quantity = row.QuantityText.Text.Trim();
                        materialsSummary += $"{material} — {quantity}\n";
                    }
                }

                string reportSummary = "Отчёт успешно сохранён!\n\n" +
                                       "Дата: " + _reportDate.ToShortDateString() + "\n" +
                                       "Проект ID: " + _projectId.ToString() + "\n" +
                                       "Что сделано:\n" + WorkDoneText.Text + "\n\n" +
                                       "Отработано: " + actualHours.ToString("0.0") + " ч.\n" +
                                       "Новый статус проекта: " + newStatus;

                if (!string.IsNullOrWhiteSpace(materialsSummary))
                    reportSummary += "\n\nИспользованные материалы:\n" + materialsSummary;

                MessageBox.Show(reportSummary, "Отчёт сохранён", MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка сохранения отчёта:\n" + ex.Message);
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

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}