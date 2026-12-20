using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

/// <summary>Добавление и редактирование пользователя (логин, пароль, роль, блокировка).</summary>
public partial class UserDialog : Window
{
    private readonly int? userId;

    public UserDialog(int? id)
    {
        InitializeComponent();
        userId = id;
        Title = id == null ? "Новый пользователь" : "Редактирование пользователя";
        PasswordLabel.Text = id == null
            ? $"Пароль * (не менее {UserValidation.MinPasswordLength} символов)"
            : "Новый пароль (оставьте пустым, чтобы не менять)";
        try
        {
            using var db = new AppDbContext();
            RoleBox.ItemsSource = db.Roles.OrderBy(r => r.RoleId).ToList();
            // Свободные карточки врачей и карточка этого пользователя
            DoctorBox.ItemsSource = db.Doctors.Include(d => d.Specialty)
                .Where(d => d.UserId == null || d.UserId == id)
                .OrderBy(d => d.LastName).ToList();

            if (id != null)
            {
                var u = db.Users.Find(id.Value);
                if (u != null)
                {
                    FullNameBox.Text = u.FullName;
                    LoginBox.Text = u.Login;
                    ActiveBox.IsChecked = u.IsActive;
                    foreach (Role r in RoleBox.Items) if (r.RoleId == u.RoleId) RoleBox.SelectedItem = r;
                    foreach (Doctor d in DoctorBox.Items) if (d.UserId == u.UserId) DoctorBox.SelectedItem = d;
                }
            }
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить данные пользователя");
        }
    }

    private void RoleBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        bool isDoctor = (RoleBox.SelectedItem as Role)?.RoleName == Session.DoctorRole;
        DoctorPanel.Visibility = isDoctor ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string fullName = FullNameBox.Text.Trim();
        string login = LoginBox.Text.Trim();
        string password = PasswordBox.Password;
        var role = RoleBox.SelectedItem as Role;
        bool active = ActiveBox.IsChecked == true;

        if (fullName.Length == 0) { Msg.Warning("Укажите ФИО пользователя."); return; }
        string err = UserValidation.CheckLogin(login);
        if (err != null) { Msg.Warning(err); return; }
        if (role == null) { Msg.Warning("Выберите роль пользователя."); return; }
        bool isDoctorRole = role.RoleName == Session.DoctorRole;
        if (isDoctorRole && DoctorBox.SelectedItem is not Doctor) { Msg.Warning("Для роли «Врач» выберите карточку врача."); return; }

        if (userId == null || password.Length > 0)
        {
            err = UserValidation.CheckPassword(password, Password2Box.Password);
            if (err != null) { Msg.Warning(err); return; }
        }

        try
        {
            using var db = new AppDbContext();

            if (db.Users.Any(u => u.Login == login && u.UserId != (userId ?? 0)))
            {
                Msg.Warning("Пользователь с таким логином уже существует. Выберите другой логин.", "Логин занят");
                return;
            }

            User user = null;
            if (userId != null)
            {
                user = db.Users.Find(userId.Value);
                if (user == null) { Msg.Error("Пользователь не найден. Возможно, запись была удалена."); return; }

                // Защита от потери доступа: нельзя остаться без активного администратора
                int adminRoleId = db.Roles.Where(r => r.RoleName == Session.AdminRole).Select(r => r.RoleId).FirstOrDefault();
                bool wasActiveAdmin = user.RoleId == adminRoleId && user.IsActive;
                bool staysActiveAdmin = role.RoleId == adminRoleId && active;
                if (wasActiveAdmin && !staysActiveAdmin)
                {
                    if (user.UserId == Session.CurrentUser?.UserId)
                    {
                        Msg.Warning("Нельзя заблокировать себя или лишить себя прав администратора.", "Операция невозможна");
                        return;
                    }
                    if (!db.Users.Any(u => u.UserId != user.UserId && u.IsActive && u.RoleId == adminRoleId))
                    {
                        Msg.Warning("В системе должен остаться хотя бы один активный администратор.", "Операция невозможна");
                        return;
                    }
                }
            }

            using var tx = db.Database.BeginTransaction();
            if (user == null)
            {
                user = new User();
                db.Users.Add(user);
            }
            user.FullName = fullName;
            user.Login = login;
            user.RoleId = role.RoleId;
            user.IsActive = active;
            if (password.Length > 0) user.PasswordHash = PasswordHelper.Hash(password);
            db.SaveChanges();

            // Привязка карточки врача: у роли «Врач» — выбранная карточка, у остальных ролей привязки нет
            int? chosenDoctorId = isDoctorRole ? (DoctorBox.SelectedItem as Doctor)?.DoctorId : null;
            foreach (var linked in db.Doctors.Where(x => x.UserId == user.UserId).ToList())
                if (linked.DoctorId != chosenDoctorId) linked.UserId = null;
            db.SaveChanges();
            if (chosenDoctorId != null)
            {
                var doctor = db.Doctors.Find(chosenDoctorId.Value);
                doctor.UserId = user.UserId;
                db.SaveChanges();
            }
            tx.Commit();

            // Если администратор изменил собственные данные — обновляем текущую сессию
            if (Session.CurrentUser != null && Session.CurrentUser.UserId == user.UserId)
            {
                Session.CurrentUser.FullName = fullName;
                Session.CurrentUser.Login = login;
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить пользователя");
        }
    }
}
