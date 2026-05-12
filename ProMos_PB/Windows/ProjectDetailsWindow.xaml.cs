using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Windows;

namespace ProMos_PB.Windows
{
    public partial class ProjectDetailsWindow : Window
    {
        private int _projectId;
        private DateTime? _futureDate;
        private bool _isInMyProjects = false;

        public ProjectDetailsWindow(int projectId, DateTime? futureDate = null)
        {
            InitializeComponent();

            _projectId = projectId;
            _futureDate = futureDate;

            LoadProjectDetails();
            LoadWorkerReports();

            CheckIfInMyProjects();

            UpdateHeaderSafe();

            if (CurrentUser.Role == "Рабочий")
            {
                ActionButtonsPanel.Visibility = Visibility.Visible;
            }

            if (_futureDate.HasValue)
            {
                CancelShiftButton.Visibility = Visibility.Visible;
            }
        }

        private void LoadProjectDetails()
        {
            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlMain = @"
                    SELECT
                        p.Name,
                        p.Description,
                        c.FIO AS ClientName,
                        ps.Name AS Status,
                        seas.Name AS Seasonality,
                        COALESCE(b.Name, '—') AS BrigadeName,
                        COALESCE(p.StartDate, '—') AS StartDate,
                        COALESCE(p.EndDate, '—') AS EndDate,
                        p.PlannedBudget,
                        p.ActualBudget
                    FROM Projects p
                    JOIN Clients c ON p.ClientId = c.Id
                    JOIN ProjectStatuses ps ON p.StatusId = ps.Id
                    JOIN ProjectSeasonality seas ON p.SeasonalityId = seas.Id
                    LEFT JOIN Brigades b ON p.BrigadeId = b.Id
                    WHERE p.Id = @id";

                using (SQLiteCommand cmd = new SQLiteCommand(sqlMain, conn))
                {
                    cmd.Parameters.AddWithValue("@id", _projectId);

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            TxtProjectName.Text = reader.IsDBNull(0) ? "—" : reader.GetString(0);

                            TxtDescription.Text = reader.IsDBNull(1)
                                ? "Описание отсутствует"
                                : reader.GetString(1);

                            TxtClient.Text = reader.IsDBNull(2)
                                ? "—"
                                : reader.GetString(2);

                            TxtStatus.Text = reader.IsDBNull(3)
                                ? "—"
                                : reader.GetString(3);

                            TxtSeasonality.Text = reader.IsDBNull(4)
                                ? "—"
                                : reader.GetString(4);

                            TxtBrigade.Text = reader.IsDBNull(5)
                                ? "—"
                                : reader.GetString(5);

                            TxtPeriod.Text =
                                reader.GetString(6) + " – " + reader.GetString(7);

                            TxtPlannedBudget.Text =
                                reader.GetDecimal(8).ToString("N0") + " ₽";

                            TxtActualBudget.Text =
                                reader.GetDecimal(9).ToString("N0") + " ₽";
                        }
                        else
                        {
                            MessageBox.Show("Проект не найден.");
                            Close();
                            return;
                        }
                    }
                }

                LoadWorkers(conn);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки проекта:\n" + ex.Message);
                Close();
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void LoadWorkers(SQLiteConnection conn)
        {
            string sqlWorkers = @"
                SELECT
                    u.FIO,
                    COALESCE(u.Specialization, '—') AS Spec,
                    COALESCE(u.Grade, '—') AS Grade
                FROM ProjectMembers pm
                JOIN Users u ON pm.UserId = u.Id
                WHERE pm.ProjectId = @id
                ORDER BY u.FIO";

            using (SQLiteCommand cmdWorkers = new SQLiteCommand(sqlWorkers, conn))
            {
                cmdWorkers.Parameters.AddWithValue("@id", _projectId);

                using (SQLiteDataReader reader = cmdWorkers.ExecuteReader())
                {
                    List<WorkerShort> workers = new List<WorkerShort>();

                    while (reader.Read())
                    {
                        workers.Add(new WorkerShort
                        {
                            FIO = reader.GetString(0),
                            Specialization = reader.GetString(1),
                            Grade = reader.GetString(2)
                        });
                    }

                    WorkersList.ItemsSource = workers;
                }
            }
        }

