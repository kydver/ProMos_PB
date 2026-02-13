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
    public partial class WorkersWindow : Window
    {
        private List<WorkerViewModel> _workers = new List<WorkerViewModel>();
        private WorkerViewModel _selectedWorker = null;
        private Border _lastSelectedBorder = null;

        public WorkersWindow()
        {
            InitializeComponent();
            LoadWorkers();
        }

        private void LoadWorkers()
        {
            _workers.Clear();

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT u.Id, u.FIO, u.Login, r.Name AS Role,
                               u.Specialization, u.Grade
                        FROM Users u
                        JOIN Roles r ON u.RoleId = r.Id
                        ORDER BY u.FIO";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var vm = new WorkerViewModel
                            {
                                Id = reader.GetInt32(0),
                                FIO = reader.GetString(1),
                                Login = reader.GetString(2),
                                Role = reader.GetString(3),
                                Specialization = reader.IsDBNull(4) ? "—" : reader.GetString(4),
                                Grade = reader.IsDBNull(5) ? "—" : reader.GetString(5)
                            };
                            _workers.Add(vm);
                        }
                    }
                }

                ConfigureSortCombos();
                UpdateAdminButtonsVisibility();
                ApplySortingSafe();
                UpdateHeaderSafe();

                WorkersItemsControl.ItemsSource = null;
                WorkersItemsControl.ItemsSource = _workers;
                WorkersItemsControl.Items.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки работников:\n" + ex.Message, "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                _workers.Clear();
                WorkersItemsControl.ItemsSource = null;
            }
        }

        private void ConfigureSortCombos()
        {
            if (SortFieldCombo == null) return;
            SortFieldCombo.Items.Clear();
            SortFieldCombo.Items.Add("По ФИО");
            SortFieldCombo.Items.Add("По роли");
            SortFieldCombo.Items.Add("По специализации");
            SortFieldCombo.SelectedIndex = 0;
        }

        private void ApplySortingSafe()
        {
            if (_workers == null || WorkersItemsControl == null) return;

            if (SortFieldCombo == null || SortFieldCombo.SelectedItem == null || SortDirectionCombo == null)
            {
                WorkersItemsControl.ItemsSource = _workers;
                return;
            }

            string field = SortFieldCombo.SelectedItem.ToString();
            bool descending = SortDirectionCombo.SelectedIndex == 1;

            IEnumerable<WorkerViewModel> sorted;

            if (field == "По ФИО")
                sorted = descending ? _workers.OrderByDescending(x => x.FIO) : _workers.OrderBy(x => x.FIO);
            else if (field == "По роли")
                sorted = descending ? _workers.OrderByDescending(x => x.Role) : _workers.OrderBy(x => x.Role);
            else if (field == "По специализации")
                sorted = descending ? _workers.OrderByDescending(x => x.Specialization) : _workers.OrderBy(x => x.Specialization);
            else
                sorted = _workers.OrderBy(x => x.FIO);

            WorkersItemsControl.ItemsSource = sorted.ToList();
        }

        private void SortCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplySortingSafe();
        }

        private void AddWorker_Click(object sender, RoutedEventArgs e)
        {
            var wnd = new EditWorkerWindow(null);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadWorkers();
            WorkersItemsControl.ItemsSource = null;
            WorkersItemsControl.ItemsSource = _workers;
            WorkersItemsControl.Items.Refresh();
        }

        private void EditWorker_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedWorker == null) return;

            var wnd = new EditWorkerWindow(_selectedWorker);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadWorkers();
            WorkersItemsControl.ItemsSource = null;
            WorkersItemsControl.ItemsSource = _workers;
            WorkersItemsControl.Items.Refresh();
        }

        private void WorkerBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var el = sender as FrameworkElement;
            if (el == null || !(el.DataContext is WorkerViewModel w)) return;

            var border = sender as Border;
            if (border == null) return;

            if (_selectedWorker == w)
            {
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                border.Effect = null;
                _lastSelectedBorder = null;
                _selectedWorker = null;
                EditWorkerButton.IsEnabled = false;
                return;
            }

            if (_lastSelectedBorder != null)
            {
                _lastSelectedBorder.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                _lastSelectedBorder.Effect = null;
            }

            border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0F0F0"));
            border.Effect = new DropShadowEffect { Color = Colors.Red, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.5 };

            _lastSelectedBorder = border;
            _selectedWorker = w;
            EditWorkerButton.IsEnabled = true;
        }

        private void UpdateAdminButtonsVisibility()
        {
            bool isAdmin = CurrentUser.Role == "Администратор";
            AddWorkerButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            EditWorkerButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class WorkerViewModel
    {
        public int Id { get; set; }
        public string FIO { get; set; }
        public string Login { get; set; }
        public string Role { get; set; }
        public string Specialization { get; set; }
        public string Grade { get; set; }
    }
}