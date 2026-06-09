using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;

namespace ProMos_PB.Windows
{
    public partial class SelectProjectForDayWindow : Window
    {
        private DateTime _selectedDate;

        public SelectProjectForDayWindow(DateTime selectedDate)
        {
            InitializeComponent();
            _selectedDate = selectedDate;
            DateText.Text = "Выберите проект для смены на " + selectedDate.ToString("dd.MM.yyyy");
            LoadMyProjects();
        }

        private void LoadMyProjects()
        {
            List<ProjectShort> myProjects = new List<ProjectShort>();

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
            SELECT p.Id,
                   p.Name,
                   c.FIO AS ClientName,
                   p.StartDate,
                   p.EndDate
            FROM Projects p
            JOIN Clients c ON p.ClientId = c.Id
            JOIN ProjectMembers pm ON p.Id = pm.ProjectId
            JOIN ProjectStatuses ps ON p.StatusId = ps.Id
            WHERE pm.UserId = @userId
              AND ps.Name = 'В работе'
              AND p.Id NOT IN
              (
                  SELECT ProjectId
                  FROM WorkCalendar
                  WHERE UserId = @userId
                    AND WorkDate = @date
              )
            ORDER BY p.Name";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@userId", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@date", _selectedDate.ToString("yyyy-MM-dd"));

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            myProjects.Add(new ProjectShort
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                ClientName = reader.GetString(2),
                                StartDate = reader.IsDBNull(3)
                                    ? null
                                    : reader.GetString(3),

                                EndDate = reader.IsDBNull(4)
                                    ? null
                                    : reader.GetString(4)
                            });
                        }
                    }
                }

                ProjectsList.ItemsSource = myProjects;

                if (myProjects.Count == 0)
                {
                    MessageBox.Show(
                        "У вас пока нет подходящих проектов на эту дату.\n" +
                        "Добавьте проекты или проверьте статусы.",
                        "Нет доступных проектов",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    Loaded += (s, e) =>
                    {
                        Close();
                    };
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ошибка загрузки проектов:\n" + ex.Message,
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );

                Loaded += (s, e) =>
                {
                    Close();
                };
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
        private void ProjectsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            AssignButton.IsEnabled = ProjectsList.SelectedItem != null;
        }

        private void Assign_Click(object sender, RoutedEventArgs e)
        {
            ProjectShort selected = ProjectsList.SelectedItem as ProjectShort;
            if (selected == null)
            {
                MessageBox.Show("Выберите проект", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
                    INSERT INTO WorkCalendar (UserId, WorkDate, DayType, ProjectId)
                    VALUES (@userId, @date, 'Смена', @projectId)";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@userId", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@date", _selectedDate.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@projectId", selected.Id);
                    cmd.ExecuteNonQuery();
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка назначения смены:\n" + ex.Message,
                                "Ошибка",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error);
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

    public class ProjectShort
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string ClientName { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }

        public string DateRange
        {
            get
            {
                string start = StartDate ?? "—";
                string end = EndDate ?? "—";
                return start + " – " + end;
            }
        }
    }
}