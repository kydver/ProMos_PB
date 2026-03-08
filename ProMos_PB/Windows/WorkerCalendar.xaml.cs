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

                    WorkDayInfo info = new WorkDayInfo();
                    info.ProjectId = pid;
                    info.ProjectName = (pid.HasValue) ? reader.GetString(2) : null;
                    info.ClientName = (pid.HasValue) ? reader.GetString(3) : null;
                    info.Description = (pid.HasValue && !reader.IsDBNull(4)) ? reader.GetString(4) : null;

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
                bool isToday = (date.Date == DateTime.Today.Date);

                Border card = CreateDayCard(date, hasShift, isToday);

                card.PreviewMouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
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
            Border card = new Border();
            card.Width = 80;
            card.Height = 80;
            card.Margin = new Thickness(4);
            card.CornerRadius = new CornerRadius(40);
            card.Background = Brushes.White;
            card.BorderBrush = Brushes.LightGray;
            card.BorderThickness = new Thickness(1);

            DropShadowEffect shadow = new DropShadowEffect();
            shadow.BlurRadius = 8;
            shadow.ShadowDepth = 2;
            shadow.Opacity = 0.15;
            shadow.Color = Colors.Black;
            card.Effect = shadow;

            Ellipse circle = new Ellipse();
            circle.Width = 64;
            circle.Height = 64;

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

            TextBlock text = new TextBlock();
            text.Text = date.Day.ToString();
            text.FontSize = 20;
            text.FontWeight = FontWeights.Bold;
            text.Foreground = hasShift ? Brushes.White : Brushes.Black;
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.VerticalAlignment = VerticalAlignment.Center;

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
                SelectProjectForDayWindow dlg = new SelectProjectForDayWindow(date);
                bool? result = dlg.ShowDialog();
                if (result.HasValue && result.Value)
                {
                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                    SendShiftNotification(date, true);
                }
            }
            else
            {
                if (date.Date <= DateTime.Today.Date)
                {
                    // Прошедший день — отчёт (заглушка)
                    MessageBox.Show("Открывается окно отчёта за день: " + date.ToShortDateString(),
                                    "Отчёт за день");

                    // Когда будет готово окно, замени на:
                     WorkerDailyReportWindow report = new WorkerDailyReportWindow(date);
                     report.ShowDialog();

                    LoadWorkDaysForCurrentMonth();
                    UpdateCalendar();
                }
                else
                {
                    ShowShiftInfoAndCancel(date);
                }
            }
        }

        private void ShowShiftInfoAndCancel(DateTime date)
        {
            if (!_workDays.ContainsKey(date)) return;
            WorkDayInfo info = _workDays[date];

            Window win = new Window();
            win.Title = "Информация о смене";
            win.Width = 420;
            win.Height = 320;
            win.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            win.Owner = this;
            win.ResizeMode = ResizeMode.NoResize;
            win.Background = (Brush)FindResource("Background");
            win.WindowStyle = WindowStyle.SingleBorderWindow;

            Grid grid = new Grid();
            grid.Margin = new Thickness(24);

            RowDefinition rd;
            rd = new RowDefinition(); rd.Height = GridLength.Auto; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition(); rd.Height = GridLength.Auto; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition(); rd.Height = GridLength.Auto; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition(); rd.Height = GridLength.Auto; grid.RowDefinitions.Add(rd);
            rd = new RowDefinition(); rd.Height = new GridLength(1, GridUnitType.Star); grid.RowDefinitions.Add(rd);
            rd = new RowDefinition(); rd.Height = GridLength.Auto; grid.RowDefinitions.Add(rd);

            TextBlock tbDate = new TextBlock();
            tbDate.Text = "Смена на " + date.ToString("dd MMMM yyyy");
            tbDate.FontSize = 18;
            tbDate.FontWeight = FontWeights.Bold;
            tbDate.Foreground = (Brush)FindResource("Primary");
            tbDate.Margin = new Thickness(0, 0, 0, 16);
            Grid.SetRow(tbDate, 0);
            grid.Children.Add(tbDate);

            TextBlock tbProject = new TextBlock();
            tbProject.Text = "Проект: " + ((info.ProjectName != null) ? info.ProjectName : "—");
            tbProject.FontSize = 14;
            tbProject.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(tbProject, 1);
            grid.Children.Add(tbProject);

            TextBlock tbClient = new TextBlock();
            tbClient.Text = "Клиент: " + ((info.ClientName != null) ? info.ClientName : "—");
            tbClient.FontSize = 14;
            tbClient.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(tbClient, 2);
            grid.Children.Add(tbClient);

            TextBlock tbDesc = new TextBlock();
            tbDesc.Text = "Описание:\n" + ((info.Description != null) ? info.Description : "Нет описания");
            tbDesc.FontSize = 13;
            tbDesc.TextWrapping = TextWrapping.Wrap;
            tbDesc.Margin = new Thickness(0, 0, 0, 24);
            Grid.SetRow(tbDesc, 3);
            grid.Children.Add(tbDesc);

            Button btnCancel = new Button();
            btnCancel.Content = "Отменить смену";
            btnCancel.Width = 180;
            btnCancel.Height = 44;
            btnCancel.Style = (Style)FindResource("ModernButton");
            btnCancel.Background = new SolidColorBrush(Color.FromRgb(216, 54, 54));
            btnCancel.Foreground = Brushes.White;

            btnCancel.Click += delegate (object s, RoutedEventArgs e)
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
                SQLiteCommand cmd = new SQLiteCommand(sql, conn);
                cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                cmd.Parameters.AddWithValue("@dt", date.ToString("yyyy-MM-dd"));
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось отменить смену:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed) conn.Close();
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

            string msg = "Рабочий " + CurrentUser.FullName + " " + action +
                         " смену на " + date.ToString("dd.MM.yyyy") +
                         " на проекте «" + projectName + "»";

            SQLiteConnection conn = null;
            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlAdmins = "SELECT Id FROM Users WHERE RoleId = (SELECT Id FROM Roles WHERE Name = 'Администратор')";
                SQLiteCommand cmdAdmins = new SQLiteCommand(sqlAdmins, conn);
                SQLiteDataReader reader = cmdAdmins.ExecuteReader();

                List<int> adminIds = new List<int>();
                while (reader.Read())
                {
                    adminIds.Add(reader.GetInt32(0));
                }
                reader.Close();

                foreach (int adminId in adminIds)
                {
                    string sqlInsert = @"
                        INSERT INTO Notifications (UserId, Message, Type, RelatedProjectId, IsRead)
                        VALUES (@uid, @msg, 'Смена', @pid, 0)";

                    SQLiteCommand cmd = new SQLiteCommand(sqlInsert, conn);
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
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось отправить уведомление администраторам:\n" + ex.Message,
                                "Предупреждение");
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != System.Data.ConnectionState.Closed) conn.Close();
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
        public int? ProjectId;
        public string ProjectName;
        public string ClientName;
        public string Description;
    }
}