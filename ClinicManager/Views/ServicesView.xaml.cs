using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

public partial class ServicesView : UserControl
{
    private List<Service> allServices = new List<Service>();

    public ServicesView()
    {
        InitializeComponent();
        ButtonPanel.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        LoadData();
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            allServices = db.Services.Include(s => s.ServiceCategory).Include(s => s.Specialty)
                .AsNoTracking().OrderBy(s => s.ServiceCategoryId).ThenBy(s => s.ServiceName).ToList();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить прейскурант");
        }
    }

    private void ApplyFilter()
    {
        string text = SearchBox.Text.Trim().ToLower();
        ServicesGrid.ItemsSource = allServices.Where(s =>
            text.Length == 0 ||
            (s.ServiceName + " " + s.ServiceCategory.CategoryName + " " + s.SpecialtyText).ToLower().Contains(text)).ToList();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ServiceDialog(null) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void ServicesGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Session.IsAdmin) EditSelected();
    }

    private void EditSelected()
    {
        if (ServicesGrid.SelectedItem is not Service service)
        {
            Msg.Info("Выберите услугу в таблице.", "Услуга не выбрана");
            return;
        }
        var dialog = new ServiceDialog(service.ServiceId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
