using System;
using System.Data.SQLite;

namespace ProMos_PB.Windows
{
    public static class NotificationService
    {
        public static void AddNotification(int userId, string message, string type, int? relatedProjectId)
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();

                    using (var cmd = new SQLiteCommand(
                        @"INSERT INTO Notifications 
                          (UserId, Message, Type, CreatedDate, RelatedProjectId, IsRead)
                          VALUES (@uid, @msg, @type, @date, @relId, 0)", conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", userId);
                        cmd.Parameters.AddWithValue("@msg", message);
                        cmd.Parameters.AddWithValue("@type", type);
                        cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

                        if (relatedProjectId.HasValue)
                            cmd.Parameters.AddWithValue("@relId", relatedProjectId.Value);
                        else
                            cmd.Parameters.AddWithValue("@relId", DBNull.Value);

                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Ошибка добавления уведомления: " + ex.Message);
            }
        }

        // Если понадобится — можно реализовать позже
        public static void AddToAdmins(string message, string type, int? relatedProjectId)
        {
            // заглушка
        }
    }
}