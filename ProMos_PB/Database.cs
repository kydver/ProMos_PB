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
            // Создаём файл базы ТОЛЬКО если его ещё нет
            bool dbWasCreated = !File.Exists("promos_pb.db");
            if (dbWasCreated)
            {
                SQLiteConnection.CreateFile("promos_pb.db");
            }

            using (SQLiteConnection conn = new SQLiteConnection(ConnectionString))
            {
                conn.Open();

                // Включаем поддержку внешних ключей
                using (SQLiteCommand pragma = new SQLiteCommand("PRAGMA foreign_keys = ON;", conn))
                    pragma.ExecuteNonQuery();

                // Вспомогательный метод для выполнения SQL с обработкой ошибок
                void Execute(string sql)
                {
                    try
                    {
                        using (var cmd = new SQLiteCommand(sql, conn))
                            cmd.ExecuteNonQuery();
                    }
                    catch (SQLiteException ex)
                    {
                        // Игнорируем "table already exists" (код ошибки 1 — generic, но обычно это оно)
                        if (ex.ErrorCode != 1 && !ex.Message.Contains("already exists"))
                            throw;
                    }
                }

                // Создание всех таблиц (IF NOT EXISTS — безопасно)
                string createTablesSql = @"
CREATE TABLE IF NOT EXISTS Roles (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, FIO TEXT NOT NULL, Login TEXT NOT NULL UNIQUE, Password TEXT NOT NULL, RoleId INTEGER NOT NULL, Specialization TEXT, Grade TEXT, FOREIGN KEY(RoleId) REFERENCES Roles(Id));
CREATE TABLE IF NOT EXISTS Brigades (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS BrigadeMembers (BrigadeId INTEGER NOT NULL, UserId INTEGER NOT NULL, PRIMARY KEY(BrigadeId, UserId), FOREIGN KEY(BrigadeId) REFERENCES Brigades(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS Clients (Id INTEGER PRIMARY KEY AUTOINCREMENT, FIO TEXT NOT NULL, Phone TEXT, Address TEXT);
CREATE TABLE IF NOT EXISTS ProjectSeasonality (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS ProjectStatuses (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS Projects (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Description TEXT, ClientId INTEGER NOT NULL, BrigadeId INTEGER, StatusId INTEGER NOT NULL, SeasonalityId INTEGER NOT NULL, PlannedBudget REAL DEFAULT 0, ActualBudget REAL DEFAULT 0, StartDate TEXT, EndDate TEXT, FOREIGN KEY(ClientId) REFERENCES Clients(Id), FOREIGN KEY(BrigadeId) REFERENCES Brigades(Id) ON DELETE SET NULL, FOREIGN KEY(StatusId) REFERENCES ProjectStatuses(Id), FOREIGN KEY(SeasonalityId) REFERENCES ProjectSeasonality(Id));
CREATE TABLE IF NOT EXISTS ProjectMembers (ProjectId INTEGER NOT NULL, UserId INTEGER NOT NULL, PRIMARY KEY(ProjectId, UserId), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id));
CREATE TABLE IF NOT EXISTS WorkOrders (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, UserId INTEGER NOT NULL, WorkDate TEXT NOT NULL, PlannedHours REAL DEFAULT 0, ActualHours REAL DEFAULT 0, Comment TEXT, Status TEXT NOT NULL, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(UserId) REFERENCES Users(Id));
CREATE TABLE IF NOT EXISTS WorkCalendar (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, WorkDate TEXT NOT NULL, DayType TEXT NOT NULL, ProjectId INTEGER, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE SET NULL);
CREATE TABLE IF NOT EXISTS Materials (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Unit TEXT NOT NULL, Price REAL NOT NULL CHECK(Price >= 0));
CREATE TABLE IF NOT EXISTS MaterialMovements (Id INTEGER PRIMARY KEY AUTOINCREMENT, MaterialId INTEGER NOT NULL, MovementType TEXT NOT NULL, Quantity REAL NOT NULL CHECK(Quantity > 0), Price REAL NOT NULL CHECK(Price >= 0), ProjectId INTEGER, MovementDate TEXT NOT NULL, AccountantId INTEGER NOT NULL, FOREIGN KEY(MaterialId) REFERENCES Materials(Id), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE SET NULL, FOREIGN KEY(AccountantId) REFERENCES Users(Id));
CREATE TABLE IF NOT EXISTS MaterialStocks (Id INTEGER PRIMARY KEY AUTOINCREMENT, MaterialId INTEGER NOT NULL UNIQUE, Quantity REAL DEFAULT 0, MinQuantity REAL DEFAULT 0, FOREIGN KEY(MaterialId) REFERENCES Materials(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS ExpenseCategories (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS Expenses (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, CategoryId INTEGER NOT NULL, Amount REAL NOT NULL CHECK(Amount >= 0), ExpenseDate TEXT NOT NULL, Comment TEXT, WorkerId INTEGER, CreatedBy INTEGER NOT NULL, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(CategoryId) REFERENCES ExpenseCategories(Id), FOREIGN KEY(WorkerId) REFERENCES Users(Id) ON DELETE SET NULL, FOREIGN KEY(CreatedBy) REFERENCES Users(Id));
CREATE TABLE IF NOT EXISTS SalaryHistory (Id INTEGER PRIMARY KEY AUTOINCREMENT, WorkerId INTEGER NOT NULL, ProjectId INTEGER NOT NULL, Amount REAL NOT NULL, PayDate TEXT NOT NULL, FOREIGN KEY(WorkerId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS DocumentTypes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS Documents (Id INTEGER PRIMARY KEY AUTOINCREMENT, ProjectId INTEGER NOT NULL, DocumentTypeId INTEGER NOT NULL, FilePath TEXT NOT NULL, CreatedDate TEXT DEFAULT (datetime('now','localtime')), FOREIGN KEY(ProjectId) REFERENCES Projects(Id) ON DELETE CASCADE, FOREIGN KEY(DocumentTypeId) REFERENCES DocumentTypes(Id));
CREATE TABLE IF NOT EXISTS Notifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, Message TEXT NOT NULL, Type TEXT NOT NULL, CreatedDate TEXT DEFAULT (datetime('now','localtime')), RelatedProjectId INTEGER, FOREIGN KEY(UserId) REFERENCES Users(Id) ON DELETE CASCADE, FOREIGN KEY(RelatedProjectId) REFERENCES Projects(Id) ON DELETE SET NULL);
CREATE TABLE IF NOT EXISTS Equipment (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Model TEXT);
CREATE TABLE IF NOT EXISTS MaintenanceTypes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS MaintenanceSchedules (Id INTEGER PRIMARY KEY AUTOINCREMENT, EquipmentId INTEGER NOT NULL, TypeId INTEGER NOT NULL, NextDate TEXT NOT NULL, Period TEXT NOT NULL, SeasonalityId INTEGER, ResponsibleUserId INTEGER, Status TEXT NOT NULL, FOREIGN KEY(EquipmentId) REFERENCES Equipment(Id) ON DELETE CASCADE, FOREIGN KEY(TypeId) REFERENCES MaintenanceTypes(Id), FOREIGN KEY(SeasonalityId) REFERENCES ProjectSeasonality(Id) ON DELETE SET NULL, FOREIGN KEY(ResponsibleUserId) REFERENCES Users(Id) ON DELETE SET NULL);
";
                Execute(createTablesSql);

                // Вставка начальных данных — все с OR IGNORE и подзапросами для ID
                Execute("INSERT OR IGNORE INTO Roles (Name) VALUES ('Администратор'),('Бухгалтер'),('Рабочий');");

                Execute(@"
INSERT OR IGNORE INTO Users (FIO, Login, Password, RoleId, Specialization, Grade) VALUES
('Иванов Иван Иванович','1','1',(SELECT Id FROM Roles WHERE Name='Администратор'),'Руководитель',NULL),
('Смирнова Елена Петровна','2','2',(SELECT Id FROM Roles WHERE Name='Бухгалтер'),'Главный бухгалтер',NULL),
('Петров Алексей Сергеевич','3','3',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Бригадир','I группа'),
('Сидоров Дмитрий Николаевич','worker2','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник АПС','III разряд'),
('Козлов Артём Васильевич','worker3','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник СОУЭ','II разряд'),
('Фёдорова Ольга Ивановна','worker4','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Помощник монтажника',NULL),
('Михайлов Павел Андреевич','worker5','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Электрик','V группа'),
('Николаева Анна Сергеевна','worker6','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник','I разряд'),
('Григорьев Роман Олегович','worker7','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Сварщик-монтажник','Высший'),
('Кузнецова Дарья Максимовна','worker8','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник','II разряд'),
('Орлов Никита Ильич','worker9','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник','III разряд'),
('Зайцев Даниил Романович','worker10','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Помощник',NULL),
('Попова Алина Дмитриевна','worker11','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник','I разряд'),
('Соколов Матвей Тимофеевич','worker12','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Электрик','IV группа'),
('Морозова Екатерина Ильинична','worker13','123',(SELECT Id FROM Roles WHERE Name='Рабочий'),'Монтажник','II разряд');");

                Execute(@"
INSERT OR IGNORE INTO Brigades (Name) VALUES
('Бригада №1 Чистополь'),('Бригада №2 Луч'),('Бригада №3 Ромашкино'),('Бригада №4 Галактионово'),
('Бригада №5 Данауровка'),('Бригада №6 Кутлушкино'),('Аварийная бригада'),('Бригада огнезащиты');");

                // BrigadeMembers — используем подзапросы
                Execute(@"
INSERT OR IGNORE INTO BrigadeMembers (BrigadeId, UserId) VALUES
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = '3')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker3')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker5')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker6')),
-- добавь остальные связи по аналогии
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker3'));");

                Execute(@"
INSERT OR IGNORE INTO Clients (FIO, Phone, Address) VALUES
('МБОУ СОШ №1','+7(84342)5-11-22','г.Чистополь, ул.Ленина, д.38'),
('МБОУ СОШ №5','+7(84342)5-12-34','г.Чистополь, ул.Гагарина, д.25'),
('Детский сад №10 «Солнышко»','+7(84342)5-55-66','г.Чистополь, ул.К.Маркса, д.70');");

                Execute("INSERT OR IGNORE INTO ProjectSeasonality (Name) VALUES ('Круглогодично'),('Весна-Осень'),('Зима'),('Лето');");

                Execute("INSERT OR IGNORE INTO ProjectStatuses (Name) VALUES ('Планируется'),('В работе'),('На проверке'),('Сдан'),('Приостановлен');");

                Execute(@"
INSERT OR IGNORE INTO Projects (Name, Description, ClientId, BrigadeId, StatusId, SeasonalityId, PlannedBudget, ActualBudget, StartDate, EndDate) VALUES
('Монтаж АПС в СОШ №1','Адресная система Болид',
 (SELECT Id FROM Clients WHERE FIO = 'МБОУ СОШ №1'),
 (SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'),
 (SELECT Id FROM ProjectStatuses WHERE Name = 'В работе'),
 (SELECT Id FROM ProjectSeasonality WHERE Name = 'Круглогодично'),
 1850000,980000,'2025-03-01',NULL),
('Монтаж АПС в СОШ №5','Система Болид',
 (SELECT Id FROM Clients WHERE FIO = 'МБОУ СОШ №5'),
 (SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'),
 (SELECT Id FROM ProjectStatuses WHERE Name = 'В работе'),
 (SELECT Id FROM ProjectSeasonality WHERE Name = 'Круглогодично'),
 1250000,600000,'2025-02-10',NULL),
('Установка громкоговорителей в детсад','Громкоговорители',
 (SELECT Id FROM Clients WHERE FIO = 'Детский сад №10 «Солнышко»'),
 (SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'),
 (SELECT Id FROM ProjectStatuses WHERE Name = 'В работе'),
 (SELECT Id FROM ProjectSeasonality WHERE Name = 'Круглогодично'),
 800000,400000,'2025-01-15',NULL);");

                // ProjectMembers
                Execute(@"
INSERT OR IGNORE INTO ProjectMembers (ProjectId, UserId) VALUES
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker3')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'), (SELECT Id FROM Users WHERE Login = 'worker5')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'), (SELECT Id FROM Users WHERE Login = 'worker6')),
((SELECT Id FROM Projects WHERE Name = 'Установка громкоговорителей в детсад'), (SELECT Id FROM Users WHERE Login = 'worker7'));");

                // WorkOrders
                Execute(@"
INSERT OR IGNORE INTO WorkOrders (ProjectId, UserId, WorkDate, PlannedHours, ActualHours, Comment, Status) VALUES
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker2'),'2025-03-10',8,8,'Монтаж шлейфов 1 этаж','Выполнено'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker3'),'2025-03-10',8,7.5,'Прокладка кабеля','Выполнено'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'), (SELECT Id FROM Users WHERE Login = 'worker4'),'2025-03-11',8,8,'Установка извещателей','Выполнено'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'), (SELECT Id FROM Users WHERE Login = 'worker5'),'2025-02-15',10,10,'Обработка балок','Выполнено'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'), (SELECT Id FROM Users WHERE Login = 'worker6'),'2025-02-15',10,9,'Нанесение состава','Выполнено'),
((SELECT Id FROM Projects WHERE Name = 'Установка громкоговорителей в детсад'), (SELECT Id FROM Users WHERE Login = 'worker7'),'2025-01-25',6,6,'Установка громкоговорителей','Выполнено');");

                // WorkCalendar
                Execute(@"
INSERT OR IGNORE INTO WorkCalendar (UserId, WorkDate, DayType, ProjectId) VALUES
((SELECT Id FROM Users WHERE Login = 'worker2'),'2025-03-10','Смена',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1')),
((SELECT Id FROM Users WHERE Login = 'worker2'),'2025-03-11','Смена',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1')),
((SELECT Id FROM Users WHERE Login = 'worker3'),'2025-03-10','Смена',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1')),
((SELECT Id FROM Users WHERE Login = 'worker5'),'2025-02-15','Смена',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5')),
((SELECT Id FROM Users WHERE Login = 'worker6'),'2025-02-15','Смена',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5')),
((SELECT Id FROM Users WHERE Login = 'worker7'),'2025-01-25','Смена',(SELECT Id FROM Projects WHERE Name = 'Установка громкоговорителей в детсад'));");

                // Materials
                Execute(@"
INSERT OR IGNORE INTO Materials (Name, Unit, Price) VALUES
('Кабель КСПВ 2x0.5','м',28.5),
('Извещатель ИП212-141М','шт',1250),
('Огнезащитный состав Феникс','кг',380),
('Громкоговоритель 6Вт','шт',890);");

                // MaterialMovements
                Execute(@"
INSERT OR IGNORE INTO MaterialMovements (MaterialId, MovementType, Quantity, Price, ProjectId, MovementDate, AccountantId) VALUES
((SELECT Id FROM Materials WHERE Name = 'Кабель КСПВ 2x0.5'),'Приход',5000,28.5,NULL,'2025-01-10',(SELECT Id FROM Users WHERE Login = '2')),
((SELECT Id FROM Materials WHERE Name = 'Извещатель ИП212-141М'),'Расход',180,1250,(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),'2025-03-05',(SELECT Id FROM Users WHERE Login = '2')),
((SELECT Id FROM Materials WHERE Name = 'Огнезащитный состав Феникс'),'Расход',1200,380,(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'),'2025-02-12',(SELECT Id FROM Users WHERE Login = '2')),
((SELECT Id FROM Materials WHERE Name = 'Громкоговоритель 6Вт'),'Расход',25,890,(SELECT Id FROM Projects WHERE Name = 'Установка громкоговорителей в детсад'),'2025-01-25',(SELECT Id FROM Users WHERE Login = '2'));");

                // MaterialStocks
                Execute(@"
INSERT OR IGNORE INTO MaterialStocks (MaterialId, Quantity, MinQuantity) VALUES
((SELECT Id FROM Materials WHERE Name = 'Кабель КСПВ 2x0.5'),4820,500),
((SELECT Id FROM Materials WHERE Name = 'Извещатель ИП212-141М'),122,20),
((SELECT Id FROM Materials WHERE Name = 'Огнезащитный состав Феникс'),2800,300),
((SELECT Id FROM Materials WHERE Name = 'Громкоговоритель 6Вт'),65,10);");

                Execute("INSERT OR IGNORE INTO ExpenseCategories (Name) VALUES ('Зарплата'),('Материалы'),('Транспорт');");

                Execute(@"
INSERT OR IGNORE INTO Expenses (ProjectId, CategoryId, Amount, ExpenseDate, Comment, WorkerId, CreatedBy) VALUES
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),(SELECT Id FROM ExpenseCategories WHERE Name = 'Зарплата'),320000,'2025-03-20','Зарплата март',NULL,(SELECT Id FROM Users WHERE Login = '2')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'),(SELECT Id FROM ExpenseCategories WHERE Name = 'Материалы'),456000,'2025-02-20','Огнезащита',NULL,(SELECT Id FROM Users WHERE Login = '2')),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),(SELECT Id FROM ExpenseCategories WHERE Name = 'Транспорт'),68000,'2025-03-15','Транспорт',NULL,(SELECT Id FROM Users WHERE Login = '2'));");

                Execute(@"
INSERT OR IGNORE INTO SalaryHistory (WorkerId, ProjectId, Amount, PayDate) VALUES
((SELECT Id FROM Users WHERE Login = 'worker2'),(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),95000,'2025-03-20'),
((SELECT Id FROM Users WHERE Login = 'worker3'),(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),88000,'2025-03-20'),
((SELECT Id FROM Users WHERE Login = 'worker4'),(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),82000,'2025-03-20');");

                Execute("INSERT OR IGNORE INTO DocumentTypes (Name) VALUES ('Проект'),('Смета'),('Акт');");

                Execute(@"
INSERT OR IGNORE INTO Documents (ProjectId, DocumentTypeId, FilePath) VALUES
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),(SELECT Id FROM DocumentTypes WHERE Name = 'Проект'),'Projects/1/project.pdf'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1'),(SELECT Id FROM DocumentTypes WHERE Name = 'Акт'),'Projects/1/act.pdf'),
((SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5'),(SELECT Id FROM DocumentTypes WHERE Name = 'Смета'),'Projects/2/smeta.pdf');");

                Execute(@"
INSERT OR IGNORE INTO Notifications (UserId, Message, Type, RelatedProjectId) VALUES
((SELECT Id FROM Users WHERE Login = '3'),'Новый объект: СОШ №1','Информация',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №1')),
((SELECT Id FROM Users WHERE Login = '2'),'Требуется оплата по проекту 2','Срочно',(SELECT Id FROM Projects WHERE Name = 'Монтаж АПС в СОШ №5')),
((SELECT Id FROM Users WHERE Login = 'worker2'),'Материалы на исходе (кабель)','Предупреждение',NULL);");

                Execute(@"
INSERT OR IGNORE INTO Equipment (Name, Model) VALUES
('ГАЗель Next','A21R32'),
('Ford Transit','Custom');");

                Execute("INSERT OR IGNORE INTO MaintenanceTypes (Name) VALUES ('ТО-1'),('ТО-2');");

                Execute(@"
INSERT OR IGNORE INTO MaintenanceSchedules (EquipmentId, TypeId, NextDate, Period, SeasonalityId, ResponsibleUserId, Status) VALUES
((SELECT Id FROM Equipment WHERE Name = 'ГАЗель Next'),(SELECT Id FROM MaintenanceTypes WHERE Name = 'ТО-1'),'2025-06-01','Ежемесячно',NULL,(SELECT Id FROM Users WHERE Login = '3'),'Запланировано'),
((SELECT Id FROM Equipment WHERE Name = 'Ford Transit'),(SELECT Id FROM MaintenanceTypes WHERE Name = 'ТО-2'),'2025-09-15','Раз в год',NULL,(SELECT Id FROM Users WHERE Login = '3'),'Запланировано');");
            }
        }
    }
}