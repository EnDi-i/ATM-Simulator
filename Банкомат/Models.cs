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
        private decimal creditLimit;

        public CreditAccount(decimal initialBalance, decimal limit) : base(initialBalance)
        {
            creditLimit = limit;
        }

        public override void Withdraw(decimal amount)
        {
            if (amount <= 0) throw new ArgumentException("Сума зняття має бути більшою за нуль.");
            if (balance + creditLimit < amount) throw new InvalidOperationException("Перевищено доступний кредитний ліміт.");

            balance -= amount;
            history.Add(new Transaction("Кредитне зняття", -amount));
        }
    }

    public class Card
    {
        public string CardNumber { get; }
        private string pinHash;
        public IAccount AssociatedAccount { get; }

        public Card(string number, string pin, IAccount account)
        {
            CardNumber = number;
            pinHash = ComputeHash(pin);
            AssociatedAccount = account;
        }

        private string ComputeHash(string pin) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(pin));

        public bool VerifyPin(string pin) => pinHash == ComputeHash(pin);

        public void ChangePin(string oldPin, string newPin)
        {
            if (!VerifyPin(oldPin)) throw new InvalidOperationException("Поточний PIN-код введено невірно.");
            if (newPin.Length != 4 || !int.TryParse(newPin, out _)) throw new ArgumentException("Новий PIN-код повинен складатися рівно з 4 цифр.");
            pinHash = ComputeHash(newPin);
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
}