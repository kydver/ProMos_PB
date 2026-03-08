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
CREATE TABLE IF NOT EXISTS Notifications (
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId            INTEGER NOT NULL,
    Message           TEXT NOT NULL,
    Type              TEXT NOT NULL,
    CreatedDate       TEXT DEFAULT (datetime('now','localtime')),
    RelatedProjectId  INTEGER,
    IsRead            INTEGER DEFAULT 0,   -- добавлен столбец для прочитанных/непрочитанных
    FOREIGN KEY(UserId)          REFERENCES Users(Id)   ON DELETE CASCADE,
    FOREIGN KEY(RelatedProjectId) REFERENCES Projects(Id) ON DELETE SET NULL
);CREATE TABLE IF NOT EXISTS Equipment (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL, Model TEXT);
CREATE TABLE IF NOT EXISTS MaintenanceTypes (Id INTEGER PRIMARY KEY AUTOINCREMENT, Name TEXT NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS MaintenanceSchedules (Id INTEGER PRIMARY KEY AUTOINCREMENT, EquipmentId INTEGER NOT NULL, TypeId INTEGER NOT NULL, NextDate TEXT NOT NULL, Period TEXT NOT NULL, SeasonalityId INTEGER, ResponsibleUserId INTEGER, Status TEXT NOT NULL, FOREIGN KEY(EquipmentId) REFERENCES Equipment(Id) ON DELETE CASCADE, FOREIGN KEY(TypeId) REFERENCES MaintenanceTypes(Id), FOREIGN KEY(SeasonalityId) REFERENCES ProjectSeasonality(Id) ON DELETE SET NULL, FOREIGN KEY(ResponsibleUserId) REFERENCES Users(Id) ON DELETE SET NULL);
CREATE TABLE IF NOT EXISTS Incomes (
        Id          INTEGER PRIMARY KEY AUTOINCREMENT,
        ProjectId   INTEGER,
        Amount      REAL NOT NULL CHECK(Amount > 0),
        IncomeDate  TEXT NOT NULL,
        Comment     TEXT,
        CreatedBy   INTEGER NOT NULL,
        FOREIGN KEY(ProjectId)  REFERENCES Projects(Id) ON DELETE SET NULL,
        FOREIGN KEY(CreatedBy)  REFERENCES Users(Id)
    );
";
                Execute(createTablesSql);

                // Добавляем столбец IsRead, если его ещё нет (безопасно)
                // Проверяем наличие столбца
                bool hasIsRead = false;
                using (var cmdCheck = new SQLiteCommand("PRAGMA table_info(Notifications)", conn))
                using (var reader = cmdCheck.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        if (reader.GetString(1) == "IsRead") // имя столбца
                        {
                            hasIsRead = true;
                            break;
                        }
                    }
                }

                if (!hasIsRead)
                {
                    Execute("ALTER TABLE Notifications ADD COLUMN IsRead INTEGER DEFAULT 0;");
                }

                // Добавляем индексы (безопасно)
                Execute("CREATE INDEX IF NOT EXISTS idx_notifications_userid ON Notifications(UserId);");
                Execute("CREATE INDEX IF NOT EXISTS idx_notifications_isread ON Notifications(IsRead);");
                Execute("CREATE INDEX IF NOT EXISTS idx_notifications_createddate ON Notifications(CreatedDate DESC);");

                if (dbWasCreated)
                {
                    Execute(createTablesSql);

                    // Вставка начальных данных — ТОЛЬКО если БД создана заново (чтобы избежать дублирования)
                    if (dbWasCreated)
                    {
                        Execute("INSERT OR IGNORE INTO Roles (Name) VALUES ('Администратор'),('Бухгалтер'),('Рабочий');");
                        Execute(@"
INSERT OR IGNORE INTO Users (FIO, Login, Password, RoleId, Specialization, Grade) VALUES
('Иванов Иван Иванович',    '1',     '1',  (SELECT Id FROM Roles WHERE Name='Администратор'), 'Руководитель',         NULL),
('Смирнова Елена Петровна', '2',       '2',    (SELECT Id FROM Roles WHERE Name='Бухгалтер'),    'Главный бухгалтер',    NULL),
('Петров Алексей Сергеевич','3',     '3',       (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Бригадир',             'I группа'),
('Сидоров Дмитрий Николаевич', 'worker1',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник АПС',        'III разряд'),
('Козлов Артём Васильевич',    'worker2',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник СОУЭ',       'II разряд'),
('Фёдорова Ольга Ивановна',    'worker3',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Помощник монтажника',  NULL),
('Михайлов Павел Андреевич',   'worker4',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электрик',             'V группа'),
('Николаева Анна Сергеевна',   'worker5',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник',            'I разряд'),
('Григорьев Роман Олегович',   'worker6',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Сварщик-монтажник',    'Высший'),
('Кузнецова Дарья Максимовна', 'worker7',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник ОПС',        'II разряд'),
('Соколов Матвей Тимофеевич',  'worker8',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электромонтёр',        'IV группа'),
('Морозова Екатерина Ильинична','worker9',  '123',    (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник АПС',        'III разряд'),
('Волков Сергей Александрович','worker10', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Бригадир',             'I группа'),
('Попова Мария Викторовна',    'worker11', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Помощник',             NULL),
('Лебедев Дмитрий Юрьевич',    'worker12', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Сварщик',              'IV разряд'),
('Ковалева Светлана Павловна', 'worker13', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник СОУЭ',       'II разряд'),
('Новиков Андрей Петрович',    'worker14', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электрик',             'V группа'),
('Зайцева Ольга Сергеевна',    'worker15', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник',            'I разряд'),
('Смирнов Владимир Иванович',  'worker16', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Бригадир аварийной',   NULL),
('Васильева Татьяна Николаевна','worker17','123',      (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Помощник',             NULL),
('Орлов Никита Ильич',         'worker18', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник огнезащиты', 'III разряд'),
('Киселёва Ирина Михайловна',  'worker19', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник АПС',        'II разряд'),
('Макаров Денис Олегович',     'worker20', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электромонтёр',        'IV группа'),
('Егорова Анастасия Дмитриевна','worker21','123',      (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Сварщик',              'Высший'),
('Филиппов Константин Сергеевич','worker22','123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Бригадир',             'I группа'),
('Романова Юлия Александровна','worker23', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник',            'I разряд'),
('Беляев Артём Владимирович',  'worker24', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электрик',             'V группа'),
('Громова Екатерина Валерьевна','worker25','123',      (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Помощник монтажника',  NULL),
('Тимофеев Павел Андреевич',   'worker26', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник СОУЭ',       'III разряд'),
('Чернова Марина Игоревна',    'worker27', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Монтажник огнезащиты', NULL),
('Дмитриев Алексей Николаевич','worker28','123',       (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Бригадир',             'II группа'),
('Степанова Ольга Викторовна', 'worker29', '123',     (SELECT Id FROM Roles WHERE Name='Рабочий'),      'Электрик',             'IV группа');
");
                        Execute(@"
INSERT OR IGNORE INTO Brigades (Name) VALUES
('Бригада №1 Чистополь'),
('Бригада №2 Луч'),
('Бригада №3 Ромашкино'),
('Бригада №4 Галактионово'),
('Бригада №5 Данауровка'),
('Бригада №6 Кутлушкино'),
('Аварийная бригада'),
('Бригада огнезащиты'),
('Бригада №7 Монтаж'),
('Бригада №8 СОУЭ'),
('Бригада №9 Электрика'),
('Бригада №10 Универсальная');
");
                        Execute(@"
INSERT OR IGNORE INTO BrigadeMembers (BrigadeId, UserId) VALUES
-- Бригада №1 Чистополь (6 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'brig1')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker1')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker3')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker5')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker9')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №1 Чистополь'), (SELECT Id FROM Users WHERE Login = 'worker19')),

-- Бригада №2 Луч (5 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker7')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker13')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker21')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №2 Луч'), (SELECT Id FROM Users WHERE Login = 'worker25')),

-- Бригада №3 Ромашкино (5 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'), (SELECT Id FROM Users WHERE Login = 'worker6')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'), (SELECT Id FROM Users WHERE Login = 'worker11')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'), (SELECT Id FROM Users WHERE Login = 'worker15')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'), (SELECT Id FROM Users WHERE Login = 'worker23')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №3 Ромашкино'), (SELECT Id FROM Users WHERE Login = 'worker29')),

-- Бригада №4 Галактионово (5 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №4 Галактионово'), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №4 Галактионово'), (SELECT Id FROM Users WHERE Login = 'worker8')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №4 Галактионово'), (SELECT Id FROM Users WHERE Login = 'worker12')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №4 Галактионово'), (SELECT Id FROM Users WHERE Login = 'worker20')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №4 Галактионово'), (SELECT Id FROM Users WHERE Login = 'worker24')),

-- Бригада огнезащиты (6 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker18')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker27')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker10')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker16')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker22')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада огнезащиты'), (SELECT Id FROM Users WHERE Login = 'worker28')),

-- Аварийная бригада (6 человек)
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker16')),
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker26')),
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker14')),
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker17')),
((SELECT Id FROM Brigades WHERE Name = 'Аварийная бригада'), (SELECT Id FROM Users WHERE Login = 'worker30')),

-- Бригада №7 Монтаж (5 человек) и т.д. — можно продолжить
((SELECT Id FROM Brigades WHERE Name = 'Бригада №7 Монтаж'), (SELECT Id FROM Users WHERE Login = 'worker8')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №7 Монтаж'), (SELECT Id FROM Users WHERE Login = 'worker12')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №7 Монтаж'), (SELECT Id FROM Users WHERE Login = 'worker20')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №7 Монтаж'), (SELECT Id FROM Users WHERE Login = 'worker24')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №7 Монтаж'), (SELECT Id FROM Users WHERE Login = 'worker28')),

-- Бригада №8 СОУЭ (5 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №8 СОУЭ'), (SELECT Id FROM Users WHERE Login = 'worker13')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №8 СОУЭ'), (SELECT Id FROM Users WHERE Login = 'worker19')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №8 СОУЭ'), (SELECT Id FROM Users WHERE Login = 'worker23')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №8 СОУЭ'), (SELECT Id FROM Users WHERE Login = 'worker27')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №8 СОУЭ'), (SELECT Id FROM Users WHERE Login = 'worker29')),

-- Бригада №9 Электрика (4 человека)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №9 Электрика'), (SELECT Id FROM Users WHERE Login = 'worker14')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №9 Электрика'), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №9 Электрика'), (SELECT Id FROM Users WHERE Login = 'worker24')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №9 Электрика'), (SELECT Id FROM Users WHERE Login = 'worker8')),

-- Бригада №10 Универсальная (5 человек)
((SELECT Id FROM Brigades WHERE Name = 'Бригада №10 Универсальная'), (SELECT Id FROM Users WHERE Login = 'worker17')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №10 Универсальная'), (SELECT Id FROM Users WHERE Login = 'worker21')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №10 Универсальная'), (SELECT Id FROM Users WHERE Login = 'worker25')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №10 Универсальная'), (SELECT Id FROM Users WHERE Login = 'worker11')),
((SELECT Id FROM Brigades WHERE Name = 'Бригада №10 Универсальная'), (SELECT Id FROM Users WHERE Login = 'worker15'));
");
                        Execute(@"
INSERT OR IGNORE INTO Clients (FIO, Phone, Address) VALUES
('МБОУ СОШ №1',                        '+7(84342)5-11-22', 'г.Чистополь, ул.Ленина, д.38'),
('МБОУ СОШ №5',                        '+7(84342)5-12-34', 'г.Чистополь, ул.Гагарина, д.25'),
('Детский сад №10 «Солнышко»',         '+7(84342)5-55-66', 'г.Чистополь, ул.К.Маркса, д.70'),
('МБОУ СОШ №3 им. Пушкина',            '+7(84342)3-45-67', 'г.Чистополь, ул. Бебеля, 12'),
('Детский сад №7 «Колокольчик»',       '+7(84342)6-78-90', 'г.Чистополь, пер. Советский, 5'),
('Администрация Чистопольского района','+7(84342)2-10-11', 'г.Чистополь, пл. Ленина, 1'),
('МБУЗ Центральная районная больница', '+7(84342)5-20-30', 'г.Чистополь, ул. Карла Маркса, 45'),
('МБОУ СОШ №8',                        '+7(84342)7-12-34', 'с. Ромашкино, ул. Центральная, 10'),
('Детский сад №15 «Теремок»',          '+7(84342)8-90-12', 'г.Чистополь, ул. Молодёжная, 3'),
('ООО «ЧистопольАгро»',                '+7(917)123-45-67', 'Чистопольский р-н, с. Данауровка'),
('МБОУ СОШ №2',                        '+7(84342)4-56-78', 'г.Чистополь, ул. Толстого, 22'),
('Поликлиника №2',                     '+7(84342)9-87-65', 'г.Чистополь, ул. Гоголя, 8'),
('МБОУ СОШ №6',                        '+7(84342)3-21-09', 'с. Галактионово, ул. Школьная, 1'),
('Детский сад №3 «Малыш»',             '+7(84342)6-54-32', 'г.Чистополь, ул. Пушкина, 17'),
('МУП «Чистопольводоканал»',           '+7(84342)5-43-21', 'г.Чистополь, ул. Водопроводная, 9'),
('МБОУ СОШ №9',                        '+7(84342)7-89-01', 'с. Кутлушкино, ул. Лесная, 4'),
('Больница скорой помощи',             '+7(84342)2-34-56', 'г.Чистополь, ул. Мира, 33'),
('ООО «Огнезащита Плюс»',              '+7(917)987-65-43', 'г.Чистополь, промзона'),
('МБОУ СОШ №4',                        '+7(84342)8-76-54', 'г.Чистополь, ул. Советская, 55'),
('Детский сад №12 «Звёздочка»',        '+7(84342)4-32-10', 'г.Чистополь, мкр. Северный'),
('МУ «Управление образования»',        '+7(84342)5-67-89', 'г.Чистополь, ул. Ленина, 2'),
('МБОУ СОШ №10',                       '+7(84342)9-01-23', 'с. Билярск, ул. Школьная'),
('Поликлиника №1',                     '+7(84342)6-78-90', 'г.Чистополь, ул. Карла Маркса, 100'),
('ООО «Монтаж-Сервис»',                '+7(917)456-78-90', 'г.Чистополь, ул. Промышленная'),
('МБОУ СОШ №11',                       '+7(84342)3-45-67', 'с. Старое Мокшино');
");
                        Execute("INSERT OR IGNORE INTO ProjectSeasonality (Name) VALUES ('Круглогодично'),('Весна-Осень'),('Зима'),('Лето');");
                        Execute("INSERT OR IGNORE INTO ProjectStatuses (Name) VALUES ('Планируется'),('В работе'),('На проверке'),('Сдан'),('Приостановлен');");
                        Execute(@"
INSERT OR IGNORE INTO Projects 
    (Name, Description, ClientId, BrigadeId, StatusId, SeasonalityId, PlannedBudget, ActualBudget, StartDate, EndDate) VALUES
('Монтаж АПС в СОШ №1',               'Адресная система Болид',               (SELECT Id FROM Clients LIMIT 1 OFFSET 0),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 0),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1850000, 1240000, '2025-03-01', NULL),
('Монтаж АПС в СОШ №5',               'Адресная система Болид',               (SELECT Id FROM Clients LIMIT 1 OFFSET 1),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 1),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1320000,  890000, '2025-02-10', NULL),
('СОУЭ в детском саду №10 «Солнышко»','Громкоговорители + световое оповещение',(SELECT Id FROM Clients LIMIT 1 OFFSET 2),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 2),  (SELECT Id FROM ProjectStatuses WHERE Name='На проверке'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'),  820000,  670000, '2025-01-15', '2025-05-20'),
('Огнезащита металлоконструкций СОШ №3','Огнезащитный состав + покраска',     (SELECT Id FROM Clients LIMIT 1 OFFSET 3),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 7),  (SELECT Id FROM ProjectStatuses WHERE Name='Сдан'),             (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'),   980000,  980000, '2024-09-10', '2024-12-20'),
('Монтаж АПС в ЦРБ',                  'Адресная система на 6 корпусов',       (SELECT Id FROM Clients LIMIT 1 OFFSET 6),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 3),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 3450000, 1980000, '2025-06-05', NULL),
('СОУЭ в детском саду №7',            'Оповещение + сирены',                  (SELECT Id FROM Clients LIMIT 1 OFFSET 4),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 9),  (SELECT Id FROM ProjectStatuses WHERE Name='Планируется'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Лето'),          680000,        0, '2026-06-01', NULL),
('Аварийный ремонт АПС в СОШ №2',     'Замена шлейфов и извещателей',         (SELECT Id FROM Clients LIMIT 1 OFFSET 10), (SELECT Id FROM Brigades LIMIT 1 OFFSET 6),  (SELECT Id FROM ProjectStatuses WHERE Name='Приостановлен'),   (SELECT Id FROM ProjectSeasonality WHERE Name='Зима'),          480000,  145000, '2026-01-15', NULL),
('Монтаж АПС в СОШ №8',               'Адресная система Болид',               (SELECT Id FROM Clients LIMIT 1 OFFSET 7),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 8),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1580000, 1050000, '2025-04-20', NULL),
('Огнезащита несущих конструкций в поликлинике №2', 'Покрытие Феникс', (SELECT Id FROM Clients LIMIT 1 OFFSET 11), (SELECT Id FROM Brigades LIMIT 1 OFFSET 7),  (SELECT Id FROM ProjectStatuses WHERE Name='Сдан'),             (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'),   840000,  840000, '2025-10-01', '2026-01-15'),
('СОУЭ в администрации района',       'Система оповещения и громкоговорители',(SELECT Id FROM Clients LIMIT 1 OFFSET 5),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 10), (SELECT Id FROM ProjectStatuses WHERE Name='На проверке'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1150000,  780000, '2025-07-10', NULL),
('Монтаж АПС в СОШ №6',               'Адресная система на 3 этажа',          (SELECT Id FROM Clients LIMIT 1 OFFSET 12), (SELECT Id FROM Brigades LIMIT 1 OFFSET 4),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1120000,  620000, '2025-03-15', NULL),
('Огнезащита в детском саду №3',      'Огнезащитная обработка деревянных конструкций', (SELECT Id FROM Clients LIMIT 1 OFFSET 13), (SELECT Id FROM Brigades LIMIT 1 OFFSET 7), (SELECT Id FROM ProjectStatuses WHERE Name='Сдан'), (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'), 520000, 520000, '2025-08-20', '2025-11-10'),
('Монтаж СОУЭ в водоканале',          'Оповещение производственных помещений', (SELECT Id FROM Clients LIMIT 1 OFFSET 14), (SELECT Id FROM Brigades LIMIT 1 OFFSET 9),  (SELECT Id FROM ProjectStatuses WHERE Name='Планируется'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 950000,        0, '2026-03-01', NULL),
('АПС в СОШ №9',                      'Адресная система Болид',               (SELECT Id FROM Clients LIMIT 1 OFFSET 15), (SELECT Id FROM Brigades LIMIT 1 OFFSET 5),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1380000,  910000, '2025-04-10', NULL),
('СОУЭ в больнице скорой помощи',     'Система оповещения и эвакуации',      (SELECT Id FROM Clients LIMIT 1 OFFSET 16), (SELECT Id FROM Brigades LIMIT 1 OFFSET 10), (SELECT Id FROM ProjectStatuses WHERE Name='На проверке'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1850000, 1320000, '2025-09-05', NULL),
('Огнезащита в ООО «Огнезащита Плюс»','Обработка металлоконструкций цеха',   (SELECT Id FROM Clients LIMIT 1 OFFSET 17), (SELECT Id FROM Brigades LIMIT 1 OFFSET 7),  (SELECT Id FROM ProjectStatuses WHERE Name='Сдан'),             (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'),  720000,  720000, '2025-11-15', '2026-02-28'),
('Монтаж АПС в СОШ №4',               'Адресная система на 4 этажа',          (SELECT Id FROM Clients LIMIT 1 OFFSET 18), (SELECT Id FROM Brigades LIMIT 1 OFFSET 0),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1480000,  980000, '2025-05-20', NULL),
('СОУЭ в детском саду №12 «Звёздочка»','Громкоговорители + сирены',         (SELECT Id FROM Clients LIMIT 1 OFFSET 19), (SELECT Id FROM Brigades LIMIT 1 OFFSET 8),  (SELECT Id FROM ProjectStatuses WHERE Name='Планируется'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Лето'),          710000,        0, '2026-07-01', NULL),
('АПС в управлении образования',      'Адресная система в административном здании', (SELECT Id FROM Clients LIMIT 1 OFFSET 20), (SELECT Id FROM Brigades LIMIT 1 OFFSET 11), (SELECT Id FROM ProjectStatuses WHERE Name='В работе'), (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 980000,  540000, '2025-02-25', NULL),
('Монтаж АПС в СОШ №10',              'Адресная система Болид',               (SELECT Id FROM Clients LIMIT 1 OFFSET 21), (SELECT Id FROM Brigades LIMIT 1 OFFSET 2),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 1240000,  780000, '2025-03-20', NULL),
('Огнезащита в поликлинике №1',       'Покрытие несущих конструкций',         (SELECT Id FROM Clients LIMIT 1 OFFSET 22), (SELECT Id FROM Brigades LIMIT 1 OFFSET 7),  (SELECT Id FROM ProjectStatuses WHERE Name='Сдан'),             (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'),   890000,  890000, '2025-10-10', '2026-01-20'),
('СОУЭ в ООО «Монтаж-Сервис»',        'Система оповещения офиса и склада',    (SELECT Id FROM Clients LIMIT 1 OFFSET 23), (SELECT Id FROM Brigades LIMIT 1 OFFSET 9),  (SELECT Id FROM ProjectStatuses WHERE Name='На проверке'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Круглогодично'), 650000,  420000, '2025-08-15', NULL),
('Аварийный монтаж АПС в СОШ №11',    'Срочная замена оборудования',          (SELECT Id FROM Clients LIMIT 1 OFFSET 24), (SELECT Id FROM Brigades LIMIT 1 OFFSET 6),  (SELECT Id FROM ProjectStatuses WHERE Name='Приостановлен'),   (SELECT Id FROM ProjectSeasonality WHERE Name='Зима'),          560000,  180000, '2026-02-10', NULL),
('Монтаж СОУЭ в детском саду №15',    'Оповещение + световые табло',          (SELECT Id FROM Clients LIMIT 1 OFFSET 8),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 8),  (SELECT Id FROM ProjectStatuses WHERE Name='Планируется'),     (SELECT Id FROM ProjectSeasonality WHERE Name='Лето'),          740000,        0, '2026-05-15', NULL),
('Огнезащита металлоконструкций в агрофирме','Обработка складов',           (SELECT Id FROM Clients LIMIT 1 OFFSET 9),  (SELECT Id FROM Brigades LIMIT 1 OFFSET 7),  (SELECT Id FROM ProjectStatuses WHERE Name='В работе'),       (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'),  1050000,  620000, '2025-04-05', NULL);
");

                        Execute(@"
INSERT OR IGNORE INTO ProjectMembers (ProjectId, UserId) VALUES
-- Проект 1 (СОШ №1)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'brig1')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker1')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker3')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker5')),

-- Проект 2 (СОШ №5)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker7')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker13')),

-- Проект 3 (детсад Солнышко)
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker6')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker11')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker15')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker23')),

-- Проект 4 (огнезащита СОШ №3)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker18')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker27')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker22')),

-- Проект 5 (ЦРБ)
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker8')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker12')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker20')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker24')),

-- Проект 6 (детсад Колокольчик)
((SELECT Id FROM Projects WHERE Name LIKE '%Колокольчик%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker13')),
((SELECT Id FROM Projects WHERE Name LIKE '%Колокольчик%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker19')),
((SELECT Id FROM Projects WHERE Name LIKE '%Колокольчик%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker29')),

-- Проект 7 (аварийный СОШ №2)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker16')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker26')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker17')),

-- Проект 8 (СОШ №8)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker8')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker12')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker20')),

-- Проект 9 (поликлиника №2)
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker18')),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker27')),

-- Проект 10 (администрация)
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker14')),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker24')),

-- Проект 11–25 — по 2–3 человека (можно продолжить паттерн)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker5')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker9')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker1')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker3')),
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker4')),
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker8')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker10')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker16')),
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker11')),
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker15')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker7')),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker18')),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker22')),
((SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker13')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker26')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker28')),
((SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker27')),
((SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker21'));
");
                        Execute(@"
INSERT OR IGNORE INTO WorkOrders 
    (ProjectId, UserId, WorkDate, PlannedHours, ActualHours, Comment, Status) VALUES
-- Проект 1
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker1'), '2025-03-10', 8.0, 8.0, 'Монтаж шлейфов 1 этаж', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker3'), '2025-03-11', 8.0, 7.5, 'Установка извещателей', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker5'), '2025-03-12', 6.5, 6.5, 'Проверка цепей', 'Выполнено'),

-- Проект 2
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker2'), '2025-02-15', 9.0, 9.0, 'Прокладка кабеля по подвалу', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker7'), '2025-02-16', 8.0, 7.8, 'Монтаж приборов', 'Выполнено'),

-- Проект 3 (детсад)
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker6'), '2025-01-20', 7.0, 7.0, 'Установка громкоговорителей в группах', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker11'), '2025-01-21', 6.0, 5.5, 'Подключение сирен', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker15'), '2025-01-22', 5.0, 5.0, 'Тестирование оповещения', 'Выполнено'),

-- Проект 4 (огнезащита)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker18'), '2024-10-05', 8.0, 8.0, 'Нанесение состава на балки', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker27'), '2024-10-06', 8.0, 7.2, 'Покраска после огнезащиты', 'Выполнено'),

-- Проект 5 (ЦРБ) — больше нарядов
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker4'), '2025-06-15', 10.0, 9.5, 'Монтаж в главном корпусе', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker8'), '2025-06-16', 9.0, 8.8, 'Прокладка кабеля по этажам', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker12'), '2025-06-17', 8.0, 8.0, 'Установка извещателей в подвале', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker20'), '2025-06-18', 7.5, 7.0, 'Проверка цепей', 'В работе'),

-- Проект 7 (аварийный)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker16'), '2026-01-20', 6.0, 5.0, 'Срочная замена шлейфа', 'Приостановлено'),

-- Остальные проекты — по 2–3 записи
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker8'), '2025-04-25', 8.0, 8.0, 'Монтаж АПС', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker12'), '2025-04-26', 7.0, 6.5, 'Тестирование', 'Выполнено'),
-- ... и так далее — можно добавить ещё 30–40 строк по аналогии для проектов 9–25
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker14'), '2025-07-15', 7.0, 7.0, 'Установка громкоговорителей', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker10'), '2025-05-25', 8.0, 8.0, 'Монтаж извещателей', 'Выполнено'),
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), (SELECT Id FROM Users WHERE Login = 'worker11'), '2026-07-05', 6.0, 0.0, 'Планируется монтаж', 'Планируется');
");
                        Execute(@"
INSERT OR IGNORE INTO WorkCalendar (UserId, WorkDate, DayType, ProjectId) VALUES
((SELECT Id FROM Users WHERE Login = 'worker1'), '2025-03-10', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker1'), '2025-03-11', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker1'), '2025-03-12', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker3'), '2025-03-10', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker3'), '2025-03-11', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1' LIMIT 1)),

((SELECT Id FROM Users WHERE Login = 'worker2'), '2025-02-15', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker2'), '2025-02-16', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker7'), '2025-02-15', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5' LIMIT 1)),

((SELECT Id FROM Users WHERE Login = 'worker6'), '2025-01-20', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker6'), '2025-01-21', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker11'), '2025-01-20', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1)),

((SELECT Id FROM Users WHERE Login = 'worker18'), '2024-10-05', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker18'), '2024-10-06', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1)),

((SELECT Id FROM Users WHERE Login = 'worker4'), '2025-06-15', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker4'), '2025-06-16', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker8'), '2025-06-15', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker8'), '2025-06-16', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker8'), '2025-06-17', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1)),

-- Остальные — по 2–4 записи на проект/человека
((SELECT Id FROM Users WHERE Login = 'worker16'), '2026-01-20', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker16'), '2026-01-21', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker8'), '2025-04-25', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker12'), '2025-04-25', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker14'), '2025-07-15', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1)),
-- ... и ещё ~30–40 аналогичных строк для остальных проектов
((SELECT Id FROM Users WHERE Login = 'worker10'), '2025-05-25', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1)),
((SELECT Id FROM Users WHERE Login = 'worker11'), '2026-07-05', 'Смена', (SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1));
");
                        Execute(@"
INSERT OR IGNORE INTO Materials (Name, Unit, Price) VALUES
('Кабель КСПВ 2×0,5',          'м',   28.50),
('Кабель КСПВ 2×0,75',         'м',   38.00),
('Кабель КСПВ 2×1,0',          'м',   45.00),
('Извещатель пожарный ИП 212-141', 'шт', 1250.00),
('Извещатель тепловой максимальный ИП 101-1', 'шт', 680.00),
('Дымовой извещатель оптико-электронный ИП 212-142', 'шт', 1350.00),
('Огнезащитный состав для металла Феникс СС', 'кг', 380.00),
('Огнезащитная краска для дерева Феникс ДФ', 'кг', 420.00),
('Громкоговоритель настенный 6 Вт', 'шт', 890.00),
('Громкоговоритель рупорный 30 Вт', 'шт', 2450.00),
('Прибор приёмно-контрольный С2000-М', 'шт', 18500.00),
('Блок резисторный оконечный Р-10к', 'шт', 15.00),
('Коробка распределительная КР-4', 'шт', 120.00),
('Труба ПВХ гофрированная Д16 мм', 'м', 18.00),
('Кабель силовой ВВГнг(А)-LS 3×1,5', 'м', 65.00),
('Сирена светозвуковая оповещательная', 'шт', 950.00),
('Источник бесперебойного питания 12В 7Ач', 'шт', 3200.00),
('Датчик движения настенный ПИР', 'шт', 850.00),
('Кронштейн универсальный для извещателя', 'шт', 45.00),
('Шлейф пожарный сигнальный 2×0,75', 'м', 32.00),
('Модуль сопряжения МС-1 Болид', 'шт', 4200.00),
('Аккумуляторная батарея 12В 7Ач', 'шт', 1100.00);
");

                        Execute(@"
INSERT OR IGNORE INTO MaterialMovements 
    (MaterialId, MovementType, Quantity, Price, ProjectId, MovementDate, AccountantId) VALUES
-- Приходы (на склад, без проекта)
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,5%'), 'Приход', 10000, 28.5, NULL, '2025-01-08', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×1,0%'), 'Приход',  6000, 45.0, NULL, '2025-01-10', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%ИП 212-141%'), 'Приход',   800, 1250, NULL, '2025-01-15', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%Феникс СС%'),  'Приход',  4000,  380, NULL, '2025-02-01', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%громкоговоритель 6 Вт%'), 'Приход', 400, 890, NULL, '2025-02-05', (SELECT Id FROM Users WHERE Login='buh')),

