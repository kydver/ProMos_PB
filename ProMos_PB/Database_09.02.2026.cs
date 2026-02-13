using System;
using System.Data.SQLite;
using System.IO;

namespace ProMos_PB
{
    public static class Database
    {
        public static string ConnectionString = "Data Source=promos_pb.db;Version=3;";

        public static void Initialize()
        {
            if (File.Exists("promos_pb.db"))
                File.Delete("promos_pb.db");

            SQLiteConnection.CreateFile("promos_pb.db");

            using (SQLiteConnection conn = new SQLiteConnection(ConnectionString))
            {
                conn.Open();

                // Включаем проверку внешних ключей
                using (SQLiteCommand pragma = new SQLiteCommand("PRAGMA foreign_keys = ON;", conn))
                    pragma.ExecuteNonQuery();

                void Execute(string sql)
                {
                    using (var cmd = new SQLiteCommand(sql, conn))
                        cmd.ExecuteNonQuery();
                }

                // 1️⃣ Создание таблиц
                string createTablesSql = @"
CREATE TABLE Roles (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, FIO TEXT NOT NULL, Login TEXT NOT NULL UNIQUE, Password TEXT NOT NULL, RoleId INTEGER NOT NULL, Specialization TEXT, Grade TEXT, FOREIGN KEY(RoleId) REFERENCES Roles(Id));
CREATE TABLE Brigades (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE BrigadeMembers (BrigadeId INTEGER NOT NULL, UserId INTEGER NOT NULL, PRIMARY KEY(BrigadeId, UserId), FOREIGN KEY(BrigadeId) REFERENCES Brigades(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE);
CREATE TABLE Clients (Id INTEGER PRIMARY KEY AUTOINCREMENT, FIO TEXT NOT NULL, Phone TEXT, Address TEXT);
CREATE TABLE ProjectSeasonality (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE ProjectStatuses (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE Projects (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Description TEXT, ClientId INTEGER NOT NULL, BrigadeId INTEGER, StatusId INTEGER NOT NULL, SeasonalityId INTEGER NOT NULL, PlannedBudget REAL DEFAULT 0, ActualBudget REAL DEFAULT 0, StartDate TEXT, EndDate TEXT, FOREIGN KEY(ClientId) REFERENCES Clients(Id), FOREIGN KEY(BrigadeId) REFERENCES Brigades(Id) ON DELETE SET NULL, FOREIGN KEY(StatusId) REFERENCES ProjectStatuses(Id), FOREIGN KEY(SeasonalityId) REFERENCES ProjectSeasonality(Id));
CREATE TABLE ProjectMembers (ProjectId INTEGER NOT NULL, UserId INTEGER NOT NULL, PRIMARY KEY(ProjectId, UserId), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id));
CREATE TABLE WorkOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, UserId INTEGER NOT NULL, WorkDate TEXT NOT NULL, PlannedHours REAL DEFAULT 0, ActualHours REAL DEFAULT 0, Comment TEXT, Status TEXT NOT NULL, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id));
CREATE TABLE WorkCalendar (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, WorkDate TEXT NOT NULL, DayType TEXT NOT NULL, ProjectId INTEGER, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE SET NULL);
CREATE TABLE Materials (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Unit TEXT NOT NULL, Price REAL NOT NULL CHECK(Price >= 0));
CREATE TABLE MaterialMovements (Id INTEGER PRIMARY KEY AUTOINCREMENT, MaterialId INTEGER NOT NULL, MovementType TEXT NOT NULL, Quantity REAL NOT NULL CHECK(Quantity > 0), Price REAL NOT NULL CHECK(Price >= 0), ProjectId INTEGER, MovementDate TEXT NOT NULL, AccountantId INTEGER NOT NULL, FOREIGN KEY(MaterialId) REFERENCES Materials(Id), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE SET NULL, FOREIGN KEY(AccountantId) REFERENCES Users(Id));
CREATE TABLE MaterialStocks (Id INTEGER PRIMARY KEY AUTOINCREMENT, MaterialId INTEGER NOT NULL UNIQUE, Quantity REAL DEFAULT 0, MinQuantity REAL DEFAULT 0, FOREIGN KEY(MaterialId) REFERENCES Materials(Id) ON DELETE CASCADE);
CREATE TABLE ExpenseCategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE Expenses (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, CategoryId INTEGER NOT NULL, Amount REAL NOT NULL CHECK(Amount >= 0), ExpenseDate TEXT NOT NULL, Comment TEXT, WorkerId INTEGER, CreatedBy INTEGER NOT NULL, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(CategoryId) REFERENCES ExpenseCategories(Id), FOREIGN KEY(WorkerId) REFERENCES Users(Id) ON DELETE SET NULL, FOREIGN KEY(CreatedBy) REFERENCES Users(Id));
CREATE TABLE SalaryHistory (Id INTEGER PRIMARY KEY AUTOINCREMENT, WorkerId INTEGER NOT NULL, ProjectId INTEGER NOT NULL, Amount REAL NOT NULL, PayDate TEXT NOT NULL, FOREIGN KEY(WorkerId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE);
CREATE TABLE DocumentTypes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE Documents (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, DocumentTypeId INTEGER NOT NULL, FilePath TEXT NOT NULL, CreatedDate TEXT DEFAULT (datetime('now','localtime')), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(DocumentTypeId) REFERENCES DocumentTypes(Id));
CREATE TABLE Notifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, Message TEXT NOT NULL, Type TEXT NOT NULL, CreatedDate TEXT DEFAULT (datetime('now','localtime')), RelatedProjectId INTEGER, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(RelatedProjectId) REFERENCES Projects(Id) ON DELETE SET NULL);
CREATE TABLE Equipment (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Model TEXT);
CREATE TABLE MaintenanceTypes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE MaintenanceSchedules (Id INTEGER PRIMARY KEY AUTOINCREMENT, EquipmentId INTEGER NOT NULL, TypeId INTEGER NOT NULL, NextDate TEXT NOT NULL, Period TEXT NOT NULL, SeasonalityId INTEGER, ResponsibleUserId INTEGER, Status TEXT NOT NULL, FOREIGN KEY(EquipmentId) REFERENCES Equipment(Id) ON DELETE CASCADE, FOREIGN KEY(TypeId) REFERENCES MaintenanceTypes(Id), FOREIGN KEY(SeasonalityId) REFERENCES ProjectSeasonality(Id) ON DELETE SET NULL, FOREIGN KEY(ResponsibleUserId) REFERENCES Users(Id) ON DELETE SET NULL);
";
                Execute(createTablesSql);

                // 2️⃣ Вставка данных

                // Roles
                Execute("INSERT INTO Roles (Name) VALUES ('Администратор'),('Бухгалтер'),('Рабочий');");

                // Users
                Execute(@"
INSERT INTO Users (FIO, Login, Password, RoleId, Specialization, Grade) VALUES
('Иванов Иван Иванович','1','1',1,'Руководитель',NULL),
('Смирнова Елена Петровна','2','2',2,'Главный бухгалтер',NULL),
('Петров Алексей Сергеевич','3','3',3,'Бригадир','I группа'),
('Сидоров Дмитрий Николаевич','worker2','123',3,'Монтажник АПС','III разряд'),
('Козлов Артём Васильевич','worker3','123',3,'Монтажник СОУЭ','II разряд'),
('Фёдорова Ольга Ивановна','worker4','123',3,'Помощник монтажника',NULL),
('Михайлов Павел Андреевич','worker5','123',3,'Электрик','V группа'),
('Николаева Анна Сергеевна','worker6','123',3,'Монтажник','I разряд'),
('Григорьев Роман Олегович','worker7','123',3,'Сварщик-монтажник','Высший'),
('Кузнецова Дарья Максимовна','worker8','123',3,'Монтажник','II разряд'),
('Орлов Никита Ильич','worker9','123',3,'Монтажник','III разряд'),
('Зайцев Даниил Романович','worker10','123',3,'Помощник',NULL),
('Попова Алина Дмитриевна','worker11','123',3,'Монтажник','I разряд'),
('Соколов Матвей Тимофеевич','worker12','123',3,'Электрик','IV группа'),
('Морозова Екатерина Ильинична','worker13','123',3,'Монтажник','II разряд');");

                // Brigades
                Execute(@"
INSERT INTO Brigades (Name) VALUES
('Бригада №1 Чистополь'),('Бригада №2 Луч'),('Бригада №3 Ромашкино'),('Бригада №4 Галактионово'),
('Бригада №5 Данауровка'),('Бригада №6 Кутлушкино'),('Аварийная бригада'),('Бригада огнезащиты');");

                // BrigadeMembers
                Execute(@"
INSERT INTO BrigadeMembers (BrigadeId, UserId) VALUES
(1,3),(1,4),(1,5),(1,8),(2,6),(2,9),(3,7),(3,10),(4,11),(5,12),(6,13),(7,4),(8,5);");

                // Clients
                Execute(@"
INSERT INTO Clients (FIO, Phone, Address) VALUES
('МБОУ СОШ №1','+7(84342)5-11-22','г.Чистополь, ул.Ленина, д.38'),
('МБОУ СОШ №5','+7(84342)5-12-34','г.Чистополь, ул.Гагарина, д.25'),
('Детский сад №10 «Солнышко»','+7(84342)5-55-66','г.Чистополь, ул.К.Маркса, д.70');");

                // ProjectSeasonality
                Execute("INSERT INTO ProjectSeasonality (Name) VALUES ('Круглогодично'),('Весна-Осень'),('Зима'),('Лето');");

                // ProjectStatuses
                Execute("INSERT INTO ProjectStatuses (Name) VALUES ('Планируется'),('В работе'),('На проверке'),('Сдан'),('Приостановлен');");

                // Projects — создаём все проекты сразу, чтобы ссылки на них работали
                Execute(@"
INSERT INTO Projects (Name, Description, ClientId, BrigadeId, StatusId, SeasonalityId, PlannedBudget, ActualBudget, StartDate, EndDate) VALUES
('Монтаж АПС в СОШ №1','Адресная система Болид',1,1,2,1,1850000,980000,'2025-03-01',NULL),
('Монтаж АПС в СОШ №5','Система Болид',2,2,2,1,1250000,600000,'2025-02-10',NULL),
('Установка громкоговорителей в детсад','Громкоговорители',3,3,2,1,800000,400000,'2025-01-15',NULL);");

                // ProjectMembers
                Execute(@"
INSERT INTO ProjectMembers (ProjectId, UserId) VALUES
(1,4),(1,5),(1,8),
(2,6),(2,9),(2,10),
(3,6),(3,11);");

                // WorkOrders
                Execute(@"
INSERT INTO WorkOrders (ProjectId, UserId, WorkDate, PlannedHours, ActualHours, Comment, Status) VALUES
(1,4,'2025-03-10',8,8,'Монтаж шлейфов 1 этаж','Выполнено'),
(1,5,'2025-03-10',8,7.5,'Прокладка кабеля','Выполнено'),
(1,8,'2025-03-11',8,8,'Установка извещателей','Выполнено'),
(2,9,'2025-02-15',10,10,'Обработка балок','Выполнено'),
(2,10,'2025-02-15',10,9,'Нанесение состава','Выполнено'),
(3,6,'2025-01-25',6,6,'Установка громкоговорителей','Выполнено');");

                // WorkCalendar
                Execute(@"
INSERT INTO WorkCalendar (UserId, WorkDate, DayType, ProjectId) VALUES
(4,'2025-03-10','Workday',1),
(4,'2025-03-11','Workday',1),
(5,'2025-03-10','Workday',1),
(9,'2025-02-15','Workday',2),
(10,'2025-02-15','Workday',2),
(6,'2025-01-25','Workday',3);");

                // Materials
                Execute(@"
INSERT INTO Materials (Name, Unit, Price) VALUES
('Кабель КСПВ 2x0.5','м',28.5),
('Извещатель ИП212-141М','шт',1250),
('Огнезащитный состав Феникс','кг',380),
('Громкоговоритель 6Вт','шт',890);");

                // MaterialMovements
                Execute(@"
INSERT INTO MaterialMovements (MaterialId, MovementType, Quantity, Price, ProjectId, MovementDate, AccountantId) VALUES
(1,'Приход',5000,28.5,NULL,'2025-01-10',2),
(2,'Расход',180,1250,1,'2025-03-05',2),
(3,'Расход',1200,380,2,'2025-02-12',2),
(4,'Расход',25,890,3,'2025-01-25',2);");

                // MaterialStocks
                Execute(@"
INSERT INTO MaterialStocks (MaterialId, Quantity, MinQuantity) VALUES
(1,4820,500),
(2,122,20),
(3,2800,300),
(4,65,10);");

                // ExpenseCategories
                Execute("INSERT INTO ExpenseCategories (Name) VALUES ('Зарплата'),('Материалы'),('Транспорт');");

                // Expenses
                Execute(@"
INSERT INTO Expenses (ProjectId, CategoryId, Amount, ExpenseDate, Comment, WorkerId, CreatedBy) VALUES
(1,1,320000,'2025-03-20','Зарплата март',NULL,2),
(2,2,456000,'2025-02-20','Огнезащита',NULL,2),
(1,3,68000,'2025-03-15','Транспорт',NULL,2);");

                // SalaryHistory
                Execute(@"
INSERT INTO SalaryHistory (WorkerId, ProjectId, Amount, PayDate) VALUES
(4,1,95000,'2025-03-20'),
(5,1,88000,'2025-03-20'),
(8,1,82000,'2025-03-20');");

                // DocumentTypes
                Execute("INSERT INTO DocumentTypes (Name) VALUES ('Проект'),('Смета'),('Акт');");

                // Documents
                Execute(@"
INSERT INTO Documents (ProjectId, DocumentTypeId, FilePath) VALUES
(1,1,'Projects/1/project.pdf'),
(1,3,'Projects/1/act.pdf'),
(2,2,'Projects/2/smeta.pdf');");

                // Notifications
                Execute(@"
INSERT INTO Notifications (UserId, Message, Type, RelatedProjectId) VALUES
(3,'Новый объект: СОШ №1','Информация',1),
(2,'Требуется оплата по проекту 2','Срочно',2),
(4,'Материалы на исходе (кабель)','Предупреждение',NULL);");

                // Equipment
                Execute(@"
INSERT INTO Equipment (Name, Model) VALUES
('ГАЗель Next','A21R32'),
('Ford Transit','Custom');");

                // MaintenanceTypes
                Execute("INSERT INTO MaintenanceTypes (Name) VALUES ('ТО-1'),('ТО-2');");

                // MaintenanceSchedules
                Execute(@"
INSERT INTO MaintenanceSchedules (EquipmentId, TypeId, NextDate, Period, SeasonalityId, ResponsibleUserId, Status) VALUES
(1,1,'2025-06-01','Ежемесячно',NULL,3,'Запланировано'),
(2,2,'2025-09-15','Раз в год',NULL,3,'Запланировано');");
            }
        }
    }
}
