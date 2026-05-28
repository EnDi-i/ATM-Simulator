using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ATM_WPF.Models;

namespace ATM_WPF
{
    public partial class MainWindow : Window
    {
        private ATM _atm;
        private bool _isUkrainian = true;

        public MainWindow()
        {
            InitializeComponent();
            var database = BankDatabaseManager.LoadDatabase();
            _atm = new ATM(database);
            SwitchScreen("Auth");
        }

        // Блокуємо введення всього, окрім цифр
        private void NumericOnly(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }
        // ── PIN placeholder helpers ───────────────────────────────────────────

        private void txtPin_PasswordChanged(object sender, RoutedEventArgs e)
        {
            lblPinPlaceholder.Visibility = string.IsNullOrEmpty(txtPin.Password)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void Grid_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            txtPin.Focus();
        }

        // ── Navigation ────────────────────────────────────────────────────────

        private void BtnHamburger_Click(object sender, RoutedEventArgs e) =>
            menuPopup.IsOpen = true;

        private void MenuMain_Click(object sender, RoutedEventArgs e)
        {
            if (_atm.IsAuthenticated) SwitchScreen("Main");
        }

        private void MenuSettings_Click(object sender, RoutedEventArgs e) =>
            SwitchScreen("Settings");

        private void MenuAbout_Click(object sender, RoutedEventArgs e) =>
            SwitchScreen("About");

        private void MenuExit_Click(object sender, RoutedEventArgs e) =>
            Application.Current.Shutdown();

        private void BtnBackToMain_Click(object sender, RoutedEventArgs e) =>
            SwitchScreen(_atm.IsAuthenticated ? "Main" : "Auth");

        private void SwitchScreen(string screenName)
        {
            menuPopup.IsOpen = false;

            lblAuthError.Visibility = Visibility.Collapsed;
            lblMainError.Visibility = Visibility.Collapsed;
            lblSettingsError.Visibility = Visibility.Collapsed;
            lblSettingsSuccess.Visibility = Visibility.Collapsed;

            ScreenAuth.Visibility = screenName == "Auth" ? Visibility.Visible : Visibility.Collapsed;
            ScreenMain.Visibility = screenName == "Main" ? Visibility.Visible : Visibility.Collapsed;
            ScreenSettings.Visibility = screenName == "Settings" ? Visibility.Visible : Visibility.Collapsed;
            ScreenAbout.Visibility = screenName == "About" ? Visibility.Visible : Visibility.Collapsed;

            btnHamburger.Visibility = screenName == "Auth" ? Visibility.Collapsed : Visibility.Visible;
        }

        // ── Authentication ────────────────────────────────────────────────────

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string cardNumber = txtCardNumber.Text.Trim();
            string pin = txtPin.Password;

            if (_atm.TryAuthenticate(cardNumber, pin))
            {
                string bankName = BankResolver.GetBankName(_atm.ActiveCard.CardNumber);
                bool isCredit = _atm.ActiveCard.AssociatedAccount is CreditAccount;
                string cardType = isCredit
                    ? (_isUkrainian ? "Кредитна" : "Credit")
                    : (_isUkrainian ? "Дебетова" : "Debit");

                txtBankInfo.Text = $"{bankName} ({cardType}) | {_atm.ActiveCard.CardNumber}";
                UpdateDashboardUI();
                SwitchScreen("Main");
                lblStatus.Text = _isUkrainian
                    ? $"Успішно! Обслуговується {bankName}."
                    : $"Success! Serviced by {bankName}.";
            }
            else
            {
                lblAuthError.Text = _isUkrainian
                    ? "Помилка: Невірний номер картки або PIN-код."
                    : "Error: Invalid card number or PIN.";
                lblAuthError.Visibility = Visibility.Visible;
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            OverlayPinConfirm.Visibility = Visibility.Collapsed;
            _atm.Logout();
            txtPin.Password = "";
            txtCardNumber.Text = "";
            txtAmount.Text = "0";
            lblStatus.Text = _isUkrainian ? "Сеанс завершено." : "Session ended.";
            SwitchScreen("Auth");
        }

        // ── Operations (поліморфізм: ATM отримує IOperation і не знає конкретний тип) ──

        private void BtnWithdraw_Click(object sender, RoutedEventArgs e)
        {
            lblMainError.Visibility = Visibility.Collapsed;

            // Перевіряємо валідність суми ДО запиту пароля
            string amountText = txtAmount.Text.Trim().Replace(',', '.');
            if (!decimal.TryParse(amountText, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal amount) || amount <= 0)
            {
                lblMainError.Text = _isUkrainian ? "Будь ласка, введіть коректну суму." : "Please enter a valid amount.";
                lblMainError.Visibility = Visibility.Visible;
                return;
            }

            // Відкриваємо оверлей
            txtWithdrawPin.Password = "";
            lblWithdrawPinError.Visibility = Visibility.Collapsed;
            OverlayPinConfirm.Visibility = Visibility.Visible;
        }

