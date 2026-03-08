using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ProMos_PB.Windows
{
    public partial class StatisticsWindow : Window
    {
        private int? _selectedProjectId = null;
        private DateTime? _startDate = null;
        private DateTime? _endDate = null;
        private List<(string Month, decimal Amount)> _monthlyData = new List<(string, decimal)>();
        private List<(string Category, decimal Amount)> _categoryData = new List<(string, decimal)>();
        private class ProjectItem
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public override string ToString() => Name ?? "Без имени";
        }
        public StatisticsWindow()
        {
            InitializeComponent();
            Loaded += StatisticsWindow_Loaded;
            SizeChanged += (s, e) => DrawCharts();
            LoadProjectsFilter();
            CmbPeriodFilter.SelectedIndex = 0;
            UpdatePeriod();
            LoadStatistics();
            UpdateHeaderSafe();
        }
        private void StatisticsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            DrawCharts();
        }
        private void LoadProjectsFilter()
        {
            try
            {
                var projects = new List<ProjectItem>
                {
                    new ProjectItem { Id = 0, Name = "Все проекты" }
                };
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            projects.Add(new ProjectItem
                            {
                                Id = reader.GetInt32(0),
                                Name = reader.IsDBNull(1) ? "Без названия" : reader.GetString(1)
                            });
                        }
                    }
                }
                CmbProjectFilter.ItemsSource = projects;
                CmbProjectFilter.DisplayMemberPath = "Name";
                CmbProjectFilter.SelectedValuePath = "Id";
                CmbProjectFilter.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки списка проектов:\n" + ex.Message);
            }
        }
        private void LoadStatistics()
        {
            _monthlyData.Clear();
            _categoryData.Clear();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string whereProject = _selectedProjectId.HasValue ? " AND p.Id = @pid" : "";
                    string whereDate = "";
                    var dateParams = new List<SQLiteParameter>();
                    if (_startDate.HasValue && _endDate.HasValue)
                    {
                        whereDate = " AND e.ExpenseDate >= @start AND e.ExpenseDate <= @end";
                        dateParams.Add(new SQLiteParameter("@start", _startDate.Value.ToString("yyyy-MM-dd")));
                        dateParams.Add(new SQLiteParameter("@end", _endDate.Value.ToString("yyyy-MM-dd")));
                    }
                    // Общие показатели
                    string sqlTotals = @"
                        SELECT
                            COUNT(DISTINCT p.Id) AS TotalProjects,
                            SUM(CASE WHEN ps.Name = 'В работе' THEN 1 ELSE 0 END) AS InWork,
                            COALESCE(SUM(p.PlannedBudget), 0) AS TotalPlanned,
                            COALESCE((SELECT SUM(e.Amount) FROM Expenses e JOIN Projects pp ON e.ProjectId = pp.Id WHERE 1=1" + whereProject.Replace("p.", "pp.") + whereDate + @"), 0) AS TotalActual
                        FROM Projects p
                        LEFT JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                        WHERE 1=1" + whereProject;
                    using (var cmd = new SQLiteCommand(sqlTotals, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@pid", _selectedProjectId.Value);
                        foreach (var p in dateParams) cmd.Parameters.Add(p);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                TxtTotalProjects.Text = reader.GetInt32(0).ToString();
                                TxtInWork.Text = reader.GetInt32(1).ToString();
                                TxtTotalPlanned.Text = $"{reader.GetDecimal(2):N0} ₽";
                                TxtTotalActual.Text = $"{reader.GetDecimal(3):N0} ₽";
                            }
                        }
                    }
                    // Расходы по месяцам
                    string sqlMonthly = @"
                        SELECT strftime('%Y-%m', e.ExpenseDate) AS Month,
                               COALESCE(SUM(e.Amount), 0) AS Total
                        FROM Expenses e
                        JOIN Projects p ON e.ProjectId = p.Id
                        WHERE 1=1" + whereProject + whereDate + @"
                        GROUP BY Month
                        ORDER BY Month";
                    using (var cmd = new SQLiteCommand(sqlMonthly, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@pid", _selectedProjectId.Value);
                        foreach (var p in dateParams) cmd.Parameters.Add(p);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string m = reader.IsDBNull(0) ? "" : reader.GetString(0);
                                decimal a = reader.IsDBNull(1) ? 0m : reader.GetDecimal(1);
                                _monthlyData.Add((m, a));
                            }
                        }
                    }
                    // Распределение по категориям
                    string sqlCategories = @"
                        SELECT ec.Name AS Category,
                               COALESCE(SUM(e.Amount), 0) AS Total
                        FROM Expenses e
                        JOIN ExpenseCategories ec ON e.CategoryId = ec.Id
                        JOIN Projects p ON e.ProjectId = p.Id
                        WHERE 1=1" + whereProject + whereDate + @"
                        GROUP BY ec.Name
                        ORDER BY Total DESC";
                    using (var cmd = new SQLiteCommand(sqlCategories, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@pid", _selectedProjectId.Value);
                        foreach (var p in dateParams) cmd.Parameters.Add(p);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                string cat = reader.IsDBNull(0) ? "Без категории" : reader.GetString(0);
                                decimal amt = reader.IsDBNull(1) ? 0m : reader.GetDecimal(1);
                                _categoryData.Add((cat, amt));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                    MessageBox.Show("Ошибка загрузки статистики:\n" + ex.Message + "\n\n" + ex.StackTrace));
            }
            Dispatcher.Invoke(DrawCharts);
        }
        private void DrawCharts()
        {
            if (!IsLoaded || ChartExpenses == null || ChartCategories == null) return;
            ChartExpenses.Children.Clear();
            ChartCategories.Children.Clear();
            DrawBarChart(ChartExpenses, _monthlyData);
            DrawPieChart(ChartCategories, _categoryData);
        }
        private void DrawBarChart(Canvas canvas, List<(string Month, decimal Amount)> data)
        {
            if (data.Count == 0 || canvas.ActualWidth < 10 || canvas.ActualHeight < 10) return;
            decimal maxAmount = data.Any() ? data.Max(item => item.Amount) : 0m;
            if (maxAmount <= 0) return;
            double barWidth = canvas.ActualWidth / data.Count * 0.75;
            double gap = canvas.ActualWidth / data.Count * 0.25;
            double startX = gap / 2;
            double maxHeight = canvas.ActualHeight - 80;
            foreach (var entry in data)
            {
                double height = maxAmount > 0 ? ((double)entry.Amount / (double)maxAmount) * maxHeight : 0;
                if (height < 2) height = 2;
                var bar = new Rectangle
                {
                    Width = barWidth,
                    Height = height,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83636")),
                    RadiusX = 6,
                    RadiusY = 6
                };
                Canvas.SetLeft(bar, startX);
                Canvas.SetBottom(bar, 50);
                canvas.Children.Add(bar);
                var label = new TextBlock
                {
                    Text = entry.Month ?? "?",
                    FontSize = 11,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(label, startX + (barWidth - 40) / 2);
                Canvas.SetBottom(label, 20);
                canvas.Children.Add(label);
                var valueText = new TextBlock
                {
                    Text = $"{entry.Amount:N0} ₽",
                    FontSize = 11,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(valueText, startX + (barWidth - 60) / 2);
                Canvas.SetBottom(valueText, height + 55);
                canvas.Children.Add(valueText);
                startX += barWidth + gap;
            }
        }
        private void DrawPieChart(Canvas canvas, List<(string Category, decimal Amount)> data)
        {
            if (data.Count == 0 || canvas.ActualWidth < 10 || canvas.ActualHeight < 10) return;
            decimal total = data.Sum(item => item.Amount);
            if (total <= 0) return;
            double centerX = canvas.ActualWidth / 2 - 140;
            double centerY = canvas.ActualHeight / 2;
            double radius = Math.Min(centerX, centerY) - 20;
            string[] colors = { "#D83636", "#43A047", "#FFB300", "#1976D2", "#7B1FA2", "#F57C00", "#388E3C" };
            var filteredData = data.Where(d => d.Amount > 0).ToList();
            if (filteredData.Count == 1)
            {
                // Один сектор - рисуем полный круг
                var ellipse = new Ellipse
                {
                    Width = radius * 2,
                    Height = radius * 2,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[0]))
                };
                Canvas.SetLeft(ellipse, centerX - radius);
                Canvas.SetTop(ellipse, centerY - radius);
                canvas.Children.Add(ellipse);
            }
            else
            {
                double startAngle = 0;
                for (int i = 0; i < filteredData.Count; i++)
                {
                    double angle = ((double)filteredData[i].Amount / (double)total) * 360;
                    var sector = new Path
                    {
                        Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i % colors.Length])),
                        Data = CreatePieSector(centerX, centerY, radius, startAngle, angle)
                    };
                    canvas.Children.Add(sector);
                    startAngle += angle;
                }
            }
            // Легенда
            double legendX = canvas.ActualWidth - 260;
            double legendY = 30;
            for (int i = 0; i < filteredData.Count; i++)
            {
                var colorRect = new Rectangle
                {
                    Width = 16,
                    Height = 16,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i % colors.Length]))
                };
                Canvas.SetLeft(colorRect, legendX);
                Canvas.SetTop(colorRect, legendY);
                canvas.Children.Add(colorRect);
                var legendText = new TextBlock
                {
                    Text = $"{filteredData[i].Category} — {filteredData[i].Amount:N0} ₽ ({(filteredData[i].Amount / total * 100):N1}%)",
                    FontSize = 13,
                    Width = 220,
                    TextWrapping = TextWrapping.Wrap
                };
                Canvas.SetLeft(legendText, legendX + 24);
                Canvas.SetTop(legendText, legendY);
                canvas.Children.Add(legendText);
                legendY += 28;
            }
        }
        private Geometry CreatePieSector(double cx, double cy, double r, double startAngle, double sweepAngle)
        {
            var geometry = new PathGeometry();
            var figure = new PathFigure { StartPoint = new Point(cx, cy) };
            double startRad = startAngle * Math.PI / 180;
            double endRad = (startAngle + sweepAngle) * Math.PI / 180;
            figure.Segments.Add(new LineSegment
            {
                Point = new Point(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad))
            });
            figure.Segments.Add(new ArcSegment
            {
                Point = new Point(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad)),
                Size = new Size(r, r),
                SweepDirection = SweepDirection.Clockwise,
                IsLargeArc = sweepAngle > 180
            });
            geometry.Figures.Add(figure);
            return geometry;
        }
        private void CmbProjectFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbProjectFilter.SelectedItem is ProjectItem item)
            {
                _selectedProjectId = item.Id == 0 ? (int?)null : item.Id;
                LoadStatistics();
            }
        }
        private void CmbPeriodFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdatePeriod();
            LoadStatistics();
        }
        private void UpdatePeriod()
        {
            if (CmbPeriodFilter.SelectedItem is ComboBoxItem selected && selected.Content is string text)
            {
                var now = DateTime.Today;
                switch (text)
                {
                    case "Весь период":
                        _startDate = null;
                        _endDate = null;
                        break;
                    case "Текущий год":
                        _startDate = new DateTime(now.Year, 1, 1);
                        _endDate = now;
                        break;
                    case "Последние 6 месяцев":
                        _startDate = new DateTime(now.AddMonths(-5).Year, now.AddMonths(-5).Month, 1);
                        _endDate = now;
                        break;
                    case "Текущий месяц":
                        _startDate = new DateTime(now.Year, now.Month, 1);
                        _endDate = now;
                        break;
                }
            }
            TxtPeriodInfo.Text = GetPeriodText();
        }
        private string GetPeriodText()
        {
            if (!_startDate.HasValue || !_endDate.HasValue) return "Весь период";
            return $"с {_startDate.Value:dd.MM.yyyy} по {_endDate.Value:dd.MM.yyyy}";
        }
        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }
}
