using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;

namespace ProMos_PB.Windows
{
    public partial class WorkerProjectsWindow : Window
    {
        private List<ProjectItem> _projects;

        public WorkerProjectsWindow()
        {
            InitializeComponent();
            _projects = new List<ProjectItem>();
            LoadMyProjects();
        }

        private void LoadMyProjects()
        {
            _projects.Clear();

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
                    SELECT p.Id, p.Name, c.FIO AS ClientName, 
                           ps.Name AS StatusName, p.StartDate, p.EndDate, p.Description
                    FROM Projects p
                    JOIN Clients c ON p.ClientId = c.Id
                    JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                    JOIN ProjectMembers pm ON p.Id = pm.ProjectId
                    WHERE pm.UserId = @uid
                      AND ps.Name = 'В работе'
                    ORDER BY p.Name";

                SQLiteCommand cmd = new SQLiteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                SQLiteDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    ProjectItem item = new ProjectItem();
                    item.Id = reader.GetInt32(0);
                    item.Name = reader.GetString(1);
                    item.ClientName = reader.GetString(2);
                    item.StatusName = reader.GetString(3);
                    item.StartDate = reader.IsDBNull(4) ? "" : reader.GetString(4);
                    item.EndDate = reader.IsDBNull(5) ? "" : reader.GetString(5);
                    item.Description = reader.IsDBNull(6) ? "" : reader.GetString(6);

                    item.DateRange = item.StartDate + " – " + (item.EndDate != "" ? item.EndDate : "в работе");

                    _projects.Add(item);
                }

                reader.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed) conn.Close();
                    conn.Dispose();
                }
            }

            ProjectsList.ItemsSource = _projects;
        }

        private void ViewProjectDetails_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null || btn.Tag == null) return;
            int projectId = Convert.ToInt32(btn.Tag);

            ProjectDetailsWindow details = new ProjectDetailsWindow(projectId);
            details.ShowDialog();
        }


        private void RemoveFromMyProjects_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            int projectId = Convert.ToInt32(btn.Tag);

            if (MessageBox.Show("Удалить проект из ваших \"Мои проекты\"?\nСмены на него больше не будут доступны для назначения.",
                                "Удаление проекта", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                return;

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = "DELETE FROM ProjectMembers WHERE ProjectId = @pid AND UserId = @uid";
                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@pid", projectId);
                        cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                        cmd.ExecuteNonQuery();
                    }
                }

                LoadMyProjects(); // обновить список
                MessageBox.Show("Проект удалён из ваших проектов.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка удаления:\n" + ex.Message);
            }
        }
    }

    public class ProjectItem
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string ClientName { get; set; }
        public string StatusName { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }
        public string Description { get; set; }
        public string DateRange { get; set; }
    }
}