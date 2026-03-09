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
    public partial class ProjectsWindow : Window
    {
        private List<ProjectViewModel> _projects = new List<ProjectViewModel>();
        private ProjectViewModel _selectedProject = null;
        private Border _lastSelectedBorder = null;

        public ProjectsWindow()
        {
            InitializeComponent();
            LoadProjects();
        }

        private void LoadProjects()
        {
            _projects.Clear();

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT p.Id, p.Name, c.FIO AS ClientName, ps.Name AS Status,
                               p.PlannedBudget, p.ActualBudget,
                               p.StartDate, p.EndDate
                        FROM Projects p
                        JOIN Clients c ON p.ClientId = c.Id
                        JOIN ProjectStatuses ps ON p.StatusId = ps.Id";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var vm = new ProjectViewModel
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                ClientName = reader.GetString(2),
                                Status = reader.GetString(3),
                                PlannedBudget = reader.GetDecimal(4),
                                ActualBudget = reader.IsDBNull(5) ? 0m : reader.GetDecimal(5),
                                StartDate = reader.IsDBNull(6) ? null : reader.GetString(6),
                                EndDate = reader.IsDBNull(7) ? null : reader.GetString(7)
                            };
                            _projects.Add(vm);
                        }
                    }
                }

                ConfigureSortCombos();
                UpdateAdminButtonsVisibility();
                ApplySortingSafe();
                UpdateHeaderSafe();

                // Принудительное обновление UI
                ProjectsItemsControl.ItemsSource = null;
                ProjectsItemsControl.ItemsSource = _projects;
                ProjectsItemsControl.Items.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов:\n" + ex.Message, "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                _projects.Clear();
                ProjectsItemsControl.ItemsSource = null;
            }
        }

        private void ConfigureSortCombos()
        {
            if (SortFieldCombo == null) return;
            SortFieldCombo.Items.Clear();
            SortFieldCombo.Items.Add("По названию");
            SortFieldCombo.Items.Add("По дате начала");
            SortFieldCombo.Items.Add("По сроку выполнения");
            if (CurrentUser.Role == "Бухгалтер" || CurrentUser.Role == "Администратор")
            {
                SortFieldCombo.Items.Add("По плановому бюджету");
                SortFieldCombo.Items.Add("По фактическому бюджету");
            }
            SortFieldCombo.SelectedIndex = 0;
        }

        private void ApplySortingSafe()
        {
            if (_projects == null || ProjectsItemsControl == null) return;

            if (SortFieldCombo == null || SortFieldCombo.SelectedItem == null || SortDirectionCombo == null)
            {
                ProjectsItemsControl.ItemsSource = _projects;
                return;
            }

            string field = SortFieldCombo.SelectedItem.ToString();
            bool descending = SortDirectionCombo.SelectedIndex == 1;

            IEnumerable<ProjectViewModel> sorted;

            if (field == "По названию")
            {
                sorted = descending ? _projects.OrderByDescending(x => x.Name) : _projects.OrderBy(x => x.Name);
            }
            else if (field == "По дате начала")
            {
                sorted = descending ? _projects.OrderByDescending(x => x.StartDate ?? "") : _projects.OrderBy(x => x.StartDate ?? "");
            }
            else if (field == "По сроку выполнения")
            {
                sorted = descending ? _projects.OrderByDescending(x => x.ExecutionDays) : _projects.OrderBy(x => x.ExecutionDays);
            }
            else if (field == "По плановому бюджету")
            {
                sorted = descending ? _projects.OrderByDescending(x => x.PlannedBudget) : _projects.OrderBy(x => x.PlannedBudget);
            }
            else if (field == "По фактическому бюджету")
            {
                sorted = descending ? _projects.OrderByDescending(x => x.ActualBudget) : _projects.OrderBy(x => x.ActualBudget);
            }
            else
            {
                sorted = _projects.OrderBy(x => x.Name);
            }

            ProjectsItemsControl.ItemsSource = sorted.ToList();
        }

        private void SortCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplySortingSafe();
        }

        private void AddProject_Click(object sender, RoutedEventArgs e)
        {
            var wnd = new EditProjectWindow(null);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadProjects();
            ProjectsItemsControl.ItemsSource = null;
            ProjectsItemsControl.ItemsSource = _projects;
            ProjectsItemsControl.Items.Refresh();
        }

        private void EditProject_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedProject == null) return;

            var wnd = new EditProjectWindow(_selectedProject);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadProjects();
            ProjectsItemsControl.ItemsSource = null;
            ProjectsItemsControl.ItemsSource = _projects;
            ProjectsItemsControl.Items.Refresh();
        }

        private void ProjectBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var el = sender as FrameworkElement;
            if (el == null || !(el.DataContext is ProjectViewModel p)) return;

            var border = sender as Border;
            if (border == null) return;

            // Одиночный клик — выделение
            if (_selectedProject == p)
            {
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                border.Effect = null;
                _lastSelectedBorder = null;
                _selectedProject = null;
                EditProjectButton.IsEnabled = false;
            }
            else
            {
                // Снимаем старое выделение
                if (_lastSelectedBorder != null)
                {
                    _lastSelectedBorder.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                    _lastSelectedBorder.Effect = null;
                }

                // Новое выделение
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                border.Effect = new DropShadowEffect { Color = Colors.Red, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.5 };

                _lastSelectedBorder = border;
                _selectedProject = p;
                EditProjectButton.IsEnabled = true;
            }

            // Двойной клик — открываем подробности
            if (e.ClickCount == 2)
            {
                try
                {
                    // Было:
                    // var detailsWindow = new ProjectDetailsWindow(p.Id, true);

                    // Стало:
                    var detailsWindow = new ProjectDetailsWindow(p.Id);
                    detailsWindow.Owner = this;
                    detailsWindow.ShowDialog();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Не удалось открыть подробности проекта:\n" + ex.Message);
                }
            }
        }

        private void UpdateAdminButtonsVisibility()
        {
            bool isAdmin = CurrentUser.Role == "Администратор";
            AddProjectButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            EditProjectButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class ProjectViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string ClientName { get; set; }
        public string Status { get; set; }
        public decimal PlannedBudget { get; set; }
        public decimal ActualBudget { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }

        public string DateRange
        {
            get
            {
                if (StartDate == null) return "Дата не указана";
                if (EndDate == null) return "с " + StartDate;
                return StartDate + " – " + EndDate;
            }
        }

        public int ExecutionDays
        {
            get
            {
                if (string.IsNullOrEmpty(StartDate) || string.IsNullOrEmpty(EndDate)) return 0;
                if (!DateTime.TryParse(StartDate, out DateTime s) || !DateTime.TryParse(EndDate, out DateTime e))
                    return 0;
                return (e - s).Days;
            }
        }

        public Visibility ActualBudgetVisibility
        {
            get
            {
                return CurrentUser.Role == "Бухгалтер" || CurrentUser.Role == "Администратор"
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Brush StatusColor
        {
            get
            {
                switch (Status)
                {
                    case "В работе": return Brushes.Blue;
                    case "Сдан": return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#43A047"));
                    case "Приостановлен": return Brushes.Orange;
                    case "На проверке": return Brushes.Purple;
                    default: return Brushes.Gray;
                }
            }
        }

        public string BudgetDiffText
        {
            get
            {
                decimal diff = ActualBudget - PlannedBudget;
                return diff > 0
                    ? $"Перерасход: +{diff:N0} ₽"
                    : $"Экономия: {Math.Abs(diff):N0} ₽";
            }
        }

        public Brush BudgetDiffColor
        {
            get
            {
                return ActualBudget > PlannedBudget
                    ? Brushes.Red
                    : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#43A047"));
            }
        }
    }
}