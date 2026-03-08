using System;
using System.Data.SQLite;
using System.Windows;

namespace ProMos_PB.Windows
{
    public partial class WorkerDailyReportWindow : Window
    {
        private DateTime _reportDate;
        private int _projectId = -1;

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
                    ProjectInfo.Text = "Проект: " + reader.GetString(1) + "   •   " + reader.GetString(2);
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

        private void SaveReport_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(WorkDoneText.Text))
            {
                MessageBox.Show("Опишите, что было сделано за день.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (ProjectStatusCombo.SelectedItem == null)
            {
                MessageBox.Show("Выберите текущий статус проекта.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            double actualHours = 0;
            string hoursInput = ActualHoursText.Text.Replace(".", ",");
            if (!double.TryParse(hoursInput, out actualHours) || actualHours <= 0)
            {
                MessageBox.Show("Укажите корректное количество отработанных часов (например, 8.0 или 7,5).", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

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

                string reportSummary = "Отчёт успешно сохранён!\n\n" +
                                       "Дата: " + _reportDate.ToShortDateString() + "\n" +
                                       "Проект ID: " + _projectId.ToString() + "\n" +
                                       "Что сделано:\n" + WorkDoneText.Text + "\n\n" +
                                       "Отработано: " + actualHours.ToString("0.0") + " ч.\n" +
                                       "Новый статус проекта: " + newStatus;

                if (!string.IsNullOrWhiteSpace(MaterialsUsedText.Text))
                {
                    reportSummary += "\n\nМатериалы:\n" + MaterialsUsedText.Text;
                }

                MessageBox.Show(reportSummary, "Отчёт сохранён", MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при сохранении отчёта:\n" + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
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