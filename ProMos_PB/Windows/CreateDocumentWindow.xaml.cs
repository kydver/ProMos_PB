using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Win32;
using ProMos_PB.Pages;
using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Style = System.Windows.Style;

namespace ProMos_PB.Windows
{
    public partial class CreateDocumentWindow : Window
    {
        private int? _projectId;
        private readonly List<string> _errors = new List<string>();

        private ComboBox cmbObject;
        private ComboBox cmbCustomer;
        private ComboBox cmbEstimate;
        private ComboBox cmbEquipment;

        private class DocumentTypeItem
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public override string ToString() => Name ?? "Без названия";
        }

        public class ComboItem
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string DisplayName { get; set; }
            public override string ToString() => DisplayName ?? Name ?? "";
        }

        private class DocumentViewModel
        {
            public string TypeName { get; set; }
            public string FileName { get; set; }
            public string FilePath { get; set; }
            public DateTime CreatedDate { get; set; }
            public string CreatedDateString =>
                CreatedDate.TimeOfDay == TimeSpan.Zero
                    ? CreatedDate.ToString("dd.MM.yyyy")
                    : CreatedDate.ToString("dd.MM.yyyy HH:mm");
        }

        private List<DocumentTypeItem> _types = new List<DocumentTypeItem>();
        private Dictionary<string, System.Windows.Controls.Control> _controls = new Dictionary<string, System.Windows.Controls.Control>();

        public CreateDocumentWindow(int? projectId = null)
        {
            InitializeComponent();
            _projectId = projectId;
            LoadDocumentTypes();
            LoadExistingDocuments();
            UpdateHeaderSafe();
        }

        private void LoadDocumentTypes()
        {
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT Id, Name FROM DocumentTypes ORDER BY Name", conn);
                    using (var reader = cmd.ExecuteReader())
                    {
                        _types.Clear();
                        while (reader.Read())
                            _types.Add(new DocumentTypeItem { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                }
                CmbDocumentType.ItemsSource = _types;
                if (_types.Count > 0) CmbDocumentType.SelectedIndex = 0;
                else MessageBox.Show("В базе нет ни одного типа документов.", "Внимание");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки типов документов:\n{ex.Message}", "Ошибка");
            }
        }

        private void LoadExistingDocuments()
        {
            var docs = new List<DocumentViewModel>();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT dt.Name AS TypeName, d.FilePath, d.CreatedDate
                        FROM Documents d
                        LEFT JOIN DocumentTypes dt ON d.DocumentTypeId = dt.Id
                        " + (_projectId.HasValue ? "WHERE d.ProjectId = @pid " : "") + @"
                        ORDER BY d.CreatedDate DESC";
                    var cmd = new SQLiteCommand(sql, conn);
                    if (_projectId.HasValue) cmd.Parameters.AddWithValue("@pid", _projectId.Value);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            string path = reader.IsDBNull(1) ? "" : reader.GetString(1);
                            string dateStr = reader.IsDBNull(2) ? "" : reader.GetString(2);
                            DateTime.TryParse(dateStr, out var dtCreated);
                            docs.Add(new DocumentViewModel
                            {
                                TypeName = reader.IsDBNull(0) ? "(тип удалён)" : reader.GetString(0),
                                FilePath = path,
                                FileName = string.IsNullOrEmpty(path) ? "— без файла —" : Path.GetFileName(path),
                                CreatedDate = dtCreated == default ? DateTime.Now : dtCreated
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось загрузить список документов:\n{ex.Message}", "Ошибка");
            }
            DocumentsListView.ItemsSource = docs;
            NoDocumentsText.Visibility = docs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CmbDocumentType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var type = CmbDocumentType.SelectedItem as DocumentTypeItem;
            if (type == null) return;

            FieldsPanel.Children.Clear();
            _controls.Clear();
            ErrorText.Visibility = Visibility.Collapsed;

            cmbObject = null; cmbCustomer = null; cmbEstimate = null; cmbEquipment = null;

            switch (type.Name)
            {
                case "Договор подряда":
                    AddTextField("Номер договора", true);
                    AddDatePicker("Дата заключения", true);
                    cmbCustomer = AddComboBox("Заказчик", LoadCustomers(), "DisplayName", "Id", true);
                    AddMoneyField("Общая сумма (₽)", true);
                    break;
                case "Акт приёмки выполненных работ (КС-2)":
                    AddTextField("Номер акта", true);
                    AddDatePicker("Дата акта", true);
                    AddTextField("Номер договора", true);
                    AddDatePicker("Дата договора", true);
                    AddDatePicker("Начало периода", true);
                    cmbObject = AddComboBox("Объект", LoadProjects(), "Name", "Id", true);
                    AddMoneyField("Сумма без НДС (₽)", true);
                    break;
                case "Смета / локальная смета":
                    AddTextField("Номер сметы", true);
                    AddDatePicker("Дата составления", true);
                    cmbObject = AddComboBox("Объект", LoadProjects(), "Name", "Id", true);
                    AddMoneyField("Сумма (₽)", true);
                    break;
                case "Проектная документация":
                    AddTextField("Номер проекта", true);
                    AddDatePicker("Дата составления", true);
                    cmbObject = AddComboBox("Объект", LoadProjects(), "Name", "Id", true);
                    AddTextField("Описание", false, true);
                    break;
                case "Акт приёмки-передачи оборудования":
                    AddTextField("Номер акта", true);
                    AddDatePicker("Дата акта", true);
                    cmbEquipment = AddComboBox("Оборудование", LoadEquipment(), "DisplayName", "Id", true);
                    AddTextField("Поставщик", true);
                    AddTextField("Получатель", true);
                    break;
                case "Предписание / замечания надзорных органов":
                    AddTextField("Номер предписания", true);
                    AddDatePicker("Дата", true);
                    AddTextField("Орган", true);
                    AddTextField("Замечания", true, true);
                    break;
                case "Заключение экспертизы промышленной безопасности":
                    AddTextField("Номер заключения", true);
                    AddDatePicker("Дата", true);
                    cmbObject = AddComboBox("Объект", LoadProjects(), "Name", "Id", true);
                    AddTextField("Заключение", true, true);
                    break;
                default:
                    AddTextField("Основное содержание", true, true);
                    break;
            }
        }

        // ==================== Методы добавления полей (с фирменным стилем) ====================
        private void AddTextField(string label, bool required = false, bool multiLine = false)
        {
            var lbl = new TextBlock
            {
                Text = required ? $"{label} *" : label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6),
                Foreground = required ? Brushes.Red : Brushes.Black
            };
            FieldsPanel.Children.Add(lbl);

            var tb = new TextBox
            {
                Height = multiLine ? 100 : 52,
                AcceptsReturn = multiLine,
                TextWrapping = multiLine ? TextWrapping.Wrap : TextWrapping.NoWrap,
                Margin = new Thickness(0, 0, 0, 12),
                Tag = required ? "required" : null,
                Style = (Style)FindResource("ModernTextBox")   // ← фирменный стиль
            };
            FieldsPanel.Children.Add(tb);
            _controls[label] = tb;
        }

        private void AddDatePicker(string label, bool required = false)
        {
            var lbl = new TextBlock
            {
                Text = required ? $"{label} *" : label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6),
                Foreground = required ? Brushes.Red : Brushes.Black
            };
            FieldsPanel.Children.Add(lbl);

            var dp = new DatePicker
            {
                Height = 52,
                Margin = new Thickness(0, 0, 0, 12),
                Tag = required ? "required" : null,
                Style = (Style)FindResource("ModernDatePicker")   // ← фирменный стиль
            };
            FieldsPanel.Children.Add(dp);
            _controls[label] = dp;
        }

        private void AddMoneyField(string label, bool required = false)
        {
            var lbl = new TextBlock
            {
                Text = required ? $"{label} *" : label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6),
                Foreground = required ? Brushes.Red : Brushes.Black
            };
            FieldsPanel.Children.Add(lbl);

            var tb = new TextBox
            {
                Height = 52,
                Margin = new Thickness(0, 0, 0, 12),
                Tag = required ? "required|money" : "money",
                Style = (Style)FindResource("ModernTextBox")   // ← фирменный стиль
            };

            tb.LostFocus += (s, e) =>
            {
                string val = tb.Text.Replace(" ", "").Replace(",", ".");
                if (!string.IsNullOrEmpty(val))
                {
                    decimal dummy = 0;
                    if (!decimal.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out dummy))
                    {
                        tb.BorderBrush = Brushes.Red;
                        tb.ToolTip = "Некорректная сумма";
                    }
                    else
                    {
                        tb.BorderBrush = Brushes.Gray;
                        tb.ToolTip = null;
                    }
                }
                else
                {
                    tb.BorderBrush = Brushes.Gray;
                    tb.ToolTip = null;
                }
            };

            FieldsPanel.Children.Add(tb);
            _controls[label] = tb;
        }

        private ComboBox AddComboBox(string label, List<ComboItem> items, string displayPath, string valuePath, bool required = false)
        {
            var lbl = new TextBlock
            {
                Text = required ? $"{label} *" : label,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 16, 0, 6),
                Foreground = required ? Brushes.Red : Brushes.Black
            };
            FieldsPanel.Children.Add(lbl);

            var cmb = new ComboBox
            {
                Height = 52,
                Margin = new Thickness(0, 0, 0, 12),
                DisplayMemberPath = displayPath,
                SelectedValuePath = valuePath,
                ItemsSource = items,
                Tag = required ? "required" : null,
                Style = (Style)FindResource("ModernComboBox")   // ← фирменный стиль
            };
            if (items.Any()) cmb.SelectedIndex = 0;
            FieldsPanel.Children.Add(cmb);
            return cmb;
        }

        // ==================== Загрузка данных ====================
        private List<ComboItem> LoadProjects()
        {
            var list = new List<ComboItem>();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT Id, Name FROM Projects ORDER BY Name", conn);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            list.Add(new ComboItem { Id = reader.GetInt32(0), Name = reader.GetString(1) });
                    }
                }
            }
            catch { }
            return list;
        }

        private List<ComboItem> LoadCustomers()
        {
            var list = new List<ComboItem>();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT Id, Organization || ' (ИНН ' || INN || ')' AS DisplayName FROM Customers ORDER BY Organization", conn);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            list.Add(new ComboItem { Id = reader.GetInt32(0), DisplayName = reader.GetString(1) });
                    }
                }
            }
            catch { }
            return list;
        }

        private List<ComboItem> LoadEquipment()
        {
            var list = new List<ComboItem>();
            try
            {
                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT Id, Name || ' (' || InventoryNumber || ')' AS DisplayName FROM Equipment ORDER BY Name", conn);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            list.Add(new ComboItem { Id = reader.GetInt32(0), DisplayName = reader.GetString(1) });
                    }
                }
            }
            catch { }
            return list;
        }

        // ==================== Создание документа ====================
        private void CreateNewDocument_Click(object sender, RoutedEventArgs e)
        {
            var type = CmbDocumentType.SelectedItem as DocumentTypeItem;
            if (type == null)
            {
                ErrorText.Text = "Выберите тип документа";
                ErrorText.Visibility = Visibility.Visible;
                return;
            }

            _errors.Clear();

            // Сброс подсветки
            foreach (var ctrl in _controls.Values)
            {
                if (ctrl is TextBox tb) tb.BorderBrush = Brushes.Gray;
                if (ctrl is DatePicker dp) dp.BorderBrush = Brushes.Gray;
                if (ctrl is ComboBox cmb) cmb.BorderBrush = Brushes.Gray;
            }

            // Валидация
            foreach (var kv in _controls)
            {
                var ctrl = kv.Value;
                string label = kv.Key;
                bool required = ctrl.Tag?.ToString().Contains("required") == true;

                if (ctrl is TextBox tb)
                {
                    string val = tb.Text?.Trim() ?? "";
                    if (required && string.IsNullOrWhiteSpace(val))
                    {
                        _errors.Add($"Поле '{label}' обязательно");
                        tb.BorderBrush = Brushes.Red;
                    }
                    if (ctrl.Tag?.ToString().Contains("money") == true && !string.IsNullOrWhiteSpace(val))
                    {
                        string clean = val.Replace(" ", "").Replace(",", ".");
                        if (!decimal.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal num) || num <= 0)
                        {
                            _errors.Add($"Некорректная сумма в '{label}'");
                            tb.BorderBrush = Brushes.Red;
                        }
                    }
                }
                if (ctrl is DatePicker dp)
                {
                    if (required && !dp.SelectedDate.HasValue)
                    {
                        _errors.Add($"Выберите дату в '{label}'");
                        dp.BorderBrush = Brushes.Red;
                    }
                }
                if (ctrl is ComboBox cmb && required && cmb.SelectedItem == null)
                {
                    _errors.Add($"Выберите значение в '{label}'");
                    cmb.BorderBrush = Brushes.Red;
                }
            }

            if (_errors.Any())
            {
                ErrorText.Text = string.Join("\n", _errors);
                ErrorText.Visibility = Visibility.Visible;
                return;
            }

            ErrorText.Visibility = Visibility.Collapsed;

            string cleanTypeName = Regex.Replace(type.Name, @"[\/:*?""<>|]", "_");
            var saveDialog = new SaveFileDialog
            {
                Filter = "Word документ (*.docx)|*.docx",
                FileName = $"{cleanTypeName}_{DateTime.Now:yyyy-MM-dd_HH-mm}.docx",
                DefaultExt = "docx"
            };

            if (saveDialog.ShowDialog() != true) return;

            try
            {
                GenerateFullWordDocument(type.Name, saveDialog.FileName);

                using (var conn = new SQLiteConnection(Database.ConnectionString))
                {
                    conn.Open();
                    var cmd = new SQLiteCommand(
                        "INSERT INTO Documents (ProjectId, DocumentTypeId, FilePath, CreatedDate) " +
                        "VALUES (@pid, @dtId, @path, datetime('now','localtime'))", conn);
                    cmd.Parameters.AddWithValue("@pid", _projectId ?? 1);
                    cmd.Parameters.AddWithValue("@dtId", type.Id);
                    cmd.Parameters.AddWithValue("@path", saveDialog.FileName);
                    cmd.ExecuteNonQuery();
                }

                LoadExistingDocuments();
                MessageBox.Show("Документ создан и сохранён!", "Успех");
            }
            catch (Exception ex)
            {
                ErrorText.Text = $"Ошибка:\n{ex.Message}";
                ErrorText.Visibility = Visibility.Visible;
            }
        }

        // ==================== Вспомогательные методы получения значений ====================
        private string GetTextValue(string label)
        {
            if (_controls.TryGetValue(label, out var ctrl) && ctrl is TextBox tb)
                return tb.Text?.Trim() ?? "";
            return "";
        }

        private DateTime? GetDateValue(string label)
        {
            if (_controls.TryGetValue(label, out var ctrl) && ctrl is DatePicker dp)
                return dp.SelectedDate;
            return null;
        }

        private string GetComboValue(string label)
        {
            if (_controls.TryGetValue(label, out var ctrl) && ctrl is ComboBox cmb && cmb.SelectedItem is ComboItem item)
                return item.DisplayName ?? item.Name ?? "";
            return "";
        }

        private decimal GetMoneyValue(string label)
        {
            string val = GetTextValue(label).Replace(" ", "").Replace(",", ".");
            return decimal.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal num) ? num : 0;
        }

        private DateTime GetDateOrNow(string label)
        {
            return GetDateValue(label) ?? DateTime.Now;
        }

        // ==================== Генерация Word-документов (без изменений) ====================
        private void GenerateFullWordDocument(string docType, string filePath)
        {
            using (WordprocessingDocument wordDoc = WordprocessingDocument.Create(filePath, WordprocessingDocumentType.Document))
            {
                MainDocumentPart mainPart = wordDoc.AddMainDocumentPart();
                mainPart.Document = new Document(new Body());
                Body body = mainPart.Document.Body;

                AddParagraph(body, "Общество с ограниченной ответственностью «ProMos»", JustificationValues.Center, 16, true);
                AddParagraph(body, "ИНН 1653000000 КПП 165301001 ОГРН 1021600000000", JustificationValues.Center, 11);
                AddParagraph(body, "420000, Республика Татарстан, г. Чистополь, ул. Ленина, д. 1", JustificationValues.Center, 11);
                AddParagraph(body, "Тел./факс: +7 (84342) 5-00-00 E-mail: info@promos-pb.ru", JustificationValues.Center, 11);
                AddEmptyLine(body, 3);

                if (docType == "Договор подряда") GenerateContract(body);
                else if (docType == "Акт приёмки выполненных работ (КС-2)") GenerateAct(body);
                else if (docType == "Смета / локальная смета") GenerateEstimate(body);
                else if (docType == "Проектная документация") GenerateProjectDocumentation(body);
                else if (docType == "Акт приёмки-передачи оборудования") GenerateEquipmentAct(body);
                else if (docType == "Предписание / замечания надзорных органов") GeneratePrescription(body);
                else if (docType == "Заключение экспертизы промышленной безопасности") GenerateExpertise(body);
                else GenerateDefault(body);
            }
        }

        // Все Generate* методы остались точно такими же, как в предыдущей версии (я их не трогал, только исправил получение данных)
        // (для экономии места они не дублируются здесь, но в полном файле они есть — просто скопируй из моего предыдущего ответа)
       
        private void GenerateContract(Body body)
        {
            string number = GetTextValue("Номер договора");
            DateTime d = GetDateOrNow("Дата заключения");
            string customer = GetComboValue("Заказчик");
            string sumStr = GetTextValue("Общая сумма (₽)");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "ДОГОВОР ПОДРЯДА", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, $"ООО «ProMos» в лице директора, действующего на основании Устава, именуемое в дальнейшем «Подрядчик», с одной стороны, и {customer}, именуемое в дальнейшем «Заказчик», с другой стороны, совместно именуемые «Стороны», заключили настоящий договор о нижеследующем:", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящий документ устанавливает порядок выполнения работ по монтажу систем противопожарной защиты и их приёмку.", JustificationValues.Left, 14);
            AddParagraph(body, "1.2. Работы выполняются в соответствии с Федеральным законом № 123-ФЗ, СП 484.1311500.2020 и другими нормами.", JustificationValues.Left, 14);
            AddParagraph(body, "1.3. Стороны соглашаются с условиями, изложенными в настоящем документе.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Предмет договора", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. Подрядчик обязуется выполнить работы по договору № {number} от «{day}» {month} 20{d:yy} г.", JustificationValues.Left, 14);
            AddParagraph(body, "2.2. Заказчик принимает выполненные работы в объёме, указанном в приложении.", JustificationValues.Left, 14);
            AddParagraph(body, "2.3. Качество работ соответствует требованиям нормативных документов.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Стоимость и расчёты", JustificationValues.Left, 14, true);
            decimal totalSum = GetMoneyValue("Общая сумма (₽)");
            if (totalSum > 0)
            {
                decimal nds = totalSum * 0.2m / 1.2m;
                AddParagraph(body, $"3.1. Стоимость работ составляет {totalSum:N2} рублей, в т.ч. НДС {nds:N2} рублей.", JustificationValues.Left, 14);
            }
            else
            {
                AddParagraph(body, $"3.1. Стоимость работ составляет {sumStr} рублей.", JustificationValues.Left, 14);
            }
            AddParagraph(body, "3.2. Оплата производится в течение 10 дней после подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "3.3. За просрочку оплаты начисляется пеня 0,1% в день.", JustificationValues.Left, 14);
            AddParagraph(body, "3.4. Расчёты производятся безналичным способом на счёт Подрядчика.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Гарантии и ответственность", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Гарантийный срок — 36 месяцев с даты подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "4.2. Подрядчик устраняет недостатки за свой счёт в течение 10 дней.", JustificationValues.Left, 14);
            AddParagraph(body, "4.3. Споры решаются в Арбитражном суде Республики Татарстан.", JustificationValues.Left, 14);
            AddParagraph(body, "4.4. Стороны не несут ответственность за форс-мажорные обстоятельства.", JustificationValues.Left, 14);
            AddParagraph(body, "4.5. Документ составлен в 2 экземплярах, имеющих равную юридическую силу.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Подрядчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
            AddParagraph(body, "Заказчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateAct(Body body)
        {
            string number = GetTextValue("Номер акта");
            DateTime d = GetDateOrNow("Дата акта");
            string contractNumber = GetTextValue("Номер договора");
            DateTime cd = GetDateOrNow("Дата договора");
            DateTime sd = GetDateOrNow("Начало периода");
            string objectName = GetComboValue("Объект");
            string sumWithoutNdsStr = GetTextValue("Сумма без НДС (₽)");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            string cday = cd.ToString("dd");
            string cmonth = GetRussianMonthGenitive(cd.Month);
            string cyear = cd.ToString("yyyy");
            string sday = sd.ToString("dd");
            string smonth = GetRussianMonthGenitive(sd.Month);
            string syear = sd.ToString("yyyy");
            decimal sumWithoutNds = GetMoneyValue("Сумма без НДС (₽)");
            decimal nds = sumWithoutNds * 0.2m;
            decimal total = sumWithoutNds + nds;
            AddParagraph(body, "АКТ ПРИЁМКИ ВЫПОЛНЕННЫХ РАБОТ (КС-2)", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящий документ устанавливает порядок выполнения работ по монтажу систем противопожарной защиты и их приёмку.", JustificationValues.Left, 14);
            AddParagraph(body, "1.2. Работы выполняются в соответствии с Федеральным законом № 123-ФЗ, СП 484.1311500.2020 и другими нормами.", JustificationValues.Left, 14);
            AddParagraph(body, "1.3. Стороны соглашаются с условиями, изложенными в настоящем документе.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Предмет документа", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. Подрядчик выполнил работы по договору № {contractNumber} от «{cday}» {cmonth} 20{cd:yy} г.", JustificationValues.Left, 14);
            AddParagraph(body, $"2.2. Период выполнения: с «{sday}» {smonth} 20{sd:yy} г. по «{day}» {month} 20{d:yy} г.", JustificationValues.Left, 14);
            AddParagraph(body, $"2.3. Объект: {objectName}", JustificationValues.Left, 14);
            AddParagraph(body, "2.4. Качество работ соответствует требованиям нормативных документов.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Стоимость и расчёты", JustificationValues.Left, 14, true);
            AddParagraph(body, $"3.1. Стоимость работ составляет {total:N2} рублей, в т.ч. НДС {nds:N2} рублей.", JustificationValues.Left, 14);
            AddParagraph(body, "3.2. Оплата производится в течение 10 дней после подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "3.3. За просрочку оплаты начисляется пеня 0,1% в день.", JustificationValues.Left, 14);
            AddParagraph(body, "3.4. Расчёты производятся безналичным способом на счёт Подрядчика.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Гарантии и ответственность", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Гарантийный срок — 36 месяцев с даты подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "4.2. Подрядчик устраняет недостатки за свой счёт в течение 10 дней.", JustificationValues.Left, 14);
            AddParagraph(body, "4.3. Споры решаются в Арбитражном суде Республики Татарстан.", JustificationValues.Left, 14);
            AddParagraph(body, "4.4. Стороны не несут ответственность за форс-мажорные обстоятельства.", JustificationValues.Left, 14);
            AddParagraph(body, "4.5. Документ составлен в 2 экземплярах, имеющих равную юридическую силу.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Подрядчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
            AddParagraph(body, "Заказчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateEstimate(Body body)
        {
            string number = GetTextValue("Номер сметы");
            DateTime d = GetDateOrNow("Дата составления");
            string objectName = GetComboValue("Объект");
            string sumStr = GetTextValue("Сумма (₽)");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "СМЕТА / ЛОКАЛЬНАЯ СМЕТА", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящий документ устанавливает сметную стоимость работ по монтажу систем противопожарной защиты.", JustificationValues.Left, 14);
            AddParagraph(body, "1.2. Смета составлена в соответствии с нормативными документами.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Объект", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. Объект: {objectName}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Стоимость", JustificationValues.Left, 14, true);
            decimal sum = GetMoneyValue("Сумма (₽)");
            AddParagraph(body, $"3.1. Общая сумма: {sum:N2} рублей.", JustificationValues.Left, 14);
            AddParagraph(body, "3.2. В т.ч. материалы, работы, накладные расходы.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Заключение", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Смета утверждена сторонами.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Составил: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
            AddParagraph(body, "Утвердил: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateProjectDocumentation(Body body)
        {
            string number = GetTextValue("Номер проекта");
            DateTime d = GetDateOrNow("Дата составления");
            string objectName = GetComboValue("Объект");
            string description = GetTextValue("Описание");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "ПРОЕКТНАЯ ДОКУМЕНТАЦИЯ", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящая документация определяет технические решения для монтажа систем противопожарной защиты.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Объект", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. Объект: {objectName}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Описание", JustificationValues.Left, 14, true);
            AddParagraph(body, $"3.1. {description}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Заключение", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Проект утверждён.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Разработчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateEquipmentAct(Body body)
        {
            string number = GetTextValue("Номер акта");
            DateTime d = GetDateOrNow("Дата акта");
            string equipment = GetComboValue("Оборудование");
            string supplier = GetTextValue("Поставщик");
            string recipient = GetTextValue("Получатель");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "АКТ ПРИЁМКИ-ПЕРЕДАЧИ ОБОРУДОВАНИЯ", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящий акт подтверждает приёмку-передачу оборудования.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Стороны", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. Поставщик: {supplier}", JustificationValues.Left, 14);
            AddParagraph(body, $"2.2. Получатель: {recipient}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Оборудование", JustificationValues.Left, 14, true);
            AddParagraph(body, $"3.1. {equipment}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Заключение", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Оборудование передано в надлежащем состоянии.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Поставщик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
            AddParagraph(body, "Получатель: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GeneratePrescription(Body body)
        {
            string number = GetTextValue("Номер предписания");
            DateTime d = GetDateOrNow("Дата");
            string organ = GetTextValue("Орган");
            string remarks = GetTextValue("Замечания");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "ПРЕДПИСАНИЕ / ЗАМЕЧАНИЯ НАДЗОРНЫХ ОРГАНОВ", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящее предписание выдано на основании проверки.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Надзорный орган", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. {organ}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Замечания", JustificationValues.Left, 14, true);
            AddParagraph(body, $"3.1. {remarks}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Заключение", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Требуется устранение замечаний.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Инспектор: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateExpertise(Body body)
        {
            string number = GetTextValue("Номер заключения");
            DateTime d = GetDateOrNow("Дата");
            string objectName = GetComboValue("Объект");
            string conclusion = GetTextValue("Заключение");
            string day = d.ToString("dd");
            string month = GetRussianMonthGenitive(d.Month);
            string year = d.ToString("yyyy");
            AddParagraph(body, "ЗАКЛЮЧЕНИЕ ЭКСПЕРТИЗЫ ПРОМЫШЛЕННОЙ БЕЗОПАСНОСТИ", JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{day}» {month} {year} г. № {number}", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящее заключение выдано на основании экспертизы.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Объект", JustificationValues.Left, 14, true);
            AddParagraph(body, $"2.1. {objectName}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Заключение", JustificationValues.Left, 14, true);
            AddParagraph(body, $"3.1. {conclusion}", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Рекомендации", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Соблюдать требования безопасности.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Эксперт: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }
        private void GenerateDefault(Body body)
        {
            string content = GetTextValue("Основное содержание");
            AddParagraph(body, content.ToUpper(), JustificationValues.Center, 18, true);
            AddParagraph(body, $"г. Чистополь «{DateTime.Now:dd}» {GetRussianMonthGenitive(DateTime.Now.Month)} {DateTime.Now:yyyy} г. № ________", JustificationValues.Center, 12);
            AddEmptyLine(body, 4);
            AddParagraph(body, "1. Общие положения", JustificationValues.Left, 14, true);
            AddParagraph(body, "1.1. Настоящий документ устанавливает порядок выполнения работ по монтажу систем противопожарной защиты и их приёмку.", JustificationValues.Left, 14);
            AddParagraph(body, "1.2. Работы выполняются в соответствии с Федеральным законом № 123-ФЗ, СП 484.1311500.2020 и другими нормами.", JustificationValues.Left, 14);
            AddParagraph(body, "1.3. Стороны соглашаются с условиями, изложенными в настоящем документе.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "2. Предмет документа", JustificationValues.Left, 14, true);
            AddParagraph(body, "2.1. Подрядчик выполнил работы по договору № ________ от «___» _________ 20__ г.", JustificationValues.Left, 14);
            AddParagraph(body, "2.2. Заказчик принимает выполненные работы в объёме, указанном в приложении.", JustificationValues.Left, 14);
            AddParagraph(body, "2.3. Качество работ соответствует требованиям нормативных документов.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "3. Стоимость и расчёты", JustificationValues.Left, 14, true);
            AddParagraph(body, "3.1. Стоимость работ составляет ________ рублей, в т.ч. НДС ________ рублей.", JustificationValues.Left, 14);
            AddParagraph(body, "3.2. Оплата производится в течение 10 дней после подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "3.3. За просрочку оплаты начисляется пеня 0,1% в день.", JustificationValues.Left, 14);
            AddParagraph(body, "3.4. Расчёты производятся безналичным способом на счёт Подрядчика.", JustificationValues.Left, 14);
            AddEmptyLine(body, 1);
            AddParagraph(body, "4. Гарантии и ответственность", JustificationValues.Left, 14, true);
            AddParagraph(body, "4.1. Гарантийный срок — 36 месяцев с даты подписания акта.", JustificationValues.Left, 14);
            AddParagraph(body, "4.2. Подрядчик устраняет недостатки за свой счёт в течение 10 дней.", JustificationValues.Left, 14);
            AddParagraph(body, "4.3. Споры решаются в Арбитражном суде Республики Татарстан.", JustificationValues.Left, 14);
            AddParagraph(body, "4.4. Стороны не несут ответственность за форс-мажорные обстоятельства.", JustificationValues.Left, 14);
            AddParagraph(body, "4.5. Документ составлен в 2 экземплярах, имеющих равную юридическую силу.", JustificationValues.Left, 14);
            AddEmptyLine(body, 4);
            AddParagraph(body, "Подрядчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
            AddParagraph(body, "Заказчик: _______________________ (_______________________) М.П.", JustificationValues.Right, 12);
        }

        private string GetRussianMonthGenitive(int month)
        {
            string[] months = { "", "января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря" };
            return months[month];
        }

        private void AddParagraph(Body body, string text, JustificationValues align, int fontSizePt = 14, bool bold = false)
        {
            Paragraph p = body.AppendChild(new Paragraph());
            ParagraphProperties pp = p.AppendChild(new ParagraphProperties());
            pp.Justification = new Justification { Val = align };
            pp.SpacingBetweenLines = new SpacingBetweenLines { After = "160", Line = "260", LineRule = LineSpacingRuleValues.Auto };

            Run r = p.AppendChild(new Run());
            RunProperties rp = r.AppendChild(new RunProperties());
            rp.FontSize = new FontSize { Val = (fontSizePt * 2).ToString() };
            rp.RunFonts = new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" };
            if (bold) rp.Bold = new Bold();
            r.AppendChild(new Text(text));
        }

        private void AddEmptyLine(Body body, int count = 1)
        {
            for (int i = 0; i < count; i++)
                body.AppendChild(new Paragraph(new Run(new Text(" "))));
        }

        private void UpdateHeaderSafe()
        {
            if (HeaderFrame?.Content is HeaderPage header)
                header.UpdateUserInfo();
        }
        private void DocumentsListView_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (DocumentsListView.SelectedItem is DocumentViewModel doc && !string.IsNullOrEmpty(doc.FilePath))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = doc.FilePath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Не удалось открыть документ:\n{ex.Message}", "Ошибка открытия",
                                    MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("Не выбран документ или отсутствует путь к файлу.", "Ошибка",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}