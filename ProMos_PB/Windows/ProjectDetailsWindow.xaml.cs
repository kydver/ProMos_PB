using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;

namespace ProMos_PB.Windows
{
    public partial class ProjectDetailsWindow : Window
    {
        private int _projectId;

        public ProjectDetailsWindow(int projectId, bool isReadOnly)
        {
            InitializeComponent();
            _projectId = projectId;
            LoadProjectDetails();
            UpdateHeaderSafe();
        }

        private void LoadProjectDetails()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    // Основная информация
                    using (var cmd = new SQLiteCommand(@"
                SELECT p.Name, p.Description, c.FIO AS ClientName, 
                       ps.Name AS Status, seas.Name AS Seasonality, 
                       COALESCE(b.Name, '—') AS BrigadeName, 
                       COALESCE(p.StartDate, '—') AS StartDate, 
                       COALESCE(p.EndDate, '—') AS EndDate,
                       p.PlannedBudget, p.ActualBudget
                FROM Projects p
                JOIN Clients c ON p.ClientId = c.Id
                JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                JOIN ProjectSeasonality seas ON p.SeasonalityId = seas.Id
                LEFT JOIN Brigades b ON p.BrigadeId = b.Id
                WHERE p.Id = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", _projectId);

                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                TxtProjectName.Text = reader.IsDBNull(0) ? "—" : reader.GetString(0);
                                TxtClient.Text = reader.IsDBNull(2) ? "—" : reader.GetString(2);
                                TxtStatus.Text = reader.IsDBNull(3) ? "—" : reader.GetString(3);
                                TxtSeasonality.Text = reader.IsDBNull(4) ? "—" : reader.GetString(4);
                                TxtBrigade.Text = reader.GetString(5);  // уже COALESCE
                                TxtPeriod.Text = $"{reader.GetString(6)} – {reader.GetString(7)}";
                                TxtPlannedBudget.Text = $"{reader.GetDecimal(8):N0} ₽";
                                TxtActualBudget.Text = $"{reader.GetDecimal(9):N0} ₽";
                            }
                            else
                            {
                                MessageBox.Show("Проект не найден в базе данных.");
                                Close();
                                return;
                            }
                        }
                    }

                    // Рабочие
                    using (var cmd = new SQLiteCommand(@"
                SELECT u.FIO, COALESCE(u.Specialization, '—') AS Spec, COALESCE(u.Grade, '—') AS Grade
                FROM ProjectMembers pm
                JOIN Users u ON pm.UserId = u.Id
                WHERE pm.ProjectId = @id", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", _projectId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            var workers = new List<WorkerShort>();
                            while (reader.Read())
                            {
                                workers.Add(new WorkerShort
                                {
                                    FIO = reader.GetString(0),
                                    Specialization = reader.GetString(1),
                                    Grade = reader.GetString(2)
                                });
                            }
                            WorkersList.ItemsSource = workers;
                        }
                    }

                    // Расходы
                    using (var cmd = new SQLiteCommand(@"
                SELECT ec.Name AS Category, e.Amount, e.ExpenseDate, COALESCE(e.Comment, '—') AS Comment
                FROM Expenses e
                JOIN ExpenseCategories ec ON e.CategoryId = ec.Id
                WHERE e.ProjectId = @id
                ORDER BY e.ExpenseDate DESC", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", _projectId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            var expenses = new List<ExpenseShort>();
                            while (reader.Read())
                            {
                                expenses.Add(new ExpenseShort
                                {
                                    CategoryName = reader.GetString(0),
                                    Amount = reader.GetDecimal(1),
                                    ExpenseDate = reader.GetString(2),
                                    Comment = reader.GetString(3)
                                });
                            }
                            ExpensesList.ItemsSource = expenses;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных проекта:\n" + ex.Message + "\n\nСтек:\n" + ex.StackTrace);
                Close();  // ← закрываем окно при ошибке, чтобы не показывать пустое
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class WorkerShort
    {
        public string FIO { get; set; }
        public string Specialization { get; set; }
        public string Grade { get; set; }
    }

    public class ExpenseShort
    {
        public string CategoryName { get; set; }
        public decimal Amount { get; set; }
        public string ExpenseDate { get; set; }
        public string Comment { get; set; }
    }
}