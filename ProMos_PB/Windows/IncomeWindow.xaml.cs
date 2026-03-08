using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class IncomeWindow : Window
    {
        private List<IncomeModel> incomes = new List<IncomeModel>();
        private List<IncomeProjectShort> projects = new List<IncomeProjectShort>();

        public IncomeWindow()
        {
            InitializeComponent();
            LoadProjects();
            RefreshIncomes();
            UpdateHeaderSafe();
        }

        private void LoadProjects()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            projects.Add(new IncomeProjectShort
                            {
                                Id = Convert.ToInt32(reader.GetValue(0)),  // безопасно
                                Name = reader.GetString(1)
                            });
                        }
                    }
                }

                // Добавляем "Все доходы" в начало списка
                projects.Insert(0, new IncomeProjectShort { Id = 0, Name = "Все доходы" });

                CmbFilterProject.ItemsSource = projects;
                CmbFilterProject.SelectedIndex = 0; // по умолчанию "Все доходы"
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов:\n" + ex.Message + "\n\n" + ex.StackTrace);
            }
        }

        private void RefreshIncomes()
        {
            incomes.Clear();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT i.Id, i.ProjectId, p.Name AS ProjectName, i.Amount, i.IncomeDate, i.Comment
                        FROM Incomes i
                        LEFT JOIN Projects p ON i.ProjectId = p.Id
                        WHERE 1=1";

                    var cmd = new SQLiteCommand(sql, conn);

                    // Фильтр только если выбран реальный проект (Id != 0)
                    if (CmbFilterProject.SelectedValue != null && Convert.ToInt32(CmbFilterProject.SelectedValue) != 0)
                    {
                        sql += " AND i.ProjectId = @projectId";
                        cmd.Parameters.AddWithValue("@projectId", CmbFilterProject.SelectedValue);
                    }

                    if (DpFrom.SelectedDate.HasValue)
                    {
                        sql += " AND i.IncomeDate >= @from";
                        cmd.Parameters.AddWithValue("@from", DpFrom.SelectedDate.Value.ToString("yyyy-MM-dd"));
                    }

                    if (DpTo.SelectedDate.HasValue)
                    {
                        sql += " AND i.IncomeDate <= @to";
                        cmd.Parameters.AddWithValue("@to", DpTo.SelectedDate.Value.ToString("yyyy-MM-dd"));
                    }

                    sql += " ORDER BY i.IncomeDate DESC";
                    cmd.CommandText = sql;

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int id = 0;
                            int projectId = 0;
                            decimal amount = 0m;

                            try
                            {
                                id = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0));
                                projectId = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1));
                            }
                            catch (Exception convEx)
                            {
                                // Если приведение Id или ProjectId не удалось — логируем и ставим 0
                                MessageBox.Show($"Ошибка приведения Id/ProjectId в строке:\n{convEx.Message}\n\nПродолжаем с Id=0");
                            }

                            // Amount — максимально безопасно
                            if (!reader.IsDBNull(3))
                            {
                                var rawAmount = reader.GetValue(3);
                                try
                                {
                                    amount = Convert.ToDecimal(rawAmount);
                                }
                                catch
                                {
                                    // Если число не парсится — пробуем как строку
                                    if (rawAmount is string str)
                                    {
                                        str = str.Replace(" ", "").Replace("₽", "").Replace(",", ".");
                                        decimal.TryParse(str, System.Globalization.NumberStyles.Any,
                                            System.Globalization.CultureInfo.InvariantCulture, out amount);
                                    }
                                }
                            }

                            incomes.Add(new IncomeModel
                            {
                                Id = id,
                                ProjectId = projectId,
                                ProjectName = reader.IsDBNull(2) ? "Без проекта" : reader.GetString(2),
                                Amount = amount,
                                IncomeDate = reader.GetString(4),
                                Comment = reader.IsDBNull(5) ? "" : reader.GetString(5)
                            });
                        }
                    }
                }

                IncomesListBox.ItemsSource = incomes;
                EditIncomeButton.IsEnabled = incomes.Count > 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки доходов:\n" + ex.Message + "\n\nСтек:\n" + ex.StackTrace);
            }
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            RefreshIncomes();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshIncomes();
        }

        private void AddIncome_Click(object sender, RoutedEventArgs e)
        {
            var window = new EditIncomeWindow(null);
            if (window.ShowDialog() == true)
            {
                RefreshIncomes();
            }
        }

        private void EditIncome_Click(object sender, RoutedEventArgs e)
        {
            if (IncomesListBox.SelectedItem is IncomeModel selected)
            {
                var window = new EditIncomeWindow(selected);
                if (window.ShowDialog() == true)
                {
                    RefreshIncomes();
                }
            }
            else
            {
                MessageBox.Show("Выберите доход для редактирования");
            }
        }

        private void IncomeBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if ((sender as Border)?.DataContext is IncomeModel selected)
            {
                IncomesListBox.SelectedItem = selected;
                EditIncome_Click(null, null);
            }
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class IncomeModel
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectName { get; set; }
        public decimal Amount { get; set; }
        public string IncomeDate { get; set; }
        public string Comment { get; set; }
    }

    public class IncomeProjectShort
    {
        public int Id { get; set; }
        public string Name { get; set; }

        public override string ToString() => Name ?? "Без названия";
    }
}