using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

public partial class DoctorsView : UserControl
{
    private List<Doctor> allDoctors = new List<Doctor>();
    private bool ready;

    public DoctorsView()
    {
        InitializeComponent();
        ButtonPanel.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        LoadData();
        ready = true;
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            allDoctors = db.Doctors.Include(d => d.Specialty).Include(d => d.Cabinet)
                .AsNoTracking().OrderBy(d => d.LastName).ToList();

            int selectedId = (SpecialtyBox.SelectedItem as Specialty)?.SpecialtyId ?? 0;
            var specialties = new List<Specialty> { new Specialty { SpecialtyId = 0, SpecialtyName = "Все специальности" } };
            specialties.AddRange(db.Specialties.AsNoTracking().OrderBy(s => s.SpecialtyName));
            bool old = ready; ready = false;
            SpecialtyBox.ItemsSource = specialties;
            SpecialtyBox.SelectedItem = specialties.FirstOrDefault(s => s.SpecialtyId == selectedId) ?? specialties[0];
            ready = old;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить список врачей");
        }
    }

    private void ApplyFilter()
    {
        int specId = (SpecialtyBox.SelectedItem as Specialty)?.SpecialtyId ?? 0;
        DoctorsGrid.ItemsSource = allDoctors.Where(d => specId == 0 || d.SpecialtyId == specId).ToList();
    }

    private void SpecialtyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ready) ApplyFilter();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new DoctorDialog(null) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void DoctorsGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Session.IsAdmin) EditSelected();
    }

    private void EditSelected()
    {
        if (DoctorsGrid.SelectedItem is not Doctor doctor)
        {
            Msg.Info("Выберите врача в таблице.", "Врач не выбран");
            return;
        }
        var dialog = new DoctorDialog(doctor.DoctorId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
