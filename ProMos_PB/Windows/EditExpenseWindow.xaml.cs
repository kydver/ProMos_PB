using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditExpenseWindow : Window
    {
        private ExpenseViewModel _expense;
        private bool _isEditMode;
        private List<ExpenseProjectShort> _projects = new List<ExpenseProjectShort>(); // ← переименовал, чтобы не конфликтовал
        private List<CategoryModel> _categories = new List<CategoryModel>();

        public EditExpenseWindow(ExpenseViewModel expense)
        {
            InitializeComponent();
            _expense = expense;
            _isEditMode = expense != null;
            LoadData();
            if (_isEditMode)
            {
                Title = "Редактирование расхода";
                DataContext = new { WindowTitle = "Редактирование расхода", DeleteButtonVisibility = Visibility.Visible };
                FillFields();
            }
            else
            {
                Title = "Добавление расхода";
                DataContext = new { WindowTitle = "Добавление расхода", DeleteButtonVisibility = Visibility.Collapsed };
            }
            UpdateHeaderSafe();
        }

        private void LoadData()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    // Проекты — загружаем и сразу присваиваем
                    _projects.Clear();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            _projects.Add(new ExpenseProjectShort
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.IsDBNull(1) ? "Без названия" : reader.GetString(1)
                            });
                        }
                    }

                    // Принудительное обновление ComboBox проектов
                    CmbProject.ItemsSource = null;
                    CmbProject.ItemsSource = _projects;
                    CmbProject.DisplayMemberPath = "Name";
                    CmbProject.SelectedValuePath = "Id";

                    // Категории
                    _categories.Clear();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM ExpenseCategories ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            _categories.Add(new CategoryModel
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.IsDBNull(1) ? "Без названия" : reader.GetString(1)
                            });
                        }
                    }

                    // Принудительное обновление ComboBox категорий
                    CmbCategory.ItemsSource = null;
                    CmbCategory.ItemsSource = _categories;
                    CmbCategory.DisplayMemberPath = "Name";
                    CmbCategory.SelectedValuePath = "Id";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных: " + ex.Message);
                Close();
            }
        }

        private void FillFields()
        {
            if (_expense == null) return;

            CmbProject.SelectedValue = _expense.ProjectId;
            CmbCategory.SelectedValue = _expense.CategoryId;
            TxtAmount.Text = _expense.Amount.ToString("N0");

            if (DateTime.TryParse(_expense.ExpenseDate, out DateTime expenseDate))
            {
                DpExpenseDate.SelectedDate = expenseDate;
            }

            TxtComment.Text = _expense.Comment;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProject.SelectedValue == null)
            {
                ShowError("Выберите проект");
                return;
            }
            if (CmbCategory.SelectedValue == null)
            {
                ShowError("Выберите категорию");
                return;
            }
            if (!decimal.TryParse(TxtAmount.Text, out decimal amount) || amount <= 0)
            {
                ShowError("Сумма должна быть положительным числом");
                return;
            }
            if (!DpExpenseDate.SelectedDate.HasValue)
            {
                ShowError("Выберите дату расхода");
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
                            UPDATE Expenses SET
                                ProjectId = @projectId,
                                CategoryId = @categoryId,
                                Amount = @amount,
                                ExpenseDate = @date,
                                Comment = @comment
                            WHERE Id = @id";
                    }
                    else
                    {
                        sql = @"
                            INSERT INTO Expenses (ProjectId, CategoryId, Amount, ExpenseDate, Comment, CreatedBy)
                            VALUES (@projectId, @categoryId, @amount, @date, @comment, @createdBy)";
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@projectId", CmbProject.SelectedValue);
                        cmd.Parameters.AddWithValue("@categoryId", CmbCategory.SelectedValue);
                        cmd.Parameters.AddWithValue("@amount", amount);
                        cmd.Parameters.AddWithValue("@date", DpExpenseDate.SelectedDate.Value.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@comment", TxtComment.Text.Trim());
                        cmd.Parameters.AddWithValue("@createdBy", CurrentUser.Id);

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _expense.Id);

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
            var result = MessageBox.Show("Вы уверены, что хотите удалить расход? Это действие нельзя отменить.",
                "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    using (var conn = new SQLiteConnection(Database.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("DELETE FROM Expenses WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _expense.Id);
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

    // Переименованная модель проектов — чтобы не конфликтовала с другими окнами
    public class ExpenseProjectShort
    {
        public int Id { get; set; }
        public string Name { get; set; }

        // Это гарантирует нормальное отображение в ComboBox
        public override string ToString() => Name ?? "Без названия";
    }

    public class CategoryModel
    {
        public int Id { get; set; }
        public string Name { get; set; }

        public override string ToString() => Name ?? "Без названия";
    }
}