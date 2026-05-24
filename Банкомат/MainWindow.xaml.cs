using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ATM_WPF.Models;

namespace ATM_WPF
{
    public partial class MainWindow : Window
    {
        private Dictionary<string, Card> bankDatabase;
        private Card activeCard;
        private bool userIsAuthenticated;
        private bool isUaLanguage = true;

        public MainWindow()
        {
            InitializeComponent();

            bankDatabase = BankDatabaseManager.LoadDatabase();

            SwitchScreen("Auth");


        }
        private void txtPin_PasswordChanged(object sender, RoutedEventArgs e)
        {
            // Якщо в полі пароля порожньо, показуємо підказку, інакше ховаємо
            if (string.IsNullOrEmpty(txtPin.Password))
            {
                lblPinPlaceholder.Visibility = Visibility.Visible;
            }
            else
            {
                lblPinPlaceholder.Visibility = Visibility.Collapsed;
            }
        }

        private void Grid_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            txtPin.Focus();
        }

        //private void LoadMockDatabase()
        //{
        //    bankDatabase = new Dictionary<string, Card>();
        //    bankDatabase.Add("1111222233334444", new Card("1111222233334444", "1234", new DebitAccount(5000)));
        //    bankDatabase.Add("5555666677778888", new Card("5555666677778888", "0000", new CreditAccount(1500, 3000)));
        //}

        private void BtnHamburger_Click(object sender, RoutedEventArgs e)
        {
            menuPopup.IsOpen = true; 
        }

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

        private void MenuMain_Click(object sender, RoutedEventArgs e) { if (userIsAuthenticated) SwitchScreen("Main"); }
        private void MenuSettings_Click(object sender, RoutedEventArgs e) { SwitchScreen("Settings"); }
        private void MenuAbout_Click(object sender, RoutedEventArgs e) { SwitchScreen("About"); }
        private void MenuExit_Click(object sender, RoutedEventArgs e) { Application.Current.Shutdown(); }

        private void BtnBackToMain_Click(object sender, RoutedEventArgs e)
        {
            SwitchScreen(userIsAuthenticated ? "Main" : "Auth");
        }

        private void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string cardNumber = txtCardNumber.Text;
            string pinInput = txtPin.Password;

