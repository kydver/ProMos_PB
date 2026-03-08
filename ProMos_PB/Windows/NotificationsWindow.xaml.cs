using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace ProMos_PB.Windows
{
    public partial class NotificationsWindow : Window
    {
        private List<NotificationItem> notifications = new List<NotificationItem>();

        public NotificationsWindow()
        {
            InitializeComponent();
            LoadNotifications();
        }

        private void LoadNotifications()
        {
            notifications.Clear();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand(
                        @"SELECT Id, Message, Type, CreatedDate, RelatedProjectId, IsRead
                          FROM Notifications
                          WHERE UserId = @uid
                          ORDER BY CreatedDate DESC", conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                NotificationItem item = new NotificationItem();
                                item.Id = reader.GetInt32(0);
                                item.Message = reader.GetString(1);
                                item.Type = reader.GetString(2);
                                item.CreatedDate = DateTime.Parse(reader.GetString(3));
                                if (!reader.IsDBNull(4))
                                    item.RelatedProjectId = reader.GetInt32(4);
                                else
                                    item.RelatedProjectId = null;
                                item.IsRead = reader.GetInt32(5) == 1;
                                notifications.Add(item);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки уведомлений:\n" + ex.Message,
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            NotificationsListView.ItemsSource = notifications;
            NoNotificationsText.Visibility = notifications.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void MarkAsReadOrAction_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;

            int? notificationIdObj = btn.Tag as int?;
            if (!notificationIdObj.HasValue) return;
            int notificationId = notificationIdObj.Value;

            NotificationItem notification = null;
            foreach (NotificationItem n in notifications)
            {
                if (n.Id == notificationId)
                {
                    notification = n;
                    break;
                }
            }
            if (notification == null || notification.IsRead) return;

       
            MarkAsRead(notificationId);

            // Обновляем модель и UI мгновенно
            notification.IsRead = true;
            NotificationsListView.Items.Refresh(); // карточка тускнеет + кнопка исчезает
            UpdateHeaderNotificationCount();
        }



        private void MarkAsRead(int notificationId)
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    using (var cmd = new SQLiteCommand(
                        "UPDATE Notifications SET IsRead = 1 WHERE Id = @id AND UserId = @uid", conn))
                    {
                        cmd.Parameters.AddWithValue("@id", notificationId);
                        cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch { }
        }

        private void UpdateHeaderNotificationCount()
        {
            foreach (Window window in Application.Current.Windows)
            {
                if (window.Content is Frame frame && frame.Content is HeaderPage header)
                {
                    header.UpdateNotificationCount();
                    return;
                }

                HeaderPage headerPage = FindVisualChild<HeaderPage>(window);
                if (headerPage != null)
                {
                    headerPage.UpdateNotificationCount();
                    return;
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

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }

    public class NotificationItem
    {
        public int Id { get; set; }
        public string Message { get; set; }
        public string Type { get; set; }
        public DateTime CreatedDate { get; set; }
        public int? RelatedProjectId { get; set; }
        public bool IsRead { get; set; }

        public string FormattedDate
        {
            get { return CreatedDate.ToString("dd.MM.yyyy HH:mm"); }
        }

        public string TypeIcon
        {
            get
            {
                switch (Type)
                {
                    case "Срочно": return "⚠️";
                    case "Предупреждение": return "⚠️";
                    case "Успех": return "✅";
                    case "Финансы": return "💰";
                    case "Прогресс": return "📈";
                    case "Новый объект": return "🆕";
                    case "Напоминание": return "⏰";
                    default: return "ℹ️";
                }
            }
        }

        public bool HasAction
        {
            get { return RelatedProjectId.HasValue; }
        }
    }

    // Конвертеры — все в старом стиле (C# 7.3)
    public class NotificationTypeBgConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            string type = value as string;
            switch (type)
            {
                case "Срочно": return new SolidColorBrush(Colors.Red);
                case "Предупреждение": return new SolidColorBrush(Colors.Orange);
                case "Успех": return new SolidColorBrush(Colors.Green);
                case "Финансы": return new SolidColorBrush(Colors.Purple);
                case "Прогресс": return new SolidColorBrush(Colors.Blue);
                case "Новый объект": return new SolidColorBrush(Colors.Teal);
                case "Напоминание": return new SolidColorBrush(Colors.DodgerBlue);
                default: return new SolidColorBrush(Colors.Gray);
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ReadBorderConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isRead = (bool)value;
            if (isRead)
                return Brushes.Transparent;
            else
                return new SolidColorBrush(Color.FromRgb(220, 53, 69));
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BooleanToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool visible = (bool)value;
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class ReadOpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isRead = (bool)value;
            return isRead ? 0.65 : 1.0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class InverseBoolToCollapsedConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            bool isRead = (bool)value;
            return isRead ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}