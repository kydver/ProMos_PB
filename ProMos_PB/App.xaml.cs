using ProMos_PB.Pages;
using ProMos_PB.Windows;
using System;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Media;

namespace ProMos_PB
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Database.Initialize();

            // Генерируем уведомления о сезонных проверках
            GenerateSeasonalMaintenanceNotifications();

            // ← Глобальные настройки: все окна полноэкранные без заголовка
            EventManager.RegisterClassHandler(
                typeof(Window),
                Window.LoadedEvent,
                new RoutedEventHandler((sender, args) =>
                {
                    if (sender is Window window)
                    {
                        window.WindowState = WindowState.Maximized;
                        window.WindowStyle = WindowStyle.None;
                        window.ResizeMode = ResizeMode.NoResize;
                        window.Topmost = false;
                    }
                }));

            // Запускаем окно логина
            new Login().Show();
        }

        private void GenerateSeasonalMaintenanceNotifications()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    using (var cmd = new SQLiteCommand(
                        @"SELECT EquipmentId, TypeId, NextDate, ResponsibleUserId, Period
                          FROM MaintenanceSchedules
                          WHERE ResponsibleUserId IS NOT NULL", conn))
                    {
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int equipmentId = reader.GetInt32(0);
                                int typeId = reader.GetInt32(1);
                                string nextDateStr = reader.GetString(2);
                                int responsibleId = reader.GetInt32(3);
                                string period = reader.GetString(4);

                                DateTime nextDate;
                                if (!DateTime.TryParse(nextDateStr, out nextDate))
                                    continue; // некорректная дата — пропускаем

                                DateTime today = DateTime.Today;
                                int daysLeft = (nextDate.Date - today).Days;

                                // Уведомляем только за 7 дней и ближе (и только если ещё не просрочено)
                                if (daysLeft >= 0 && daysLeft <= 7)
                                {
                                    string equipmentName = GetEquipmentName(equipmentId, conn);
                                    string typeName = GetMaintenanceTypeName(typeId, conn);

                                    string message = $"Приближается {period.ToLower()}: {typeName} для {equipmentName}. Дата: {nextDate:dd.MM.yyyy} (осталось {daysLeft} дн.)";
                                    string type = daysLeft <= 2 ? "Срочно" : "Напоминание";

                                    // Добавляем уведомление (NotificationService уже есть)
                                    NotificationService.AddNotification(responsibleId, message, type, null);
                                }
                            }
                        }
                    }
                }

                // После генерации — обновляем бейдж в хедере (если окно уже открыто)
                UpdateAllHeaderBadges();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Ошибка генерации уведомлений о ТО: " + ex.Message);
            }
        }

        private string GetEquipmentName(int id, SQLiteConnection conn)
        {
            using (var cmd = new SQLiteCommand("SELECT Name || ' ' || Model FROM Equipment WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                object result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value ? result.ToString() : "оборудование";
            }
        }

        private string GetMaintenanceTypeName(int id, SQLiteConnection conn)
        {
            using (var cmd = new SQLiteCommand("SELECT Name FROM MaintenanceTypes WHERE Id = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                object result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value ? result.ToString() : "ТО";
            }
        }

        // Обновляем бейдж во всех открытых окнах (на случай, если уже открыто несколько)
        private void UpdateAllHeaderBadges()
        {
            foreach (Window window in Application.Current.Windows)
            {
                HeaderPage header = FindVisualChild<HeaderPage>(window);
                if (header != null)
                {
                    header.UpdateNotificationCount();
                }
            }
        }

        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t) return t;

                T found = FindVisualChild<T>(child);
                if (found != null) return found;
            }
            return null;
        }
    }
}