-- Расходы по проектам
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,5%'), 'Расход', 3150, 28.5, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), '2025-03-08', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%ИП 212-141%'), 'Расход',  380, 1250, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), '2025-03-12', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,75%'), 'Расход', 1800, 38.0, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), '2025-02-14', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%громкоговоритель 6 Вт%'), 'Расход', 190, 890, (SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), '2025-01-18', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%Феникс СС%'),  'Расход', 1550, 380, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), '2024-10-08', (SELECT Id FROM Users WHERE Login='buh')),

((SELECT Id FROM Materials WHERE Name LIKE '%ИП 212-141%'), 'Расход',  420, 1250, (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), '2025-06-20', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×1,0%'), 'Расход', 2200, 45.0, (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), '2025-06-22', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%С2000-М%'),    'Расход',    8, 18500,(SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), '2025-06-25', (SELECT Id FROM Users WHERE Login='buh')),

-- Ещё несколько расходов на разные проекты
((SELECT Id FROM Materials WHERE Name LIKE '%громкоговоритель 30 Вт%'), 'Расход', 45, 2450, (SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), '2025-07-18', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%Феникс ДФ%'),  'Расход',  920, 420, (SELECT Id FROM Projects WHERE Name LIKE '%детском саду №3%' LIMIT 1), '2025-09-05', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%ВВГнг 3×1,5%'), 'Расход', 1450, 65, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), '2025-04-22', (SELECT Id FROM Users WHERE Login='buh')),

