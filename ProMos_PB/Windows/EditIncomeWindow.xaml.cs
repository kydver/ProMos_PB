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
        private IncomeModel _income;
        private bool _isEditMode;
        private List<IncomeProjectShort1> _projects = new List<IncomeProjectShort1>();

        public EditIncomeWindow(IncomeModel income)
        {
            InitializeComponent();
            _income = income;
            _isEditMode = income != null;

            LoadProjects();

            if (_isEditMode)
            {
                Title = "Редактирование дохода";
                DataContext = new { WindowTitle = "Редактирование дохода", DeleteButtonVisibility = Visibility.Visible };
                FillFields();
            }
            else
            {
                Title = "Добавление дохода";
                DataContext = new { WindowTitle = "Добавление дохода", DeleteButtonVisibility = Visibility.Collapsed };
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

                // Один раз присваиваем ItemsSource — без null и без Refresh
                CmbProject.ItemsSource = _projects;
                CmbProject.DisplayMemberPath = "Name";
                CmbProject.SelectedValuePath = "Id";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проектов: " + ex.Message);
                Close();
            }
        }

        private void FillFields()
        {
            if (_income == null) return;

            // Выбор проекта по Id — безопасно
            if (_income.ProjectId > 0)
            {
                CmbProject.SelectedValue = _income.ProjectId;
            }

            TxtAmount.Text = _income.Amount.ToString("N0");

            if (DateTime.TryParse(_income.IncomeDate, out DateTime date))
            {
                DpIncomeDate.SelectedDate = date;
            }

            TxtComment.Text = _income.Comment;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (CmbProject.SelectedValue == null)
            {
                ShowError("Выберите проект");
                return;
            }

            if (!decimal.TryParse(TxtAmount.Text, out decimal amount) || amount <= 0)
            {
                ShowError("Сумма должна быть положительным числом");
                return;
            }

            if (!DpIncomeDate.SelectedDate.HasValue)
            {
                ShowError("Выберите дату поступления");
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
                        cmd.Parameters.AddWithValue("@date", DpIncomeDate.SelectedDate.Value.ToString("yyyy-MM-dd"));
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
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }

    // Переименованная модель специально для этого окна — без конфликтов
    public class IncomeProjectShort1
    {
        public int Id { get; set; }
        public string Name { get; set; }

        // Это гарантирует, что в ComboBox будет название, даже если DisplayMemberPath слетит
        public override string ToString() => Name ?? "Без названия";
    }
}