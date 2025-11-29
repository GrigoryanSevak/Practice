using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace NashDekorApp
{
    public partial class Form1 : Form
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        private IntPtr hIcon = IntPtr.Zero;
        private int failedAttempts = 0;
        private string captchaText = "";
        private DateTime blockUntil = DateTime.MinValue;
        private bool permanentBlock = false;
        private readonly Dictionary<string, object> currentUser = new Dictionary<string, object>();
        private PictureBox captchaPictureBox;
        private TextBox captchaTextBox;
        private Label lblBlockTimer;
        private System.Windows.Forms.Timer blockTimer;
        private static Form activeEditForm = null;
        public Form1()
        {
            InitializeComponent();
            this.Text = "Наш Декор";
            this.Size = new Size(1200, 800);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.White; // Основной фон #FFFFFF
            this.Font = new Font("Segoe UI", 10F);
            this.Load += Form1_Load;

            using (var bmp = new Bitmap("Наш декор.ico"))
            {
                hIcon = bmp.GetHicon();
                this.Icon = Icon.FromHandle(hIcon);
            }
        }
        private void InitializeComponent() { }
        private void Form1_Load(object sender, EventArgs e)
        {
            CreateDatabaseIfNotExists();
            InitializeBlockTimer();
            ShowLoginForm();
        }
        private void InitializeBlockTimer()
        {
            blockTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            blockTimer.Tick += (s, e) =>
            {
                if (DateTime.Now >= blockUntil)
                {
                    blockUntil = DateTime.MinValue;
                    blockTimer.Stop();
                    ShowLoginForm();
                }
                else if (lblBlockTimer != null)
                {
                    var remaining = blockUntil - DateTime.Now;
                    lblBlockTimer.Text = $"Вход заблокирован ещё на {remaining.Minutes:00}:{remaining.Seconds:00}";
                }
            };
        }
        private void CreateDatabaseIfNotExists()
        {
            using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
            conn.Open();
            string sql = @"
                CREATE TABLE IF NOT EXISTS Users (
                    Login TEXT PRIMARY KEY,
                    Password TEXT NOT NULL,
                    Role TEXT NOT NULL,
                    FullName TEXT NOT NULL,
                    PhotoPath TEXT
                );
                CREATE TABLE IF NOT EXISTS Logins (
                    ID INTEGER PRIMARY KEY AUTOINCREMENT,
                    Time DATETIME DEFAULT CURRENT_TIMESTAMP,
                    Login TEXT,
                    Success INTEGER
                );
                CREATE TABLE IF NOT EXISTS Products (
                    ProductID INTEGER PRIMARY KEY AUTOINCREMENT,
                    ProductName TEXT NOT NULL,
                    Article TEXT NOT NULL UNIQUE,
                    Description TEXT,
                    MinPartnerPrice REAL NOT NULL CHECK(MinPartnerPrice >= 0),
                    Quantity INTEGER NOT NULL DEFAULT 0 CHECK(Quantity >= 0)
                );
                CREATE TABLE IF NOT EXISTS Materials (
                    MaterialID INTEGER PRIMARY KEY AUTOINCREMENT,
                    MaterialName TEXT NOT NULL UNIQUE,
                    StockQuantity REAL NOT NULL DEFAULT 0 CHECK(StockQuantity >= 0)
                );
                CREATE TABLE IF NOT EXISTS ProductMaterials (
                    ProductID INTEGER,
                    MaterialID INTEGER,
                    Coefficient REAL NOT NULL DEFAULT 1.0 CHECK(Coefficient > 0),
                    DefectPercent REAL NOT NULL DEFAULT 0.0 CHECK(DefectPercent >= 0 AND DefectPercent <= 100),
                    PRIMARY KEY (ProductID, MaterialID),
                    FOREIGN KEY (ProductID) REFERENCES Products(ProductID) ON DELETE CASCADE,
                    FOREIGN KEY (MaterialID) REFERENCES Materials(MaterialID) ON DELETE CASCADE
                );
                CREATE TABLE IF NOT EXISTS Suppliers (
                    SupplierID INTEGER PRIMARY KEY AUTOINCREMENT,
                    SupplierName TEXT NOT NULL UNIQUE
                );";
            new SQLiteCommand(sql, conn).ExecuteNonQuery();
            try
            {
                new SQLiteCommand("ALTER TABLE Products ADD COLUMN Category TEXT", conn).ExecuteNonQuery();
            }
            catch { } // если колонка уже есть — пропустит
            try
            {
                new SQLiteCommand("ALTER TABLE Products ADD COLUMN SupplierID INTEGER", conn).ExecuteNonQuery();
            }
            catch { } // если колонка уже есть — пропустит
            try
            {
                new SQLiteCommand("ALTER TABLE Materials ADD COLUMN Price REAL DEFAULT 0", conn).ExecuteNonQuery();
            }
            catch { }
            try
            {
                new SQLiteCommand("ALTER TABLE Products ADD COLUMN Width REAL DEFAULT 0", conn).ExecuteNonQuery();
            }
            catch { }
            try
            {
                new SQLiteCommand("ALTER TABLE Products ADD COLUMN Quantity INTEGER DEFAULT 0", conn).ExecuteNonQuery();
            }
            catch { }
            if ((long)new SQLiteCommand("SELECT COUNT(*) FROM Users", conn).ExecuteScalar() == 0)
            {
                new SQLiteCommand(@"
                    INSERT INTO Users (Login, Password, Role, FullName) VALUES
                    ('94d5ous@gmail.com', 'uzWC67', 'Администратор', 'Смирнов Алексей Викторович'),
                    ('1diph5e@tutanota.com', '8ntwUp', 'Менеджер', 'Фёдоров Иван Сергеевич'),
                    ('5d4zbu@tutanota.com', 'rwVDh9', 'Пользователь', 'Горбунов Максим Андреевич'),
                    ('uth4iz@mail.com', '2L6KZG', 'Администратор', 'Кузнецова Ольга Игоревна'),
                    ('tjde7c@yahoo.com', 'YOyhfR', 'Менеджер', 'Никитина Елена Олеговна'),
                    ('ptec8ym@yahoo.com', 'LdNyos', 'Пользователь', 'Морозова Анна Дмитриевна');
                    INSERT INTO Products (ProductName, Article, Description, MinPartnerPrice, Quantity) VALUES
                    ('Плинтус Classic 80', 'PL-001', 'Высота 80 мм, белый, ПВХ, идеален для жилых помещений', 420.00, 0),
                    ('Плинтус Classic 100', 'PL-002', 'Высота 100 мм, белый, повышенная прочность', 580.50, 0),
                    ('Молдинг Gold Premium', 'ML-205', 'Ширина 100 мм, премиум-класс, позолота', 680.00, 0),
                    ('Розетка потолочная R-70', 'RZ-070', 'Диаметр 700 мм, лепнина, классический стиль', 3890.00, 0),
                    ('Карниз потолочный C-120', 'CR-120', 'Скрытый монтаж, 120 мм, минимализм', 890.00, 0),
                    ('Панно декоративное 60x90', 'PN-112', 'Ручная роспись, золото, эксклюзив', 12400.00, 0),
                    ('Колонна декоративная 2.4м', 'CL-240', 'Диаметр 200 мм, классика, мраморная текстура', 18900.00, 0);
                    INSERT INTO Materials (MaterialName, StockQuantity) VALUES
                    ('ПВХ лист 3мм', 350.5),
                    ('Краска белая глянцевая', 120.0),
                    ('Клей ПВА профессиональный', 280.0),
                    ('Фурнитура золото 24K', 800.0),
                    ('Грунтовка глубокого проникновения', 200.0);
                    INSERT INTO ProductMaterials (ProductID, MaterialID, Coefficient, DefectPercent) VALUES
                    (1, 1, 0.82, 4.5),
                    (1, 2, 0.25, 1.8),
                    (2, 1, 1.05, 5.2),
                    (3, 1, 1.35, 8.0),
                    (3, 4, 0.15, 3.0),
                    (4, 1, 2.1, 10.0),
                    (4, 5, 0.8, 6.0),
                    (5, 1, 0.9, 4.0),
                    (6, 2, 0.7, 12.0),
                    (7, 1, 3.2, 15.0);", conn).ExecuteNonQuery();
            }
            // Заполняем категории для всех товаров (один раз)
            new SQLiteCommand(@"
    UPDATE Products SET Category =
        CASE
            WHEN Article LIKE 'PL%' THEN 'Плинтус'
            WHEN Article = 'ML-205' THEN 'Молдинг'
            WHEN Article = 'RZ-070' THEN 'Розетка потолочная'
            WHEN Article = 'CR-120' THEN 'Карниз'
            WHEN Article = 'PN-112' THEN 'Панно'
            WHEN Article = 'CL-240' THEN 'Колонна'
            ELSE 'Без категории'
        END
    WHERE Category IS NULL OR Category = '';
", conn).ExecuteNonQuery();
            if ((long)new SQLiteCommand("SELECT COUNT(*) FROM Suppliers", conn).ExecuteScalar() == 0)
            {
                new SQLiteCommand(@"
                    INSERT INTO Suppliers (SupplierName) VALUES
                    ('ООО «ЕвроЛепнина» (Москва)'),
                    ('ООО «ДекорПласт» (Санкт-Петербург)'),
                    ('ИП «Лепнина-Стиль» (Краснодар)'),
                    ('ООО «Арт-Декор Про» (Екатеринбург)'),
                    ('ЗАО «Ордер» (Казань)'),
                    ('ООО «Перфект» (Нижний Новгород)'),
                    ('Группа компаний «Gaudi Decor» (Москва)'),
                    ('ООО «Нова-Декор» (Ростов-на-Дону)');", conn).ExecuteNonQuery();
            }
            // Назначаем поставщиков существующим продуктам, если не назначены
            // Назначаем реалистичных поставщиков существующим товарам
            new SQLiteCommand(@"
                UPDATE Products SET SupplierID =
                    CASE ProductID
                        WHEN 1 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ООО «ДекорПласт» (Санкт-Петербург)')
                        WHEN 2 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ООО «ДекорПласт» (Санкт-Петербург)')
                        WHEN 3 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'Группа компаний «Gaudi Decor» (Москва)')
                        WHEN 4 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ООО «ЕвроЛепнина» (Москва)')
                        WHEN 5 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ЗАО «Ордер» (Казань)')
                        WHEN 6 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ООО «Перфект» (Нижний Новгород)')
                        WHEN 7 THEN (SELECT SupplierID FROM Suppliers WHERE SupplierName = 'ООО «Арт-Декор Про» (Екатеринбург)')
                        ELSE SupplierID
                    END
                WHERE SupplierID IS NULL OR SupplierID NOT IN (SELECT SupplierID FROM Suppliers);", conn).ExecuteNonQuery();
            new SQLiteCommand(@"
                UPDATE Materials SET Price =
                    CASE MaterialName
                        WHEN 'ПВХ лист 3мм' THEN 100.0
                        WHEN 'Краска белая глянцевая' THEN 50.0
                        WHEN 'Клей ПВА профессиональный' THEN 30.0
                        WHEN 'Фурнитура золото 24K' THEN 200.0
                        WHEN 'Грунтовка глубокого проникновения' THEN 40.0
                        ELSE Price
                    END
                WHERE Price = 0 OR Price IS NULL;", conn).ExecuteNonQuery();
            new SQLiteCommand(@"
                UPDATE Products SET Width =
                    CASE ProductID
                        WHEN 1 THEN 0.08
                        WHEN 2 THEN 0.10
                        WHEN 3 THEN 0.10
                        WHEN 4 THEN 0.70
                        WHEN 5 THEN 0.12
                        WHEN 6 THEN 0.90
                        WHEN 7 THEN 0.20
                        ELSE Width
                    END
                WHERE Width = 0;", conn).ExecuteNonQuery();
            // Update MinPartnerPrice to calculated cost from materials
            using (var reader = new SQLiteCommand("SELECT ProductID FROM Products", conn).ExecuteReader())
            {
                while (reader.Read())
                {
                    int id = reader.GetInt32(0);
                    double cost = CalculateProductCost(id);
                    using var updateCmd = new SQLiteCommand("UPDATE Products SET MinPartnerPrice = @cost WHERE ProductID = @id", conn);
                    updateCmd.Parameters.AddWithValue("@cost", cost);
                    updateCmd.Parameters.AddWithValue("@id", id);
                    updateCmd.ExecuteNonQuery();
                }
            }
        }
        private void GenerateCaptcha()
        {
            var rand = new Random();
            var chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            captchaText = "";
            for (int i = 0; i < 6; i++)
                captchaText += chars[rand.Next(chars.Length)];
            var bmp = new Bitmap(340, 140);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                for (int i = 0; i < 800; i++)
                {
                    int x1 = rand.Next(340), y1 = rand.Next(140);
                    int x2 = rand.Next(340), y2 = rand.Next(140);
                    g.DrawLine(new Pen(Color.FromArgb(220, 220, 220)), x1, y1, x2, y2);
                }
                for (int i = 0; i < 6; i++)
                {
                    float x = 25 + i * 55 + rand.Next(-15, 15);
                    float y = 75 + rand.Next(-25, 25);
                    var font = new Font("Arial", 38 + rand.Next(-8, 8), FontStyle.Bold | FontStyle.Italic);
                    var color = Color.FromArgb(rand.Next(30, 150), rand.Next(30, 150), rand.Next(30, 150));
                    var brush = new SolidBrush(color);
                    g.TranslateTransform(x, y);
                    g.RotateTransform(rand.Next(-40, 40));
                    g.DrawString(captchaText[i].ToString(), font, brush, 0, 0);
                    g.ResetTransform();
                }
            }
            if (captchaPictureBox != null)
            {
                captchaPictureBox.Image?.Dispose();
                captchaPictureBox.Image = bmp;
            }
        }
        private void ShowLoginForm()
        {
            Controls.Clear();
            var logoBox = new PictureBox
            {
                Image = Image.FromFile("Наш декор.png"),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(200, 100),
                Location = new Point(20, 20)
            };
            Controls.Add(logoBox);
            int formHeight = permanentBlock || DateTime.Now < blockUntil ? 720 : (failedAttempts >= 1 ? 920 : 620);
            var panel = new Panel
            {
                Size = new Size(460, formHeight),
                Location = new Point((Width - 460) / 2, (Height - formHeight) / 2),
                BackColor = Color.FromArgb(187, 217, 178), // Дополнительный фон #BBD9B2
                BorderStyle = BorderStyle.FixedSingle
            };
            var lblTitle = new Label
            {
                Text = "НАШ ДЕКОР",
                Font = new Font("Gabriola", 32F, FontStyle.Bold),
                ForeColor = Color.FromArgb(45, 96, 51), // Акцент #2D6033
                AutoSize = true,
                Location = new Point(70, 60)
            };
            var txtLogin = new TextBox
            {
                Width = 360,
                Location = new Point(50, 200),
                Font = new Font("Segoe UI", 12F)
            };
            var txtPass = new TextBox
            {
                Width = 360,
                Location = new Point(50, 280),
                Font = new Font("Segoe UI", 12F),
                UseSystemPasswordChar = true
            };
            var chkShowPass = new CheckBox
            {
                Text = "Показать пароль",
                Location = new Point(50, 320),
                AutoSize = true
            };
            chkShowPass.CheckedChanged += (s, e) => txtPass.UseSystemPasswordChar = !chkShowPass.Checked;
            var btnLogin = new Button
            {
                Text = "Войти",
                Size = new Size(360, 60),
                Location = new Point(50, 370),
                BackColor = Color.FromArgb(45, 96, 51), // Акцент #2D6033
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                Enabled = DateTime.Now >= blockUntil && !permanentBlock
            };
            btnLogin.Click += (s, e) => AttemptLogin(txtLogin.Text.Trim(), txtPass.Text, captchaTextBox?.Text?.Trim() ?? "");
            var btnGuest = new Button
            {
                Text = "Войти как гость",
                Size = new Size(360, 60),
                Location = new Point(50, 460),
                BackColor = Color.FromArgb(187, 217, 178), // Дополнительный #BBD9B2
                ForeColor = Color.FromArgb(45, 96, 51), // Акцент текст
                FlatStyle = FlatStyle.Flat
            };
            btnGuest.Click += (s, e) =>
            {
                LogAttempt("guest", true); // <-- добавьте эту строку
                currentUser.Clear();
                currentUser["Role"] = "Гость";
                currentUser["FullName"] = "Гость";
                ShowMainInterface();
            };
            panel.Controls.AddRange(new Control[]
            {
                lblTitle,
                new Label { Text = "Логин", Location = new Point(50, 180), ForeColor = Color.Gray },
                new Label { Text = "Пароль", Location = new Point(50, 260), ForeColor = Color.Gray },
                txtLogin, txtPass, chkShowPass, btnLogin, btnGuest
            });
            if (permanentBlock)
            {
                var lblBlock = new Label
                {
                    Text = "Вход заблокирован навсегда!\nПерезапустите приложение.",
                    ForeColor = Color.Red,
                    Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter
                };
                panel.Controls.Add(lblBlock);
            }
            else if (DateTime.Now < blockUntil)
            {
                lblBlockTimer = new Label
                {
                    Text = "",
                    ForeColor = Color.Red,
                    Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                    Location = new Point(20, 550),
                    Size = new Size(420, 100),
                    TextAlign = ContentAlignment.MiddleCenter
                };
                panel.Controls.Add(lblBlockTimer);
                blockTimer.Start();
            }
            else if (failedAttempts >= 1)
            {
                GenerateCaptcha();
                captchaPictureBox = new PictureBox
                {
                    Size = new Size(360, 150),
                    Location = new Point(50, 550),
                    BorderStyle = BorderStyle.FixedSingle,
                    SizeMode = PictureBoxSizeMode.StretchImage
                };
                captchaTextBox = new TextBox
                {
                    Width = 240,
                    Location = new Point(50, 710),
                    Font = new Font("Segoe UI", 16F),
                    TextAlign = HorizontalAlignment.Center
                };
                var btnRefresh = new Button
                {
                    Text = "Обновить",
                    Size = new Size(110, 50),
                    Location = new Point(300, 705),
                    BackColor = Color.FromArgb(45, 96, 51), // Акцент
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnRefresh.Click += (s, e) => { GenerateCaptcha(); captchaTextBox.Clear(); captchaTextBox.Focus(); };
                panel.Controls.AddRange(new Control[]
                {
                    new Label { Text = "Введите код с картинки:", Location = new Point(50, 530), ForeColor = Color.Gray },
                    captchaPictureBox, captchaTextBox, btnRefresh
                });
            }
            Controls.Add(panel);
            if (DateTime.Now >= blockUntil && !permanentBlock) txtLogin.Focus();
        }
        private void AttemptLogin(string login, string password, string captcha)
        {
            if (permanentBlock || DateTime.Now < blockUntil)
            {
                ShowLoginForm();
                return;
            }
            if (failedAttempts >= 1 && !string.Equals(captcha, captchaText, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Неверный код с картинки!\nПроверьте правильность ввода.", "Ошибка капчи", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                GenerateCaptcha();
                captchaTextBox.Clear();
                captchaTextBox.Focus();
                return;
            }
            bool success = false;
            string role = "", fullName = "";
            try
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT Role, FullName FROM Users WHERE Login = @l AND (Password = @p OR @p = '')", conn);
                cmd.Parameters.AddWithValue("@l", login);
                cmd.Parameters.AddWithValue("@p", password);
                using var reader = cmd.ExecuteReader();
                if (reader.Read())
                {
                    role = reader.GetString(0);
                    fullName = reader.GetString(1);
                    success = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка подключения к базе данных:\n{ex.Message}", "Критическая ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            LogAttempt(login, success);
            if (success)
            {
                failedAttempts = 0;
                blockUntil = DateTime.MinValue;
                permanentBlock = false;
                blockTimer.Stop();
                currentUser.Clear();
                currentUser["Role"] = role;
                currentUser["FullName"] = fullName;
                ShowMainInterface();
            }
            else
            {
                failedAttempts++;
                MessageBox.Show("Неверный логин или пароль!", "Ошибка входа", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if (failedAttempts == 3)
                {
                    blockUntil = DateTime.Now.AddMinutes(3);
                    MessageBox.Show("Слишком много попыток!\nВход заблокирован на 3 минуты.", "Блокировка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else if (failedAttempts >= 4)
                {
                    permanentBlock = true;
                    MessageBox.Show("Критическое количество попыток!\nВход заблокирован до перезапуска приложения.", "Блокировка", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                }
                ShowLoginForm();
            }
        }
        private void LogAttempt(string login, bool success)
        {
            try
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("INSERT INTO Logins (Login, Success) VALUES (@l, @s)", conn);
                cmd.Parameters.AddWithValue("@l", string.IsNullOrEmpty(login) ? "unknown" : login);
                cmd.Parameters.AddWithValue("@s", success ? 1 : 0);
                cmd.ExecuteNonQuery();
            }
            catch { }
        }
        private void ShowMainInterface()
        {
            Controls.Clear();
            this.Text = $"Наш Декор — {currentUser.GetValueOrDefault("FullName", "Гость")}";
            // Добавляем логотип на главной форме
            var logoBox = new PictureBox
            {
                Image = Image.FromFile("Наш декор.png"),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(200, 100),
                Location = new Point(20, 20)
            };
            Controls.Add(logoBox);
            var userPanel = new Panel
            {
                Size = new Size(420, 110),
                Location = new Point(Width - 450, 20),
                BackColor = Color.FromArgb(187, 217, 178), // Дополнительный #BBD9B2
                BorderStyle = BorderStyle.FixedSingle
            };
            var picUser = new PictureBox
            {
                Size = new Size(90, 90),
                Location = new Point(15, 10),
                SizeMode = PictureBoxSizeMode.StretchImage,
                BorderStyle = BorderStyle.None
            };
            if (currentUser.TryGetValue("PhotoPath", out object photoObj) && photoObj is string photoPath && !string.IsNullOrEmpty(photoPath) && File.Exists(photoPath))
            {
                picUser.Image = MakeCircularImage(Image.FromFile(photoPath), 90);
            }
            else
            {
                var bmp = new Bitmap(90, 90);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.LightGray);
                    g.DrawString("?", new Font("Segoe UI", 40F, FontStyle.Bold), Brushes.White, 25, 15);
                }
                picUser.Image = bmp;
            }
            var lblUserInfo = new Label
            {
                Text = $"{currentUser.GetValueOrDefault("FullName", "Гость")}\n{currentUser.GetValueOrDefault("Role", "Гость")}",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Color.FromArgb(45, 96, 51), // Акцент
                Location = new Point(115, 25),
                AutoSize = true
            };
            var btnLogout = new Button
            {
                Text = "Выйти",
                Size = new Size(100, 38),
                Location = new Point(300, 60),
                BackColor = Color.IndianRed,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnLogout.Click += (s, e) =>
            {
                currentUser.Clear();
                failedAttempts = 0;
                blockUntil = DateTime.MinValue;
                permanentBlock = false;
                blockTimer.Stop();
                ShowLoginForm();
            };
            userPanel.Controls.AddRange(new Control[] { picUser, lblUserInfo, btnLogout });
            Controls.Add(userPanel);
            var buttons = new List<Button>
            {
                MenuButton("Просмотр продукции", 180, () => new CatalogForm(this).ShowDialog()),
                MenuButton("История входов", 300, () => new HistoryForm(this).ShowDialog()),
            };
            string role = currentUser.GetValueOrDefault("Role")?.ToString() ?? "Гость";
            if (role == "Администратор" || role == "Менеджер")
                buttons.Add(MenuButton("Управление товарами", 420, () => new ProductManagementForm(this).ShowDialog()));
            if (role == "Администратор")
                buttons.Add(MenuButton("Управление пользователями", 540, () => new UserManagementForm(this).ShowDialog()));
            buttons.Add(MenuButton("Выйти из системы", 660, () =>
            {
                if (MessageBox.Show("Вы уверены, что хотите выйти из системы?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    currentUser.Clear();
                    ShowLoginForm();
                }
            }));
            Controls.AddRange(buttons.ToArray());
        }
        private Button MenuButton(string text, int top, Action action)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(700, 90),
                Location = new Point((Width - 700) / 2, top),
                Font = new Font("Gabriola", 16F),
                BackColor = Color.FromArgb(187, 217, 178), // Дополнительный
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(50, 0, 0, 0)
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.LightGray;
            b.MouseEnter += (s, e) => { b.BackColor = Color.FromArgb(45, 96, 51); b.ForeColor = Color.White; };
            b.MouseLeave += (s, e) => { b.BackColor = Color.FromArgb(187, 217, 178); b.ForeColor = Color.Black; };
            b.Click += (s, e) => action();
            return b;
        }
        private Image MakeCircularImage(Image img, int size)
        {
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new TextureBrush(img);
            using var pen = new Pen(Color.FromArgb(45, 96, 51), 3); // Акцент
            var rect = new Rectangle(0, 0, size, size);
            g.FillEllipse(brush, rect);
            g.DrawEllipse(pen, rect);
            return bmp;
        }
        public static int CalculateRequiredMaterial(int productId, int materialId, int productCount, double param1, double param2, double stockQuantity)
        {
            if (productCount <= 0 || param1 <= 0 || param2 <= 0 || stockQuantity < 0) return -1;
            try
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT Coefficient, DefectPercent FROM ProductMaterials WHERE ProductID = @pid AND MaterialID = @mid", conn);
                cmd.Parameters.AddWithValue("@pid", productId);
                cmd.Parameters.AddWithValue("@mid", materialId);
                using var reader = cmd.ExecuteReader();
                if (!reader.Read()) return -1;
                double coefficient = reader.GetDouble(0);
                double defectPercent = reader.GetDouble(1);
                double requiredPerUnit = param1 * param2 * coefficient;
                double totalRequired = requiredPerUnit * productCount;
                double withDefect = totalRequired * (1 + defectPercent / 100.0);
                double needed = withDefect - stockQuantity;
                return needed > 0 ? (int)Math.Ceiling(needed) : 0;
            }
            catch
            {
                return -1;
            }
        }
        public static double CalculateProductCost(int productId)
        {
            double cost = 0;
            try
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand(@"
                    SELECT m.Price, pm.Coefficient, pm.DefectPercent
                    FROM ProductMaterials pm
                    JOIN Materials m ON pm.MaterialID = m.MaterialID
                    WHERE pm.ProductID = @pid", conn);
                cmd.Parameters.AddWithValue("@pid", productId);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    double price = reader.GetDouble(0);
                    double coeff = reader.GetDouble(1);
                    double defect = reader.GetDouble(2);
                    cost += price * coeff * (1 + defect / 100);
                }
                cost = Math.Floor(cost * 100) / 100; // Занижение до сотых
                return cost < 0 ? 0 : cost;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка расчета стоимости продукта: " + ex.Message);
                return 0;
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && hIcon != IntPtr.Zero)
            {
                DestroyIcon(hIcon);
                hIcon = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }
        public class BackForm : Form
        {
            private IntPtr hIcon = IntPtr.Zero;
            protected Form1 ParentForm;
            public BackForm(Form1 parent, string title)
            {
                ParentForm = parent;
                this.Text = $"Наш Декор — {title}";
                this.Size = new Size(1420, 1200);
                this.StartPosition = FormStartPosition.CenterParent;
                this.BackColor = Color.White; // Основной #FFFFFF
                this.Font = new Font("Segoe UI", 10.5F);

                using (var bmp = new Bitmap("Наш декор.ico"))
                {
                    hIcon = bmp.GetHicon();
                    this.Icon = Icon.FromHandle(hIcon);
                }

                var btnBack = new Button
                {
                    Text = "Назад",
                    Size = new Size(140, 60),
                    Location = new Point(20, 20),
                    BackColor = Color.FromArgb(45, 96, 51), // Акцент
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 12F, FontStyle.Bold)
                };
                btnBack.Click += (s, e) => this.Close();
                Controls.Add(btnBack);
            }
            protected override void Dispose(bool disposing)
            {
                if (disposing && hIcon != IntPtr.Zero)
                {
                    DestroyIcon(hIcon);
                    hIcon = IntPtr.Zero;
                }
                base.Dispose(disposing);
            }
        }
        public class CatalogForm : BackForm
        {
            private TextBox txtSearch;
            private ComboBox cmbSupplier;
            private DataTable originalTable;
            private FlowLayoutPanel flowPanel;
            public CatalogForm(Form1 parent) : base(parent, "Каталог продукции")
            {
                var header = new Panel { Dock = DockStyle.Top, Height = 120, BackColor = Color.FromArgb(45, 96, 51) }; // Акцент
                /// var title = new Label { Text = "Каталог продукции", Font = new Font("Gabriola", 26F, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(30, 30) };
                /// header.Controls.Add(title);
                /// Controls.Add(header);
                var searchPanel = new Panel { Dock = DockStyle.Top, Height = 80, BackColor = Color.FromArgb(187, 217, 178) }; // Дополнительный
                var lblSearch = new Label { Text = "Поиск по названию, артикулу или описанию:", Location = new Point(180, 25), AutoSize = true, Font = new Font("Segoe UI", 12F), ForeColor = Color.FromArgb(80, 80, 80) };
                txtSearch = new TextBox { Location = new Point(530, 22), Width = 500, Font = new Font("Segoe UI", 14F), BorderStyle = BorderStyle.FixedSingle };
                txtSearch.TextChanged += (s, e) => ApplyFilter();
                var btnClear = new Button { Text = "×", Location = new Point(1040, 22), Size = new Size(40, 40), Font = new Font("Segoe UI", 16F, FontStyle.Bold), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(220, 220, 220), ForeColor = Color.Gray };
                btnClear.Click += (s, e) => { txtSearch.Clear(); txtSearch.Focus(); };
                var lblSupplier = new Label { Text = "Поставщик:", Location = new Point(1100, 25), AutoSize = true, Font = new Font("Segoe UI", 12F), ForeColor = Color.FromArgb(80, 80, 80) };
                cmbSupplier = new ComboBox { Location = new Point(1190, 22), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 12F) };
                cmbSupplier.SelectedIndexChanged += (s, e) => ApplyFilter();
                searchPanel.Controls.AddRange(new Control[] { lblSearch, txtSearch, btnClear, lblSupplier, cmbSupplier });
                Controls.Add(searchPanel);
                flowPanel = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoScroll = true,
                    Padding = new Padding(100, 100, 100, 100),
                };
                Controls.Add(flowPanel);
                LoadSuppliers();
                LoadProducts();
                this.Load += CatalogForm_Load;
            }
            private void CatalogForm_Load(object sender, EventArgs e)
            {
                LoadSuppliers();
                LoadProducts();
            }
            private void LoadSuppliers()
            {
                cmbSupplier.Items.Add("Все поставщики");
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT SupplierName FROM Suppliers ORDER BY SupplierName", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    cmbSupplier.Items.Add(reader.GetString(0));
                }
                cmbSupplier.SelectedIndex = 0;
            }
            private void LoadProducts()
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var da = new SQLiteDataAdapter(@"
        SELECT p.ProductID,
               p.ProductName AS ProductName,
               p.Article AS Article,
               p.MinPartnerPrice AS MinPartnerPrice,
               p.Description AS Description,
               COALESCE(s.SupplierName, 'Без поставщика') AS SupplierName,
               p.Category AS Category,
               p.Width AS Width,
               p.Quantity AS Quantity
        FROM Products p
        LEFT JOIN Suppliers s ON p.SupplierID = s.SupplierID
        ORDER BY p.ProductName", conn);
                originalTable = new DataTable();
                da.Fill(originalTable);
                RenderCards(originalTable.DefaultView.ToTable());
            }
            private void RenderCards(DataTable dt)
            {
                flowPanel.Controls.Clear();
                int spacing = 5;
                foreach (DataRow row in dt.Rows)
                {
                    int id = Convert.ToInt32(row["ProductID"]);
                    string category = row["Category"].ToString();
                    string name = row["ProductName"].ToString();
                    string article = row["Article"].ToString();
                    double minPrice = Convert.ToDouble(row["MinPartnerPrice"]);
                    double width = Convert.ToDouble(row["Width"]);
                    int quantity = Convert.ToInt32(row["Quantity"]);
                    double cost = CalculateProductCost(id);
                    double productTotal = minPrice * quantity;
                    var card = new Panel
                    {
                        Width = flowPanel.Width - flowPanel.Padding.Left - flowPanel.Padding.Right - SystemInformation.VerticalScrollBarWidth,
                        Height = flowPanel.Height - flowPanel.Padding.Top,
                        BackColor = Color.FromArgb(187, 217, 178), // Дополнительный
                        BorderStyle = BorderStyle.FixedSingle,
                        Margin = new Padding(0, 0, 0, 10)
                    };
                    int y = 10;
                    var lblTypeName = new Label
                    {
                        Text = $"{category} | {name}",
                        Font = new Font("Gabriola", 12F, FontStyle.Bold),
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 200, 0)
                    };
                    card.Controls.Add(lblTypeName);
                    var lblCost = new Label
                    {
                        Text = $"Стоимость (р): {productTotal:F2}",
                        Font = new Font("Segoe UI", 12F),
                        AutoSize = true
                    };
                    lblCost.Location = new Point(card.Width - lblCost.Width - 150, y);
                    card.Controls.Add(lblCost);
                    y += Math.Max(lblTypeName.Height, lblCost.Height) + spacing;
                    var lblArticle = new Label
                    {
                        Text = $"Артикул: {article}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblArticle);
                    y += lblArticle.Height + spacing;
                    var lblMinPrice = new Label
                    {
                        Text = $"Минимальная стоимость для партнера (р): {minPrice:F2}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblMinPrice);
                    y += lblMinPrice.Height + spacing;
                    var lblWidth = new Label
                    {
                        Text = $"Ширина (м): {width:F2}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblWidth);
                    y += lblWidth.Height + spacing;
                    var lblQuantity = new Label
                    {
                        Text = $"Количество: {quantity}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblQuantity);
                    y += lblQuantity.Height + spacing;
                    card.Height = y + 10;
                    card.Click += (s, e) =>
                    {
                        new ProductMaterialsForm(ParentForm, id, name).ShowDialog();
                    };
                    flowPanel.Controls.Add(card);
                }
            }
            private void ApplyFilter()
            {
                if (originalTable == null) return;
                string filter = "";
                string searchFilter = txtSearch.Text.Trim();
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    string escaped = searchFilter.Replace("'", "''");
                    filter += $"(ProductName LIKE '%{escaped}%' OR Article LIKE '%{escaped}%' OR Description LIKE '%{escaped}%')";
                }
                string supplier = cmbSupplier.SelectedItem?.ToString();
                if (!string.IsNullOrEmpty(supplier) && supplier != "Все поставщики")
                {
                    string escapedSupplier = supplier.Replace("'", "''");
                    if (!string.IsNullOrEmpty(filter)) filter += " AND ";
                    filter += $"SupplierName = '{escapedSupplier}'";
                }
                try
                {
                    originalTable.DefaultView.RowFilter = filter;
                    RenderCards(originalTable.DefaultView.ToTable());
                    if (originalTable.DefaultView.Count == 0)
                        MessageBox.Show("По вашему запросу ничего не найдено.\nПопробуйте изменить поисковый запрос.", "Результаты не найдены", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка фильтрации: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    RenderCards(originalTable); // Добавил вывод ошибки для отладки
                }
            }
        }
        public class ProductManagementForm : BackForm
        {
            private TextBox txtSearch;
            private ComboBox cmbSupplier;
            private DataTable originalTable;
            private FlowLayoutPanel flowPanel;
            public ProductManagementForm(Form1 parent) : base(parent, "Управление товарами")
            {
                var btnAdd = new Button { Text = "Добавить товар", Location = new Point(200, 100), Size = new Size(220, 60), BackColor = Color.FromArgb(45, 96, 51), ForeColor = Color.White, Font = new Font("Segoe UI", 12F, FontStyle.Bold) };
                btnAdd.Click += (s, e) =>
                {
                    if (activeEditForm != null)
                    {
                        MessageBox.Show("Уже открыто окно редактирования товара!\nЗакройте его перед открытием нового.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    var form = new ProductEditForm(ParentForm, 0);
                    activeEditForm = form;
                    form.FormClosed += (s, e) => { activeEditForm = null; LoadProducts(); };
                    form.ShowDialog();
                };
                var lblSearch = new Label { Text = "Поиск:", Location = new Point(450, 115), AutoSize = true };
                txtSearch = new TextBox { Location = new Point(510, 112), Width = 500, Font = new Font("Segoe UI", 14F) };
                txtSearch.TextChanged += (s, e) => ApplyFilter();
                var lblSupplier = new Label { Text = "Поставщик:", Location = new Point(1020, 115), AutoSize = true };
                cmbSupplier = new ComboBox { Location = new Point(1100, 112), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 12F) };
                cmbSupplier.SelectedIndexChanged += (s, e) => ApplyFilter();
                flowPanel = new FlowLayoutPanel
                {
                    Location = new Point(50, 180),
                    Size = new Size(1300, 520),
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoScroll = true,
                    Padding = new Padding(20)
                };
                Controls.AddRange(new Control[] { btnAdd, lblSearch, txtSearch, lblSupplier, cmbSupplier, flowPanel });
                LoadSuppliers();
                LoadProducts();
            }
            private void LoadSuppliers()
            {
                cmbSupplier.Items.Add("Все поставщики");
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT SupplierName FROM Suppliers ORDER BY SupplierName", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    cmbSupplier.Items.Add(reader.GetString(0));
                }
                cmbSupplier.SelectedIndex = 0;
            }
            private void LoadProducts()
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var da = new SQLiteDataAdapter(@"
                    SELECT p.ProductID,
                           p.ProductName AS ProductName,
                           p.Article AS Article,
                           p.MinPartnerPrice AS MinPartnerPrice,
                           p.Description AS Description,
                           COALESCE(s.SupplierName, 'Без поставщика') AS SupplierName,
                           p.Category AS Category,
                           p.Width AS Width,
                           p.Quantity AS Quantity
                    FROM Products p
                    LEFT JOIN Suppliers s ON p.SupplierID = s.SupplierID
                    ORDER BY p.ProductName", conn);
                originalTable = new DataTable();
                da.Fill(originalTable);
                RenderCards(originalTable.DefaultView.ToTable());
            }
            private void RenderCards(DataTable dt)
            {
                flowPanel.Controls.Clear();
                int spacing = 5;
                foreach (DataRow row in dt.Rows)
                {
                    int id = Convert.ToInt32(row["ProductID"]);
                    string category = row["Category"].ToString();
                    string name = row["ProductName"].ToString();
                    string article = row["Article"].ToString();
                    double minPrice = Convert.ToDouble(row["MinPartnerPrice"]);
                    double width = Convert.ToDouble(row["Width"]);
                    int quantity = Convert.ToInt32(row["Quantity"]);
                    double cost = CalculateProductCost(id);
                    double productTotal = minPrice * quantity;
                    var card = new Panel
                    {
                        Width = flowPanel.ClientSize.Width - flowPanel.Padding.Left - flowPanel.Padding.Right - SystemInformation.VerticalScrollBarWidth,
                        BackColor = Color.FromArgb(187, 217, 178), // Дополнительный
                        BorderStyle = BorderStyle.FixedSingle,
                        Margin = new Padding(0, 0, 0, 10)
                    };
                    card.Tag = id; // Store ID
                    int y = 10;
                    var lblTypeName = new Label
                    {
                        Text = $"{category} | {name}",
                        Font = new Font("Gabriola", 12F, FontStyle.Bold),
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 200, 0)
                    };
                    card.Controls.Add(lblTypeName);
                    var lblCost = new Label
                    {
                        Text = $"Стоимость (р): {productTotal:F2}",
                        Font = new Font("Segoe UI", 12F),
                        AutoSize = true
                    };
                    lblCost.Location = new Point(card.Width - lblCost.Width - 150, y);
                    card.Controls.Add(lblCost);
                    y += Math.Max(lblTypeName.Height, lblCost.Height) + spacing;
                    var lblArticle = new Label
                    {
                        Text = $"Артикул: {article}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblArticle);
                    y += lblArticle.Height + spacing;
                    var lblMinPrice = new Label
                    {
                        Text = $"Минимальная стоимость для партнера (р): {minPrice:F2}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblMinPrice);
                    y += lblMinPrice.Height + spacing;
                    var lblWidth = new Label
                    {
                        Text = $"Ширина (м): {width:F2}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblWidth);
                    y += lblWidth.Height + spacing;
                    var lblQuantity = new Label
                    {
                        Text = $"Количество: {quantity}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblQuantity);
                    y += lblQuantity.Height + spacing;
                    var lblProductTotal = new Label
                    {
                        Text = $"Общая стоимость (р): {productTotal:F2}",
                        Location = new Point(10, y),
                        AutoSize = true,
                        MaximumSize = new Size(card.Width - 20, 0)
                    };
                    card.Controls.Add(lblProductTotal);
                    y += lblProductTotal.Height + spacing;
                    // Add buttons for management
                    var btnMaterials = new Button
                    {
                        Text = "Материалы",
                        Size = new Size(150, 40),
                        Location = new Point(10, y),
                        BackColor = Color.FromArgb(45, 96, 51),
                        ForeColor = Color.White,
                        FlatStyle = FlatStyle.Flat
                    };
                    btnMaterials.Click += (s, e) => new ProductMaterialsForm(ParentForm, id, name).ShowDialog();
                    card.Controls.Add(btnMaterials);
                    var btnEdit = new Button
                    {
                        Text = "Редактировать",
                        Size = new Size(150, 40),
                        Location = new Point(170, y),
                        BackColor = Color.FromArgb(45, 96, 51),
                        ForeColor = Color.White,
                        FlatStyle = FlatStyle.Flat
                    };
                    btnEdit.Click += (s, e) =>
                    {
                        if (activeEditForm == null)
                        {
                            var form = new ProductEditForm(ParentForm, id);
                            activeEditForm = form;
                            form.FormClosed += (s2, e2) => { activeEditForm = null; LoadProducts(); };
                            form.ShowDialog();
                        }
                    };
                    card.Controls.Add(btnEdit);
                    var btnDelete = new Button
                    {
                        Text = "Удалить",
                        Size = new Size(150, 40),
                        Location = new Point(card.Width - 160, y),
                        BackColor = Color.IndianRed,
                        ForeColor = Color.White,
                        FlatStyle = FlatStyle.Flat
                    };
                    btnDelete.Click += (s, e) =>
                    {
                        if (MessageBox.Show($"Вы уверены, что хотите удалить товар:\n\"{name}\"?\n\nЭто действие нельзя отменить!", "Подтверждение удаления", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                        {
                            try
                            {
                                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                                conn.Open();
                                var cmd = new SQLiteCommand("DELETE FROM Products WHERE ProductID = @id", conn);
                                cmd.Parameters.AddWithValue("@id", id);
                                cmd.ExecuteNonQuery();
                                MessageBox.Show("Товар успешно удалён!", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                                LoadProducts();
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show($"Не удалось удалить товар:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                        }
                    };
                    card.Controls.Add(btnDelete);
                    y += btnMaterials.Height + spacing;
                    card.Height = y + 10;
                    flowPanel.Controls.Add(card);
                }
            }
            private void ApplyFilter()
            {
                if (originalTable == null) return;
                string filter = "";
                string searchFilter = txtSearch.Text.Trim();
                if (!string.IsNullOrEmpty(searchFilter))
                {
                    string escaped = searchFilter.Replace("'", "''");
                    filter += $"(ProductName LIKE '%{escaped}%' OR Article LIKE '%{escaped}%' OR Description LIKE '%{escaped}%')";
                }
                string supplier = cmbSupplier.SelectedItem?.ToString();
                if (!string.IsNullOrEmpty(supplier) && supplier != "Все поставщики")
                {
                    string escapedSupplier = supplier.Replace("'", "''");
                    if (!string.IsNullOrEmpty(filter)) filter += " AND ";
                    filter += $"SupplierName = '{escapedSupplier}'";
                }
                try
                {
                    originalTable.DefaultView.RowFilter = filter;
                    RenderCards(originalTable.DefaultView.ToTable());
                    if (originalTable.DefaultView.Count == 0)
                        MessageBox.Show("По вашему запросу ничего не найдено.\nПопробуйте изменить условия поиска.", "Результаты не найдены", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка фильтрации: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    RenderCards(originalTable); // Добавил вывод ошибки для отладки
                }
            }
        }
        public class ProductEditForm : BackForm
        {
            public ProductEditForm(Form1 parent, int productId) : base(parent, productId == 0 ? "Добавление товара" : "Редактирование товара")
            {
                var txtName = new TextBox { Location = new Point(50, 100), Width = 800 };
                var txtArticle = new TextBox { Location = new Point(50, 180), Width = 400 };
                var txtDesc = new TextBox { Location = new Point(50, 260), Width = 800, Height = 200, Multiline = true, ScrollBars = ScrollBars.Vertical };
                var txtPrice = new TextBox { Location = new Point(50, 480), Width = 300 };
                var txtWidth = new TextBox { Location = new Point(50, 530), Width = 300 };
                var txtQuantity = new TextBox { Location = new Point(50, 580), Width = 300 };
                var lblSupplier = new Label { Text = "Поставщик:", Location = new Point(50, 630), Font = new Font("Gabriola", 12F, FontStyle.Bold) };
                var cmbSupplier = new ComboBox { Location = new Point(50, 660), Width = 800, DropDownStyle = ComboBoxStyle.DropDownList };
                LoadSuppliers(cmbSupplier);
                if (productId != 0)
                {
                    using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT ProductName, Article, Description, MinPartnerPrice, SupplierID, Width, Quantity FROM Products WHERE ProductID = @id", conn);
                    cmd.Parameters.AddWithValue("@id", productId);
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        txtName.Text = r.GetString(0);
                        txtArticle.Text = r.GetString(1);
                        txtDesc.Text = r.IsDBNull(2) ? "" : r.GetString(2);
                        txtPrice.Text = r.GetDouble(3).ToString("F2");
                        txtWidth.Text = r.GetDouble(5).ToString("F2");
                        txtQuantity.Text = r.GetInt32(6).ToString();
                        if (!r.IsDBNull(4))
                        {
                            int supplierId = r.GetInt32(4);
                            cmbSupplier.SelectedIndex = cmbSupplier.Items.IndexOf(GetSupplierName(supplierId));
                        }
                    }
                }
                var btnSave = new Button { Text = "Сохранить", Location = new Point(50, 720), Size = new Size(800, 80), BackColor = Color.FromArgb(45, 96, 51), ForeColor = Color.White, Font = new Font("Segoe UI", 16F, FontStyle.Bold) };
                btnSave.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtName.Text) || string.IsNullOrWhiteSpace(txtArticle.Text) || !double.TryParse(txtPrice.Text, out double price) || price < 0 || !double.TryParse(txtWidth.Text, out double width) || width < 0 || !int.TryParse(txtQuantity.Text, out int quantity) || quantity < 0 || cmbSupplier.SelectedItem == null)
                    {
                        MessageBox.Show("Проверьте правильность заполнения полей:\n• Название и артикул обязательны\n• Цена, ширина и количество должны быть положительными числами\n• Выберите поставщика", "Ошибка ввода", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    int supplierId = GetSupplierId(cmbSupplier.SelectedItem.ToString());
                    try
                    {
                        using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                        conn.Open();
                        string sql = productId == 0
                            ? "INSERT INTO Products (ProductName, Article, Description, MinPartnerPrice, SupplierID, Width, Quantity) VALUES (@n, @a, @d, @p, @s, @w, @q)"
                            : "UPDATE Products SET ProductName = @n, Article = @a, Description = @d, MinPartnerPrice = @p, SupplierID = @s, Width = @w, Quantity = @q WHERE ProductID = @id";
                        var cmd = new SQLiteCommand(sql, conn);
                        cmd.Parameters.AddWithValue("@n", txtName.Text.Trim());
                        cmd.Parameters.AddWithValue("@a", txtArticle.Text.Trim());
                        cmd.Parameters.AddWithValue("@d", txtDesc.Text.Trim());
                        cmd.Parameters.AddWithValue("@p", price);
                        cmd.Parameters.AddWithValue("@s", supplierId);
                        cmd.Parameters.AddWithValue("@w", width);
                        cmd.Parameters.AddWithValue("@q", quantity);
                        if (productId != 0) cmd.Parameters.AddWithValue("@id", productId);
                        cmd.ExecuteNonQuery();
                        MessageBox.Show(productId == 0 ? "Товар успешно добавлен!" : "Товар успешно обновлён!", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        this.Close();
                    }
                    catch (SQLiteException ex) when (ex.ResultCode == SQLiteErrorCode.Constraint)
                    {
                        MessageBox.Show("Товар с таким артикулом уже существует!", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Ошибка сохранения:\n{ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                };
                Controls.AddRange(new Control[] {
                    new Label { Text = "Название товара:", Location = new Point(50, 70), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtName,
                    new Label { Text = "Артикул:", Location = new Point(50, 150), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtArticle,
                    new Label { Text = "Описание:", Location = new Point(50, 230), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtDesc,
                    new Label { Text = "Цена для партнёров (₽):", Location = new Point(50, 450), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtPrice,
                    new Label { Text = "Ширина (м):", Location = new Point(50, 500), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtWidth,
                    new Label { Text = "Количество (шт):", Location = new Point(50, 550), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtQuantity,
                    lblSupplier, cmbSupplier,
                    btnSave
                });
            }
            private void LoadSuppliers(ComboBox cmb)
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT SupplierName FROM Suppliers ORDER BY SupplierName", conn);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    cmb.Items.Add(reader.GetString(0));
                }
                if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
            }
            private int GetSupplierId(string name)
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT SupplierID FROM Suppliers WHERE SupplierName = @n", conn);
                cmd.Parameters.AddWithValue("@n", name);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            private string GetSupplierName(int id)
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT SupplierName FROM Suppliers WHERE SupplierID = @id", conn);
                cmd.Parameters.AddWithValue("@id", id);
                return cmd.ExecuteScalar()?.ToString() ?? "";
            }
        }
        public class ProductMaterialsForm : BackForm
        {
            private int ProductId;
            private string ProductName;
            private DataGridView dgvMaterials;
            public ProductMaterialsForm(Form1 parent, int productId, string productName) : base(parent, $"Материалы — {productName}")
            {
                ProductId = productId;
                ProductName = productName;
                var header = new Panel { Dock = DockStyle.Top, Height = 90, BackColor = Color.FromArgb(45, 96, 51) }; // Акцент
                var title = new Label { Text = "Материалы для производства", Font = new Font("Gabriola", 20F, FontStyle.Bold), ForeColor = Color.White, Location = new Point(30, 20) };
                var subtitle = new Label { Text = productName, Font = new Font("Gabriola", 16F), ForeColor = Color.White, Location = new Point(30, 55) };
                header.Controls.AddRange(new Control[] { title, subtitle });
                Controls.Add(header);
                dgvMaterials = new DataGridView
                {
                    Location = new Point(30, 120),
                    Size = new Size(1340, 450),
                    BackgroundColor = Color.FromArgb(187, 217, 178), // Дополнительный
                    BorderStyle = BorderStyle.None,
                    ReadOnly = true,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    RowTemplate = { Height = 50 }
                };
                var btnCalc = new Button
                {
                    Text = "Рассчитать закупку материала",
                    Location = new Point(30, 600),
                    Size = new Size(500, 80),
                    BackColor = Color.FromArgb(45, 96, 51),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 14F, FontStyle.Bold)
                };
                btnCalc.Click += (s, e) => OpenCalculator();
                Controls.AddRange(new Control[] { dgvMaterials, btnCalc });
                LoadMaterials();
            }
            private void LoadMaterials()
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var da = new SQLiteDataAdapter(@"
                    SELECT m.MaterialName AS [Наименование материала],
                           m.StockQuantity AS [На складе],
                           pm.Coefficient AS [Коэффициент],
                           pm.DefectPercent AS [Брак %]
                    FROM ProductMaterials pm
                    JOIN Materials m ON pm.MaterialID = m.MaterialID
                    WHERE pm.ProductID = @id", conn);
                da.SelectCommand.Parameters.AddWithValue("@id", ProductId);
                var dt = new DataTable();
                da.Fill(dt);
                dgvMaterials.DataSource = dt;
            }
            private void OpenCalculator()
            {
                if (dgvMaterials.SelectedRows.Count == 0)
                {
                    MessageBox.Show("Выберите материал для расчёта!", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                string materialName = dgvMaterials.SelectedRows[0].Cells["Наименование материала"].Value.ToString();
                double stock = Convert.ToDouble(dgvMaterials.SelectedRows[0].Cells["На складе"].Value);
                var calcForm = new Form
                {
                    Text = $"Расчёт закупки: {materialName}",
                    Size = new Size(600, 580),
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    BackColor = Color.FromArgb(187, 217, 178) // Дополнительный
                };
                using (var bmp = new Bitmap("Наш декор.ico"))
                {
                    IntPtr hIconLocal = bmp.GetHicon();
                    calcForm.Icon = Icon.FromHandle(hIconLocal);

                    var lblCount = new Label { Text = "Количество продукции (шт):", Location = new Point(50, 50), AutoSize = true };
                    var txtCount = new TextBox { Location = new Point(50, 80), Width = 500 };
                    var lblP1 = new Label { Text = "Параметр 1 (длина/высота, м):", Location = new Point(50, 130), AutoSize = true };
                    var txtP1 = new TextBox { Location = new Point(50, 160), Width = 500 };
                    var lblP2 = new Label { Text = "Параметр 2 (ширина/глубина, м):", Location = new Point(50, 210), AutoSize = true };
                    var txtP2 = new TextBox { Location = new Point(50, 240), Width = 500 };
                    var btnCalc = new Button { Text = "РАССЧИТАТЬ", Location = new Point(50, 320), Size = new Size(500, 80), BackColor = Color.FromArgb(45, 96, 51), ForeColor = Color.White, Font = new Font("Segoe UI", 16F, FontStyle.Bold) };
                    var lblResult = new Label { Location = new Point(50, 420), Width = 500, Height = 100, Font = new Font("Segoe UI", 14F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
                    btnCalc.Click += (s, e) =>
                    {
                        if (!int.TryParse(txtCount.Text, out int count) || count <= 0 ||
                            !double.TryParse(txtP1.Text, out double p1) || p1 <= 0 ||
                            !double.TryParse(txtP2.Text, out double p2) || p2 <= 0)
                        {
                            lblResult.Text = "Ошибка: введите корректные положительные числа!";
                            lblResult.ForeColor = Color.Red;
                            return;
                        }
                        int materialId = GetMaterialId(materialName);
                        int result = Form1.CalculateRequiredMaterial(ProductId, materialId, count, p1, p2, stock);
                        lblResult.ForeColor = result > 0 ? Color.DarkRed : Color.DarkGreen;
                        lblResult.Text = result switch
                        {
                            -1 => "Ошибка: материал не найден",
                            0 => "На складе достаточно материала!",
                            _ => $"Нужно закупить: {result} единиц"
                        };
                    };
                    calcForm.Controls.AddRange(new Control[] { lblCount, txtCount, lblP1, txtP1, lblP2, txtP2, btnCalc, lblResult });
                    calcForm.ShowDialog();
                    Form1.DestroyIcon(hIconLocal);
                }
            }
            private int GetMaterialId(string name)
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var cmd = new SQLiteCommand("SELECT MaterialID FROM Materials WHERE MaterialName = @n", conn);
                cmd.Parameters.AddWithValue("@n", name);
                var res = cmd.ExecuteScalar();
                return res != null ? Convert.ToInt32(res) : -1;
            }
        }
        public class UserManagementForm : BackForm
        {
            private DataGridView dgv;
            public UserManagementForm(Form1 parent) : base(parent, "Управление пользователями")
            {
                var btnAdd = new Button { Text = "Добавить пользователя", Location = new Point(50, 100), Size = new Size(300, 60), BackColor = Color.FromArgb(45, 96, 51), ForeColor = Color.White };
                btnAdd.Click += (s, e) => { new UserEditForm(ParentForm).ShowDialog(); LoadUsers(); };
                dgv = new DataGridView { Location = new Point(50, 180), Size = new Size(1300, 500), ReadOnly = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
                dgv.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) new UserEditForm(ParentForm, dgv.Rows[e.RowIndex].Cells["Login"].Value.ToString()).ShowDialog(); LoadUsers(); };
                var btnDelete = new Button { Text = "Удалить пользователя", Location = new Point(1050, 700), Size = new Size(300, 60), BackColor = Color.IndianRed, ForeColor = Color.White };
                btnDelete.Click += (s, e) =>
                {
                    if (dgv.SelectedRows.Count > 0 && dgv.SelectedRows[0].Cells["Login"].Value.ToString() != "admin" && MessageBox.Show("Удалить пользователя?", "Подтверждение", MessageBoxButtons.YesNo) == DialogResult.Yes)
                    {
                        using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                        conn.Open();
                        var cmd = new SQLiteCommand("DELETE FROM Users WHERE Login = @l", conn);
                        cmd.Parameters.AddWithValue("@l", dgv.SelectedRows[0].Cells["Login"].Value);
                        cmd.ExecuteNonQuery();
                        LoadUsers();
                    }
                };
                Controls.AddRange(new Control[] { btnAdd, dgv, btnDelete });
                LoadUsers();
            }
            private void LoadUsers()
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var da = new SQLiteDataAdapter("SELECT Login, Role, FullName FROM Users", conn);
                var dt = new DataTable();
                da.Fill(dt);
                dgv.DataSource = dt;
            }
        }
        public class UserEditForm : BackForm
        {
            public UserEditForm(Form1 parent, string login = null) : base(parent, login == null ? "Новый пользователь" : "Редактирование пользователя")
            {
                var txtLogin = new TextBox { Location = new Point(50, 100), Width = 800, Enabled = login == null };
                var txtPass = new TextBox { Location = new Point(50, 180), Width = 800, UseSystemPasswordChar = true };
                var txtName = new TextBox { Location = new Point(50, 260), Width = 800 };
                var cmbRole = new ComboBox { Location = new Point(50, 340), Width = 800, DropDownStyle = ComboBoxStyle.DropDownList };
                cmbRole.Items.AddRange(new[] { "Администратор", "Менеджер", "Гость" });
                if (login != null)
                {
                    using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                    conn.Open();
                    var cmd = new SQLiteCommand("SELECT Password, FullName, Role FROM Users WHERE Login = @l", conn);
                    cmd.Parameters.AddWithValue("@l", login);
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        txtLogin.Text = login;
                        txtPass.Text = r.GetString(0);
                        txtName.Text = r.GetString(1);
                        cmbRole.SelectedItem = r.GetString(2);
                    }
                }
                var btnSave = new Button { Text = "Сохранить", Location = new Point(50, 440), Size = new Size(800, 80), BackColor = Color.FromArgb(45, 96, 51), ForeColor = Color.White, Font = new Font("Segoe UI", 16F, FontStyle.Bold) };
                btnSave.Click += (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(txtLogin.Text) || string.IsNullOrWhiteSpace(txtPass.Text))
                    {
                        MessageBox.Show("Заполните все поля!", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                    conn.Open();
                    var cmd = login == null
                        ? new SQLiteCommand("INSERT INTO Users (Login, Password, Role, FullName) VALUES (@l, @p, @r, @n)", conn)
                        : new SQLiteCommand("UPDATE Users SET Password = @p, Role = @r, FullName = @n WHERE Login = @l", conn);
                    cmd.Parameters.AddWithValue("@l", txtLogin.Text);
                    cmd.Parameters.AddWithValue("@p", txtPass.Text);
                    cmd.Parameters.AddWithValue("@r", cmbRole.SelectedItem ?? "Гость");
                    cmd.Parameters.AddWithValue("@n", txtName.Text);
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("Пользователь сохранён!", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    this.Close();
                };
                Controls.AddRange(new Control[] {
                    new Label { Text = "Логин:", Location = new Point(50, 70), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtLogin,
                    new Label { Text = "Пароль:", Location = new Point(50, 150), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtPass,
                    new Label { Text = "ФИО:", Location = new Point(50, 230), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, txtName,
                    new Label { Text = "Роль:", Location = new Point(50, 310), Font = new Font("Gabriola", 12F, FontStyle.Bold) }, cmbRole,
                    btnSave
                });
            }
        }
        public class HistoryForm : BackForm
        {
            private DataGridView dgv;
            private DataTable originalTable;
            private TextBox txtLoginFilter;
            private DateTimePicker dtpFrom;
            private DateTimePicker dtpTo;
            private ComboBox cmbStatus;
            public HistoryForm(Form1 parent) : base(parent, "История входов")
            {
                var filterPanel = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = 140,
                    BackColor = Color.FromArgb(187, 217, 178), // Дополнительный
                    Padding = new Padding(20)
                };
                var lblTitle = new Label
                {
                    Text = "Фильтры",
                    Font = new Font("Gabriola", 16F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(45, 96, 51),
                    Location = new Point(10, 10),
                    AutoSize = true
                };
                var lblLogin = new Label { Text = "Логин:", Location = new Point(30, 50), AutoSize = true };
                txtLoginFilter = new TextBox
                {
                    Location = new Point(100, 47),
                    Width = 250,
                    Font = new Font("Segoe UI", 12F)
                };
                txtLoginFilter.TextChanged += (s, e) => ApplyFilters();
                var lblFrom = new Label { Text = "С даты:", Location = new Point(380, 50), AutoSize = true };
                dtpFrom = new DateTimePicker
                {
                    Location = new Point(450, 47),
                    Width = 200,
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "dd.MM.yyyy HH:mm"
                };
                dtpFrom.ValueChanged += (s, e) => ApplyFilters();
                var lblTo = new Label { Text = "По дату:", Location = new Point(680, 50), AutoSize = true };
                dtpTo = new DateTimePicker
                {
                    Location = new Point(750, 47),
                    Width = 200,
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "dd.MM.yyyy HH:mm"
                };
                dtpTo.Value = DateTime.Now;
                dtpTo.ValueChanged += (s, e) => ApplyFilters();
                var lblStatus = new Label { Text = "Статус:", Location = new Point(980, 50), AutoSize = true };
                cmbStatus = new ComboBox
                {
                    Location = new Point(1050, 47),
                    Width = 200,
                    DropDownStyle = ComboBoxStyle.DropDownList
                };
                cmbStatus.Items.AddRange(new[] { "Все", "Успешно", "Неудачно" });
                cmbStatus.SelectedIndex = 0;
                cmbStatus.SelectedIndexChanged += (s, e) => ApplyFilters();
                var btnClear = new Button
                {
                    Text = "Обновить",
                    Location = new Point(1280, 40),
                    Size = new Size(100, 40),
                    BackColor = Color.FromArgb(45, 96, 51),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat
                };
                btnClear.Click += (s, e) =>
                {
                    txtLoginFilter.Clear();
                    dtpFrom.Value = new DateTime(DateTime.Now.Year, 1, 1);
                    dtpTo.Value = DateTime.Now;
                    cmbStatus.SelectedIndex = 0;
                    ApplyFilters();
                };
                filterPanel.Controls.AddRange(new Control[]
                {
                    lblTitle, lblLogin, txtLoginFilter,
                    lblFrom, dtpFrom, lblTo, dtpTo,
                    lblStatus, cmbStatus, btnClear
                });
                dgv = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    BackgroundColor = Color.FromArgb(187, 217, 178), // Дополнительный
                    BorderStyle = BorderStyle.None,
                    ReadOnly = true,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    RowHeadersVisible = false,
                    AllowUserToResizeRows = false,
                    ColumnHeadersHeight = 60,
                    RowTemplate = { Height = 50 }
                };
                dgv.EnableHeadersVisualStyles = false;
                dgv.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(45, 96, 51);
                dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
                dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Gabriola", 12F, FontStyle.Bold);
                dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 96, 51);
                dgv.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(187, 217, 178);
                Controls.Add(dgv);
                Controls.Add(filterPanel);
                LoadHistory();
                ApplyFilters();
            }
            private void LoadHistory()
            {
                using var conn = new SQLiteConnection("Data Source=nash_dekor.db;Version=3;");
                conn.Open();
                var da = new SQLiteDataAdapter(@"
            SELECT
                ID,
                Time AS [Время входа],
                Login AS [Логин],
                CASE WHEN Success = 1 THEN 'Успешно' ELSE 'Неудачно' END AS [Статус]
            FROM Logins
            ORDER BY Time DESC", conn);
                originalTable = new DataTable();
                da.Fill(originalTable);
                dgv.DataSource = originalTable;
            }
            private void ApplyFilters()
            {
                if (originalTable == null) return;
                string filter = "1=1";
                if (!string.IsNullOrWhiteSpace(txtLoginFilter.Text))
                {
                    string escaped = txtLoginFilter.Text.Trim().Replace("'", "''");
                    filter += $" AND [Логин] LIKE '%{escaped}%'";
                }
                // Правильный формат для SQLite в RowFilter — 'yyyy-MM-dd HH:mm:ss'
                string from = dtpFrom.Value.ToString("yyyy-MM-dd HH:mm:ss");
                string to = dtpTo.Value.ToString("yyyy-MM-dd HH:mm:ss");
                filter += $" AND [Время входа] >= '{from}'";
                filter += $" AND [Время входа] <= '{to}'";
                if (cmbStatus.SelectedItem?.ToString() == "Успешно")
                    filter += " AND [Статус] = 'Успешно'";
                else if (cmbStatus.SelectedItem?.ToString() == "Неудачно")
                    filter += " AND [Статус] = 'Неудачно'";
                try
                {
                    originalTable.DefaultView.RowFilter = filter;
                    dgv.DataSource = originalTable.DefaultView;
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка фильтрации: " + ex.Message + "\n\nФильтр: " + filter,
                                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
        internal static class Program
        {
            [STAThread]
            static void Main()
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Form1());
            }
        }
    }
}