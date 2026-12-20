using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

/// <summary>Строка таблицы пользователей.</summary>
public class UserRow
{
    public int UserId { get; set; }
    public string FullName { get; set; }
    public string Login { get; set; }
    public string RoleName { get; set; }
    public string DoctorName { get; set; }
    public bool IsActive { get; set; }
    public string StatusText => IsActive ? "Активен" : "Заблокирован";
}

public partial class UsersView : UserControl
{
    private readonly ObservableCollection<UserRow> rows = new ObservableCollection<UserRow>();
    private readonly ICollectionView view;
    private bool ready;

    public UsersView()
    {
        InitializeComponent();
        view = CollectionViewSource.GetDefaultView(rows);
        view.Filter = Match;
        UsersGrid.ItemsSource = view;
        LoadData();
        ready = true;
        UpdateCount();
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            var users = db.Users.Include(u => u.Role).AsNoTracking().OrderBy(u => u.FullName).ToList();
            var doctors = db.Doctors.AsNoTracking().Where(d => d.UserId != null).ToList()
                .ToDictionary(d => d.UserId.Value);

            rows.Clear();
            foreach (var u in users)
            {
                rows.Add(new UserRow
                {
                    UserId = u.UserId,
                    FullName = u.FullName,
                    Login = u.Login,
                    RoleName = u.Role?.RoleName,
                    DoctorName = doctors.TryGetValue(u.UserId, out var d) ? d.FullName : "",
                    IsActive = u.IsActive
                });
            }

            int selectedRole = (RoleBox.SelectedItem as Role)?.RoleId ?? 0;
            var roles = new List<Role> { new Role { RoleId = 0, RoleName = "Все роли" } };
            roles.AddRange(db.Roles.AsNoTracking().OrderBy(r => r.RoleId));
            bool old = ready; ready = false;
            RoleBox.ItemsSource = roles;
            RoleBox.SelectedItem = roles.FirstOrDefault(r => r.RoleId == selectedRole) ?? roles[0];
            ready = old;
            view.Refresh();
            UpdateCount();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить список пользователей");
        }
    }

    private bool Match(object o)
    {
        var r = (UserRow)o;
        string role = (RoleBox.SelectedItem as Role)?.RoleName;
        if (!string.IsNullOrEmpty(role) && role != "Все роли" && r.RoleName != role) return false;

        int status = StatusBox.SelectedIndex;
        if (status == 1 && !r.IsActive) return false;
        if (status == 2 && r.IsActive) return false;

        string text = SearchBox.Text.Trim().ToLower();
        if (text.Length == 0) return true;
        return ((r.FullName ?? "") + " " + (r.Login ?? "") + " " + (r.RoleName ?? "") + " " + (r.DoctorName ?? ""))
            .ToLower().Contains(text);
    }

    private void UpdateCount()
    {
        int shown = view.Cast<object>().Count();
        CountText.Text = $"Показано пользователей: {shown} из {rows.Count}. Сортировка — щелчком по заголовку столбца. " +
                         "Двойной щелчок по строке открывает редактирование (логин, пароль, роль, блокировка).";
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!ready) return;
        view.Refresh();
        UpdateCount();
    }

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ready) return;
        view.Refresh();
        UpdateCount();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UserDialog(null) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void UsersGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject node && FindCell(node) != null) EditSelected();
    }

    private static DataGridCell FindCell(DependencyObject node)
    {
        while (node != null && node is not DataGridCell)
            node = System.Windows.Media.VisualTreeHelper.GetParent(node);
        return node as DataGridCell;
    }

    private void EditSelected()
    {
        if (UsersGrid.SelectedItem is not UserRow row)
        {
            Msg.Info("Выберите пользователя в таблице.", "Пользователь не выбран");
            return;
        }
        var dialog = new UserDialog(row.UserId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
