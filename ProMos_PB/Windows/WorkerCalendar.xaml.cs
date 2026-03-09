using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ProMos_PB.Windows
{
    public partial class WorkerCalendar : Window
    {
        private DateTime _currentMonth;
        private Dictionary<DateTime, WorkDayInfo> _workDays;

        public WorkerCalendar()
        {
            InitializeComponent();
            _currentMonth = DateTime.Today;
            _workDays = new Dictionary<DateTime, WorkDayInfo>();
            LoadWorkDaysForCurrentMonth();
            UpdateCalendar();
        }

        private void LoadWorkDaysForCurrentMonth()
        {
            _workDays.Clear();
            DateTime start = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
            DateTime end = start.AddMonths(1).AddDays(-1);

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
                    SELECT wc.WorkDate, wc.ProjectId, p.Name, c.FIO, p.Description
                    FROM WorkCalendar wc
                    LEFT JOIN Projects p ON wc.ProjectId = p.Id
                    LEFT JOIN Clients c ON p.ClientId = c.Id
                    WHERE wc.UserId = @uid
                      AND wc.WorkDate >= @start
                      AND wc.WorkDate <= @end";

                SQLiteCommand cmd = new SQLiteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                cmd.Parameters.AddWithValue("@start", start.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@end", end.ToString("yyyy-MM-dd"));

                SQLiteDataReader reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    DateTime date = DateTime.Parse(reader.GetString(0));
                    int? pid = null;
                    if (!reader.IsDBNull(1))
                    {
                        pid = reader.GetInt32(1);
                    }

                    WorkDayInfo info = new WorkDayInfo
                    {
                        ProjectId = pid,
                        ProjectName = pid.HasValue ? reader.GetString(2) : null,
                        ClientName = pid.HasValue ? reader.GetString(3) : null,
                        Description = pid.HasValue && !reader.IsDBNull(4) ? reader.GetString(4) : null
                    };

                    _workDays.Add(date, info);
                }
                reader.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки календаря:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed)
                        conn.Close();
                    conn.Dispose();
                }
            }
        }

        private void UpdateCalendar()
        {
            MonthYearLabel.Text = _currentMonth.ToString("MMMM yyyy", new System.Globalization.CultureInfo("ru-RU"));
            DaysGrid.Children.Clear();

            DateTime first = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
            int days = DateTime.DaysInMonth(_currentMonth.Year, _currentMonth.Month);
            int offset = (((int)first.DayOfWeek + 6) % 7);

            for (int i = 0; i < offset; i++)
            {
                DaysGrid.Children.Add(new Border { Width = 80, Height = 80, Margin = new Thickness(4) });
            }

            for (int d = 1; d <= days; d++)
            {
                DateTime date = new DateTime(_currentMonth.Year, _currentMonth.Month, d);
                bool hasShift = _workDays.ContainsKey(date);
                bool isToday = date.Date == DateTime.Today.Date;

                Border card = CreateDayCard(date, hasShift, isToday);

                card.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount == 2)
                    {
                        e.Handled = true;
                        OnDayDoubleClick(date, hasShift);
                    }
                };

                DaysGrid.Children.Add(card);
            }
        }

        private Border CreateDayCard(DateTime date, bool hasShift, bool isToday)
        {
            Border card = new Border
            {
                Width = 80,
                Height = 80,
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(40),
                Background = Brushes.White,
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1)
            };

            DropShadowEffect shadow = new DropShadowEffect
            {
                BlurRadius = 8,
                ShadowDepth = 2,
                Opacity = 0.15,
                Color = Colors.Black
            };
            card.Effect = shadow;

            Ellipse circle = new Ellipse
            {
                Width = 64,
                Height = 64
            };

            if (hasShift)
            {
                circle.Fill = new SolidColorBrush(Color.FromRgb(216, 54, 54));
                circle.Stroke = new SolidColorBrush(Color.FromRgb(216, 54, 54));
                circle.StrokeThickness = 2;
            }
            else if (isToday)
            {
                circle.Fill = new SolidColorBrush(Color.FromRgb(255, 229, 229));
                circle.Stroke = new SolidColorBrush(Color.FromRgb(216, 54, 54));
                circle.StrokeThickness = 2;
            }
            else
            {
                circle.Fill = Brushes.White;
                circle.Stroke = Brushes.Transparent;
                circle.StrokeThickness = 0;
            }

            TextBlock text = new TextBlock
            {
                Text = date.Day.ToString(),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = hasShift ? Brushes.White : Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Grid g = new Grid();
            g.Children.Add(circle);
            g.Children.Add(text);
            card.Child = g;

            if (hasShift)
            {
                card.ToolTip = "Смена на " + date.ToString("dd.MM.yyyy") + "\nДвойной клик для действий";
            }

            return card;
        }

        private void OnDayDoubleClick(DateTime date, bool hasShift)
        {
            if (!hasShift)
            {
                // Свободный день → выбор проекта (только свои)
                SelectProjectForDayWindow dlg = new SelectProjectForDayWindow(date);
                bool? result = dlg.ShowDialog();
                if (result == true)
                {
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                    SendShiftNotification(date, true);
                }
            }
            else
            {
                // Есть смена
                if (date.Date <= DateTime.Today.Date)
                {
                    // Сегодня или прошлое → отчёт за день
                    WorkerDailyReportWindow report = new WorkerDailyReportWindow(date);
                    report.ShowDialog();

                    // После отчёта обновляем календарь
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                }
                else
                {
                    // Будущее → подробности проекта + возможность отмены смены
                    ProjectDetailsWindow details = new ProjectDetailsWindow(_workDays[date].ProjectId.Value, date);
                    details.ShowDialog();

                    // После закрытия обновляем календарь (на случай отмены смены)
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                }
            }
        }

        private void ShowShiftInfoAndCancel(DateTime date)
        {
            if (!_workDays.ContainsKey(date)) return;
            WorkDayInfo info = _workDays[date];

            Window win = new Window
            {
                Title = "Информация о смене",
                Width = 420,
                Height = 320,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = FindResource("Background") as Brush,
                WindowStyle = WindowStyle.SingleBorderWindow
            };

            Grid grid = new Grid { Margin = new Thickness(24) };

            RowDefinition rd;
            rd = new RowDefinition { Height = GridLength.Auto }; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition { Height = GridLength.Auto }; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition { Height = GridLength.Auto }; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition { Height = GridLength.Auto }; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition { Height = GridLength.Auto }; grid.RowDefinitions.Add(rd);

            TextBlock tbDate = new TextBlock
            {
                Text = "Смена на " + date.ToString("dd MMMM yyyy"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = FindResource("Primary") as Brush,
                Margin = new Thickness(0, 0, 0, 16)
            };
            Grid.SetRow(tbDate, 0);
            grid.Children.Add(tbDate);

            TextBlock tbProject = new TextBlock
            {
                Text = "Проект: " + (info.ProjectName ?? "—"),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(tbProject, 1);
            grid.Children.Add(tbProject);

            TextBlock tbClient = new TextBlock
            {
                Text = "Клиент: " + (info.ClientName ?? "—"),
                FontSize = 14,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(tbClient, 2);
            grid.Children.Add(tbClient);

            TextBlock tbDesc = new TextBlock
            {
                Text = "Описание:\n" + (info.Description ?? "Нет описания"),
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 24)
            };
            Grid.SetRow(tbDesc, 3);
            grid.Children.Add(tbDesc);

            Button btnCancel = new Button
            {
                Content = "Отменить смену",
                Width = 180,
                Height = 44,
                Style = FindResource("ModernButton") as Style,
                Background = new SolidColorBrush(Color.FromRgb(216, 54, 54)),
                Foreground = Brushes.White
            };

            btnCancel.Click += (s, ev) =>
            {
                MessageBoxResult result = MessageBox.Show(
                    "Отменить смену на " + date.ToString("dd.MM.yyyy") + "?\nЭто действие нельзя отменить.",
                    "Подтверждение отмены",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    CancelShift(date);
                    win.Close();
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                    SendShiftNotification(date, false);
                }
            };

            Grid.SetRow(btnCancel, 5);
            grid.Children.Add(btnCancel);

            win.Content = grid;
            win.ShowDialog();
        }

        private void CancelShift(DateTime date)
        {
            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = "DELETE FROM WorkCalendar WHERE UserId = @uid AND WorkDate = @dt";
                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                    cmd.Parameters.AddWithValue("@dt", date.ToString("yyyy-MM-dd"));
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось отменить смену:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed)
                        conn.Close();
                    conn.Dispose();
                }
            }
        }

        private void SendShiftNotification(DateTime date, bool isAssign)
        {
            string action = isAssign ? "назначил" : "отменил";
            string projectName = "без проекта";
            if (_workDays.ContainsKey(date) && _workDays[date].ProjectName != null)
            {
                projectName = _workDays[date].ProjectName;
            }

            string msg = $"Рабочий {CurrentUser.FullName} {action} смену на {date:dd.MM.yyyy} на проекте «{projectName}»";

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlAdmins = "SELECT Id FROM Users WHERE RoleId = (SELECT Id FROM Roles WHERE Name = 'Администратор')";
                using (SQLiteCommand cmdAdmins = new SQLiteCommand(sqlAdmins, conn))
                using (SQLiteDataReader reader = cmdAdmins.ExecuteReader())
                {
                    List<int> adminIds = new List<int>();
                    while (reader.Read())
                    {
                        adminIds.Add(reader.GetInt32(0));
                    }

                    foreach (int adminId in adminIds)
                    {
                        string sqlInsert = @"
                            INSERT INTO Notifications (UserId, Message, Type, RelatedProjectId, IsRead)
                            VALUES (@uid, @msg, 'Смена', @pid, 0)";

                        using (SQLiteCommand cmd = new SQLiteCommand(sqlInsert, conn))
                        {
                            cmd.Parameters.AddWithValue("@uid", adminId);
                            cmd.Parameters.AddWithValue("@msg", msg);
                            object pidValue = DBNull.Value;
                            if (_workDays.ContainsKey(date) && _workDays[date].ProjectId.HasValue)
                            {
                                pidValue = _workDays[date].ProjectId.Value;
                            }
                            cmd.Parameters.AddWithValue("@pid", pidValue);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось отправить уведомление администраторам:\n" + ex.Message, "Предупреждение");
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed)
                        conn.Close();
                    conn.Dispose();
                }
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

    public class WorkDayInfo
    {
        public int? ProjectId { get; set; }
        public string ProjectName { get; set; }
        public string ClientName { get; set; }
        public string Description { get; set; }
    }
}