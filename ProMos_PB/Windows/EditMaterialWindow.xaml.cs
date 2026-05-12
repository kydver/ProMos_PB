using ProMos_PB.Pages;
using System;
using System.Data.SQLite;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditMaterialWindow : Window
    {
        private readonly MaterialViewModel _material;
        private readonly bool _isEditMode;

        public EditMaterialWindow(MaterialViewModel material)
        {
            InitializeComponent();
            _material = material;
            _isEditMode = material != null;

            // Валидация числовых полей
            TxtPrice.PreviewTextInput += NumberValidation;
            TxtQuantity.PreviewTextInput += NumberValidation;
            TxtMinQuantity.PreviewTextInput += NumberValidation;

            Loaded += EditMaterialWindow_Loaded;
        }

        private void EditMaterialWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_isEditMode)
            {
                Title = "Редактирование материала";
                WindowTitle.Text = "Редактирование материала";
                DeleteText.Visibility = Visibility.Visible;
                FillFields();
            }
            else
            {
                Title = "Добавление материала";
                WindowTitle.Text = "Добавление материала";
                DeleteText.Visibility = Visibility.Collapsed;
            }

            UpdateHeaderSafe();
        }

        private void NumberValidation(object sender, TextCompositionEventArgs e)
        {
            var textBox = sender as TextBox;
            string newText = textBox.Text.Insert(textBox.SelectionStart, e.Text);
            e.Handled = !IsValidDecimal(newText);
        }

        private bool IsValidDecimal(string text)
        {
            return decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out _) ||
                   string.IsNullOrEmpty(text);
        }

        private void FillFields()
        {
            if (_material == null) return;

            TxtName.Text = _material.Name;
            TxtUnit.Text = _material.Unit;
            TxtPrice.Text = _material.Price.ToString("N2", CultureInfo.InvariantCulture);
            TxtQuantity.Text = _material.Quantity.ToString("N2", CultureInfo.InvariantCulture);
            TxtMinQuantity.Text = _material.MinQuantity.ToString("N2", CultureInfo.InvariantCulture);
        }

        // ==================== КНОПКА НАЗАД ====================
        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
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
            if (!decimal.TryParse(TxtPrice.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal price) || price < 0)
            {
                ShowError("Цена должна быть положительным числом");
                return;
            }
            if (!decimal.TryParse(TxtQuantity.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal quantity) || quantity < 0)
            {
                ShowError("Количество на складе должно быть положительным");
                return;
            }
            if (!decimal.TryParse(TxtMinQuantity.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal minQuantity) || minQuantity < 0)
            {
                ShowError("Минимальное количество должно быть положительным");
                return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var transaction = conn.BeginTransaction())
                    {
                        int materialId;
                        if (_isEditMode)
                        {
                            materialId = _material.Id;
                            string sqlUpdateMaterial =
                                "UPDATE Materials SET Name = @name, Unit = @unit, Price = @price WHERE Id = @id";
                            using (var cmd = new SQLiteCommand(sqlUpdateMaterial, conn))
                            {
                                cmd.Parameters.AddWithValue("@name", TxtName.Text.Trim());
                                cmd.Parameters.AddWithValue("@unit", TxtUnit.Text.Trim());
                                cmd.Parameters.AddWithValue("@price", price);
                                cmd.Parameters.AddWithValue("@id", materialId);
                                cmd.ExecuteNonQuery();
                            }
                        }
                        else
                        {
                            string sqlInsertMaterial =
                                "INSERT INTO Materials (Name, Unit, Price) VALUES (@name, @unit, @price); SELECT last_insert_rowid();";
                            using (var cmd = new SQLiteCommand(sqlInsertMaterial, conn))
                            {
                                cmd.Parameters.AddWithValue("@name", TxtName.Text.Trim());
                                cmd.Parameters.AddWithValue("@unit", TxtUnit.Text.Trim());
                                cmd.Parameters.AddWithValue("@price", price);
                                materialId = Convert.ToInt32(cmd.ExecuteScalar());
                            }
                        }

                        // Обновление/создание остатка
                        long stockCount = 0;
                        using (var cmdCheck = new SQLiteCommand("SELECT COUNT(*) FROM MaterialStocks WHERE MaterialId = @id", conn))
                        {
                            cmdCheck.Parameters.AddWithValue("@id", materialId);
                            stockCount = (long)cmdCheck.ExecuteScalar();
                        }

                        string sqlStock = stockCount > 0 ?
                            "UPDATE MaterialStocks SET Quantity = @quantity, MinQuantity = @minQuantity WHERE MaterialId = @id" :
                            "INSERT INTO MaterialStocks (MaterialId, Quantity, MinQuantity) VALUES (@id, @quantity, @minQuantity)";

                        using (var cmdStock = new SQLiteCommand(sqlStock, conn))
                        {
                            cmdStock.Parameters.AddWithValue("@id", materialId);
                            cmdStock.Parameters.AddWithValue("@quantity", quantity);
                            cmdStock.Parameters.AddWithValue("@minQuantity", minQuantity);
                            cmdStock.ExecuteNonQuery();
                        }

                        // Уведомление администраторам при низком остатке
                        if (quantity <= minQuantity)
                        {
                            string materialName = TxtName.Text.Trim();
                            string unit = TxtUnit.Text.Trim();
                            string message = $"Материал '{materialName}' на складе в критическом остатке: {quantity:N2} {unit} (минимум: {minQuantity:N2})";
                            string type = "Срочно";

                            using (var adminCmd = new SQLiteCommand(
                                "SELECT u.Id FROM Users u JOIN Roles r ON u.RoleId = r.Id WHERE r.Name = 'Администратор'", conn))
                            using (var adminReader = adminCmd.ExecuteReader())
                            {
                                while (adminReader.Read())
                                {
                                    NotificationService.AddNotification(adminReader.GetInt32(0), message, type, null);
                                }
                            }
                        }

                        transaction.Commit();
                    }
                }

                DialogResult = true;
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
                    DialogResult = true;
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
            try
            {
                if (HeaderFrame?.Content is HeaderPage header)
                    header.UpdateUserInfo();
            }
            catch { }
        }
    }
}