        private void BtnCancelWithdraw_Click(object sender, RoutedEventArgs e)
        {
            OverlayPinConfirm.Visibility = Visibility.Collapsed;
        }

        private void BtnConfirmWithdraw_Click(object sender, RoutedEventArgs e)
        {
            // Перевірка введеного пароля
            if (!_atm.ActiveCard.VerifyPin(txtWithdrawPin.Password))
            {
                lblWithdrawPinError.Text = _isUkrainian ? "Невірний PIN-код!" : "Invalid PIN!";
                lblWithdrawPinError.Visibility = Visibility.Visible;
                return;
            }

            // Якщо пароль вірний - закриваємо оверлей і виконуємо зняття
            OverlayPinConfirm.Visibility = Visibility.Collapsed;
            ExecuteOperation(new WithdrawOperation());
        }

        private void BtnDeposit_Click(object sender, RoutedEventArgs e) =>
            ExecuteOperation(new DepositOperation());

        /// <summary>
        /// Центральний метод виконання операції через IOperation.
        /// Один і той самий код обробляє будь-яку операцію — поліморфізм у дії.
        /// </summary>
        private void ExecuteOperation(IOperation operation)
        {
            lblMainError.Visibility = Visibility.Collapsed;

            // Обробляємо і кому, і крапку незалежно від системної локалі
            string amountText = txtAmount.Text.Trim().Replace(',', '.');
            if (!decimal.TryParse(amountText,
                    System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out decimal amount) || amount <= 0)
            {
                lblMainError.Text = _isUkrainian
                    ? "Будь ласка, введіть коректну суму (більше нуля)."
                    : "Please enter a valid amount (greater than zero).";
                lblMainError.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                _atm.ExecuteOperation(operation, amount);
                UpdateDashboardUI();
                lblStatus.Text = $"{operation.GetTypeName(_isUkrainian)}: {amount:F2} " +
                                 (_isUkrainian ? "грн" : "UAH");
            }
            catch (Exception ex)
            {
                lblMainError.Text = ex.Message;
                lblMainError.Visibility = Visibility.Visible;
            }
        }

        // ── Settings ──────────────────────────────────────────────────────────

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            lblSettingsError.Visibility = Visibility.Collapsed;
            lblSettingsSuccess.Visibility = Visibility.Collapsed;

            // 1. Тема та мова — не кидають винятків, застосовуємо безумовно
            ApplyTheme(cmbTheme.SelectedIndex == 0);
            _isUkrainian = cmbLanguage.SelectedIndex == 0;
            ApplyLanguage();

            // 2. Зміна PIN — окремий блок тільки якщо заповнено хоча б одне поле
            bool oldFilled = !string.IsNullOrEmpty(txtOldPin.Password);
            bool newFilled = !string.IsNullOrEmpty(txtNewPin.Password);
            bool confirmFilled = !string.IsNullOrEmpty(txtConfirmNewPin.Password);

            if (oldFilled || newFilled || confirmFilled)
            {
                if (!oldFilled || !newFilled || !confirmFilled)
                {
                    lblSettingsError.Text = _isUkrainian
                        ? "Заповніть усі три поля для зміни PIN-коду."
                        : "Fill in all three fields to change the PIN.";
                    lblSettingsError.Visibility = Visibility.Visible;
                    return;
                }

                if (txtNewPin.Password != txtConfirmNewPin.Password)
                {
                    lblSettingsError.Text = _isUkrainian
                        ? "Нові PIN-коди не співпадають!"
                        : "New PINs do not match!";
                    lblSettingsError.Visibility = Visibility.Visible;
                    return;
                }

                try
                {
                    _atm.ChangePin(txtOldPin.Password, txtNewPin.Password);
                    txtOldPin.Password = "";
                    txtNewPin.Password = "";
                }
                catch (Exception ex)
                {
                    lblSettingsError.Text = ex.Message;
                    lblSettingsError.Visibility = Visibility.Visible;
                    return;
                }
            }

            lblSettingsSuccess.Text = _isUkrainian
                ? "Налаштування успішно збережено."
                : "Settings saved successfully.";
            lblSettingsSuccess.Visibility = Visibility.Visible;
        }

        // ── UI update helpers ─────────────────────────────────────────────────

        private void UpdateDashboardUI()
        {
            txtBalance.Text = $"{_atm.ActiveCard.AssociatedAccount.GetBalance():F2} " +
                              (_isUkrainian ? "грн" : "UAH");

            // TransactionViewModel локалізує тип транзакції для поточної мови
            dgTransactions.ItemsSource = _atm.ActiveCard.AssociatedAccount.GetHistory()
                .Select(t => new TransactionViewModel(t, _isUkrainian))
                .ToList();

            dgTransactions.Columns[0].Header = _isUkrainian ? "Дата та час" : "Date & Time";
            dgTransactions.Columns[1].Header = _isUkrainian ? "Тип операції" : "Operation Type";
            dgTransactions.Columns[2].Header = _isUkrainian ? "Сума" : "Amount";
        }