-- Дополнительные 15–20 строк (можно продолжить паттерн)
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,5%'), 'Расход', 1200, 28.5, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), '2025-05-28', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%Извещатель тепловой%' LIMIT 1), 'Расход', 180, 680, (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1), '2025-04-15', (SELECT Id FROM Users WHERE Login='buh')),
((SELECT Id FROM Materials WHERE Name LIKE '%Аккумуляторная%' LIMIT 1), 'Приход', 60, 1100, NULL, '2025-03-01', (SELECT Id FROM Users WHERE Login='buh')),
-- ... и т.д. — добавляй по необходимости
((SELECT Id FROM Materials WHERE Name LIKE '%Шлейф 2×0,75%' LIMIT 1), 'Расход', 2100, 32, (SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), '2025-09-12', (SELECT Id FROM Users WHERE Login='buh'));
");
                        Execute(@"
INSERT OR IGNORE INTO MaterialStocks (MaterialId, Quantity, MinQuantity) VALUES
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,5%'),     6850, 1500),
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×0,75%'),    4200, 1000),
((SELECT Id FROM Materials WHERE Name LIKE '%КСПВ 2×1,0%'),     3800,  800),
((SELECT Id FROM Materials WHERE Name LIKE '%ИП 212-141%'),      420,   80),
((SELECT Id FROM Materials WHERE Name LIKE '%ИП 101-1%'),        310,   50),
((SELECT Id FROM Materials WHERE Name LIKE '%ИП 212-142%'),      280,   60),
((SELECT Id FROM Materials WHERE Name LIKE '%Феникс СС%'),      2450,  400),
((SELECT Id FROM Materials WHERE Name LIKE '%Феникс ДФ%'),      1680,  300),
((SELECT Id FROM Materials WHERE Name LIKE '%громкоговоритель 6 Вт%'),  210,   30),
((SELECT Id FROM Materials WHERE Name LIKE '%громкоговоритель 30 Вт%'),  85,   15),
((SELECT Id FROM Materials WHERE Name LIKE '%С2000-М%'),          18,    5),
((SELECT Id FROM Materials WHERE Name LIKE '%Р-10к%'),          1200,  200),
((SELECT Id FROM Materials WHERE Name LIKE '%КР-4%'),            380,   50),
((SELECT Id FROM Materials WHERE Name LIKE '%Д16 мм%'),         5200, 1000),
((SELECT Id FROM Materials WHERE Name LIKE '%ВВГнг 3×1,5%'),    2900,  600),
((SELECT Id FROM Materials WHERE Name LIKE '%Сирена светозвуковая%'), 145,   20),
((SELECT Id FROM Materials WHERE Name LIKE '%Источник бесперебойного%'), 42,   10),
((SELECT Id FROM Materials WHERE Name LIKE '%Датчик движения%'),  190,   30),
((SELECT Id FROM Materials WHERE Name LIKE '%Кронштейн универсальный%'), 680,  100),
((SELECT Id FROM Materials WHERE Name LIKE '%Шлейф 2×0,75%'),   4100,  800),
((SELECT Id FROM Materials WHERE Name LIKE '%МС-1 Болид%'),      32,    8),
((SELECT Id FROM Materials WHERE Name LIKE '%Аккумуляторная 12В 7Ач%'), 95,   20);
");
                        Execute(@"
INSERT OR IGNORE INTO ExpenseCategories (Name) VALUES
('Зарплата'),
('Материалы'),
('Транспорт'),
('Инструменты и оборудование'),
('Питание и проживание бригады'),
('Аренда спецтехники'),
('Налоги и отчисления'),
('Прочее / непредвиденные расходы');
");
                        Execute(@"
INSERT OR IGNORE INTO Expenses
    (ProjectId, CategoryId, Amount, ExpenseDate, Comment, WorkerId, CreatedBy) VALUES
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 480000, '2025-04-05', 'Зарплата март-апрель', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 720000, '2025-03-10', 'Кабель, извещатели, приборы', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Транспорт'), 92000, '2025-03-01', 'Доставка оборудования', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Инструменты и оборудование'), 65000, '2025-03-05', 'Перфораторы, лестницы', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 380000, '2025-03-25', 'Зарплата февраль-март', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 580000, '2025-02-12', 'Кабель и аксессуары', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Транспорт'), 78000, '2025-02-08', 'Перевозка бригады', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 220000, '2025-02-10', 'Зарплата январь', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 340000, '2025-01-18', 'Громкоговорители, сирены', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Питание и проживание бригады'), 45000, '2025-01-25', 'Питание на объекте', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 620000, '2024-10-10', 'Огнезащитный состав', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 310000, '2024-12-20', 'Зарплата осень', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Прочее / непредвиденные расходы'), 28000, '2024-11-05', 'Замена повреждённого инструмента', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 920000, '2025-07-10', 'Зарплата июнь-июль', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 1850000, '2025-06-20', 'Большая партия оборудования', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Транспорт'), 180000, '2025-06-05', 'Многократные рейсы', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Аренда спецтехники'), 250000, '2025-06-15', 'Автовышка на 2 недели', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Налоги и отчисления'), 145000, '2025-07-01', 'Отчисления с зарплаты', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 420000, '2025-05-05', 'Зарплата апрель-май', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 520000, '2025-04-22', 'Кабель и извещатели', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 480000, '2025-07-20', 'Громкоговорители и блоки питания', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 280000, '2025-08-05', 'Зарплата июль', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 350000, '2025-06-01', 'Зарплата май', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Транспорт'), 68000, '2025-05-20', 'Перевозка материалов', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 320000, '2026-07-10', 'Оповещение и кабель', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 380000, '2025-04-15', 'Зарплата март-апрель', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 580000, '2025-11-05', 'Огнезащита + кабель', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 410000, '2026-01-20', 'Зарплата декабрь-январь', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Материалы'), 280000, '2025-08-10', 'Оповещение офиса и склада', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Зарплата'), 180000, '2026-02-20', 'Аварийные работы', NULL, (SELECT Id FROM Users WHERE Login='2')),
-- Дополнительные расходы на разные проекты и категории
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Транспорт'), 75000, '2025-03-18', 'Поездки в Галактионово', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Инструменты и оборудование'), 55000, '2025-04-12', 'Новые перфораторы', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Аренда спецтехники'), 160000, '2025-09-10', 'Автовышка', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Питание и проживание бригады'), 82000, '2025-05-05', 'Проживание в Данауровке', NULL, (SELECT Id FROM Users WHERE Login='2')),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1), (SELECT Id FROM ExpenseCategories WHERE Name='Прочее / непредвиденные расходы'), 42000, '2026-01-22', 'Замена повреждённого кабеля', NULL, (SELECT Id FROM Users WHERE Login='2'));
");

                        Execute(@"
INSERT OR IGNORE INTO SalaryHistory (WorkerId, ProjectId, Amount, PayDate) VALUES
-- Проект 1 (СОШ №1)
((SELECT Id FROM Users WHERE Login = 'brig1'),   (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), 120000, '2025-04-05'),
((SELECT Id FROM Users WHERE Login = 'worker1'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), 105000, '2025-04-05'),
((SELECT Id FROM Users WHERE Login = 'worker3'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1),  92000, '2025-04-05'),
((SELECT Id FROM Users WHERE Login = 'worker5'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1),  88000, '2025-04-05'),

-- Проект 2 (СОШ №5)
((SELECT Id FROM Users WHERE Login = 'worker2'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1),  98000, '2025-03-25'),
((SELECT Id FROM Users WHERE Login = 'worker7'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1),  85000, '2025-03-25'),
((SELECT Id FROM Users WHERE Login = 'worker13'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1),  78000, '2025-03-25'),

-- Проект 3 (Солнышко)
((SELECT Id FROM Users WHERE Login = 'worker6'), (SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1),  72000, '2025-02-10'),
((SELECT Id FROM Users WHERE Login = 'worker11'),(SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1),  68000, '2025-02-10'),
((SELECT Id FROM Users WHERE Login = 'worker15'),(SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1),  65000, '2025-02-10'),
((SELECT Id FROM Users WHERE Login = 'worker23'),(SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1),  62000, '2025-02-10'),

-- Проект 4 (огнезащита СОШ №3)
((SELECT Id FROM Users WHERE Login = 'worker18'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1),  95000, '2024-12-20'),
((SELECT Id FROM Users WHERE Login = 'worker27'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1),  88000, '2024-12-20'),
((SELECT Id FROM Users WHERE Login = 'worker22'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1),  92000, '2024-12-20'),

-- Проект 5 (ЦРБ) — больше выплат
((SELECT Id FROM Users WHERE Login = 'worker4'), (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 135000, '2025-07-10'),
((SELECT Id FROM Users WHERE Login = 'worker8'), (SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 118000, '2025-07-10'),
((SELECT Id FROM Users WHERE Login = 'worker12'),(SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 110000, '2025-07-10'),
((SELECT Id FROM Users WHERE Login = 'worker20'),(SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 105000, '2025-07-10'),
((SELECT Id FROM Users WHERE Login = 'worker24'),(SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1),  98000, '2025-07-10'),

-- Проект 7 (аварийный СОШ №2)
((SELECT Id FROM Users WHERE Login = 'worker16'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1),  85000, '2026-01-25'),
((SELECT Id FROM Users WHERE Login = 'worker26'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №2%' LIMIT 1),  78000, '2026-01-25'),

-- Проект 8 (СОШ №8)
((SELECT Id FROM Users WHERE Login = 'worker8'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1),  92000, '2025-05-05'),
((SELECT Id FROM Users WHERE Login = 'worker12'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1),  88000, '2025-05-05'),
((SELECT Id FROM Users WHERE Login = 'worker20'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1),  85000, '2025-05-05'),

-- Проект 9 (поликлиника №2)
((SELECT Id FROM Users WHERE Login = 'worker18'),(SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №2%' LIMIT 1),  98000, '2026-01-15'),
((SELECT Id FROM Users WHERE Login = 'worker27'),(SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №2%' LIMIT 1),  92000, '2026-01-15'),

-- Проект 10 (администрация)
((SELECT Id FROM Users WHERE Login = 'worker14'),(SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1),  105000, '2025-07-25'),
((SELECT Id FROM Users WHERE Login = 'worker4'), (SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1),  98000, '2025-07-25'),
((SELECT Id FROM Users WHERE Login = 'worker24'),(SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1),  92000, '2025-07-25'),

-- Проект 11 (СОШ №6)
((SELECT Id FROM Users WHERE Login = 'worker5'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1),  88000, '2025-04-05'),
((SELECT Id FROM Users WHERE Login = 'worker9'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1),  82000, '2025-04-05'),

-- Проект 14 (СОШ №9)
((SELECT Id FROM Users WHERE Login = 'worker1'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1),  95000, '2025-05-01'),
((SELECT Id FROM Users WHERE Login = 'worker3'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1),  88000, '2025-05-01'),

-- Проект 15 (больница скорой)
((SELECT Id FROM Users WHERE Login = 'worker4'), (SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), 110000, '2025-09-20'),
((SELECT Id FROM Users WHERE Login = 'worker8'), (SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), 102000, '2025-09-20'),

-- Проект 17 (СОШ №4)
((SELECT Id FROM Users WHERE Login = 'worker10'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1),  92000, '2025-06-05'),
((SELECT Id FROM Users WHERE Login = 'worker16'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1),  85000, '2025-06-05'),

-- Проект 18 (Звёздочка)
((SELECT Id FROM Users WHERE Login = 'worker11'),(SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1),  72000, '2026-07-15'),
((SELECT Id FROM Users WHERE Login = 'worker15'),(SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1),  68000, '2026-07-15'),

-- Проект 20 (СОШ №10)
((SELECT Id FROM Users WHERE Login = 'worker2'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1),  98000, '2025-04-10'),
((SELECT Id FROM Users WHERE Login = 'worker7'), (SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1),  92000, '2025-04-10'),

-- Проект 21 (поликлиника №1)
((SELECT Id FROM Users WHERE Login = 'worker18'),(SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), 105000, '2026-01-25'),
((SELECT Id FROM Users WHERE Login = 'worker22'),(SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1),  98000, '2026-01-25'),

-- Проект 22 (Монтаж-Сервис)
((SELECT Id FROM Users WHERE Login = 'worker13'),(SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1),  85000, '2025-08-20'),
((SELECT Id FROM Users WHERE Login = 'worker19'),(SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1),  78000, '2025-08-20'),

-- Проект 23 (СОШ №11)
((SELECT Id FROM Users WHERE Login = 'worker26'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1),  82000, '2026-02-15'),
((SELECT Id FROM Users WHERE Login = 'worker28'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1),  78000, '2026-02-15'),

-- Проект 25 (агрофирма)
((SELECT Id FROM Users WHERE Login = 'worker27'),(SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1),  95000, '2025-05-10'),
((SELECT Id FROM Users WHERE Login = 'worker21'),(SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1),  88000, '2025-05-10'),

-- Дополнительные выплаты (для разнообразия)
((SELECT Id FROM Users WHERE Login = 'worker17'),(SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1),   65000, '2025-04-05'),
((SELECT Id FROM Users WHERE Login = 'worker29'),(SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1),     72000, '2025-07-10'),
((SELECT Id FROM Users WHERE Login = 'worker25'),(SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1),  68000, '2025-02-10');
");
                        Execute(@"
INSERT OR IGNORE INTO DocumentTypes (Name) VALUES
('Проектная документация'),
('Смета / локальная смета'),
('Акт приёмки выполненных работ (КС-2)'),
('Акт приёмки-передачи оборудования'),
('Предписание / замечания надзорных органов'),
('Заключение экспертизы промышленной безопасности');
");
                        Execute(@"
INSERT OR IGNORE INTO Documents (ProjectId, DocumentTypeId, FilePath, CreatedDate) VALUES
-- Проект 1
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/1/project.pdf', '2025-02-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/1/smeta.pdf',   '2025-02-25'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/1/ks2_1.pdf',   '2025-04-10'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/1/ks2_2.pdf',   '2025-04-15'),

-- Проект 2
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/2/project.pdf', '2025-01-25'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/2/smeta.pdf',   '2025-02-01'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/2/ks2.pdf',     '2025-03-30'),

-- Проект 3 (Солнышко)
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/3/project_soun.pdf', '2024-12-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/3/smeta_soun.pdf',   '2025-01-05'),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/3/act_soun.pdf',     '2025-05-25'),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Предписание%' LIMIT 1), 'Projects/3/predpisanie.pdf',  '2025-04-01'),

-- Проект 4 (огнезащита СОШ №3)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/4/project_ognez.pdf', '2024-08-15'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/4/smeta_ognez.pdf',   '2024-08-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №3%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/4/act_ognez.pdf',     '2024-12-20'),

-- Проект 5 (ЦРБ) — больше документов
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/5/project_crb.pdf', '2025-04-10'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/5/smeta_crb_1.pdf', '2025-04-15'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/5/smeta_crb_2.pdf', '2025-05-01'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/5/ks2_crb_1.pdf',   '2025-07-15'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/5/ks2_crb_2.pdf',   '2025-07-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Заключение%' LIMIT 1), 'Projects/5/expert_crb.pdf',  '2025-06-01'),

-- Остальные проекты — по 1–3 документа
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/8/project.pdf', '2025-03-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/8/smeta.pdf',   '2025-03-25'),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/10/project_admin.pdf', '2025-06-01'),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/10/act_admin.pdf', '2025-08-05'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/17/project.pdf', '2025-04-10'),
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1),   'Projects/18/smeta_zvezdochka.pdf', '2026-06-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/20/project.pdf', '2025-02-15'),
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/21/act_pk1.pdf', '2026-01-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1), 'Projects/22/smeta_ms.pdf', '2025-07-25'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/23/project_11.pdf', '2026-01-10'),
((SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Смета%' LIMIT 1), 'Projects/25/smeta_agro.pdf', '2025-03-15');
-- И ещё несколько для полноты
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №6%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Проект%' LIMIT 1), 'Projects/11/project_6.pdf', '2025-02-20'),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №9%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Акт приёмки%' LIMIT 1), 'Projects/14/act_9.pdf', '2025-05-05'),
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), (SELECT Id FROM DocumentTypes WHERE Name LIKE '%Заключение%' LIMIT 1), 'Projects/15/expert_bsh.pdf', '2025-08-10');
");
                        Execute(@"
INSERT OR IGNORE INTO Notifications
    (UserId, Message, Type, CreatedDate, RelatedProjectId, IsRead) VALUES
-- Администратор (логин '1')
((SELECT Id FROM Users WHERE Login = '1'), 'Получен крупный тендер на 5 объектов в центре города', 'Новый объект', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '1'), 'Задержка поставки огнезащитного состава — 4 дня', 'Предупреждение', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '1'), 'Проект реконструкции ДК ""Юбилейный"" сдан в срок', 'Успех', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '1'), 'Жалоба заказчика по объекту СОШ №12 — срочно разобраться', 'Срочно', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '1'), 'План работ на следующую неделю утверждён', 'Информация', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '1'), 'Поступило предписание от МЧС по СОШ №10', 'Предупреждение', datetime('now','localtime'), NULL, 0),

