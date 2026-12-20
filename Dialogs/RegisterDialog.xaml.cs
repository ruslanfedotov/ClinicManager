using System.Windows;
using ClinicManager.Data;
using ClinicManager.Helpers;

namespace ClinicManager.Dialogs;

/// <summary>Самостоятельная регистрация нового сотрудника (роль «Регистратор») на экране входа.</summary>
public partial class RegisterDialog : Window
{
    /// <summary>Логин созданной учётной записи (после успешной регистрации).</summary>
    public string CreatedLogin { get; private set; }

    public RegisterDialog()
    {
        InitializeComponent();
        FullNameBox.Focus();
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        string fullName = FullNameBox.Text.Trim();
        string login = LoginBox.Text.Trim();

        if (fullName.Length == 0) { Msg.Warning("Укажите ФИО."); return; }
        string err = UserValidation.CheckLogin(login) ?? UserValidation.CheckPassword(PasswordBox.Password, Password2Box.Password);
        if (err != null) { Msg.Warning(err); return; }

        try
        {
            using var db = new AppDbContext();
            if (db.Users.Any(u => u.Login == login))
            {
                Msg.Warning("Пользователь с таким логином уже существует. Выберите другой логин.", "Логин занят");
                return;
            }
            var role = db.Roles.FirstOrDefault(r => r.RoleName == Session.RegistrarRole);
            if (role == null)
            {
                Msg.Error("В базе данных не найдена роль «Регистратор». Обратитесь к администратору.");
                return;
            }
            db.Users.Add(new User
            {
                FullName = fullName,
                Login = login,
                RoleId = role.RoleId,
                IsActive = true,
                PasswordHash = PasswordHelper.Hash(PasswordBox.Password)
            });
            db.SaveChanges();
            CreatedLogin = login;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "зарегистрировать пользователя");
        }
    }
}