        private void ApplyTheme(bool isDark)
        {
            this.Resources["BgBrush"] = new SolidColorBrush(isDark
                ? (Color)ColorConverter.ConvertFromString("#121212")
                : (Color)ColorConverter.ConvertFromString("#F0F0F0"));
            this.Resources["PanelBgBrush"] = new SolidColorBrush(isDark
                ? (Color)ColorConverter.ConvertFromString("#1F1F1F")
                : Colors.White);
            this.Resources["TextBrush"] = new SolidColorBrush(isDark ? Colors.White : Colors.Black);
            this.Resources["MutedTextBrush"] = new SolidColorBrush(isDark
                ? (Color)ColorConverter.ConvertFromString("#B3B3B3")
                : (Color)ColorConverter.ConvertFromString("#666666"));
            this.Resources["BorderBrush"] = new SolidColorBrush(isDark
                ? (Color)ColorConverter.ConvertFromString("#333333")
                : (Color)ColorConverter.ConvertFromString("#CCCCCC"));
        }

        private void ApplyLanguage()
        {
            menuBtnMain.Content = _isUkrainian ? "Головна сторінка" : "Home Screen";
            menuBtnSettings.Content = _isUkrainian ? "Налаштування" : "Settings";
            menuBtnAbout.Content = _isUkrainian ? "Про застосунок" : "About";
            menuBtnExit.Content = _isUkrainian ? "Вихід" : "Exit";

            lblAppTitle.Text = _isUkrainian ? "Симулятор Банкомата" : "ATM Simulator";
            txtAuthTitle.Text = _isUkrainian ? "Вхід до системи ATM" : "ATM Login";
            lblCard.Text = _isUkrainian ? "Номер картки:" : "Card Number:";
            lblPin.Text = _isUkrainian ? "PIN-код:" : "PIN Code:";
            btnLogin.Content = _isUkrainian ? "Увійти" : "Login";
            btnExitApp.Content = _isUkrainian ? "Вийти" : "Exit";

            txtMainTitle.Text = _isUkrainian ? "Виконання операцій" : "Operations";
            lblAmount.Text = _isUkrainian ? "Сума (грн):" : "Amount (UAH):";
            btnWithdraw.Content = _isUkrainian ? "Зняти" : "Withdraw";
            btnDeposit.Content = _isUkrainian ? "Поповнити" : "Deposit";
            btnLogout.Content = _isUkrainian ? "Завершити сеанс" : "Logout";
            lblBalanceTitle.Text = _isUkrainian ? "Доступний баланс" : "Available Balance";
            lblHistoryTitle.Text = _isUkrainian ? "Історія транзакцій рахунку" : "Account Transaction History";

            txtSettingsTitle.Text = _isUkrainian ? "Налаштування застосунку" : "App Settings";
            lblTheme.Text = _isUkrainian ? "Тема:" : "Theme:";
            lblLang.Text = _isUkrainian ? "Мова:" : "Language:";
            lblOldPin.Text = _isUkrainian ? "Поточний PIN-код:" : "Current PIN:";
            lblNewPin.Text = _isUkrainian ? "Новий PIN-код (4 цифри):" : "New PIN (4 digits):";
            btnSaveSettings.Content = _isUkrainian ? "Зберегти зміни" : "Save Changes";
            btnBackToMainArrow.ToolTip = _isUkrainian ? "Назад" : "Back";

            txtAboutTitle.Text = _isUkrainian ? "Про програмний комплекс" : "About the Software";
            txtAboutDesc1.Text = _isUkrainian ? "Назва проекту: Симулятор роботи банкомата (ATM)" : "Project: ATM Simulator";
            txtAboutDesc2.Text = "Version: 3.0 SPA + Dynamic UI (WPF)";
            txtAboutDesc3.Text = _isUkrainian ? "Розробник: Голтвянський В. Ю." : "Developer: V. Y. Holtvianskyi";
            txtAboutDesc4.Text = _isUkrainian ? "Академічна група: КС-24" : "Group: KS-24";
            txtAboutDesc5.Text = _isUkrainian
                ? "Навчальний заклад: Черкаський національний університет імені Богдана Хмельницького"
                : "University: Cherkasy National University named after Bohdan Khmelnytsky";
            btnAboutOk.Content = _isUkrainian ? "Зрозуміло" : "Understood";

            if (_atm.IsAuthenticated) UpdateDashboardUI();
        }
        private void BtnExitApp_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}