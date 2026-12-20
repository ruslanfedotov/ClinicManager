using System.Windows;
using System.Windows.Controls;
using ClinicManager.Helpers;
using ClinicManager.Views;

namespace ClinicManager;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        UserText.Text = Session.CurrentUser.FullName;
        RoleText.Text = Session.RoleName;
        BuildTabs();
    }

    /// <summary>Состав вкладок зависит от роли пользователя.</summary>
    private void BuildTabs()
    {
        AddTab("Расписание", new ScheduleView());
        AddTab("Список записей", new AppointmentsView());
        AddTab("Пациенты", new PatientsView());
        if (!Session.IsDoctor)
        {
            AddTab("Врачи", new DoctorsView());
            AddTab("Услуги", new ServicesView());
        }
        if (Session.IsAdmin)
        {
            AddTab("Отчёты", new ReportsView());
            AddTab("Пользователи", new UsersView());
        }
    }

    private void AddTab(string header, UserControl content)
    {
        MainTabs.Items.Add(new TabItem { Header = header, Content = content, FontSize = 14, Padding = new Thickness(12, 6, 12, 6) });
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        if (!Msg.Confirm("Выйти из системы и вернуться к окну входа?", "Выход")) return;
        Session.End();
        var login = new LoginWindow();
        Application.Current.MainWindow = login;
        login.Show();
        Close();
    }
}
