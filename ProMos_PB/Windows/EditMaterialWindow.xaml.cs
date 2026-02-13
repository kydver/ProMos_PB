using ProMos_PB.Pages;
using System;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditMaterialWindow : Window
    {
        private MaterialViewModel _material;
        private bool _isEditMode;

        public EditMaterialWindow(MaterialViewModel material)
        {
            InitializeComponent();
            _material = material;
            _isEditMode = material != null;
            if (_isEditMode)
            {
                Title = "Редактирование материала";
                DataContext = new { WindowTitle = "Редактирование материала", DeleteButtonVisibility = Visibility.Visible };
                FillFields();
            }
            else
            {
                Title = "Добавление материала";
                DataContext = new { WindowTitle = "Добавление материала", DeleteButtonVisibility = Visibility.Collapsed };
            }
            UpdateHeaderSafe();
        }

        private void FillFields()
        {
            TxtName.Text = _material.Name;
            TxtUnit.Text = _material.Unit;
            TxtPrice.Text = _material.Price.ToString("N2");
            TxtQuantity.Text = _material.Quantity.ToString("N2");
            TxtMinQuantity.Text = _material.MinQuantity.ToString("N2");
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                ShowError("Название материала обязательно");
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtUnit.Text))
            {
                ShowError("Единица измерения обязательна");
                return;
            }
            if (!decimal.TryParse(TxtPrice.Text, out decimal price) || price < 0)
            {
                ShowError("Цена должна быть положительным числом");
                return;
            }
            if (!decimal.TryParse(TxtQuantity.Text, out decimal quantity) || quantity < 0)
            {
                ShowError("Количество на складе должно быть положительным");
                return;
            }
            if (!decimal.TryParse(TxtMinQuantity.Text, out decimal minQuantity) || minQuantity < 0)
            {
                ShowError("Минимальное количество должно быть положительным");
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql;
                    if (_isEditMode)
                    {
                        sql = @"
                            UPDATE Materials SET
                                Name = @name,
                                Unit = @unit,
                                Price = @price
                            WHERE Id = @id;
                            UPDATE MaterialStocks SET
                                Quantity = @quantity,
                                MinQuantity = @minQuantity
                            WHERE MaterialId = @id";
                    }
                    else
                    {
                        sql = @"
                            INSERT INTO Materials (Name, Unit, Price)
                            VALUES (@name, @unit, @price);
                            INSERT INTO MaterialStocks (MaterialId, Quantity, MinQuantity)
                            VALUES (last_insert_rowid(), @quantity, @minQuantity)";
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@name", TxtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@unit", TxtUnit.Text.Trim());
                        cmd.Parameters.AddWithValue("@price", price);
                        cmd.Parameters.AddWithValue("@quantity", quantity);
                        cmd.Parameters.AddWithValue("@minQuantity", minQuantity);

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _material.Id);

                        cmd.ExecuteNonQuery();
                    }
                }
                Close();
            }
            catch (Exception ex)
            {
                ShowError("Ошибка сохранения: " + ex.Message);
            }
        }

        private void Delete_Click(object sender, MouseButtonEventArgs e)
        {
            var result = MessageBox.Show("Вы уверены, что хотите удалить материал? Это действие нельзя отменить.",
                "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    using (var conn = new SQLiteConnection(Database.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("DELETE FROM Materials WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _material.Id);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка удаления: " + ex.Message);
                }
            }
        }

        private void ShowError(string message)
        {
            StatusText.Text = message;
            StatusText.Visibility = Visibility.Visible;
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }
}