        private void LoadWorkerReports()
        {
            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                List<WorkerReportInfo> reports =
                    new List<WorkerReportInfo>();

                string sql = @"
                    SELECT
                        wo.Id,
                        u.FIO,
                        wo.WorkDate,
                        wo.ActualHours,
                        wo.Comment
                    FROM WorkOrders wo
                    JOIN Users u ON wo.UserId = u.Id
                    WHERE wo.ProjectId = @pid
                    ORDER BY wo.WorkDate DESC";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string workDate = reader.GetString(2);
                            string workerName = reader.GetString(1);

                            string materials =
                                LoadMaterialsForReport(
                                    conn,
                                    workDate,
                                    workerName);

                            reports.Add(new WorkerReportInfo
                            {
                                WorkerName = workerName,

                                WorkDate =
                                    Convert.ToDateTime(workDate)
                                    .ToString("dd.MM.yyyy"),

                                ActualHours =
                                    "Отработано: " +
                                    Convert.ToDouble(reader["ActualHours"])
                                    .ToString("0.0") +
                                    " ч.",

                                Comment =
                                    reader.IsDBNull(4)
                                    ? "Комментарий отсутствует"
                                    : reader.GetString(4),

                                Materials =
                                    string.IsNullOrWhiteSpace(materials)
                                    ? "Материалы не использовались"
                                    : materials
                            });
                        }
                    }
                }

                ReportsList.ItemsSource = reports;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка загрузки отчётов:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private string LoadMaterialsForReport(
            SQLiteConnection conn,
            string workDate,
            string workerName)
        {
            try
            {
                List<string> materials = new List<string>();

                string sql = @"
                    SELECT
                        m.Name,
                        mm.Quantity
                    FROM MaterialMovements mm
                    JOIN Materials m
                        ON mm.MaterialId = m.Id
                    JOIN Users u
                        ON mm.AccountantId = u.Id
                    WHERE mm.ProjectId = @pid
                    AND mm.MovementDate = @dt
                    AND u.FIO = @fio
                    AND mm.MovementType = 'Consumption'";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@dt", workDate);
                    cmd.Parameters.AddWithValue("@fio", workerName);

                    using (SQLiteDataReader reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            materials.Add(
                                reader.GetString(0) +
                                " — " +
                                Convert.ToDouble(reader["Quantity"])
                                .ToString("0.##"));
                        }
                    }
                }

                return string.Join("\n", materials);
            }
            catch
            {
                return "";
            }
        }

        private void CheckIfInMyProjects()
        {
            if (CurrentUser.Role != "Рабочий")
                return;

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
                    SELECT COUNT(*)
                    FROM ProjectMembers
                    WHERE ProjectId = @pid
                    AND UserId = @uid";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    long count =
                        Convert.ToInt64(cmd.ExecuteScalar());

                    _isInMyProjects = count > 0;
                }

                AddToMyProjectsButton.Visibility =
                    _isInMyProjects
                    ? Visibility.Collapsed
                    : Visibility.Visible;

                RemoveFromMyProjectsButton.Visibility =
                    _isInMyProjects
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            catch
            {
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void AddToMyProjects_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (MessageBox.Show(
                "Добавить проект в \"Мои проекты\"?",
                "Подтверждение",
                MessageBoxButton.YesNo)
                != MessageBoxResult.Yes)
            {
                return;
            }

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlInsert = @"
                    INSERT INTO ProjectMembers
                    (ProjectId, UserId)
                    VALUES
                    (@pid, @uid)";

                using (SQLiteCommand cmd = new SQLiteCommand(sqlInsert, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    cmd.ExecuteNonQuery();
                }

                SendNotificationToAdmins(true);

                MessageBox.Show("Проект добавлен.");

                CheckIfInMyProjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void RemoveFromMyProjects_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (MessageBox.Show(
                "Удалить проект из \"Мои проекты\"?",
                "Подтверждение",
                MessageBoxButton.YesNo)
                != MessageBoxResult.Yes)
            {
                return;
            }

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlDelete = @"
                    DELETE FROM ProjectMembers
                    WHERE ProjectId = @pid
                    AND UserId = @uid";

                using (SQLiteCommand cmd = new SQLiteCommand(sqlDelete, conn))
                {
                    cmd.Parameters.AddWithValue("@pid", _projectId);
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    cmd.ExecuteNonQuery();
                }

                SendNotificationToAdmins(false);

                MessageBox.Show("Проект удалён.");

                CheckIfInMyProjects();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void CancelFutureShift_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!_futureDate.HasValue)
                return;

            if (MessageBox.Show(
                "Отменить смену на " +
                _futureDate.Value.ToString("dd.MM.yyyy") +
                "?",
                "Подтверждение",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning)
                != MessageBoxResult.Yes)
            {
                return;
            }

            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sql = @"
                    DELETE FROM WorkCalendar
                    WHERE UserId = @uid
                    AND WorkDate = @dt";

                using (SQLiteCommand cmd = new SQLiteCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);

                    cmd.Parameters.AddWithValue(
                        "@dt",
                        _futureDate.Value.ToString("yyyy-MM-dd"));

                    cmd.ExecuteNonQuery();
                }

                SendShiftNotification(_futureDate.Value, false);

                MessageBox.Show("Смена отменена.");

                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка:\n" + ex.Message);
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void SendNotificationToAdmins(bool isAdding)
        {
            string action = isAdding ? "добавил" : "удалил";

            string msg =
                "Рабочий " +
                CurrentUser.FullName +
                " " +
                action +
                " проект в \"Мои проекты\".";

            SendNotification(msg, "Мои проекты");
        }

        private void SendShiftNotification(
            DateTime date,
            bool isAssign)
        {
            string action =
                isAssign
                ? "назначил"
                : "отменил";

            string msg =
                "Рабочий " +
                CurrentUser.FullName +
                " " +
                action +
                " смену на " +
                date.ToString("dd.MM.yyyy");

            SendNotification(msg, "Смена");
        }

        private void SendNotification(
            string message,
            string type)
        {
            SQLiteConnection conn = null;

            try
            {
                conn = new SQLiteConnection(Database.ConnectionString);
                conn.Open();

                string sqlAdmins = @"
                    SELECT Id
                    FROM Users
                    WHERE RoleId =
                    (
                        SELECT Id
                        FROM Roles
                        WHERE Name = 'Администратор'
                    )";

                using (SQLiteCommand cmdAdmins =
                       new SQLiteCommand(sqlAdmins, conn))
                {
                    using (SQLiteDataReader reader =
                           cmdAdmins.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            int adminId = reader.GetInt32(0);

                            string sqlInsert = @"
                                INSERT INTO Notifications
                                (
                                    UserId,
                                    Message,
                                    Type,
                                    RelatedProjectId,
                                    IsRead
                                )
                                VALUES
                                (
                                    @uid,
                                    @msg,
                                    @type,
                                    @pid,
                                    0
                                )";

                            using (SQLiteCommand cmd =
                                   new SQLiteCommand(sqlInsert, conn))
                            {
                                cmd.Parameters.AddWithValue("@uid", adminId);
                                cmd.Parameters.AddWithValue("@msg", message);
                                cmd.Parameters.AddWithValue("@type", type);
                                cmd.Parameters.AddWithValue("@pid", _projectId);

                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (conn != null)
                {
                    if (conn.State != ConnectionState.Closed)
                    {
                        conn.Close();
                    }

                    conn.Dispose();
                }
            }
        }

        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close();
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame != null &&
                HeaderFrame.Content is HeaderPage header)
            {
                header.UpdateUserInfo();
            }
        }
    }

    public class WorkerShort
    {
        public string FIO { get; set; }

        public string Specialization { get; set; }

        public string Grade { get; set; }
    }

    public class WorkerReportInfo
    {
        public string WorkerName { get; set; }

        public string WorkDate { get; set; }

        public string ActualHours { get; set; }

        public string Comment { get; set; }

        public string Materials { get; set; }
    }
}