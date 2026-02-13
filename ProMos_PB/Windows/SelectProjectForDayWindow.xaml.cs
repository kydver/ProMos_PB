using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;

namespace ProMos_PB.Windows
{
    public partial class SelectProjectForDayWindow : Window
    {
        private DateTime _selectedDate;

        public SelectProjectForDayWindow(DateTime selectedDate)
        {
            InitializeComponent();
            _selectedDate = selectedDate;
            DataContext = new { SelectedDateText = $"Выберите проект для смены на {selectedDate:dd.MM.yyyy}" };
            LoadFreeProjects();
        }

        private void LoadFreeProjects()
        {
            var freeProjects = new List<ProjectShort>();

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT p.Id, p.Name, c.FIO AS ClientName, p.StartDate, p.EndDate
                        FROM Projects p
                        JOIN Clients c ON p.ClientId = c.Id
                        JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                        WHERE ps.Name = 'В работе'
                          AND p.Id NOT IN (
                              SELECT ProjectId 
                              FROM WorkCalendar 
                              WHERE UserId = @userId 
                                AND WorkDate = @date
                          )
                        ORDER BY p.Name";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@userId", CurrentUser.Id);
                        cmd.Parameters.AddWithValue("@date", _selectedDate.ToString("yyyy-MM-dd"));

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                freeProjects.Add(new ProjectShort
                                {
                                    Id = reader.GetInt32(0),
                                    Name = reader.GetString(1),
                                    ClientName = reader.GetString(2),
                                    StartDate = reader.IsDBNull(3) ? null : reader.GetString(3),
                                    EndDate = reader.IsDBNull(4) ? null : reader.GetString(4)
                                });
                            }
                        }
                    }
                }

                // Отладка (убери после проверки)
                // MessageBox.Show($"Найдено свободных проектов для {_selectedDate:dd.MM.yyyy}: {freeProjects.Count}");

                ProjectsList.ItemsSource = null;
                ProjectsList.ItemsSource = freeProjects;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов:\n" + ex.Message);
                DialogResult = false;
                Close();
            }
        }

        private void Assign_Click(object sender, RoutedEventArgs e)
        {
            var selected = ProjectsList.SelectedItem as ProjectShort;
            if (selected == null)
            {
                MessageBox.Show("Выберите проект");
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        INSERT INTO WorkCalendar (UserId, WorkDate, DayType, ProjectId)
                        VALUES (@userId, @date, 'Смена', @projectId)";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@userId", CurrentUser.Id);
                        cmd.Parameters.AddWithValue("@date", _selectedDate.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@projectId", selected.Id);
                        cmd.ExecuteNonQuery();
                    }
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка назначения смены:\n" + ex.Message);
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
        public string DateRange => $"{StartDate ?? "?"} – {EndDate ?? "?"}";
    }
}