            if (bankDatabase.ContainsKey(cardNumber) && bankDatabase[cardNumber].VerifyPin(pinInput))
            {
                activeCard = bankDatabase[cardNumber];
                userIsAuthenticated = true;

                string bankName = BankResolver.GetBankName(activeCard.CardNumber);
                string cardType = activeCard.AssociatedAccount is CreditAccount ? "Кредитна" : "Дебетова";
                txtBankInfo.Text = $"{bankName} ({cardType}) | {activeCard.CardNumber}";

                UpdateDashboardUI();
                SwitchScreen("Main");
                lblStatus.Text = isUaLanguage ? $"Успішно! Обслуговується {bankName}." : $"Success! Serviced by {bankName}.";
            }
            else
            {
                lblAuthError.Text = isUaLanguage ? "Помилка: Невірний номер або PIN-код." : "Error: Invalid card or PIN.";
                lblAuthError.Visibility = Visibility.Visible;
            }
        }

        private void BtnWithdraw_Click(object sender, RoutedEventArgs e)
        {
            if (!userIsAuthenticated) return;
            lblMainError.Visibility = Visibility.Collapsed;

            if (decimal.TryParse(txtAmount.Text, out decimal amount))
            {
                try
                {
                    activeCard.AssociatedAccount.Withdraw(amount);
                    UpdateDashboardUI();
                    lblStatus.Text = (isUaLanguage ? "Знято " : "Withdrawn ") + $"{amount:F2}";
                }
                catch (Exception ex)
                {
                    lblMainError.Text = ex.Message;
                    lblMainError.Visibility = Visibility.Visible;
                }
            }
        }

        private void BtnDeposit_Click(object sender, RoutedEventArgs e)
        {
            if (!userIsAuthenticated) return;
            lblMainError.Visibility = Visibility.Collapsed;

            if (decimal.TryParse(txtAmount.Text, out decimal amount))
            {
                try
                {
                    activeCard.AssociatedAccount.Deposit(amount);
                    UpdateDashboardUI();
                    lblStatus.Text = (isUaLanguage ? "Поповнено на " : "Deposited ") + $"{amount:F2}";
                }
                catch (Exception ex)
                {
                    lblMainError.Text = ex.Message;
                    lblMainError.Visibility = Visibility.Visible;
                }
            }
        }

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            lblSettingsError.Visibility = Visibility.Collapsed;
            lblSettingsSuccess.Visibility = Visibility.Collapsed;

            try
            {
                ApplyTheme(cmbTheme.SelectedIndex == 0);
                isUaLanguage = cmbLanguage.SelectedIndex == 0;
                ApplyLanguage();

                if (userIsAuthenticated && !string.IsNullOrEmpty(txtOldPin.Password) && !string.IsNullOrEmpty(txtNewPin.Password))
                {
                    activeCard.ChangePin(txtOldPin.Password, txtNewPin.Password);
                    txtOldPin.Password = "";
                    txtNewPin.Password = "";
                }

                lblSettingsSuccess.Text = isUaLanguage ? "Налаштування успішно збережено." : "Settings saved successfully.";
                lblSettingsSuccess.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                lblSettingsError.Text = ex.Message;
                lblSettingsError.Visibility = Visibility.Visible;
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            activeCard = null;
            userIsAuthenticated = false;
            txtPin.Password = "";
            txtAmount.Text = "0";
            lblStatus.Text = isUaLanguage ? "Сеанс завершено." : "Session ended.";
            SwitchScreen("Auth");
        }

        private void UpdateDashboardUI()
        {
            txtBalance.Text = $"{activeCard.AssociatedAccount.GetBalance():F2} " + (isUaLanguage ? "грн" : "UAH");
            dgTransactions.ItemsSource = null;
            dgTransactions.ItemsSource = activeCard.AssociatedAccount.GetHistory();

            dgTransactions.Columns[0].Header = isUaLanguage ? "Дата та час" : "Date & Time";
            dgTransactions.Columns[1].Header = isUaLanguage ? "Тип операції" : "Operation Type";
            dgTransactions.Columns[2].Header = isUaLanguage ? "Сума" : "Amount";

            FileDatabase.SaveTransactions(activeCard.CardNumber, activeCard.AssociatedAccount.GetHistory());
        }

        private void ApplyTheme(bool isDark)
        {
            this.Resources["BgBrush"] = new SolidColorBrush(isDark ? (Color)ColorConverter.ConvertFromString("#121212") : (Color)ColorConverter.ConvertFromString("#F0F0F0"));
            this.Resources["PanelBgBrush"] = new SolidColorBrush(isDark ? (Color)ColorConverter.ConvertFromString("#1F1F1F") : (Color)ColorConverter.ConvertFromString("#FFFFFF"));
            this.Resources["TextBrush"] = new SolidColorBrush(isDark ? Colors.White : Colors.Black);
            this.Resources["MutedTextBrush"] = new SolidColorBrush(isDark ? (Color)ColorConverter.ConvertFromString("#B3B3B3") : (Color)ColorConverter.ConvertFromString("#666666"));
            this.Resources["BorderBrush"] = new SolidColorBrush(isDark ? (Color)ColorConverter.ConvertFromString("#333333") : (Color)ColorConverter.ConvertFromString("#CCCCCC"));
        }

        private void ApplyLanguage()
        {
            menuBtnMain.Content = isUaLanguage ? "Головна сторінка" : "Home Screen";
            menuBtnSettings.Content = isUaLanguage ? "Налаштування" : "Settings";
            menuBtnAbout.Content = isUaLanguage ? "Про застосунок" : "About";
            menuBtnExit.Content = isUaLanguage ? "Вихід" : "Exit";

            lblAppTitle.Text = isUaLanguage ? "Симулятор Банкомата" : "ATM Simulator";
            txtAuthTitle.Text = isUaLanguage ? "Вхід до системи ATM" : "ATM Login";
            lblCard.Text = isUaLanguage ? "Номер картки:" : "Card Number:";
            lblPin.Text = isUaLanguage ? "PIN-код:" : "PIN Code:";
            btnLogin.Content = isUaLanguage ? "Увійти" : "Login";

            txtMainTitle.Text = isUaLanguage ? "Виконання операцій" : "Operations";
            lblAmount.Text = isUaLanguage ? "Сума (грн):" : "Amount (UAH):";
            btnWithdraw.Content = isUaLanguage ? "Зняти" : "Withdraw";
            btnDeposit.Content = isUaLanguage ? "Поповнити" : "Deposit";
            btnLogout.Content = isUaLanguage ? "Завершити сеанс" : "Logout";
            lblBalanceTitle.Text = isUaLanguage ? "Доступний баланс" : "Available Balance";
            lblHistoryTitle.Text = isUaLanguage ? "Історія транзакцій" : "Transaction History";

            txtSettingsTitle.Text = isUaLanguage ? "Налаштування застосунку" : "App Settings";
            lblTheme.Text = isUaLanguage ? "Тема:" : "Theme:";
            lblLang.Text = isUaLanguage ? "Мова:" : "Language:";
            lblOldPin.Text = isUaLanguage ? "Поточний PIN-код:" : "Current PIN:";
            lblNewPin.Text = isUaLanguage ? "Новий PIN-код:" : "New PIN:";
            btnSaveSettings.Content = isUaLanguage ? "Зберегти зміни" : "Save Changes";
            btnBackToMain.Content = isUaLanguage ? "Назад" : "Back";

            txtAboutTitle.Text = isUaLanguage ? "Про програмний комплекс" : "About the Software";
            txtAboutDesc1.Text = isUaLanguage ? "Назва проекту: Симулятор роботи банкомата (ATM)" : "Project: ATM Simulator";
            txtAboutDesc3.Text = isUaLanguage ? "Розробник: Голтвянський В. Ю." : "Developer: V. Y. Holtvianskyi";
            txtAboutDesc4.Text = isUaLanguage ? "Академічна група: КС-24" : "Group: KS-24";
            txtAboutDesc5.Text = isUaLanguage ? "Навчальний заклад: Черкаський національний університет імені Богдана Хмельницького" : "University: Cherkasy National University";
            btnAboutOk.Content = isUaLanguage ? "Зрозуміло" : "Understood";

            if (userIsAuthenticated) UpdateDashboardUI(); 
        }
    }
}