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
        private readonly ExpenseViewModel _expense;
        private readonly bool _isEditMode;
        private readonly List<ExpenseProjectShort> _projects = new List<ExpenseProjectShort>();
        private readonly List<CategoryModel> _categories = new List<CategoryModel>();

        public EditExpenseWindow(ExpenseViewModel expense)
        {
            InitializeComponent();
            _expense = expense;
            _isEditMode = expense != null;

            Loaded += EditExpenseWindow_Loaded;
        }

        private void EditExpenseWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadData();

            if (_isEditMode)
            {
                Title = "Редактирование расхода";
                WindowTitle.Text = "Редактирование расхода";
                DeleteText.Visibility = Visibility.Visible;
                FillFields();
            }
            else
            {
                Title = "Добавление расхода";
                WindowTitle.Text = "Добавление расхода";
                DeleteText.Visibility = Visibility.Collapsed;
                DpExpenseDate.SelectedDate = DateTime.Today;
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

                    // Проекты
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
                    CmbCategory.ItemsSource = _categories;
                    CmbCategory.DisplayMemberPath = "Name";
                    CmbCategory.SelectedValuePath = "Id";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки данных: " + ex.Message);
            }
        }

        private void FillFields()
        {
            if (_expense == null) return;

            CmbProject.SelectedValue = _expense.ProjectId;
            CmbCategory.SelectedValue = _expense.CategoryId;
            TxtAmount.Text = _expense.Amount.ToString("N0");

            if (DateTime.TryParse(_expense.ExpenseDate, out DateTime date))
                DpExpenseDate.SelectedDate = date;

            TxtComment.Text = _expense.Comment;
        }

        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProject.SelectedValue == null) { ShowError("Выберите проект"); return; }
            if (CmbCategory.SelectedValue == null) { ShowError("Выберите категорию"); return; }
            if (!decimal.TryParse(TxtAmount.Text.Trim(), out decimal amount) || amount <= 0)
            {
                ShowError("Сумма должна быть положительным числом"); return;
            }
            if (!DpExpenseDate.SelectedDate.HasValue)
            {
                ShowError("Выберите дату расхода"); return;
            }

            DateTime selectedDate = DpExpenseDate.SelectedDate.Value.Date;
            if (selectedDate < new DateTime(2018, 4, 16))
            {
                ShowError("Дата не может быть раньше 16.04.2018"); return;
            }
            if (selectedDate > DateTime.Today)
            {
                ShowError("Дата не может быть в будущем"); return;
            }

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = _isEditMode ?
                        @"UPDATE Expenses SET ProjectId=@p, CategoryId=@c, Amount=@a, ExpenseDate=@d, Comment=@comm 
                          WHERE Id=@id" :
                        @"INSERT INTO Expenses (ProjectId, CategoryId, Amount, ExpenseDate, Comment, CreatedBy) 
                          VALUES (@p, @c, @a, @d, @comm, @createdBy)";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@p", CmbProject.SelectedValue);
                        cmd.Parameters.AddWithValue("@c", CmbCategory.SelectedValue);
                        cmd.Parameters.AddWithValue("@a", amount);
                        cmd.Parameters.AddWithValue("@d", selectedDate.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@comm", TxtComment.Text.Trim());

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _expense.Id);
                        else
                            cmd.Parameters.AddWithValue("@createdBy", CurrentUser.Id);

                        cmd.ExecuteNonQuery();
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
            var result = MessageBox.Show("Удалить расход?", "Подтверждение",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);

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

    // Модели (оставляем как было)
    public class ExpenseProjectShort
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name ?? "Без названия";
    }

    public class CategoryModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name ?? "Без названия";
    }
}