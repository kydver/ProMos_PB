using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Input;

namespace ProMos_PB.Windows
{
    public partial class EditIncomeWindow : Window
    {
        private readonly IncomeModel _income;
        private readonly bool _isEditMode;
        private readonly List<IncomeProjectShort1> _projects = new List<IncomeProjectShort1>();

        public EditIncomeWindow(IncomeModel income)
        {
            InitializeComponent();
            _income = income;
            _isEditMode = income != null;

            Loaded += EditIncomeWindow_Loaded;
        }

        private void EditIncomeWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadProjects();

            if (_isEditMode)
            {
                Title = "Редактирование дохода";
                WindowTitle.Text = "Редактирование дохода";     // ← Добавлено
                DeleteText.Visibility = Visibility.Visible;
                FillFields();
            }
            else
            {
                Title = "Добавление дохода";
                WindowTitle.Text = "Добавление дохода";         // ← Добавлено
                DeleteText.Visibility = Visibility.Collapsed;
                DpIncomeDate.SelectedDate = DateTime.Today;
            }

            UpdateHeaderSafe();
        }

        private void LoadProjects()
        {
            try
            {
                _projects.Clear();
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            _projects.Add(new IncomeProjectShort1
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.IsDBNull(1) ? "Без названия" : reader.GetString(1)
                            });
                        }
                    }
                }

                CmbProject.ItemsSource = _projects;
                CmbProject.DisplayMemberPath = "Name";
                CmbProject.SelectedValuePath = "Id";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов: " + ex.Message);
            }
        }

        private void FillFields()
        {
            if (_income == null) return;

            if (_income.ProjectId > 0)
                CmbProject.SelectedValue = _income.ProjectId;

            TxtAmount.Text = _income.Amount.ToString("N0");

            if (DateTime.TryParse(_income.IncomeDate, out DateTime date))
                DpIncomeDate.SelectedDate = date;

            TxtComment.Text = _income.Comment;
        }

        // ==================== КНОПКА НАЗАД ====================
        private void BtnBack_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProject.SelectedValue == null)
            {
                ShowError("Выберите проект");
                return;
            }
            if (!decimal.TryParse(TxtAmount.Text.Trim(), out decimal amount) || amount <= 0)
            {
                ShowError("Сумма должна быть положительным числом");
                return;
            }
            if (!DpIncomeDate.SelectedDate.HasValue)
            {
                ShowError("Выберите дату поступления");
                return;
            }

            DateTime selectedDate = DpIncomeDate.SelectedDate.Value.Date;

            if (selectedDate < new DateTime(2018, 4, 16))
            {
                ShowError("Дата не может быть раньше 16.04.2018 (дата основания компании)");
                return;
            }
            if (selectedDate > DateTime.Today)
            {
                ShowError("Дата не может быть в будущем");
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
                            UPDATE Incomes SET
                                ProjectId = @projectId,
                                Amount = @amount,
                                IncomeDate = @date,
                                Comment = @comment
                            WHERE Id = @id";
                    }
                    else
                    {
                        sql = @"
                            INSERT INTO Incomes (ProjectId, Amount, IncomeDate, Comment, CreatedBy)
                            VALUES (@projectId, @amount, @date, @comment, @createdBy)";
                    }

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@projectId", CmbProject.SelectedValue);
                        cmd.Parameters.AddWithValue("@amount", amount);
                        cmd.Parameters.AddWithValue("@date", selectedDate.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@comment", TxtComment.Text.Trim());

                        if (_isEditMode)
                            cmd.Parameters.AddWithValue("@id", _income.Id);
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
            var result = MessageBox.Show("Вы уверены, что хотите удалить доход? Это действие нельзя отменить.",
                "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    using (var conn = new SQLiteConnection(Database.ConnectionString))
                    {
                        conn.Open();
                        using (var cmd = new SQLiteCommand("DELETE FROM Incomes WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", _income.Id);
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

    public class IncomeProjectShort1
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public override string ToString() => Name ?? "Без названия";
    }
}