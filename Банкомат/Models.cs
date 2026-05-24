using System;
using System.Collections.Generic;
using System.IO;

namespace ATM_WPF.Models
{
    public interface ITransaction
    {
        DateTime Date { get; }
        string Type { get; }
        decimal Amount { get; }
    }

    public interface IAccount
    {
        decimal GetBalance();
        void Withdraw(decimal amount);
        void Deposit(decimal amount);
        IReadOnlyList<ITransaction> GetHistory();
    }

    public class Transaction : ITransaction
    {
        public DateTime Date { get; private set; }
        public string Type { get; private set; }
        public decimal Amount { get; private set; }

        public Transaction(string type, decimal amount)
        {
            Date = DateTime.Now;
            Type = type;
            Amount = amount;
        }
    }

    public abstract class Account : IAccount
    {
        protected decimal balance;
        protected List<ITransaction> history = new List<ITransaction>();

        public Account(decimal initialBalance)
        {
            balance = initialBalance;
        }

        public decimal GetBalance() => balance;
        public IReadOnlyList<ITransaction> GetHistory() => history.AsReadOnly();

        public void Deposit(decimal amount)
        {
            if (amount <= 0) throw new ArgumentException("Сума поповнення має бути більшою за нуль.");
            balance += amount;
            history.Add(new Transaction("Поповнення", amount));
        }

        public abstract void Withdraw(decimal amount);
    }

    public class DebitAccount : Account
    {
        public DebitAccount(decimal initialBalance) : base(initialBalance) { }

        public override void Withdraw(decimal amount)
        {
            if (amount <= 0) throw new ArgumentException("Сума зняття має бути більшою за нуль.");
            if (balance < amount) throw new InvalidOperationException("Недостатньо коштів на дебетовому рахунку.");

            balance -= amount;
            history.Add(new Transaction("Зняття", -amount));
        }
    }

    public class CreditAccount : Account
    {
        public decimal CreditLimit { get; private set; }

        public CreditAccount(decimal initialBalance, decimal limit) : base(initialBalance)
        {
            CreditLimit = limit;
        }

        public override void Withdraw(decimal amount)
        {
            if (amount <= 0) throw new ArgumentException("Сума зняття має бути більшою за нуль.");
            if (balance + CreditLimit < amount) throw new InvalidOperationException("Перевищено доступний кредитний ліміт.");

            balance -= amount;
            history.Add(new Transaction("Кредитне зняття", -amount));
        }
    }

    public class Card
    {
        public string CardNumber { get; }
        private string pin; 
        public string Pin => pin;
        public IAccount AssociatedAccount { get; }

        public Card(string number, string pin, IAccount account)
        {
            CardNumber = number;
            this.pin = pin;
            AssociatedAccount = account;
        }

        private string ComputeHash(string pin) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(pin));

        public bool VerifyPin(string inputPin) => this.pin == inputPin;

        public void ChangePin(string oldPin, string newPin)
        {
            if (!VerifyPin(oldPin)) throw new InvalidOperationException("Старий PIN невірний.");
            this.pin = newPin;
        }
    }

    public static class FileDatabase
    {
        public static void SaveTransactions(string cardNumber, IReadOnlyList<ITransaction> history)
        {
            try
            {
                string filePath = $"{cardNumber}_history.txt";
                using (StreamWriter sw = new StreamWriter(filePath, false))
                {
                    foreach (var t in history)
                        sw.WriteLine($"{t.Date:dd.MM.yyyy HH:mm} | {t.Type} | {t.Amount} грн");
                }
            }
            catch (IOException ex)
            {
                throw new Exception($"Помилка запису результатів у файл: {ex.Message}");
            }
        }
    }
    public static class BankResolver
    {
        public static string GetBankName(string n) => n.Substring(0, 4) switch
        {
            "4149" => "ПриватБанк (Visa)",
            "4441" => "Монобанк (Visa)",
            "5375" => "Монобанк (Mastercard)",
            "5167" => "Ощадбанк",
            "4904" => "ПУМБ",
            "4314" => "Райффайзен",
            "4731" => "А-Банк",
            _ => "Інший банк"
        };
    }

    public static class BankDatabaseManager
    {
        private const string DbFilePath = "bank_database.txt";

        public static Dictionary<string, Card> LoadDatabase()
        {
            var database = new Dictionary<string, Card>();

            if (!File.Exists(DbFilePath))
            {
                Random rnd = new Random();
                string[] bins = { "4149", "4441", "5375", "5167", "4904", "4314", "4731" };

                for (int i = 0; i < bins.Length; i++)
                {
                    string bin = bins[i];
                    string n = bin + "111122223333";

                    if (i % 2 == 0)
                    {
                        database.Add(n, new Card(n, "1111", new DebitAccount(5000)));
                    }
                    else
                    {
                        database.Add(n, new Card(n, "2222", new CreditAccount(1500, 10000)));
                    }
                }
                SaveDatabase(database);
                return database;
            }

            foreach (string line in File.ReadAllLines(DbFilePath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] p = line.Split('|');
                IAccount acc = p[2] == "Credit" ? new CreditAccount(decimal.Parse(p[3]), decimal.Parse(p[4])) : new DebitAccount(decimal.Parse(p[3]));
                database.Add(p[0], new Card(p[0], p[1], acc));
            }
            return database;
        }

        public static void SaveDatabase(Dictionary<string, Card> database)
        {
            using (StreamWriter sw = new StreamWriter(DbFilePath, false))
            {
                foreach (var kvp in database)
                {
                    var c = kvp.Value;
                    string type = c.AssociatedAccount is CreditAccount ? "Credit" : "Debit";
                    decimal bal = c.AssociatedAccount.GetBalance();
                    decimal lim = c.AssociatedAccount is CreditAccount cr ? cr.CreditLimit : 0;
                    sw.WriteLine($"{c.CardNumber}|{c.Pin}|{type}|{bal}|{lim}");
                }
            }
        }
    }
}

