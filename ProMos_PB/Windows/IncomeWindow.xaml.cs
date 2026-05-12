using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class IncomeWindow : Window
    {
        private readonly ObservableCollection<IncomeModel> incomes = new ObservableCollection<IncomeModel>();
        private readonly List<IncomeProjectShort> projects = new List<IncomeProjectShort>();

        public IncomeWindow()
        {
            InitializeComponent();
            Loaded += IncomeWindow_Loaded; // надёжная инициализация после загрузки окна
        }

        private void IncomeWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                IncomesListBox.ItemsSource = incomes; // Привязываем только один раз!

                LoadProjects();
                RefreshIncomes();
                UpdateHeaderSafe();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Критическая ошибка при инициализации окна доходов:\n" + ex.Message,
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadProjects()
        {
            projects.Clear();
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
                                Id = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0)),
                                Name = reader.IsDBNull(1) ? "Без названия" : reader.GetString(1)
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки списка проектов:\n" + ex.Message,
                    "Предупреждение", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                        SELECT i.Id, i.ProjectId, p.Name AS ProjectName, 
                               i.Amount, i.IncomeDate, i.Comment
                        FROM Incomes i
                        LEFT JOIN Projects p ON i.ProjectId = p.Id
                        ORDER BY i.IncomeDate DESC, i.Id DESC";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var model = new IncomeModel
                            {
                                Id = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0)),
                                ProjectId = reader.IsDBNull(1) ? 0 : Convert.ToInt32(reader.GetValue(1)),
                                ProjectName = reader.IsDBNull(2) ? "Без проекта" : reader.GetString(2),
                                Amount = GetDecimalSafe(reader, 3),
                                IncomeDate = reader.IsDBNull(4) ? "" : reader.GetString(4),
                                Comment = reader.IsDBNull(5) ? "" : reader.GetString(5)
                            };

                            incomes.Add(model);
                        }
                    }
                }

                EditIncomeButton.IsEnabled = incomes.Count > 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при обновлении списка доходов:\n{ex.Message}",
                    "Ошибка базы данных", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Безопасное получение decimal из SQLite
        private decimal GetDecimalSafe(SQLiteDataReader reader, int ordinal)
        {
            if (reader.IsDBNull(ordinal))
                return 0m;

            try
            {
                var value = reader.GetValue(ordinal);
                return Convert.ToDecimal(value);
            }
            catch
            {
                return 0m;
            }
        }

        private void AddIncome_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var window = new EditIncomeWindow(null); // null = новый доход
                if (window.ShowDialog() == true)
                {
                    RefreshIncomes();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка открытия окна добавления дохода:\n" + ex.Message);
            }
        }

        private void EditIncome_Click(object sender, RoutedEventArgs e)
        {
            if (IncomesListBox.SelectedItem is IncomeModel selected)
            {
                try
                {
                    var window = new EditIncomeWindow(selected);
                    if (window.ShowDialog() == true)
                    {
                        RefreshIncomes();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка открытия окна редактирования:\n" + ex.Message);
                }
            }
            else
            {
                MessageBox.Show("Пожалуйста, выберите доход для редактирования.",
                    "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void IncomeBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if ((sender as Border)?.DataContext is IncomeModel selected)
                {
                    IncomesListBox.SelectedItem = selected;
                    EditIncome_Click(null, null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка при выборе дохода:\n" + ex.Message);
            }
        }

        private void UpdateHeaderSafe()
        {
            try
            {
                if (HeaderFrame?.Content is HeaderPage header)
                {
                    header.UpdateUserInfo();
                }
            }
            catch { /* Игнорируем, чтобы не падало всё окно */ }
        }

        // Если добавишь фильтры позже — можешь использовать этот метод
        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            RefreshIncomes();
        }
    }

    // ====================== МОДЕЛИ ======================
    public class IncomeModel
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string ProjectName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string IncomeDate { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
    }

    public class IncomeProjectShort
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;

        public override string ToString() => Name ?? "Без названия";
    }
}