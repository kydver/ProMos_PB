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
    public partial class MaterialsWindow : Window
    {
        private List<MaterialViewModel> _materials = new List<MaterialViewModel>();
        private MaterialViewModel _selectedMaterial = null;
        private Border _lastSelectedBorder = null;

        public MaterialsWindow()
        {
            InitializeComponent();
            LoadMaterials();
        }

        private void LoadMaterials()
        {
            _materials.Clear();  // ← обязательно!

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                SELECT m.Id, m.Name, m.Unit, m.Price, 
                       COALESCE(ms.Quantity, 0) AS Quantity, 
                       COALESCE(ms.MinQuantity, 0) AS MinQuantity
                FROM Materials m
                LEFT JOIN MaterialStocks ms ON m.Id = ms.MaterialId
                ORDER BY m.Name";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            _materials.Add(new MaterialViewModel
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.GetString(1),
                                Unit = reader.GetString(2),
                                Price = reader.GetDecimal(3),
                                Quantity = reader.GetDecimal(4),
                                MinQuantity = reader.GetDecimal(5)
                            });
                        }
                    }
                }

                ConfigureSortCombos();
                UpdateAdminButtonsVisibility();
                ApplySortingSafe();
                UpdateHeaderSafe();

                MaterialsItemsControl.ItemsSource = null;
                MaterialsItemsControl.ItemsSource = _materials;
                MaterialsItemsControl.Items.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки материалов:\n" + ex.Message);
                _materials.Clear();
                MaterialsItemsControl.ItemsSource = null;
            }
        }

        private void ConfigureSortCombos()
        {
            if (SortFieldCombo == null) return;
            SortFieldCombo.Items.Clear();
            SortFieldCombo.Items.Add("По названию");
            SortFieldCombo.Items.Add("По цене");
            SortFieldCombo.Items.Add("По количеству на складе");
            SortFieldCombo.SelectedIndex = 0;
        }

        private void ApplySortingSafe()
        {
            if (_materials == null || MaterialsItemsControl == null) return;

            if (SortFieldCombo == null || SortFieldCombo.SelectedItem == null || SortDirectionCombo == null)
            {
                MaterialsItemsControl.ItemsSource = _materials;
                return;
            }

            string field = SortFieldCombo.SelectedItem.ToString();
            bool descending = SortDirectionCombo.SelectedIndex == 1;

            IEnumerable<MaterialViewModel> sorted;

            if (field == "По названию")
                sorted = descending ? _materials.OrderByDescending(x => x.Name) : _materials.OrderBy(x => x.Name);
            else if (field == "По цене")
                sorted = descending ? _materials.OrderByDescending(x => x.Price) : _materials.OrderBy(x => x.Price);
            else if (field == "По количеству на складе")
                sorted = descending ? _materials.OrderByDescending(x => x.Quantity) : _materials.OrderBy(x => x.Quantity);
            else
                sorted = _materials.OrderBy(x => x.Name);

            MaterialsItemsControl.ItemsSource = sorted.ToList();
        }

        private void SortCombo_Changed(object sender, SelectionChangedEventArgs e)
        {
            ApplySortingSafe();
        }

        private void AddMaterial_Click(object sender, RoutedEventArgs e)
        {
            var wnd = new EditMaterialWindow(null);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadMaterials();
            MaterialsItemsControl.ItemsSource = null;
            MaterialsItemsControl.ItemsSource = _materials;
            MaterialsItemsControl.Items.Refresh();
        }

        private void EditMaterial_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMaterial == null) return;

            var wnd = new EditMaterialWindow(_selectedMaterial);
            wnd.Owner = this;
            wnd.ShowDialog();
            LoadMaterials();
            MaterialsItemsControl.ItemsSource = null;
            MaterialsItemsControl.ItemsSource = _materials;
            MaterialsItemsControl.Items.Refresh();
        }

        private void MaterialBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var el = sender as FrameworkElement;
            if (el == null || !(el.DataContext is MaterialViewModel m)) return;

            var border = sender as Border;
            if (border == null) return;

            if (_selectedMaterial == m)
            {
                border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF"));
                border.Effect = null;
                _lastSelectedBorder = null;
                _selectedMaterial = null;
                EditMaterialButton.IsEnabled = false;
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
            _selectedMaterial = m;
            EditMaterialButton.IsEnabled = true;
        }

        private void UpdateAdminButtonsVisibility()
        {
            bool isAdmin = CurrentUser.Role == "Администратор";
            AddMaterialButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
            EditMaterialButton.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    public class MaterialViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Unit { get; set; }
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public decimal MinQuantity { get; set; }
    }
}