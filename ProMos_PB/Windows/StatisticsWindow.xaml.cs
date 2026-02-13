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

        public StatisticsWindow()
        {
            InitializeComponent();
            LoadProjectsFilter();
            LoadStatistics();
            UpdateHeaderSafe();
        }

        private void LoadProjectsFilter()
        {
            CmbProjectFilter.Items.Clear();
            CmbProjectFilter.Items.Add(new { Id = 0, Name = "Все проекты" });

            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            CmbProjectFilter.Items.Add(new { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                        }
                    }
                }
                CmbProjectFilter.DisplayMemberPath = "Name";
                CmbProjectFilter.SelectedValuePath = "Id";
                CmbProjectFilter.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Ошибка загрузки проектов для фильтра:\n" + ex.Message);
            }
        }

        private void LoadStatistics()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    string whereProject = _selectedProjectId.HasValue ? "AND p.Id = @projectId" : "";
                    string sqlTotals = $@"
                        SELECT COUNT(*) AS TotalProjects,
                               SUM(CASE WHEN ps.Name = 'В работе' THEN 1 ELSE 0 END) AS InWork,
                               COALESCE(SUM(p.PlannedBudget), 0) AS TotalPlanned,
                               COALESCE(SUM(p.ActualBudget), 0) AS TotalActual
                        FROM Projects p
                        JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                        WHERE 1=1 {whereProject}";

                    using (var cmd = new SQLiteCommand(sqlTotals, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@projectId", _selectedProjectId.Value);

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
                    string sqlMonthly = $@"
                        SELECT strftime('%Y-%m', e.ExpenseDate) AS Month,
                               COALESCE(SUM(e.Amount), 0) AS Total
                        FROM Expenses e
                        JOIN Projects p ON e.ProjectId = p.Id
                        WHERE 1=1 {whereProject}
                        GROUP BY Month
                        ORDER BY Month";

                    var monthlyData = new List<(string Month, decimal Amount)>();

                    using (var cmd = new SQLiteCommand(sqlMonthly, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@projectId", _selectedProjectId.Value);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                monthlyData.Add((reader.GetString(0), reader.GetDecimal(1)));
                            }
                        }
                    }

                    DrawBarChart(ChartExpenses, monthlyData);

                    // Распределение по категориям
                    string sqlCategories = $@"
                        SELECT ec.Name AS Category,
                               COALESCE(SUM(e.Amount), 0) AS Total
                        FROM Expenses e
                        JOIN ExpenseCategories ec ON e.CategoryId = ec.Id
                        JOIN Projects p ON e.ProjectId = p.Id
                        WHERE 1=1 {whereProject}
                        GROUP BY ec.Name
                        ORDER BY Total DESC";

                    var categoryData = new List<(string Category, decimal Amount)>();

                    using (var cmd = new SQLiteCommand(sqlCategories, conn))
                    {
                        if (_selectedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@projectId", _selectedProjectId.Value);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                categoryData.Add((reader.GetString(0), reader.GetDecimal(1)));
                            }
                        }
                    }

                    DrawPieChart(ChartCategories, categoryData);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Ошибка загрузки статистики:\n" + ex.Message);
            }
        }

        private void DrawBarChart(Canvas canvas, List<(string Month, decimal Amount)> data)
        {
            canvas.Children.Clear();
            if (data.Count == 0) return;

            decimal maxAmount = data.Max(d => d.Amount);
            if (maxAmount == 0) return;

            double barWidth = canvas.ActualWidth / data.Count * 0.8;
            double gap = barWidth * 0.25;
            double startX = gap;

            foreach (var item in data)
            {
                double height = (double)(item.Amount / maxAmount) * 250;
                var bar = new Rectangle
                {
                    Width = barWidth,
                    Height = height,
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D83636")),
                    RadiusX = 8,
                    RadiusY = 8
                };
                Canvas.SetLeft(bar, startX);
                Canvas.SetTop(bar, canvas.ActualHeight - height - 30);
                canvas.Children.Add(bar);

                var label = new TextBlock
                {
                    Text = item.Month,
                    FontSize = 12,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(label, startX + barWidth / 2 - 20);
                Canvas.SetTop(label, canvas.ActualHeight - 20);
                canvas.Children.Add(label);

                var value = new TextBlock
                {
                    Text = $"{item.Amount:N0} ₽",
                    FontSize = 12,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(value, startX + barWidth / 2 - 30);
                Canvas.SetTop(value, canvas.ActualHeight - height - 50);
                canvas.Children.Add(value);

                startX += barWidth + gap;
            }
        }

        private void DrawPieChart(Canvas canvas, List<(string Category, decimal Amount)> data)
        {
            canvas.Children.Clear();
            if (data.Count == 0) return;

            decimal total = data.Sum(d => d.Amount);
            if (total == 0) return;

            double startAngle = 0;
            string[] colors = { "#D83636", "#43A047", "#FFB300", "#1976D2", "#7B1FA2", "#F57C00", "#388E3C" };

            double legendX = canvas.ActualWidth - 220;
            double legendY = 20;

            for (int i = 0; i < data.Count; i++)
            {
                double angle = (double)(data[i].Amount / total) * 360;
                var sector = new Path
                {
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i % colors.Length])),
                    Data = CreatePieSector(canvas.ActualWidth / 2, canvas.ActualHeight / 2, 140, startAngle, angle)
                };
                canvas.Children.Add(sector);

                // Цветной квадрат легенды
                var legendRect = new Rectangle
                {
                    Width = 20,
                    Height = 20,
                    Fill = sector.Fill
                };
                Canvas.SetLeft(legendRect, legendX);
                Canvas.SetTop(legendRect, legendY + i * 35);
                canvas.Children.Add(legendRect);

                // Текст легенды с описанием категории
                var legendText = new TextBlock
                {
                    Text = $"{data[i].Category} — {data[i].Amount:N0} ₽ ({(data[i].Amount / total * 100):N1}%)",
                    FontSize = 14,
                    TextWrapping = TextWrapping.Wrap,
                    Width = 200
                };
                Canvas.SetLeft(legendText, legendX + 30);
                Canvas.SetTop(legendText, legendY + i * 35);
                canvas.Children.Add(legendText);

                startAngle += angle;
            }
        }

        private Geometry CreatePieSector(double cx, double cy, double r, double startAngle, double sweepAngle)
        {
            var geometry = new PathGeometry();
            var figure = new PathFigure { StartPoint = new Point(cx, cy) };

            double startRad = startAngle * Math.PI / 180;
            double endRad = (startAngle + sweepAngle) * Math.PI / 180;

            var line = new LineSegment
            {
                Point = new Point(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad))
            };
            figure.Segments.Add(line);

            var arc = new ArcSegment
            {
                Point = new Point(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad)),
                Size = new Size(r, r),
                SweepDirection = SweepDirection.Clockwise,
                IsLargeArc = sweepAngle > 180
            };
            figure.Segments.Add(arc);

            geometry.Figures.Add(figure);
            return geometry;
        }

        private void CmbProjectFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbProjectFilter.SelectedItem != null)
            {
                var item = CmbProjectFilter.SelectedItem;
                var idProp = item.GetType().GetProperty("Id");
                if (idProp != null && idProp.GetValue(item) is int id)
                {
                    _selectedProjectId = id == 0 ? (int?)null : id;
                    LoadStatistics();
                }
            }
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
    }
}