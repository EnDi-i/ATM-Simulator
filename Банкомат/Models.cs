using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ATM_WPF.Models
{
    // ══════════════════════════════════════════════════════════════════════════
    //  ENUM — тип транзакції (без прив'язки до мови)
    // ══════════════════════════════════════════════════════════════════════════

    public enum TransactionKind
    {
        Deposit,
        Withdrawal,
        CreditWithdrawal
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  INTERFACES
    // ══════════════════════════════════════════════════════════════════════════

    public interface ITransaction
    {
        DateTime Date { get; }
        TransactionKind Kind { get; }
        decimal Amount { get; }
    }

    public interface IAccount
    {
        decimal GetBalance();
        void Withdraw(decimal amount);
        void Deposit(decimal amount);
        IReadOnlyList<ITransaction> GetHistory();
    }

    /// <summary>
    /// Інтерфейс для поліморфного виконання операцій ATM.
    /// Банкомат працює з операцією через цей інтерфейс, не знаючи конкретного типу.
    /// </summary>
    public interface IOperation
    {
        string GetTypeName(bool isUkrainian);
        void Execute(IAccount account, decimal amount);
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  TRANSACTION
    // ══════════════════════════════════════════════════════════════════════════

    public class Transaction : ITransaction
    {
        public DateTime Date { get; }
        public TransactionKind Kind { get; }
        public decimal Amount { get; }

        public Transaction(TransactionKind kind, decimal amount)
        {
            Date = DateTime.Now;
            Kind = kind;
            Amount = amount;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  VIEW MODEL — локалізований рядок типу транзакції для DataGrid
    // ══════════════════════════════════════════════════════════════════════════

    public class TransactionViewModel
    {
        public DateTime Date { get; }
        public string Type { get; }
        public decimal Amount { get; }

        public TransactionViewModel(ITransaction t, bool isUkrainian)
        {
            Date = t.Date;
            Amount = t.Amount;
            Type = t.Kind switch
            {
                TransactionKind.Deposit => isUkrainian ? "Поповнення" : "Deposit",
                TransactionKind.Withdrawal => isUkrainian ? "Зняття" : "Withdrawal",
                TransactionKind.CreditWithdrawal => isUkrainian ? "Кредитне зняття" : "Credit Withdrawal",
                _ => t.Kind.ToString()
            };
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  ACCOUNT HIERARCHY  (наслідування + поліморфізм Withdraw)
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Абстрактний базовий клас рахунку. Реалізує спільну логіку балансу та
    /// поповнення. Конкретна логіка зняття — у нащадках (поліморфізм).
    /// </summary>
    public abstract class Account : IAccount
    {
        protected decimal balance;
        protected readonly List<ITransaction> history = new();

        protected Account(decimal initialBalance) => balance = initialBalance;

        public decimal GetBalance() => balance;
        public IReadOnlyList<ITransaction> GetHistory() => history.AsReadOnly();

        public void Deposit(decimal amount)
        {
            if (amount <= 0)
                throw new ArgumentException("Сума поповнення має бути більшою за нуль.");
            balance += amount;
            history.Add(new Transaction(TransactionKind.Deposit, amount));
        }

        /// <summary>Поліморфний метод: різна поведінка у DebitAccount та CreditAccount.</summary>
        public abstract void Withdraw(decimal amount);
    }

    public class DebitAccount : Account
    {
        public DebitAccount(decimal initialBalance) : base(initialBalance) { }

        public override void Withdraw(decimal amount)
        {
            if (amount <= 0)
                throw new ArgumentException("Сума зняття має бути більшою за нуль.");
            if (balance < amount)
                throw new InvalidOperationException("Недостатньо коштів на дебетовому рахунку.");

            balance -= amount;
            history.Add(new Transaction(TransactionKind.Withdrawal, -amount));
        }
    }

    public class CreditAccount : Account
    {
        public decimal CreditLimit { get; }

        public CreditAccount(decimal initialBalance, decimal limit) : base(initialBalance)
        {
            CreditLimit = limit;
        }

        public override void Withdraw(decimal amount)
        {
            if (amount <= 0)
                throw new ArgumentException("Сума зняття має бути більшою за нуль.");
            if (balance + CreditLimit < amount)
                throw new InvalidOperationException("Перевищено доступний кредитний ліміт.");

            balance -= amount;
            history.Add(new Transaction(TransactionKind.CreditWithdrawal, -amount));
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  OPERATION HIERARCHY  (наслідування + поліморфізм Execute)
    //
    //  Клас ATM викликає operation.Execute(account, amount) — і не знає,
    //  яка конкретна операція виконується (поліморфізм на рівні операцій).
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Абстрактна операція ATM. Нащадки визначають конкретну дію над рахунком.
    /// </summary>
    public abstract class Operation : IOperation
    {
        public abstract string GetTypeName(bool isUkrainian);
        public abstract void Execute(IAccount account, decimal amount);
    }

    public class WithdrawOperation : Operation
    {
        public override string GetTypeName(bool isUkrainian) =>
            isUkrainian ? "Зняття" : "Withdrawal";

        public override void Execute(IAccount account, decimal amount) =>
            account.Withdraw(amount);
    }

    public class DepositOperation : Operation
    {
        public override string GetTypeName(bool isUkrainian) =>
            isUkrainian ? "Поповнення" : "Deposit";

        public override void Execute(IAccount account, decimal amount) =>
            account.Deposit(amount);
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  CARD  (інкапсуляція: Pin — internal, доступний лише в межах збірки)
    // ══════════════════════════════════════════════════════════════════════════

    public class Card
    {
        public string CardNumber { get; }
        private string pin;

        // internal: доступно тільки в межах збірки ATM_WPF (BankDatabaseManager),
        // але не для зовнішнього коду — дотримання інкапсуляції.
        internal string Pin => pin;

        public IAccount AssociatedAccount { get; }

        public Card(string number, string pin, IAccount account)
        {
            CardNumber = number;
            this.pin = pin;
            AssociatedAccount = account;
        }

        public bool VerifyPin(string inputPin) => this.pin == inputPin;

        public void ChangePin(string oldPin, string newPin)
        {
            if (!VerifyPin(oldPin))
                throw new InvalidOperationException("Старий PIN-код невірний.");
            if (string.IsNullOrWhiteSpace(newPin) || newPin.Length != 4 || !newPin.All(char.IsDigit))
                throw new ArgumentException("Новий PIN-код має складатися рівно з 4 цифр.");

            this.pin = newPin;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  ATM CLASS  — керує сесією, авторизацією та виконанням операцій
    //
    //  Окремий клас, як вимагає умова: "Банкомат подається як окремий клас."
    //  Також гарантує збереження БД після кожної операції.
    // ══════════════════════════════════════════════════════════════════════════

    public class ATM
    {
        private readonly Dictionary<string, Card> _database;
        private Card _activeCard;

        public bool IsAuthenticated => _activeCard != null;
        public Card ActiveCard => _activeCard;

        public ATM(Dictionary<string, Card> database)
        {
            _database = database;
        }
        public bool TryAuthenticate(string cardNumber, string pin)
        {
            // Валідація за алгоритмом Луна перед пошуком у БД
            if (!LuhnUtility.IsValid(cardNumber))
                return false;

            if (_database.TryGetValue(cardNumber, out Card card) && card.VerifyPin(pin))
            {
                _activeCard = card;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Виконує операцію поліморфно через IOperation.
        /// ATM не знає, Withdraw чи Deposit — лише викликає Execute().
        /// </summary>
        public void ExecuteOperation(IOperation operation, decimal amount)
        {
            if (!IsAuthenticated)
                throw new InvalidOperationException("Сеанс не авторизовано.");

            operation.Execute(_activeCard.AssociatedAccount, amount);

            // Зберігаємо оновлений баланс у БД
            BankDatabaseManager.SaveDatabase(_database);
            FileDatabase.SaveTransactions(_activeCard.CardNumber, _activeCard.AssociatedAccount.GetHistory());
        }

        public void ChangePin(string oldPin, string newPin)
        {
            if (!IsAuthenticated)
                throw new InvalidOperationException("Сеанс не авторизовано.");

            _activeCard.ChangePin(oldPin, newPin);
            BankDatabaseManager.SaveDatabase(_database); // зберігаємо новий PIN
        }

        public void Logout() => _activeCard = null;
    }

    // ══════════════════════════════════════════════════════════════════════════
    //  UTILITIES
    // ══════════════════════════════════════════════════════════════════════════

    public static class BankResolver
    {
        public static string GetBankName(string cardNumber) =>
            cardNumber.Length >= 4 ? cardNumber[..4] switch
            {
                "4149" => "ПриватБанк (Visa)",
                "4441" => "Монобанк (Visa)",
                "5375" => "Монобанк (Mastercard)",
                "5167" => "Ощадбанк",
                "4904" => "ПУМБ",
                "4314" => "Райффайзен",
                "4731" => "А-Банк",
                _ => "Інший банк"
            } : "Невідомий банк";
    }

    public static class FileDatabase
    {
        public static void SaveTransactions(string cardNumber, IReadOnlyList<ITransaction> history)
        {
            try
            {
                using StreamWriter sw = new($"{cardNumber}_history.txt", false);
                foreach (var t in history)
                {
                    string typeName = t.Kind switch
                    {
                        TransactionKind.Deposit => "Поповнення",
                        TransactionKind.Withdrawal => "Зняття",
                        TransactionKind.CreditWithdrawal => "Кредитне зняття",
                        _ => t.Kind.ToString()
                    };
                    sw.WriteLine($"{t.Date:dd.MM.yyyy HH:mm} | {typeName} | {t.Amount:F2} грн");
                }
            }
            catch (IOException ex)
            {
                throw new Exception($"Помилка запису у файл: {ex.Message}");
            }
        }
    }

    public static class BankDatabaseManager
    {
        private const string DbFilePath = "bank_database.txt";

        public static Dictionary<string, Card> LoadDatabase()
        {
            if (!File.Exists(DbFilePath))
                return CreateAndSeedDatabase();

            var database = new Dictionary<string, Card>();
            foreach (string line in File.ReadAllLines(DbFilePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] p = line.Split('|');
                if (p.Length < 5) continue;

                IAccount acc = p[2] == "Credit"
                    ? new CreditAccount(decimal.Parse(p[3]), decimal.Parse(p[4]))
                    : (IAccount)new DebitAccount(decimal.Parse(p[3]));

                database[p[0]] = new Card(p[0], p[1], acc);
            }
            return database;
        }

        private static Dictionary<string, Card> CreateAndSeedDatabase()
        {
            var database = new Dictionary<string, Card>();
            string[] bins = { "4149", "4441", "5375", "5167", "4904", "4314", "4731" };

            for (int i = 0; i < bins.Length; i++)
            {
                // ВИКОРИСТОВУЄМО АЛГОРИТМ ЛУНА ДЛЯ ГЕНЕРАЦІЇ
                string cardNumber = LuhnUtility.GenerateCardNumber(bins[i]);

                IAccount account = i % 2 == 0
                    ? (IAccount)new DebitAccount(5000)
                    : new CreditAccount(1500, 10000);

                string defaultPin = i % 2 == 0 ? "1111" : "2222";
                database[cardNumber] = new Card(cardNumber, defaultPin, account);
            }

            SaveDatabase(database);
            return database;
        }

        public static void SaveDatabase(Dictionary<string, Card> database)
        {
            using StreamWriter sw = new(DbFilePath, false);
            foreach (var kvp in database)
            {
                Card c = kvp.Value;
                string type = c.AssociatedAccount is CreditAccount ? "Credit" : "Debit";
                decimal bal = c.AssociatedAccount.GetBalance();
                decimal lim = c.AssociatedAccount is CreditAccount cr ? cr.CreditLimit : 0;
                sw.WriteLine($"{c.CardNumber}|{c.Pin}|{type}|{bal}|{lim}");
            }
        }
    }
    // ══════════════════════════════════════════════════════════════════════════
    //  LUHN ALGORITHM UTILITY
    // ══════════════════════════════════════════════════════════════════════════
    public static class LuhnUtility
    {
        /// <summary>
        /// Перевіряє номер картки за алгоритмом Луна.
        /// </summary>
        public static bool IsValid(string cardNumber)
        {
            if (string.IsNullOrWhiteSpace(cardNumber) || !cardNumber.All(char.IsDigit))
                return false;

            int sum = 0;
            bool alternate = false;

            // Йдемо з кінця до початку
            for (int i = cardNumber.Length - 1; i >= 0; i--)
            {
                int n = cardNumber[i] - '0';

                if (alternate)
                {
                    n *= 2;
                    if (n > 9) n -= 9; // те саме, що сума цифр двозначного числа
                }

                sum += n;
                alternate = !alternate;
            }

            return sum % 10 == 0;
        }

        /// <summary>
        /// Генерує валідний 16-значний номер картки за заданим BIN.
        /// </summary>
        public static string GenerateCardNumber(string bin, int length = 16)
        {
            Random rnd = new Random();
            string partialCard = bin;

            // Генеруємо випадкові цифри, залишаючи 1 місце для контрольної суми
            while (partialCard.Length < length - 1)
            {
                partialCard += rnd.Next(0, 10).ToString();
            }

            // Розрахунок контрольної цифри (check digit)
            int sum = 0;
            bool alternate = true;

            for (int i = partialCard.Length - 1; i >= 0; i--)
            {
                int n = partialCard[i] - '0';
                if (alternate)
                {
                    n *= 2;
                    if (n > 9) n -= 9;
                }
                sum += n;
                alternate = !alternate;
            }

            int checkDigit = (10 - (sum % 10)) % 10;
            return partialCard + checkDigit.ToString();
        }
    }
}