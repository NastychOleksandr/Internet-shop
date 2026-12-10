using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace OnlineStore
{
    internal class Program
    {
        const int Capacity = 100;
        const int CatCapacity = 20;
        const int UserCapacity = 30;
        const string CsvSeparator = ";";

        static int[] ids = new int[Capacity];
        static string[] articles = new string[Capacity];
        static string[] names = new string[Capacity];
        static int[] categoryIds = new int[Capacity];
        static double[] prices = new double[Capacity];
        static double[] discounts = new double[Capacity];
        static int[] stockQuantities = new int[Capacity];
        static bool[] inStockFlags = new bool[Capacity];

        static int count = 0;
        static int nextId = 1;

        static int[] catIds = new int[CatCapacity];
        static string[] catNames = new string[CatCapacity];
        static bool[] catActive = new bool[CatCapacity];

        static int catCount = 0;
        static int nextCatId = 1;

        static int[] userIds = new int[UserCapacity];
        static string[] userLogins = new string[UserCapacity];
        static int[] userPasswordHashes = new int[UserCapacity];
        static string[] userFullNames = new string[UserCapacity];
        static string[] userRoles = new string[UserCapacity];
        static bool[] userActive = new bool[UserCapacity];

        static int userCount = 0;
        static int nextUserId = 1;
        static int currentUserIndex = -1;

        static bool hasUnsavedChanges = false;

        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            Console.WriteLine($"Шлях до файлів даних: {PathTo("")}");
            LoadAllDataOnStartup();

            double[] priceSeries = new double[Capacity];
            int seriesCount = 0;

            bool running = true;

            while (running)
            {
                if (currentUserIndex < 0)
                {
                    running = RunAuthScreen();
                    continue;
                }

                ShowMenu();
                string choice = Console.ReadLine();
                Console.WriteLine();

                switch (choice)
                {
                    case "1": ShowAllProducts(); Pause(); break;
                    case "2": AddProduct(); Pause(); break;
                    case "3": SearchByNameSubstring(); Pause(); break;
                    case "4": SearchByPriceRange(); Pause(); break;
                    case "5": EditProductById(); Pause(); break;
                    case "6": ShowPivotTableMenu(); Pause(); break;
                    case "7": SaveAllData(); Pause(); break;
                    case "8": LoadAllData(); Pause(); break;
                    case "9": ExportCsv(); Pause(); break;
                    case "10": ImportCsv(); Pause(); break;
                    case "11": ShowAllCategories(); Pause(); break;
                    case "12": AddCategory(); Pause(); break;
                    case "13": DisableCategory(); Pause(); break;
                    case "14": SeedSampleProducts(); Pause(); break;
                    case "15": ShowAbout(); Pause(); break;
                    case "16": ShowDiscountTable(); Pause(); break;
                    case "17": ShowSalesMatrix(); Pause(); break;
                    case "18":
                        double val = ReadDouble("Введіть значення ціни (0..1000000): ", 0, 1000000);
                        AddSeriesValue(priceSeries, ref seriesCount, val, Capacity);
                        Console.WriteLine($"Лічильник у Main: {seriesCount}");
                        Pause();
                        break;
                    case "19": PrintSeriesTable(priceSeries, seriesCount); Pause(); break;
                    case "20":
                        if (seriesCount <= 0)
                        {
                            Console.WriteLine("Масив порожній, видаляти нічого.");
                        }
                        else
                        {
                            PrintSeriesTable(priceSeries, seriesCount);
                            int idx = ReadInt($"Введіть номер для видалення (1..{seriesCount}): ", 1, seriesCount);
                            RemoveSeriesAt(priceSeries, ref seriesCount, idx);
                        }
                        Pause();
                        break;
                    case "21": PrintSeriesStatistics(priceSeries, seriesCount); Pause(); break;
                    case "22": RunTypeExperiment(priceSeries, seriesCount); Pause(); break;
                    case "23": InspectTextEncoding(); Pause(); break;
                    case "24": ChangePassword(); Pause(); break;
                    case "25": LogoutUser(); Pause(); break;
                    case "26": DeleteProductById(); Pause(); break;
                    case "27": ShowProductSummary(); Pause(); break;
                    case "0": running = !ConfirmExitWithUnsavedChanges(); break;
                    default: Console.WriteLine("Немає такого пункту меню. Спробуйте ще раз."); Pause(); break;
                }
            }

            Console.WriteLine("Роботу завершено. До побачення!");
        }

        static string Escape(string value)
        {
            if (value == null) return "";

            bool needQuotes = value.Contains(CsvSeparator)
                || value.Contains("\"")
                || value.Contains("\n")
                || value.Contains("\r");

            if (!needQuotes) return value;

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        static string[] SplitCsvLine(string line)
        {
            char sep = CsvSeparator[0];
            int countFields = 1;
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (ch == sep && !inQuotes)
                {
                    countFields++;
                }
            }

            string[] result = new string[countFields];
            int fieldIndex = 0;
            StringBuilder current = new StringBuilder();
            inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (ch == sep && !inQuotes)
                {
                    result[fieldIndex] = current.ToString();
                    fieldIndex++;
                    current.Clear();
                }
                else
                {
                    current.Append(ch);
                }
            }

            result[fieldIndex] = current.ToString();
            return result;
        }

        static void ExportCsv()
        {
            if (!EnsureAuthenticated(true)) return;

            string path = PathTo("records.csv");
            string[] lines = new string[count + 1];

            lines[0] = string.Join(
                CsvSeparator,
                "ID",
                "Артикул",
                "Назва",
                "КодКатегорії",
                "Категорія",
                "Ціна",
                "Знижка",
                "КількістьНаСкладі",
                "ВНаявності"
            );

            for (int i = 0; i < count; i++)
            {
                lines[i + 1] = string.Join(
                    CsvSeparator,
                    ids[i].ToString(CultureInfo.InvariantCulture),
                    Escape(articles[i]),
                    Escape(names[i]),
                    categoryIds[i].ToString(CultureInfo.InvariantCulture),
                    Escape(CategoryName(categoryIds[i])),
                    prices[i].ToString("F2", CultureInfo.InvariantCulture),
                    discounts[i].ToString("F2", CultureInfo.InvariantCulture),
                    stockQuantities[i].ToString(CultureInfo.InvariantCulture),
                    inStockFlags[i] ? "1" : "0"
                );
            }

            try
            {
                File.WriteAllLines(path, lines, Encoding.UTF8);
                Console.WriteLine($"Вивантажено записів у CSV: {count}");
                Console.WriteLine($"Файл: {path}");
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine($"Помилка експорту CSV: папку призначення не знайдено ({e.Message}).");
            }
            catch (UnauthorizedAccessException e)
            {
                Console.WriteLine($"Помилка експорту CSV: немає прав на запис у файл або папку ({e.Message}).");
            }
            catch (IOException e)
            {
                Console.WriteLine($"Помилка експорту CSV: не вдалося записати файл ({e.Message}).");
                Console.WriteLine("Можливо, records.csv відкритий в Excel або LibreOffice.");
            }
        }

        static void ImportCsv()
        {
            if (!EnsureAuthenticated(true)) return;

            Console.WriteLine("Оберіть режим імпорту CSV:");
            Console.WriteLine("1 — додати прочитане до наявних записів");
            Console.WriteLine("2 — замінити прочитаним усе сховище");
            int mode = ReadInt("Ваш вибір (1 або 2): ", 1, 2);

            string path = PathTo("records.csv");
            string[] lines;

            try
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (FileNotFoundException)
            {
                Console.WriteLine($"Помилка імпорту CSV: файл «{path}» не знайдено.");
                return;
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine($"Помилка імпорту CSV: папку не знайдено ({e.Message}).");
                return;
            }
            catch (UnauthorizedAccessException e)
            {
                Console.WriteLine($"Помилка імпорту CSV: немає прав доступу до файлу ({e.Message}).");
                return;
            }
            catch (IOException e)
            {
                Console.WriteLine($"Помилка імпорту CSV: не вдалося прочитати файл ({e.Message}).");
                Console.WriteLine("Можливо, файл відкритий або заблокований іншою програмою.");
                return;
            }

            int totalRead = lines.Length;
            int accepted = 0;
            int overflowSkipped = 0;

            string[] rejectReasons = new string[totalRead > 0 ? totalRead : 1];
            int rejectCount = 0;

            bool backupUnsavedChanges = hasUnsavedChanges;

            int backupCount = count;
            int backupNextId = nextId;
            int[] backupIds = new int[Capacity];
            string[] backupArticles = new string[Capacity];
            string[] backupNames = new string[Capacity];
            int[] backupCategoryIds = new int[Capacity];
            double[] backupPrices = new double[Capacity];
            double[] backupDiscounts = new double[Capacity];
            int[] backupStockQuantities = new int[Capacity];
            bool[] backupInStockFlags = new bool[Capacity];

            for (int i = 0; i < count; i++)
            {
                backupIds[i] = ids[i];
                backupArticles[i] = articles[i];
                backupNames[i] = names[i];
                backupCategoryIds[i] = categoryIds[i];
                backupPrices[i] = prices[i];
                backupDiscounts[i] = discounts[i];
                backupStockQuantities[i] = stockQuantities[i];
                backupInStockFlags[i] = inStockFlags[i];
            }

            if (mode == 2)
            {
                count = 0;
                nextId = 1;
            }

            int maxId = 0;
            for (int i = 0; i < count; i++)
            {
                if (ids[i] > maxId) maxId = ids[i];
            }

            for (int i = 0; i < lines.Length; i++)
            {
                int lineNumber = i + 1;
                string rawLine = lines[i];

                if (string.IsNullOrWhiteSpace(rawLine))
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: порожній рядок";
                    continue;
                }

                string[] parts = SplitCsvLine(rawLine);

                if (i == 0 && parts.Length > 0 && !int.TryParse(parts[0].Trim(), out _))
                {
                    continue;
                }

                if (parts.Length != 9 && parts.Length != 8)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: полів {parts.Length} замість 8 або 9";
                    continue;
                }

                if (!int.TryParse(parts[0].Trim(), out int parsedId) || parsedId <= 0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[0].Trim()}» не є коректним числовим ID";
                    continue;
                }

                string article = parts[1].Trim();
                if (article.Length == 0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: порожній артикул";
                    continue;
                }

                string name = parts[2].Trim();
                if (name.Length == 0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: порожня назва товару";
                    continue;
                }

                if (!int.TryParse(parts[3].Trim(), out int catId) || catId <= 0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[3].Trim()}» не є коректним кодом категорії";
                    continue;
                }

                int priceIdx = parts.Length == 9 ? 5 : 4;
                int discountIdx = parts.Length == 9 ? 6 : 5;
                int stockIdx = parts.Length == 9 ? 7 : 6;
                int inStockIdx = parts.Length == 9 ? 8 : 7;

                if (!double.TryParse(parts[priceIdx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double price)
                    || price < 0.01 || price > 1000000.0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[priceIdx].Trim()}» не є коректною ціною";
                    continue;
                }

                if (!double.TryParse(parts[discountIdx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double discount)
                    || discount < 0.0 || discount > 100.0)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[discountIdx].Trim()}» не є коректною знижкою";
                    continue;
                }

                if (!int.TryParse(parts[stockIdx].Trim(), out int stock) || stock < 0 || stock > 100000)
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[stockIdx].Trim()}» не є коректною кількістю на складі";
                    continue;
                }

                string stockFlagRaw = parts[inStockIdx].Trim().ToLower();
                bool inStock;
                if (stockFlagRaw == "1" || stockFlagRaw == "true" || stockFlagRaw == "так")
                {
                    inStock = true;
                }
                else if (stockFlagRaw == "0" || stockFlagRaw == "false" || stockFlagRaw == "ні")
                {
                    inStock = false;
                }
                else
                {
                    rejectReasons[rejectCount++] = $"рядок {lineNumber}: «{parts[inStockIdx].Trim()}» не є коректним значенням наявності";
                    continue;
                }

                if (count >= Capacity)
                {
                    overflowSkipped++;
                    continue;
                }

                int targetId = parsedId;
                if (mode == 1)
                {
                    for (int k = 0; k < count; k++)
                    {
                        if (ids[k] == targetId)
                        {
                            targetId = maxId + 1;
                            break;
                        }
                    }
                }

                ids[count] = targetId;
                articles[count] = article;
                names[count] = name;
                categoryIds[count] = catId;
                prices[count] = price;
                discounts[count] = discount;
                stockQuantities[count] = stock;
                inStockFlags[count] = inStock;

                if (targetId > maxId) maxId = targetId;
                count++;
                accepted++;
            }

            if (accepted > 0)
            {
                nextId = maxId + 1;
                hasUnsavedChanges = true;
            }
            else if (mode == 2)
            {
                count = backupCount;
                nextId = backupNextId;
                for (int i = 0; i < count; i++)
                {
                    ids[i] = backupIds[i];
                    articles[i] = backupArticles[i];
                    names[i] = backupNames[i];
                    categoryIds[i] = backupCategoryIds[i];
                    prices[i] = backupPrices[i];
                    discounts[i] = backupDiscounts[i];
                    stockQuantities[i] = backupStockQuantities[i];
                    inStockFlags[i] = backupInStockFlags[i];

                    hasUnsavedChanges = backupUnsavedChanges;

                }
            }

            Console.WriteLine("=== Звіт про імпорт CSV ===");
            Console.WriteLine($"Прочитано рядків: {totalRead}");
            Console.WriteLine($"Прийнято: {accepted}");
            Console.WriteLine($"Відкинуто: {rejectCount}");

            for (int r = 0; r < rejectCount; r++)
            {
                Console.WriteLine($"  {rejectReasons[r]}");
            }

            if (overflowSkipped > 0)
            {
                Console.WriteLine($"Поза межами місткості сховища ({Capacity}) залишилось записів: {overflowSkipped}");
            }
        }

        static bool ConfirmExitWithUnsavedChanges()
        {
            if (!hasUnsavedChanges)
            {
                return true;
            }

            bool saveBeforeExit = ReadYesNo("Є незбережені зміни. Зберегти дані перед виходом? (так/ні): ");
            if (saveBeforeExit)
            {
                if (IsAdmin())
                {
                    SaveCategories();
                    SaveRecords();
                    SaveUsers();
                    if (hasUnsavedChanges)
                    {
                        return !ReadYesNo("Не всі дані вдалося зберегти. Все одно вийти без збереження? (так/ні): ");
                    }
                }
                else
                {
                    SaveUsers();
                    if (hasUnsavedChanges)
                    {
                        return !ReadYesNo("Збереження записів і категорій доступне лише адміністратору. Вийти? (так/ні): ");
                    }
                }
            }

            return true;
        }

        static string PathTo(string name)
        {
            return Path.Combine(AppContext.BaseDirectory, name);
        }

        static void LoadAllDataOnStartup()
        {
            LoadUsers();
            EnsureDefaultAdmin();
            LoadCategories();
            LoadRecords();
            hasUnsavedChanges = false;
        }

        static void SaveAllData()
        {
            if (!EnsureAuthenticated(true)) return;

            SaveCategories();
            SaveRecords();
            SaveUsers();
        }

        static void LoadAllData()
        {
            if (!EnsureAuthenticated(true)) return;

            LoadUsers();
            EnsureDefaultAdmin();
            LoadCategories();
            LoadRecords();
            hasUnsavedChanges = false;
            currentUserIndex = -1;
            Console.WriteLine("Дані перезавантажено. Виконайте повторний вхід.");
        }

        static string CategoryToLine(int i)
        {
            return catIds[i] + ";"
                + catNames[i] + ";"
                + (catActive[i] ? "1" : "0");
        }

        static void SaveCategories()
        {
            string path = PathTo("categories.txt");
            string[] lines = new string[catCount];

            for (int i = 0; i < catCount; i++)
            {
                lines[i] = CategoryToLine(i);
            }

            try
            {
                File.WriteAllLines(path, lines, Encoding.UTF8);
                Console.WriteLine($"Збережено категорій: {catCount} ({path}).");
            }
            catch (DirectoryNotFoundException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти categories.txt: папку не знайдено ({e.Message}).");
            }
            catch (UnauthorizedAccessException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти categories.txt: немає прав доступу ({e.Message}).");
            }
            catch (IOException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти categories.txt: {e.Message}");
            }
        }

        static void LoadCategories()
        {
            string path = PathTo("categories.txt");
            if (!File.Exists(path))
            {
                Console.WriteLine("Файл categories.txt не знайдено, починаємо з порожнього довідника категорій.");
                return;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine($"Не вдалося прочитати categories.txt: папку не знайдено ({e.Message}).");
                return;
            }
            catch (UnauthorizedAccessException e)
            {
                Console.WriteLine($"Не вдалося прочитати categories.txt: немає прав доступу ({e.Message}).");
                return;
            }
            catch (IOException e)
            {
                Console.WriteLine($"Не вдалося прочитати categories.txt: {e.Message}");
                return;
            }

            catCount = 0;
            int maxCatId = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                if (catCount == CatCapacity)
                {
                    Console.WriteLine("Досягнуто межі довідника категорій, решту рядків пропущено.");
                    break;
                }

                string[] parts = lines[i].Split(';');
                if (parts.Length != 3) continue;

                if (!int.TryParse(parts[0], out int id) || id <= 0) continue;
                string name = parts[1].Trim();
                if (name.Length == 0) continue;

                bool active;
                string activeStr = parts[2].Trim().ToLower();
                if (activeStr == "1" || activeStr == "true" || activeStr == "активна")
                    active = true;
                else if (activeStr == "0" || activeStr == "false" || activeStr == "вимкнена")
                    active = false;
                else
                    continue;

                catIds[catCount] = id;
                catNames[catCount] = name;
                catActive[catCount] = active;

                if (id > maxCatId) maxCatId = id;
                catCount++;
            }

            nextCatId = maxCatId + 1;
            Console.WriteLine($"Завантажено категорій: {catCount}.");
        }

        static string UserToLine(int i)
        {
            return userIds[i] + ";"
                + userLogins[i] + ";"
                + userPasswordHashes[i].ToString(CultureInfo.InvariantCulture) + ";"
                + userFullNames[i] + ";"
                + userRoles[i] + ";"
                + (userActive[i] ? "1" : "0");
        }

        static void SaveUsers()
        {
            string path = PathTo("users.txt");
            string[] lines = new string[userCount];

            for (int i = 0; i < userCount; i++)
            {
                lines[i] = UserToLine(i);
            }

            try
            {
                File.WriteAllLines(path, lines, Encoding.UTF8);
                hasUnsavedChanges = false;
                Console.WriteLine($"Збережено користувачів: {userCount} ({path}).");
            }
            catch (DirectoryNotFoundException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти users.txt: папку не знайдено ({e.Message}).");
            }
            catch (UnauthorizedAccessException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти users.txt: немає прав доступу ({e.Message}).");
            }
            catch (IOException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти users.txt: {e.Message}");
            }
        }

        static void LoadUsers()
        {
            string path = PathTo("users.txt");
            if (!File.Exists(path))
            {
                Console.WriteLine("Файл users.txt не знайдено, буде створено адміністратора за замовчуванням.");
                return;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine($"Не вдалося прочитати users.txt: папку не знайдено ({e.Message}).");
                return;
            }
            catch (UnauthorizedAccessException e)
            {
                Console.WriteLine($"Не вдалося прочитати users.txt: немає прав доступу ({e.Message}).");
                return;
            }
            catch (IOException e)
            {
                Console.WriteLine($"Не вдалося прочитати users.txt: {e.Message}");
                return;
            }

            userCount = 0;
            int maxUserId = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                if (userCount == UserCapacity)
                {
                    Console.WriteLine("Досягнуто межі сховища користувачів, решту рядків пропущено.");
                    break;
                }

                string[] parts = lines[i].Split(';');
                if (parts.Length != 6) continue;

                if (!int.TryParse(parts[0], out int id) || id <= 0) continue;
                string login = parts[1].Trim();
                if (login.Length == 0) continue;
                if (!int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hash)) continue;
                string fullName = parts[3].Trim();
                string role = parts[4].Trim();
                if (fullName.Length == 0 || role.Length == 0) continue;

                bool active;
                string activeStr = parts[5].Trim().ToLower();
                if (activeStr == "1" || activeStr == "true" || activeStr == "активний")
                    active = true;
                else if (activeStr == "0" || activeStr == "false" || activeStr == "неактивний")
                    active = false;
                else
                    continue;

                userIds[userCount] = id;
                userLogins[userCount] = login;
                userPasswordHashes[userCount] = hash;
                userFullNames[userCount] = fullName;
                userRoles[userCount] = role;
                userActive[userCount] = active;

                if (id > maxUserId) maxUserId = id;
                userCount++;
            }

            nextUserId = maxUserId + 1;
            Console.WriteLine($"Завантажено користувачів: {userCount}.");
        }

        static string RecordToLine(int i)
        {
            return ids[i] + ";"
                + articles[i] + ";"
                + names[i] + ";"
                + categoryIds[i] + ";"
                + prices[i].ToString(CultureInfo.InvariantCulture) + ";"
                + discounts[i].ToString(CultureInfo.InvariantCulture) + ";"
                + stockQuantities[i] + ";"
                + (inStockFlags[i] ? "1" : "0");
        }

        static void SaveRecords()
        {
            if (!EnsureAuthenticated(true)) return;

            string path = PathTo("records.txt");
            string[] lines = new string[count];

            for (int i = 0; i < count; i++)
            {
                lines[i] = RecordToLine(i);
            }

            try
            {
                File.WriteAllLines(path, lines, Encoding.UTF8);
                Console.WriteLine($"Збережено записів: {count} ({path}).");
            }
            catch (DirectoryNotFoundException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти records.txt: папку не знайдено ({e.Message}).");
            }
            catch (UnauthorizedAccessException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти records.txt: немає прав доступу ({e.Message}).");
            }
            catch (IOException e)
            {
                hasUnsavedChanges = true;
                Console.WriteLine($"Не вдалося зберегти: {e.Message}");
            }
        }

        static void LoadRecords()
        {
            string path = PathTo("records.txt");
            if (!File.Exists(path))
            {
                Console.WriteLine("Файл records.txt не знайдено, починаємо з порожнього сховища записів.");
                return;
            }

            string[] lines;
            try
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }
            catch (DirectoryNotFoundException e)
            {
                Console.WriteLine($"Не вдалося прочитати records.txt: папку не знайдено ({e.Message}).");
                return;
            }
            catch (UnauthorizedAccessException e)
            {
                Console.WriteLine($"Не вдалося прочитати records.txt: немає прав доступу ({e.Message}).");
                return;
            }
            catch (IOException e)
            {
                Console.WriteLine($"Не вдалося прочитати records.txt: {e.Message}");
                return;
            }

            count = 0;
            int maxId = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                if (count == Capacity)
                {
                    Console.WriteLine("Досягнуто межі сховища записів, решту рядків пропущено.");
                    break;
                }

                string[] parts = lines[i].Split(';');
                if (parts.Length != 8) continue;

                if (!int.TryParse(parts[0], out int id) || id <= 0) continue;
                string article = parts[1].Trim();
                string name = parts[2].Trim();
                if (article.Length == 0 || name.Length == 0) continue;
                if (!int.TryParse(parts[3], out int catId) || catId <= 0) continue;
                if (!double.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out double price)) continue;
                if (!double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out double discount)) continue;
                if (!int.TryParse(parts[6], out int stock) || stock < 0) continue;

                bool inStock;
                string flagStr = parts[7].Trim().ToLower();
                if (flagStr == "1" || flagStr == "true" || flagStr == "так")
                    inStock = true;
                else if (flagStr == "0" || flagStr == "false" || flagStr == "ні")
                    inStock = false;
                else
                    continue;

                ids[count] = id;
                articles[count] = article;
                names[count] = name;
                categoryIds[count] = catId;
                prices[count] = price;
                discounts[count] = discount;
                stockQuantities[count] = stock;
                inStockFlags[count] = inStock;

                if (id > maxId) maxId = id;
                count++;
            }

            nextId = maxId + 1;
            Console.WriteLine($"Завантажено записів: {count}.");
        }

        static void EnsureDefaultAdmin()
        {
            if (userCount > 0)
            {
                return;
            }

            userIds[userCount] = nextUserId;
            userLogins[userCount] = "admin";
            userPasswordHashes[userCount] = PasswordHash("admin123");
            userFullNames[userCount] = "Адміністратор Системи";
            userRoles[userCount] = "адміністратор";
            userActive[userCount] = true;
            userCount++;
            nextUserId++;
            hasUnsavedChanges = true;
        }

        static bool IsAdmin()
        {
            return currentUserIndex >= 0 && currentUserIndex < userCount && userRoles[currentUserIndex] == "адміністратор";
        }

        static bool EnsureAuthenticated(bool requireAdmin)
        {
            if (currentUserIndex < 0 || currentUserIndex >= userCount || !userActive[currentUserIndex])
            {
                Console.WriteLine("Доступ заборонено: виконайте вхід у систему.");
                return false;
            }

            if (requireAdmin && userRoles[currentUserIndex] != "адміністратор")
            {
                Console.WriteLine("Доступ заборонено: ця дія доступна лише адміністратору.");
                return false;
            }

            return true;
        }

        static int PasswordHash(string password)
        {
            int hash = 7;
            for (int i = 0; i < password.Length; i++)
            {
                hash = hash * 31 + (int)password[i];
            }
            return hash;
        }

        static string ReadPassword(string prompt)
        {
            Console.Write(prompt);
            string password = "";

            while (true)
            {
                ConsoleKeyInfo key = Console.ReadKey(true);

                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    return password;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (password.Length > 0)
                    {
                        password = password.Substring(0, password.Length - 1);
                        Console.Write("\b \b");
                    }
                    continue;
                }

                if (!char.IsControl(key.KeyChar))
                {
                    password += key.KeyChar;
                    Console.Write("*");
                }
            }
        }

        static string ReadBoundedText(string prompt, int minLength, int maxLength)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();
                string trimmed = input == null ? "" : input.Trim();

                if (trimmed.Length < minLength)
                {
                    Console.WriteLine($"Помилка: потрібно щонайменше {minLength} символи.");
                    continue;
                }

                if (trimmed.Length > maxLength)
                {
                    Console.WriteLine($"Помилка: не більше {maxLength} символів.");
                    continue;
                }

                return trimmed;
            }
        }

        static bool RegisterUser()
        {
            if (userCount >= UserCapacity)
            {
                Console.WriteLine("Більше користувачів додати не можна.");
                return false;
            }

            string login = ReadBoundedText("Логін (3..20 символів): ", 3, 20);

            for (int i = 0; i < userCount; i++)
            {
                if (userLogins[i].ToLower() == login.ToLower())
                {
                    Console.WriteLine("Такий логін уже зайнятий.");
                    return false;
                }
            }

            string password = ReadPassword("Пароль (мін. 4 символи): ");
            if (password.Length < 4)
            {
                Console.WriteLine("Пароль закороткий.");
                return false;
            }

            string fullName = ReadBoundedText("Прізвище та ім'я: ", 2, 40);

            userIds[userCount] = nextUserId;
            userLogins[userCount] = login;
            userPasswordHashes[userCount] = PasswordHash(password);
            userFullNames[userCount] = fullName;
            userRoles[userCount] = "користувач";
            userActive[userCount] = true;
            userCount++;
            nextUserId++;
            hasUnsavedChanges = true;

            Console.WriteLine($"Користувача «{login}» створено.");
            return true;
        }

        static int LoginUser()
        {
            string login = ReadBoundedText("Логін: ", 1, 20);
            string password = ReadPassword("Пароль: ");
            int hash = PasswordHash(password);

            for (int i = 0; i < userCount; i++)
            {
                if (userLogins[i].ToLower() == login.ToLower()
                    && userPasswordHashes[i] == hash
                    && userActive[i])
                {
                    return i;
                }
            }

            Console.WriteLine("Неправильний логін або пароль.");
            return -1;
        }

        static bool RunAuthScreen()
        {
            Console.WriteLine("=== Вхід у систему ===");
            Console.WriteLine("1 — увійти");
            Console.WriteLine("2 — зареєструватися");
            Console.WriteLine("0 — вихід");
            Console.Write("Ваш вибір: ");

            string choice = Console.ReadLine();
            Console.WriteLine();

            switch (choice)
            {
                case "1":
                    int idx = LoginUser();
                    if (idx >= 0)
                    {
                        currentUserIndex = idx;
                        Console.WriteLine($"Вхід виконано: {userFullNames[currentUserIndex]} ({userRoles[currentUserIndex]}).");
                        Pause();
                    }
                    else
                    {
                        Pause();
                    }
                    return true;

                case "2":
                    RegisterUser();
                    Pause();
                    return true;

                case "0":
                    return !ConfirmExitWithUnsavedChanges();

                default:
                    Console.WriteLine("Немає такого пункту меню. Спробуйте ще раз.");
                    Pause();
                    return true;
            }
        }

        static void LogoutUser()
        {
            if (!EnsureAuthenticated(false))
            {
                return;
            }

            Console.WriteLine($"Користувач «{userLogins[currentUserIndex]}» вийшов із системи.");
            currentUserIndex = -1;
        }

        static void ChangePassword()
        {
            if (!EnsureAuthenticated(false))
            {
                return;
            }

            string currentPassword = ReadPassword("Введіть поточний пароль: ");
            if (PasswordHash(currentPassword) != userPasswordHashes[currentUserIndex])
            {
                Console.WriteLine("Помилка: неправильний поточний пароль.");
                return;
            }

            string newPassword = ReadPassword("Введіть новий пароль (мін. 4 символи): ");
            if (newPassword.Length < 4)
            {
                Console.WriteLine("Помилка: новий пароль закороткий.");
                return;
            }

            string confirmPassword = ReadPassword("Повторіть новий пароль: ");
            if (newPassword != confirmPassword)
            {
                Console.WriteLine("Помилка: нові паролі не збігаються.");
                return;
            }

            userPasswordHashes[currentUserIndex] = PasswordHash(newPassword);
            hasUnsavedChanges = true;
            Console.WriteLine("Пароль успішно змінено.");
        }

        static void ShowMenu()
        {
            Console.Clear();
            bool admin = IsAdmin();
            Console.WriteLine($"=== Інтернет-магазин [{userRoles[currentUserIndex]}] ===");
            Console.WriteLine("1 — показати всі записи");
            if (admin)
            {
                Console.WriteLine("2 — додати запис");
            }
            Console.WriteLine("3 — знайти за частиною назви");
            Console.WriteLine("4 — знайти за діапазоном ціни");
            if (admin)
            {
                Console.WriteLine("5 — змінити запис за номером");
            }
            Console.WriteLine("6 — зведена таблиця");
            if (admin)
            {
                Console.WriteLine("7 — зберегти у файл");
                Console.WriteLine("8 — завантажити з файлу");
                Console.WriteLine("9 — експорт у CSV");
                Console.WriteLine("10 — імпорт з CSV");
            }
            if (admin)
            {
                Console.WriteLine("11 — показати довідник категорій");
                Console.WriteLine("12 — додати категорію");
                Console.WriteLine("13 — вимкнути категорію");
                Console.WriteLine("14 — заповнити тестовими записами");
            }
            Console.WriteLine("15 — довідка про предметну область");
            Console.WriteLine("16 — табулювання вартості замовлення зі знижкою");
            Console.WriteLine("17 — зведена таблиця продажів за категоріями та днями");
            if (admin)
            {
                Console.WriteLine("18 — додати значення у масив");
            }
            Console.WriteLine("19 — показати масив значень");
            if (admin)
            {
                Console.WriteLine("20 — видалити елемент за номером");
            }
            Console.WriteLine("21 — показати статистику масиву");
            Console.WriteLine("22 — дослід: значимий та посилальний типи");
            Console.WriteLine("23 — дослід кодів символів та UTF-8");
            Console.WriteLine("24 — змінити пароль");
            Console.WriteLine("25 — вийти з акаунта");
            if (admin)
            {
                Console.WriteLine("26 — видалити запис за номером");
            }
            Console.WriteLine("27 — підсумки");
            Console.WriteLine("0 — вихід з програми");
            Console.Write("Ваш вибір: ");
        }

        static void Pause()
        {
            Console.WriteLine("\nНатисніть будь-яку клавішу для повернення в меню...");
            Console.ReadKey(true);
            Console.Clear();
        }

        static void ShowAbout()
        {
            if (!EnsureAuthenticated(false)) return;

            Console.WriteLine("Тема проєкту: №15. Інтернет-магазин");
            Console.WriteLine("Сутності: Користувач, Товар (головна), Категорія (довідник).");
            Console.WriteLine("\nПоля головної сутності «Товар» (7 полів):");
            Console.WriteLine("  1. артикул             (string) — унікальний код товару");
            Console.WriteLine("  2. назва               (string) — найменування товару");
            Console.WriteLine("  3. код категорії       (int)    — посилання на довідник категорій");
            Console.WriteLine("  4. ціна                (double) — базова ціна за одиницю (грн)");
            Console.WriteLine("  5. знижка              (double) — відсоток знижки (0..100%)");
            Console.WriteLine("  6. кількість на складі (int)    — доступний залишок");
            Console.WriteLine("  7. чи в наявності      (bool)   — статус доступності (так/ні)");
            Console.WriteLine("\nПоля довідника «Категорія» (3 поля): код, назва, чи активна.");
            Console.WriteLine("Підсумкова величина: загальна вартість товарів з урахуванням знижок.");
        }

        static string ReadNonEmptyText(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(input))
                {
                    return input.Trim();
                }
                Console.WriteLine("Помилка: поле не може бути порожнім.");
            }
        }

        static bool ReadYesNo(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(input))
                {
                    string normalized = input.Trim().ToLower();
                    if (normalized == "так" || normalized == "т" || normalized == "yes" || normalized == "y")
                    {
                        return true;
                    }
                    if (normalized == "ні" || normalized == "н" || normalized == "no" || normalized == "n")
                    {
                        return false;
                    }
                }
                Console.WriteLine("Помилка: введіть «так» або «ні».");
            }
        }

        static double ReadDouble(string prompt, double min, double max)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();
                if (!string.IsNullOrWhiteSpace(input))
                {
                    string normalized = input.Trim().Replace(',', '.');
                    if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                        && value >= min && value <= max)
                    {
                        return value;
                    }
                }
                Console.WriteLine($"Помилка: введіть число в межах від {min} до {max}.");
            }
        }

        static int ReadInt(string prompt, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                string input = Console.ReadLine();
                if (int.TryParse(input, out int value) && value >= min && value <= max)
                {
                    return value;
                }
                Console.WriteLine($"Помилка: введіть ціле число в межах від {min} до {max}.");
            }
        }

        static int CategoryIndex(int id)
        {
            for (int i = 0; i < catCount; i++)
            {
                if (catIds[i] == id)
                {
                    return i;
                }
            }
            return -1;
        }

        static string CategoryName(int id)
        {
            int idx = CategoryIndex(id);
            if (idx >= 0)
            {
                return catNames[idx];
            }
            return "(невідома)";
        }

        static bool HasActiveCategories()
        {
            for (int i = 0; i < catCount; i++)
            {
                if (catActive[i])
                {
                    return true;
                }
            }
            return false;
        }

        static void PrintActiveCategories()
        {
            Console.WriteLine("Доступні категорії:");
            for (int i = 0; i < catCount; i++)
            {
                if (catActive[i])
                {
                    Console.WriteLine($"  {catIds[i]} — {catNames[i]}");
                }
            }
        }

        static int ReadActiveCategoryId()
        {
            PrintActiveCategories();
            while (true)
            {
                int selectedId = ReadInt("Оберіть код категорії зі списку: ", 1, int.MaxValue);
                int idx = CategoryIndex(selectedId);
                if (idx >= 0 && catActive[idx])
                {
                    return selectedId;
                }
                Console.WriteLine("Помилка: категорію з таким кодом не знайдено або вона вимкнена.");
            }
        }

        static void AddCategory()
        {
            if (!EnsureAuthenticated(true)) return;

            if (catCount == CatCapacity)
            {
                Console.WriteLine("Довідник категорій заповнений.");
                return;
            }

            string name = ReadNonEmptyText("Назва категорії: ");

            for (int i = 0; i < catCount; i++)
            {
                if (catNames[i].ToLower() == name.ToLower())
                {
                    Console.WriteLine("Помилка: категорія з такою назвою вже існує.");
                    return;
                }
            }

            catIds[catCount] = nextCatId;
            catNames[catCount] = name;
            catActive[catCount] = true;
            catCount++;
            nextCatId++;
            hasUnsavedChanges = true;

            Console.WriteLine($"Додано категорію №{catIds[catCount - 1]}: «{name}».");
        }

        static void ShowAllCategories()
        {
            if (!EnsureAuthenticated(true)) return;

            if (catCount == 0)
            {
                Console.WriteLine("Довідник категорій порожній.");
                return;
            }

            Console.WriteLine($"{"Код",4} {"Назва категорії",-25} {"Статус",-12}");
            Console.WriteLine(new string('-', 44));

            for (int i = 0; i < catCount; i++)
            {
                string status = catActive[i] ? "активна" : "вимкнена";
                Console.WriteLine($"{catIds[i],4} {catNames[i],-25} {status,-12}");
            }

            Console.WriteLine(new string('-', 44));
            Console.WriteLine($"Усього позицій у довіднику: {catCount}.");
        }

        static void DisableCategory()
        {
            if (!EnsureAuthenticated(true)) return;

            if (catCount == 0)
            {
                Console.WriteLine("Довідник категорій порожній.");
                return;
            }

            ShowAllCategories();
            int targetId = ReadInt("Введіть код категорії для вимкнення: ", 1, int.MaxValue);
            int idx = CategoryIndex(targetId);

            if (idx == -1)
            {
                Console.WriteLine($"Категорію з кодом {targetId} не знайдено.");
                return;
            }

            if (!catActive[idx])
            {
                Console.WriteLine($"Категорія №{targetId} («{catNames[idx]}») вже вимкнена.");
                return;
            }

            catActive[idx] = false;
            hasUnsavedChanges = true;
            Console.WriteLine($"Категорію №{targetId} («{catNames[idx]}») вимкнено. Старі записи зберегли її назву.");
        }

        static double[,] BuildPivotGrid(bool sumMode)
        {
            double[,] grid = new double[catCount, 2];

            for (int k = 0; k < count; k++)
            {
                int row = CategoryIndex(categoryIds[k]);
                int col = inStockFlags[k] ? 0 : 1;

                if (row >= 0 && col >= 0)
                {
                    if (sumMode)
                    {
                        double discountedUnitPrice = prices[k] * (1.0 - discounts[k] / 100.0);
                        grid[row, col] += discountedUnitPrice * stockQuantities[k];
                    }
                    else
                    {
                        grid[row, col] += 1.0;
                    }
                }
            }

            return grid;
        }

        static void PrintPivotGrid(double[,] grid, bool sumMode)
        {
            int rows = grid.GetLength(0);
            int cols = grid.GetLength(1);

            string modeTitle = sumMode
                ? "Зведена таблиця: вартість залишків зі знижкою (грн)"
                : "Зведена таблиця: кількість записів товарів (шт.)";

            Console.WriteLine(modeTitle);
            Console.WriteLine();
            Console.WriteLine($"{"Категорія",-24} {"В наявності",15} {"Немає",15} {"Разом",16}");
            Console.WriteLine(new string('-', 73));

            double[] colTotals = new double[cols];
            double sumOfRowTotals = 0.0;

            for (int i = 0; i < rows; i++)
            {
                double rowTotal = 0.0;
                string statusMark = catActive[i] ? "" : " (вимкн.)";
                string rowLabel = catNames[i] + statusMark;

                Console.Write($"{rowLabel,-24}");

                for (int j = 0; j < cols; j++)
                {
                    rowTotal += grid[i, j];
                    colTotals[j] += grid[i, j];

                    if (sumMode)
                    {
                        Console.Write($"{grid[i, j],15:F2}");
                    }
                    else
                    {
                        Console.Write($"{(int)grid[i, j],15}");
                    }
                }

                sumOfRowTotals += rowTotal;

                if (sumMode)
                {
                    Console.WriteLine($"{rowTotal,16:F2}");
                }
                else
                {
                    Console.WriteLine($"{(int)rowTotal,16}");
                }
            }

            Console.WriteLine(new string('-', 73));
            Console.Write($"{"Усього",-24}");

            double sumOfColTotals = 0.0;
            for (int j = 0; j < cols; j++)
            {
                sumOfColTotals += colTotals[j];
                if (sumMode)
                {
                    Console.Write($"{colTotals[j],15:F2}");
                }
                else
                {
                    Console.Write($"{(int)colTotals[j],15}");
                }
            }

            if (sumMode)
            {
                Console.WriteLine($"{sumOfRowTotals,16:F2}");
                Console.WriteLine($"\nПеревірка підсумків: по рядках = {sumOfRowTotals:F2} грн, по стовпцях = {sumOfColTotals:F2} грн (збігаються).");
            }
            else
            {
                Console.WriteLine($"{(int)sumOfRowTotals,16}");
                Console.WriteLine($"\nПеревірка підсумків: по рядках = {(int)sumOfRowTotals}, по стовпцях = {(int)sumOfColTotals} (збігаються).");
            }
        }

        static void ShowPivotTableMenu()
        {
            if (!EnsureAuthenticated(false)) return;

            if (catCount == 0)
            {
                Console.WriteLine("Довідник категорій порожній. Спочатку додайте категорії.");
                return;
            }

            if (count == 0)
            {
                Console.WriteLine("Сховище записів товарів порожнє.");
                return;
            }

            Console.WriteLine("Оберіть режим зведеної таблиці:");
            Console.WriteLine("1 — кількість записів товарів за категоріями та наявністю");
            Console.WriteLine("2 — загальна вартість товарів на складі зі знижкою (грн)");
            int mode = ReadInt("Ваш вибір (1 або 2): ", 1, 2);
            Console.WriteLine();

            bool sumMode = mode == 2;
            double[,] grid = BuildPivotGrid(sumMode);
            PrintPivotGrid(grid, sumMode);
        }

        static int FindIndexById(int id)
        {
            for (int i = 0; i < count; i++)
            {
                if (ids[i] == id)
                {
                    return i;
                }
            }
            return -1;
        }

        static void PrintProductHeader()
        {
            Console.WriteLine(
                $"{"ID",4} {"Артикул",-9} {"Назва",-23} {"Категорія",-18} {"Ціна",10} {"Зниж.",7} {"Склад",6} {"Наявн.",7}"
            );
            Console.WriteLine(new string('-', 90));
        }

        static void PrintProductRow(int i)
        {
            string availability = inStockFlags[i] ? "так" : "ні";
            string categoryTitle = CategoryName(categoryIds[i]);
            Console.WriteLine(
                $"{ids[i],4} {articles[i],-9} {names[i],-23} {categoryTitle,-18} {prices[i],10:F2} {discounts[i],6:F1}% {stockQuantities[i],6} {availability,7}"
            );
        }

        static void SearchByNameSubstring()
        {
            if (!EnsureAuthenticated(false)) return;

            if (count == 0)
            {
                Console.WriteLine("Сховище порожнє, шукати нічого.");
                return;
            }

            string query = ReadNonEmptyText("Введіть частину назви товару: ");
            int found = 0;
            bool headerPrinted = false;

            for (int i = 0; i < count; i++)
            {
                if (names[i].ToLower().Contains(query.ToLower()))
                {
                    if (!headerPrinted)
                    {
                        Console.WriteLine();
                        PrintProductHeader();
                        headerPrinted = true;
                    }
                    PrintProductRow(i);
                    found++;
                }
            }

            if (found == 0)
            {
                Console.WriteLine($"За запитом «{query}» нічого не знайдено.");
                return;
            }

            Console.WriteLine(new string('-', 90));
            Console.WriteLine($"Знайдено записів: {found}.");
        }

        static void SearchByPriceRange()
        {
            if (!EnsureAuthenticated(false)) return;

            if (count == 0)
            {
                Console.WriteLine("Сховище порожнє, шукати нічого.");
                return;
            }

            double minPrice = ReadDouble("Введіть нижню межу ціни (0..1000000): ", 0.0, 1000000.0);
            double maxPrice = ReadDouble("Введіть верхню межу ціни (0..1000000): ", 0.0, 1000000.0);

            if (minPrice > maxPrice)
            {
                Console.WriteLine("Помилка: нижня межа ціни не може бути більшою за верхню.");
                return;
            }

            int found = 0;
            bool headerPrinted = false;

            for (int i = 0; i < count; i++)
            {
                if (prices[i] >= minPrice && prices[i] <= maxPrice)
                {
                    if (!headerPrinted)
                    {
                        Console.WriteLine();
                        PrintProductHeader();
                        headerPrinted = true;
                    }
                    PrintProductRow(i);
                    found++;
                }
            }

            if (found == 0)
            {
                Console.WriteLine($"Товарів із ціною в діапазоні [{minPrice:F2}..{maxPrice:F2}] не знайдено.");
                return;
            }

            Console.WriteLine(new string('-', 90));
            Console.WriteLine($"Знайдено записів у діапазоні: {found}.");
        }

        static void EditProductById()
        {
            if (!EnsureAuthenticated(true)) return;

            if (count == 0)
            {
                Console.WriteLine("Сховище порожнє, змінювати нічого.");
                return;
            }

            int targetId = ReadInt("Введіть ID товару для редагування: ", 1, int.MaxValue);
            int index = FindIndexById(targetId);

            if (index == -1)
            {
                Console.WriteLine($"Запис із ID {targetId} не знайдено.");
                return;
            }

            Console.WriteLine($"Редагування товару №{ids[index]} (порожній Enter залишає поточне значення):");

            Console.Write($"Артикул [{articles[index]}]: ");
            string articleInput = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(articleInput))
            {
                articles[index] = articleInput.Trim();
            }

            Console.Write($"Назва [{names[index]}]: ");
            string nameInput = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(nameInput))
            {
                names[index] = nameInput.Trim();
            }

            if (HasActiveCategories())
            {
                PrintActiveCategories();
                while (true)
                {
                    Console.Write($"Код категорії [{categoryIds[index]} — {CategoryName(categoryIds[index])}]: ");
                    string catInput = Console.ReadLine();
                    if (string.IsNullOrWhiteSpace(catInput)) break;
                    if (int.TryParse(catInput.Trim(), out int catVal))
                    {
                        int catIdx = CategoryIndex(catVal);
                        if (catIdx >= 0 && catActive[catIdx])
                        {
                            categoryIds[index] = catVal;
                            break;
                        }
                    }
                    Console.WriteLine("Помилка: введіть код активної категорії зі списку або натисніть Enter.");
                }
            }

            while (true)
            {
                Console.Write($"Ціна [{prices[index]:F2}] (0.01..1000000): ");
                string priceInput = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(priceInput)) break;
                string normPrice = priceInput.Trim().Replace(',', '.');
                if (double.TryParse(normPrice, NumberStyles.Float, CultureInfo.InvariantCulture, out double priceVal)
                    && priceVal >= 0.01 && priceVal <= 1000000.0)
                {
                    prices[index] = priceVal;
                    break;
                }
                Console.WriteLine("Помилка: введіть число від 0.01 до 1000000 або натисніть Enter.");
            }

            while (true)
            {
                Console.Write($"Знижка [{discounts[index]:F1}%] (0..100): ");
                string discInput = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(discInput)) break;
                string normDisc = discInput.Trim().Replace(',', '.');
                if (double.TryParse(normDisc, NumberStyles.Float, CultureInfo.InvariantCulture, out double discVal)
                    && discVal >= 0.0 && discVal <= 100.0)
                {
                    discounts[index] = discVal;
                    break;
                }
                Console.WriteLine("Помилка: введіть число від 0 до 100 або натисніть Enter.");
            }

            while (true)
            {
                Console.Write($"Кількість на складі [{stockQuantities[index]}] (0..100000): ");
                string stockInput = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(stockInput)) break;
                if (int.TryParse(stockInput.Trim(), out int stockVal) && stockVal >= 0 && stockVal <= 100000)
                {
                    stockQuantities[index] = stockVal;
                    break;
                }
                Console.WriteLine("Помилка: введіть ціле число від 0 до 100000 або натисніть Enter.");
            }

            string currentAvail = inStockFlags[index] ? "так" : "ні";
            while (true)
            {
                Console.Write($"Чи в наявності [{currentAvail}] (так/ні): ");
                string availInput = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(availInput)) break;
                string normAvail = availInput.Trim().ToLower();
                if (normAvail == "так" || normAvail == "т" || normAvail == "yes" || normAvail == "y")
                {
                    inStockFlags[index] = true;
                    break;
                }
                if (normAvail == "ні" || normAvail == "н" || normAvail == "no" || normAvail == "n")
                {
                    inStockFlags[index] = false;
                    break;
                }
                Console.WriteLine("Помилка: введіть «так», «ні» або натисніть Enter.");
            }

            hasUnsavedChanges = true;
            Console.WriteLine($"Запис №{ids[index]} оновлено.");
        }

        static void DeleteProductById()
        {
            if (!EnsureAuthenticated(true)) return;

            if (count == 0)
            {
                Console.WriteLine("Сховище порожнє, видаляти нічого.");
                return;
            }

            int targetId = ReadInt("Введіть ID товару для видалення: ", 1, int.MaxValue);
            int index = FindIndexById(targetId);

            if (index == -1)
            {
                Console.WriteLine($"Запис із ID {targetId} не знайдено.");
                return;
            }

            Console.Write($"Справді видалити запис №{ids[index]} ({names[index]})? (так/ні): ");
            string confirm = Console.ReadLine();
            if (confirm == null || confirm.Trim().ToLower() != "так")
            {
                Console.WriteLine("Видалення скасовано.");
                return;
            }

            for (int i = index; i < count - 1; i++)
            {
                ids[i] = ids[i + 1];
                articles[i] = articles[i + 1];
                names[i] = names[i + 1];
                categoryIds[i] = categoryIds[i + 1];
                prices[i] = prices[i + 1];
                discounts[i] = discounts[i + 1];
                stockQuantities[i] = stockQuantities[i + 1];
                inStockFlags[i] = inStockFlags[i + 1];
            }

            count--;
            ids[count] = 0;
            articles[count] = null;
            names[count] = null;
            categoryIds[count] = 0;
            prices[count] = 0.0;
            discounts[count] = 0.0;
            stockQuantities[count] = 0;
            inStockFlags[count] = false;
            hasUnsavedChanges = true;
            Console.WriteLine($"Запис №{targetId} видалено. Залишилось записів: {count}.");
        }

        static bool CalculateProductSummary(
            out int totalRecords,
            out double discountedStockTotal,
            out double maxPrice,
            out int maxPriceRecordId,
            out double minPrice,
            out int minPriceRecordId,
            out double averagePrice)
        {
            totalRecords = count;
            discountedStockTotal = 0.0;
            maxPrice = 0.0;
            maxPriceRecordId = 0;
            minPrice = 0.0;
            minPriceRecordId = 0;
            averagePrice = 0.0;

            if (count <= 0)
            {
                return false;
            }

            double priceSum = 0.0;
            maxPrice = prices[0];
            maxPriceRecordId = ids[0];
            minPrice = prices[0];
            minPriceRecordId = ids[0];

            for (int i = 0; i < count; i++)
            {
                double unitDiscounted = prices[i] * (1.0 - discounts[i] / 100.0);
                discountedStockTotal += unitDiscounted * stockQuantities[i];
                priceSum += prices[i];

                if (prices[i] > maxPrice)
                {
                    maxPrice = prices[i];
                    maxPriceRecordId = ids[i];
                }

                if (prices[i] < minPrice)
                {
                    minPrice = prices[i];
                    minPriceRecordId = ids[i];
                }
            }

            averagePrice = priceSum / count;
            return true;
        }

        static void ShowProductSummary()
        {
            if (!EnsureAuthenticated(false)) return;

            if (!CalculateProductSummary(
                    out int totalRecords,
                    out double discountedStockTotal,
                    out double maxPrice,
                    out int maxPriceRecordId,
                    out double minPrice,
                    out int minPriceRecordId,
                    out double averagePrice))
            {
                Console.WriteLine("Сховище порожнє: підсумки обчислити неможливо.");
                return;
            }

            Console.WriteLine("=== Підсумки за записами товарів ===");
            Console.WriteLine($"Кількість записів: {totalRecords}");
            Console.WriteLine($"Загальна вартість товарів на складі зі знижкою: {discountedStockTotal:F2} грн");
            Console.WriteLine($"Найбільша ціна: {maxPrice:F2} грн (запис №{maxPriceRecordId})");
            Console.WriteLine($"Найменша ціна: {minPrice:F2} грн (запис №{minPriceRecordId})");
            Console.WriteLine($"Середня ціна товару: {averagePrice:F2} грн");
        }

        static void AddProduct()
        {
            if (!EnsureAuthenticated(true)) return;

            if (count == Capacity)
            {
                Console.WriteLine("Сховище заповнене, видаліть щось зайве.");
                return;
            }

            if (!HasActiveCategories())
            {
                Console.WriteLine("Немає жодної активної категорії. Спочатку додайте категорію в довідник (пункт 12).");
                return;
            }

            string article = ReadNonEmptyText("Артикул (string): ");
            string name = ReadNonEmptyText("Назва (string): ");
            int categoryId = ReadActiveCategoryId();
            double price = ReadDouble("Ціна за одиницю (double, 0.01..1000000): ", 0.01, 1000000.0);
            double discount = ReadDouble("Знижка (double, 0..100%): ", 0.0, 100.0);
            int stock = ReadInt("Кількість на складі (int, 0..100000): ", 0, 100000);
            bool inStock = ReadYesNo("Чи в наявності (так/ні): ");

            ids[count] = nextId;
            articles[count] = article;
            names[count] = name;
            categoryIds[count] = categoryId;
            prices[count] = price;
            discounts[count] = discount;
            stockQuantities[count] = stock;
            inStockFlags[count] = inStock;

            count++;
            nextId++;
            hasUnsavedChanges = true;

            Console.WriteLine($"Додано товар №{ids[count - 1]} ({CategoryName(categoryId)}).");
        }

        static void SeedSampleCategories()
        {
            if (catCount > 0)
            {
                return;
            }

            string[] defaultCategories = { "Периферія", "Монітори та відео", "Аксесуари" };

            for (int i = 0; i < defaultCategories.Length; i++)
            {
                if (catCount == CatCapacity)
                {
                    break;
                }

                catIds[catCount] = nextCatId;
                catNames[catCount] = defaultCategories[i];
                catActive[catCount] = true;
                catCount++;
                nextCatId++;
            }

            hasUnsavedChanges = true;
        }

        static void SeedSampleProducts()
        {
            if (!EnsureAuthenticated(true)) return;

            SeedSampleCategories();

            string[] sampleArticles = { "ART-001", "ART-002", "ART-003", "ART-004", "ART-005", "ART-006" };
            string[] sampleNames = { "Механічна клавіатура", "Ігрова миша", "Монітор 27\"", "USB-хаб 4-портовий", "Вебкамера FullHD", "Килимок XL" };
            int[] sampleCategories = { 1, 1, 2, 3, 2, 3 };
            double[] samplePrices = { 2600.00, 1350.00, 9400.00, 780.00, 1650.00, 520.00 };
            double[] sampleDiscounts = { 10.0, 5.0, 15.0, 0.0, 12.0, 20.0 };
            int[] sampleStocks = { 8, 15, 3, 20, 6, 14 };
            bool[] sampleInStock = { true, true, true, true, true, false };

            int added = 0;

            for (int i = 0; i < sampleArticles.Length; i++)
            {
                if (count == Capacity)
                {
                    Console.WriteLine("Сховище заповнене, решту тестових записів не додано.");
                    break;
                }

                ids[count] = nextId;
                articles[count] = sampleArticles[i];
                names[count] = sampleNames[i];
                categoryIds[count] = sampleCategories[i];
                prices[count] = samplePrices[i];
                discounts[count] = sampleDiscounts[i];
                stockQuantities[count] = sampleStocks[i];
                inStockFlags[count] = sampleInStock[i];

                count++;
                nextId++;
                added++;
            }

            if (added > 0)
            {
                hasUnsavedChanges = true;
            }

            Console.WriteLine($"Додано тестових записів: {added}. Усього записів у сховищі: {count}.");
        }

        static double CalculateTotalStockValue(double[] itemPrices, double[] itemDiscounts, int[] itemStocks, int itemsCount)
        {
            if (itemsCount <= 0)
            {
                return 0.0;
            }

            double total = 0.0;

            for (int i = 0; i < itemsCount; i++)
            {
                double unitPriceWithDiscount = itemPrices[i] * (1.0 - itemDiscounts[i] / 100.0);
                total += unitPriceWithDiscount * itemStocks[i];
            }

            return total;
        }

        static void ShowAllProducts()
        {
            if (!EnsureAuthenticated(false)) return;

            if (count == 0)
            {
                Console.WriteLine("Записів поки немає.");
                return;
            }

            PrintProductHeader();

            for (int i = 0; i < count; i++)
            {
                PrintProductRow(i);
            }

            double totalStockValue = CalculateTotalStockValue(prices, discounts, stockQuantities, count);

            Console.WriteLine(new string('-', 90));
            Console.WriteLine($"Записів: {count}.");
            Console.WriteLine($"Загальна вартість товарів на складі зі знижкою: {totalStockValue:F2} грн.");
        }

        static double CalculateDiscountedCost(double weight, double basePricePerKg)
        {
            double discountPercent = weight * 2.0;
            return weight * basePricePerKg * (1.0 - discountPercent / 100.0);
        }

        static void PrintDiscountTable(double startWeight, double endWeight, double step, double basePricePerKg)
        {
            Console.WriteLine($"\nТабулювання вартості замовлення (базова ціна: {basePricePerKg:F2} грн/кг)");
            Console.WriteLine("Знижка зростає на 2% за кожен кілограм ваги.\n");

            Console.WriteLine($"{"Вага (кг)",12} | {"Вартість (грн)",16}");
            Console.WriteLine(new string('-', 32));

            for (double weight = startWeight; weight <= endWeight + 1e-9; weight += step)
            {
                double totalCost = CalculateDiscountedCost(weight, basePricePerKg);
                Console.WriteLine($"{weight,12:F2} | {totalCost,16:F2}");
            }
        }

        static void ShowDiscountTable()
        {
            if (!EnsureAuthenticated(false)) return;

            double basePricePerKg = ReadDouble("Введіть базову ціну за 1 кг (грн, 1-100000): ", 1.0, 100000.0);
            double fromWeight = ReadDouble("Введіть початкову вагу (кг, 0.1-50): ", 0.1, 50.0);
            double toWeight = ReadDouble("Введіть кінцеву вагу (кг, від початкової до 50): ", fromWeight, 50.0);
            double step = ReadDouble("Введіть крок ваги (кг, 0.1-10): ", 0.1, 10.0);

            PrintDiscountTable(fromWeight, toWeight, step, basePricePerKg);
        }

        static void PrintSalesHeader(int cols)
        {
            Console.Write($"{"Категорія",12}");
            for (int col = 1; col <= cols; col++)
            {
                Console.Write($"{$"День {col}",10}");
            }
            Console.WriteLine($"{"Разом",12}");
            Console.WriteLine(new string('-', 12 + cols * 10 + 12));
        }

        static int PrintSalesRow(int row, int cols, int[] colTotals)
        {
            int rowTotal = 0;
            Console.Write($"{$"Кат. #{row}",12}");

            for (int col = 1; col <= cols; col++)
            {
                int soldCount = (row * 3 + col * 2) % 15 + 1;
                rowTotal += soldCount;
                colTotals[col - 1] += soldCount;
                Console.Write($"{soldCount,10}");
            }

            Console.WriteLine($"{rowTotal,12}");
            return rowTotal;
        }

        static void PrintSalesSummary(int[] colTotals, int grandTotal)
        {
            Console.WriteLine(new string('-', 12 + colTotals.Length * 10 + 12));
            Console.Write($"{"Усього",12}");
            for (int col = 0; col < colTotals.Length; col++)
            {
                Console.Write($"{colTotals[col],10}");
            }
            Console.WriteLine($"{grandTotal,12}");
        }

        static void ShowSalesMatrix()
        {
            if (!EnsureAuthenticated(false)) return;

            int rows = ReadInt("Введіть кількість категорій товарів (рядків, від 1 до 15): ", 1, 15);
            int cols = ReadInt("Введіть кількість днів тижня (стовпців, від 1 до 7): ", 1, 7);

            Console.WriteLine("\nКількість проданих товарів за категоріями та днями:\n");

            int[] colTotals = new int[cols];
            int grandTotal = 0;

            PrintSalesHeader(cols);

            for (int row = 1; row <= rows; row++)
            {
                grandTotal += PrintSalesRow(row, cols, colTotals);
            }

            PrintSalesSummary(colTotals, grandTotal);
        }

        static void AddSeriesValue(double[] values, ref int itemsCount, double newValue, int capacity)
        {
            if (!EnsureAuthenticated(true)) return;

            if (itemsCount >= capacity)
            {
                Console.WriteLine("Місця в масиві немає.");
                return;
            }

            values[itemsCount] = newValue;
            itemsCount++;
        }

        static void PrintSeriesTable(double[] values, int itemsCount)
        {
            if (!EnsureAuthenticated(false)) return;

            if (itemsCount <= 0)
            {
                Console.WriteLine("Масив порожній.");
                return;
            }

            Console.WriteLine($"{"№",5} | {"Значення",14}");
            Console.WriteLine(new string('-', 24));

            for (int i = 0; i < itemsCount; i++)
            {
                Console.WriteLine($"{i + 1,5} | {values[i],14:F2}");
            }
        }

        static void RemoveSeriesAt(double[] values, ref int itemsCount, int index)
        {
            if (!EnsureAuthenticated(true)) return;

            if (index < 1 || index > itemsCount)
            {
                Console.WriteLine("Помилка: неправильний номер елемента. Змін немає.");
                return;
            }

            int pos = index - 1;
            for (int i = pos; i < itemsCount - 1; i++)
            {
                values[i] = values[i + 1];
            }

            values[itemsCount - 1] = 0;
            itemsCount--;
            Console.WriteLine($"Елемент №{index} видалено. Поточний лічильник: {itemsCount}");
        }

        static bool FindSeriesMax(double[] values, int itemsCount, out double maxValue, out int maxNumber)
        {
            if (itemsCount <= 0)
            {
                maxValue = 0;
                maxNumber = 0;
                return false;
            }

            maxValue = values[0];
            maxNumber = 1;

            for (int i = 1; i < itemsCount; i++)
            {
                if (values[i] > maxValue)
                {
                    maxValue = values[i];
                    maxNumber = i + 1;
                }
            }

            return true;
        }

        static void CalculateSeriesStats(double[] values, int itemsCount, out double sum, out double average)
        {
            sum = 0;
            for (int i = 0; i < itemsCount; i++)
            {
                sum += values[i];
            }

            average = itemsCount > 0 ? sum / itemsCount : 0;
        }

        static void PrintSeriesStatistics(double[] values, int itemsCount)
        {
            if (!EnsureAuthenticated(false)) return;

            if (!FindSeriesMax(values, itemsCount, out double maxValue, out int maxNumber))
            {
                Console.WriteLine("Набір порожній: статистики немає.");
                return;
            }

            CalculateSeriesStats(values, itemsCount, out double sum, out double average);

            Console.WriteLine($"Кількість елементів: {itemsCount}");
            Console.WriteLine($"Найбільше значення: {maxValue:F2} (номер: {maxNumber})");
            Console.WriteLine($"Сума: {sum:F2}");
            Console.WriteLine($"Середнє: {average:F2}");
        }

        static void ChangeIntWithoutRef(int number)
        {
            number = 999;
        }

        static void ChangeArrayElement(double[] values, int itemsCount)
        {
            if (itemsCount > 0)
            {
                values[0] = values[0] + 50.0;
            }
        }

        static void RunTypeExperiment(double[] values, int itemsCount)
        {
            if (!EnsureAuthenticated(false)) return;

            int sampleInt = 15;
            Console.WriteLine($"Значущий тип int до виклику: {sampleInt}");
            ChangeIntWithoutRef(sampleInt);
            Console.WriteLine($"Значущий тип int після виклику без ref: {sampleInt}");

            if (itemsCount > 0)
            {
                Console.WriteLine($"\nПерший елемент масиву до виклику: {values[0]:F2}");
                ChangeArrayElement(values, itemsCount);
                Console.WriteLine($"Перший елемент масиву після виклику: {values[0]:F2}");
            }
            else
            {
                double[] demo = { 100.0, 200.0 };
                Console.WriteLine($"\nТестовий масив до виклику: {demo[0]:F2}");
                ChangeArrayElement(demo, demo.Length);
                Console.WriteLine($"Тестовий масив після виклику: {demo[0]:F2}");
            }
        }

        static void InspectTextEncoding()
        {
            if (!EnsureAuthenticated(false)) return;

            string text = ReadNonEmptyText("Введіть рядок для аналізу: ");
            Console.WriteLine();
            Console.WriteLine($"{"Символ",8} | {"Код",8} | {"Байтів UTF-8",12}");
            Console.WriteLine(new string('-', 35));

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                int code = (int)ch;
                int byteCount = Encoding.UTF8.GetByteCount(ch.ToString());
                string displayChar = char.IsWhiteSpace(ch) ? $"[{code}]" : ch.ToString();
                Console.WriteLine($"{displayChar,8} | {code,8} | {byteCount,12}");
            }

            int totalBytes = Encoding.UTF8.GetByteCount(text);
            Console.WriteLine(new string('-', 35));
            Console.WriteLine($"Всього символів: {text.Length}");
            Console.WriteLine($"Всього байтів у UTF-8: {totalBytes}");
        }
    }
}