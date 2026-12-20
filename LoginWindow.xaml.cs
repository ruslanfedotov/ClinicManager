using System.Windows;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        LoginBox.Focus();
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new RegisterDialog { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            LoginBox.Text = dialog.CreatedLogin;
            PasswordBox.Clear();
            PasswordBox.Focus();
            Msg.Info("Учётная запись создана. Введите пароль и нажмите «Войти».", "Регистрация завершена");
        }
    }

    private void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        string login = LoginBox.Text.Trim();
        string password = PasswordBox.Password;

        if (login.Length == 0 || password.Length == 0)
        {
            Msg.Warning("Введите логин и пароль, затем нажмите «Войти».", "Не все поля заполнены");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            var user = db.Users.Include(u => u.Role)
                .FirstOrDefault(u => u.Login == login && u.IsActive);

            if (user == null || !PasswordHelper.Verify(password, user.PasswordHash))
            {
                Msg.Error("Неверный логин или пароль. Проверьте раскладку клавиатуры и регистр символов и повторите ввод.",
                          "Ошибка входа");
                PasswordBox.Clear();
                PasswordBox.Focus();
                return;
            }

            // Для врача запоминаем его карточку, чтобы показывать только его записи
            int? doctorId = db.Doctors.Where(d => d.UserId == user.UserId).Select(d => (int?)d.DoctorId).FirstOrDefault();
            Session.Start(user, doctorId);

            var main = new MainWindow();
            Application.Current.MainWindow = main;
            main.Show();
            Close();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "подключиться к базе данных");
        }
    }
}
