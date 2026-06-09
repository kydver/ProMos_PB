using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace ProMos_PB.Windows
{
    public partial class ExpensesWindow : Window
    {
        private List<ExpenseViewModel> _expenses = new List<ExpenseViewModel>();
        private ExpenseViewModel _selectedExpense = null;
        private Border _lastSelectedBorder = null;

        public ExpensesWindow()
        {
            InitializeComponent();

            LoadExpenses();
            LoadProjectsForFilter();
            UpdateButtonsVisibility();
        }

        private void LoadExpenses()
        {
            _expenses.Clear();

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    string sql = @"
                        SELECT 
                            e.Id,
                            e.ProjectId,
                            p.Name AS ProjectName,
                            e.CategoryId,
                            ec.Name AS CategoryName,
                            e.Amount,
                            e.ExpenseDate,
                            e.Comment,
                            e.WorkerId,
                            w.FIO AS WorkerName
                        FROM Expenses e
                        JOIN Projects p ON e.ProjectId = p.Id
                        JOIN ExpenseCategories ec ON e.CategoryId = ec.Id
                        LEFT JOIN Users w ON e.WorkerId = w.Id
                        ORDER BY e.ExpenseDate DESC";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            _expenses.Add(new ExpenseViewModel
                            {
                                Id = reader.GetInt32(0),
                                ProjectId = reader.GetInt32(1),
                                ProjectName = reader.GetString(2),

                                CategoryId = reader.GetInt32(3),
                                CategoryName = reader.GetString(4),

                                Amount = reader.GetDecimal(5),

                                ExpenseDate = reader.GetString(6),

                                Comment = reader.IsDBNull(7)
                                    ? ""
                                    : reader.GetString(7),

                                WorkerName = reader.IsDBNull(9)
                                    ? "—"
                                    : reader.GetString(9)
                            });
                        }
                    }
                }

                ApplyFilteringAndSorting();
                UpdateHeaderSafe();

                ExpensesItemsControl.ItemsSource = null;
                ExpensesItemsControl.ItemsSource = _expenses;
                ExpensesItemsControl.Items.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Ошибка загрузки расходов:\n" + ex.Message,
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                _expenses.Clear();
                ExpensesItemsControl.ItemsSource = null;
            }
        }

        private void UpdateButtonsVisibility()
        {
            bool canManage =
                CurrentUser.Role == "Администратор" ||
                CurrentUser.Role == "Бухгалтер";

            AddExpenseButton.Visibility =
                canManage ? Visibility.Visible : Visibility.Collapsed;

            EditExpenseButton.Visibility =
                canManage ? Visibility.Visible : Visibility.Collapsed;
        }

        private void LoadProjectsForFilter()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    using (var cmd = new SQLiteCommand(
                        "SELECT Id, Name FROM Projects ORDER BY Name",
                        conn))

                    using (var reader = cmd.ExecuteReader())
                    {
                        var projects = new List<ProjectFilterItem>
                        {
                            new ProjectFilterItem
                            {
                                Id = 0,
                                Name = "Все проекты"
                            }
                        };

                        while (reader.Read())
                        {
                            projects.Add(new ProjectFilterItem
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1)
                            });
                        }

                        ProjectFilterCombo.ItemsSource = projects;
                        ProjectFilterCombo.DisplayMemberPath = "Name";
                        ProjectFilterCombo.SelectedValuePath = "Id";
                        ProjectFilterCombo.SelectedIndex = 0;
                    }
                }
            }
            catch
            {
            }
        }

        private void ApplyFilteringAndSorting()
        {
            var filtered = _expenses.AsEnumerable();

            if (ProjectFilterCombo.SelectedIndex > 0)
            {
                int projectId =
                    ((ProjectFilterItem)ProjectFilterCombo.SelectedItem).Id;

                filtered = filtered.Where(e => e.ProjectId == projectId);
            }

            ExpensesItemsControl.ItemsSource = filtered.ToList();
        }

        private void ProjectFilter_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            ApplyFilteringAndSorting();
        }

        private void AddExpense_Click(object sender, RoutedEventArgs e)
        {
            var wnd = new EditExpenseWindow(null);

            wnd.Owner = this;
            wnd.ShowDialog();

            LoadExpenses();

            ExpensesItemsControl.ItemsSource = null;
            ExpensesItemsControl.ItemsSource = _expenses;
            ExpensesItemsControl.Items.Refresh();
        }

        private void EditExpense_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedExpense == null)
                return;

            var wnd = new EditExpenseWindow(_selectedExpense);

            wnd.Owner = this;
            wnd.ShowDialog();

            LoadExpenses();

            ExpensesItemsControl.ItemsSource = null;
            ExpensesItemsControl.ItemsSource = _expenses;
            ExpensesItemsControl.Items.Refresh();
        }

        private void ExpenseBorder_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            var el = sender as FrameworkElement;

            if (el == null || !(el.DataContext is ExpenseViewModel ex))
                return;

            var border = sender as Border;

            if (border == null)
                return;

            if (_selectedExpense == ex)
            {
                border.Background =
                    new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString("#FFFFFF"));

                border.Effect = null;

                _lastSelectedBorder = null;
                _selectedExpense = null;

                EditExpenseButton.IsEnabled = false;

                return;
            }

            if (_lastSelectedBorder != null)
            {
                _lastSelectedBorder.Background =
                    new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString("#FFFFFF"));

                _lastSelectedBorder.Effect = null;
            }

            border.Effect = new DropShadowEffect
            {
                Color = Colors.Red,
                BlurRadius = 10,
                ShadowDepth = 0,
                Opacity = 0.5
            };

            _lastSelectedBorder = border;
            _selectedExpense = ex;

            EditExpenseButton.IsEnabled = true;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
            {
                header.UpdateUserInfo();
            }
        }
    }

    public class ExpenseViewModel
    {
        public int Id { get; set; }

        public int ProjectId { get; set; }
        public string ProjectName { get; set; }

        public int CategoryId { get; set; }
        public string CategoryName { get; set; }

        public decimal Amount { get; set; }

        public string ExpenseDate { get; set; }

        public string Comment { get; set; }

        public string WorkerName { get; set; }
    }

    public class ProjectFilterItem
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public override string ToString()
        {
            return Name;
        }
    }
}