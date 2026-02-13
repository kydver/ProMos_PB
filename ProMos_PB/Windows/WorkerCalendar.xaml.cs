using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ProMos_PB.Windows
{
    public partial class WorkerCalendar : Window
    {
        private DateTime _currentMonth;
        private Dictionary<DateTime, int?> _workDays; // дата → ProjectId (null = просто смена)

        public WorkerCalendar()
        {
            InitializeComponent();
            _currentMonth = DateTime.Today;
            LoadWorkDaysForCurrentMonth();
            UpdateCalendar();
        }

        private void LoadWorkDaysForCurrentMonth()
        {
            _workDays = new Dictionary<DateTime, int?>();

            DateTime start = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
            DateTime end = start.AddMonths(1).AddDays(-1);

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT WorkDate, ProjectId 
                        FROM WorkCalendar 
                        WHERE UserId = @userId 
                          AND WorkDate >= @start 
                          AND WorkDate <= @end";

                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@userId", CurrentUser.Id);
                        cmd.Parameters.AddWithValue("@start", start.ToString("yyyy-MM-dd"));
                        cmd.Parameters.AddWithValue("@end", end.ToString("yyyy-MM-dd"));

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                DateTime date = DateTime.Parse(reader.GetString(0));
                                int? projectId = reader.IsDBNull(1) ? null : (int?)reader.GetInt32(1);
                                _workDays[date] = projectId;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки календаря:\n" + ex.Message);
            }
        }

        private void UpdateCalendar()
        {
            MonthYearLabel.Text = _currentMonth.ToString("MMMM yyyy", new System.Globalization.CultureInfo("ru-RU"));

            DaysGrid.Children.Clear();

            DateTime firstDay = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
            int daysInMonth = DateTime.DaysInMonth(_currentMonth.Year, _currentMonth.Month);
            int offset = ((int)firstDay.DayOfWeek + 6) % 7; // Пн = 0

            // Пустые ячейки
            for (int i = 0; i < offset; i++)
            {
                DaysGrid.Children.Add(new Border { Width = 80, Height = 80, Margin = new Thickness(4) });
            }

            // Дни месяца — маленькие кружки
            for (int day = 1; day <= daysInMonth; day++)
            {
                DateTime date = new DateTime(_currentMonth.Year, _currentMonth.Month, day);
                bool isWorked = _workDays.ContainsKey(date);
                bool isToday = date.Date == DateTime.Today.Date;

                // Внешняя карточка (фон + тень)
                var card = new Border
                {
                    Width = 80,
                    Height = 80,
                    Margin = new Thickness(4),
                    CornerRadius = new CornerRadius(40), // почти круг
                    Background = Brushes.White,
                    BorderBrush = Brushes.LightGray,
                    BorderThickness = new Thickness(1),
                    Effect = new DropShadowEffect
                    {
                        BlurRadius = 8,
                        ShadowDepth = 2,
                        Opacity = 0.15,
                        Color = Colors.Black
                    }
                };

                // Кружок внутри (цвет дня)
                var circle = new Ellipse
                {
                    Width = 64,
                    Height = 64,
                    Fill = isWorked ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83636")) : // Primary
                           isToday ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFE5E5")) : // очень светлый красный
                                      Brushes.White,
                    Stroke = isWorked || isToday ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83636")) : Brushes.Transparent,
                    StrokeThickness = 2
                };

                // Текст дня внутри кружка
                var txtDay = new TextBlock
                {
                    Text = day.ToString(),
                    FontSize = 20,
                    FontWeight = FontWeights.Bold,
                    Foreground = isWorked ? Brushes.White : Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                // Оборачиваем текст в Viewbox, чтобы он был по центру кружка
                var content = new Grid();
                content.Children.Add(circle);
                content.Children.Add(txtDay);

                card.Child = content;

                // Hover-эффект только для свободных дней
                if (!isWorked)
                {
                    card.MouseEnter += (s, e) =>
                    {
                        card.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5F5F5"));
                        circle.Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83636"));
                        circle.StrokeThickness = 2.5;
                    };

                    card.MouseLeave += (s, e) =>
                    {
                        card.Background = Brushes.White;
                        circle.Stroke = Brushes.Transparent;
                        circle.StrokeThickness = 0;
                    };
                }

                // Кнопка для кликабельности
                var btn = new Button
                {
                    Content = card,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(0),
                    Tag = date
                };

                btn.Click += DayButton_Click;
                DaysGrid.Children.Add(btn);
            }
        }
        private void DayButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn) || !(btn.Tag is DateTime selectedDate))
                return;

            if (_workDays.ContainsKey(selectedDate))
            {
                // Удаляем смену
                if (MessageBox.Show($"Снять смену на {selectedDate:dd.MM.yyyy}?",
                                    "Подтверждение",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    RemoveWorkDay(selectedDate);
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                }
            }
            else
            {
                // Выбор проекта
                var dlg = new SelectProjectForDayWindow(selectedDate);
                if (dlg.ShowDialog() == true)
                {
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                }
            }
        }

        private void RemoveWorkDay(DateTime date)
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = "DELETE FROM WorkCalendar WHERE UserId = @uid AND WorkDate = @dt";
                    using (var cmd = new SQLiteCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                        cmd.Parameters.AddWithValue("@dt", date.ToString("yyyy-MM-dd"));
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось удалить смену:\n" + ex.Message);
            }
        }

        private void PreviousMonth_Click(object sender, RoutedEventArgs e)
        {
            _currentMonth = _currentMonth.AddMonths(-1);
            LoadWorkDaysForCurrentMonth();
            UpdateCalendar();
        }

        private void NextMonth_Click(object sender, RoutedEventArgs e)
        {
            _currentMonth = _currentMonth.AddMonths(1);
            LoadWorkDaysForCurrentMonth();
            UpdateCalendar();
        }
    }
}