-- Бухгалтер (логин '2')
((SELECT Id FROM Users WHERE Login = '2'), 'Поступил платёж 3 200 000 ₽ по договору №145/2026', 'Финансы', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '2'), 'Перерасход по ФОТ +9,4% — проверить табели', 'Предупреждение', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '2'), 'Подготовить КС-3 и КС-2 по объекту №17 до 15 марта', 'Напоминание', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '2'), 'Аренда автовышки за февраль — 287 000 ₽ подтверждено', 'Информация', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '2'), 'Счёт от ""ОгнезащитаПро"" на 1 180 000 ₽ — оплатить до 10 марта', 'Финансы', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '2'), 'Перерасход по транспорту в проекте ЦРБ — +18%', 'Предупреждение', datetime('now','localtime'), NULL, 0),

-- Бригадир / Рабочий (логин '3')
((SELECT Id FROM Users WHERE Login = '3'), 'Завтра 6:45 сбор на объекте Поликлиника №8', 'Напоминание', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Кабель КСПВ 2×0,75 — остаток менее 800 м', 'Предупреждение', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Монтаж извещателей в корпусе А завершён на 100%', 'Прогресс', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Получены оповещатели ""Маяк-12"" — 120 шт', 'Информация', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Сработал шлейф на объекте СОШ №10 — авария', 'Срочно', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Проверка сопротивления изоляции — 12 марта', 'Напоминание', datetime('now','localtime'), NULL, 0),
((SELECT Id FROM Users WHERE Login = '3'), 'Остаток извещателей ИП 212-142 — 18 шт', 'Предупреждение', datetime('now','localtime'), NULL, 0);
");

                        Execute(@"
INSERT OR IGNORE INTO Equipment (Name, Model) VALUES
('ГАЗель Next',                'A21R32'),
('Ford Transit',               'Custom 2023'),
('КамАЗ самосвал',             '65115'),
('Автовышка',                  'Palfinger 18 м'),
('Манипулятор',                'Hyundai HD120'),
('LADA Largus фургон',         'FL90'),
('Бульдозер',                  'ЧТЗ Б10М'),
('Кран-манипулятор',           'Tadano TM-ZR1200'),
('Грузовик с фургоном',        'Mercedes-Benz Sprinter 519 CDI'),
('Мини-экскаватор',            'Hitachi ZX26U-5');
");
                        Execute(@"
INSERT OR IGNORE INTO MaintenanceTypes (Name) VALUES
('ТО-1 (ежемесячное)'),
('ТО-2 (сезонное/полугодовое)'),
('Замена масла и фильтров'),
('Ремонт ходовой части / подвески'),
('Диагностика и ремонт электрооборудования');
");
                        Execute(@"
INSERT OR IGNORE INTO MaintenanceSchedules 
    (EquipmentId, TypeId, NextDate, Period, SeasonalityId, ResponsibleUserId, Status) VALUES
((SELECT Id FROM Equipment WHERE Name LIKE '%ГАЗель Next%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-1%' LIMIT 1), '2026-03-20', 'Ежемесячно', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%ГАЗель Next%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-2%' LIMIT 1), '2026-09-01', 'Раз в 6 месяцев', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Ford Transit%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-1%' LIMIT 1), '2026-04-05', 'Ежемесячно', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'В работе'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Ford Transit%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Замена масла%' LIMIT 1), '2026-05-15', 'Каждые 10 000 км', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),

((SELECT Id FROM Equipment WHERE Name LIKE '%КамАЗ самосвал%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-2%' LIMIT 1), '2026-08-10', 'Раз в год', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Автовышка%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Диагностика%' LIMIT 1), '2026-04-25', 'Ежеквартально', (SELECT Id FROM ProjectSeasonality WHERE Name='Весна-Осень'), (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Манипулятор%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-1%' LIMIT 1), '2026-03-15', 'Ежемесячно', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Выполнено'),
((SELECT Id FROM Equipment WHERE Name LIKE '%LADA Largus%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Ремонт ходовой%' LIMIT 1), '2026-06-30', 'По необходимости', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'В работе'),

((SELECT Id FROM Equipment WHERE Name LIKE '%Бульдозер%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-2%' LIMIT 1), '2026-10-01', 'Раз в год', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Кран-манипулятор%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-1%' LIMIT 1), '2026-03-28', 'Ежемесячно', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Грузовик с фургоном%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Замена масла%' LIMIT 1), '2026-04-18', 'Каждые 8 000 км', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Мини-экскаватор%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-2%' LIMIT 1), '2026-07-15', 'Раз в 6 месяцев', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),

-- Дополнительные записи для разнообразия
((SELECT Id FROM Equipment WHERE Name LIKE '%ГАЗель Next%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Ремонт ходовой%' LIMIT 1), '2026-05-10', 'По необходимости', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Ford Transit%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Диагностика%' LIMIT 1), '2026-04-30', 'Ежеквартально', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'В работе'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Автовышка%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-1%' LIMIT 1), '2026-03-25', 'Ежемесячно', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Выполнено'),
((SELECT Id FROM Equipment WHERE Name LIKE '%КамАЗ самосвал%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Замена масла%' LIMIT 1), '2026-04-12', 'Каждые 12 000 км', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Манипулятор%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%ТО-2%' LIMIT 1), '2026-09-20', 'Раз в год', NULL, (SELECT Id FROM Users WHERE Login='brig1'), 'Запланировано'),
((SELECT Id FROM Equipment WHERE Name LIKE '%Бульдозер%' LIMIT 1), (SELECT Id FROM MaintenanceTypes WHERE Name LIKE '%Диагностика%' LIMIT 1), '2026-06-05', 'Ежеквартально', NULL, (SELECT Id FROM Users WHERE Login='admin'), 'Запланировано');
");
                        Execute(@"
INSERT OR IGNORE INTO Incomes (ProjectId, Amount, IncomeDate, Comment, CreatedBy) VALUES
-- Проект 1 (СОШ №1)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), 1200000, '2025-03-15', 'Аванс по договору №145/2025', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №1%' LIMIT 1), 650000, '2025-04-10', 'Оплата за выполненные работы (КС-2)', 2),

-- Проект 2 (СОШ №5)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), 800000, '2025-02-20', 'Предоплата 60%', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №5%' LIMIT 1), 520000, '2025-03-25', 'Окончательный расчёт', 2),

-- Проект 3 (Солнышко)
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), 450000, '2025-01-20', 'Аванс на материалы и работы', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%Солнышко%' LIMIT 1), 370000, '2025-05-25', 'Финальная оплата после акта', 2),

-- Проект 5 (ЦРБ — крупный объект)
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 2000000, '2025-06-10', 'Аванс 60% по тендеру', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 950000, '2025-07-15', 'Оплата за 1-й этап', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%ЦРБ%' LIMIT 1), 800000, '2025-08-05', 'Оплата за 2-й этап', 2),

-- Проект 8 (СОШ №8)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), 700000, '2025-04-25', 'Предоплата 50%', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №8%' LIMIT 1), 880000, '2025-05-20', 'Окончательный платёж', 2),

-- Проект 10 (администрация)
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), 600000, '2025-07-10', 'Аванс по договору', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%администраци%' LIMIT 1), 550000, '2025-08-15', 'Оплата после проверки', 2),

-- Проект 15 (больница скорой)
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), 1300000, '2025-09-10', 'Аванс 70%', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%больнице скорой%' LIMIT 1), 550000, '2025-10-05', 'Доплата за доп. работы', 2),

-- Проект 17 (СОШ №4)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №4%' LIMIT 1), 900000, '2025-05-25', 'Основной платёж', 2),

-- Проект 18 (Звёздочка)
((SELECT Id FROM Projects WHERE Name LIKE '%Звёздочка%' LIMIT 1), 400000, '2026-07-10', 'Предоплата', 2),

-- Проект 20 (СОШ №10)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), 750000, '2025-03-25', 'Аванс', 2),
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №10%' LIMIT 1), 490000, '2025-04-20', 'Окончательный расчёт', 2),

-- Проект 21 (поликлиника №1)
((SELECT Id FROM Projects WHERE Name LIKE '%поликлинике №1%' LIMIT 1), 600000, '2025-11-10', 'Платёж по акту', 2),

-- Проект 22 (Монтаж-Сервис)
((SELECT Id FROM Projects WHERE Name LIKE '%Монтаж-Сервис%' LIMIT 1), 420000, '2025-08-20', 'Оплата за офис + склад', 2),

-- Проект 23 (СОШ №11 — аварийный)
((SELECT Id FROM Projects WHERE Name LIKE '%СОШ №11%' LIMIT 1), 180000, '2026-02-15', 'Срочная оплата', 2),

-- Проект 25 (агрофирма)
((SELECT Id FROM Projects WHERE Name LIKE '%агрофирме%' LIMIT 1), 1050000, '2025-04-10', 'Полная оплата', 2),

-- Дополнительные (без привязки к проекту или мелкие)
(NULL, 250000, '2025-01-05', 'Возврат от поставщика (переплата)', 2),
(NULL, 180000, '2025-09-01', 'Грант на оборудование', 2),
(NULL, 90000, '2026-01-15', 'Компенсация от страховой', 2);
");
                    }
                }
            }
        }
    }
}
