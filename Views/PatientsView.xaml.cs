using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

public partial class PatientsView : UserControl
{
    private List<Patient> allPatients = new List<Patient>();

    public PatientsView()
    {
        InitializeComponent();
        ButtonPanel.Visibility = Session.CanManagePatients ? Visibility.Visible : Visibility.Collapsed;
        LoadData();
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            allPatients = db.Patients.AsNoTracking().OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToList();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить список пациентов");
        }
    }

    /// <summary>Поиск работает в реальном времени по нескольким полям сразу.</summary>
    private void ApplyFilter()
    {
        string[] words = SearchBox.Text.Trim().ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<Patient> result = allPatients;
        foreach (string word in words)
        {
            string w = word;
            result = result.Where(p =>
                (p.FullName + " " + p.Phone + " " + p.PolicyNumber + " " + p.Address + " " + p.Email)
                    .ToLower().Contains(w));
        }
        var list = result.ToList();
        PatientsGrid.ItemsSource = list;
        CountText.Text = $"Показано пациентов: {list.Count} из {allPatients.Count}";
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded || allPatients.Count > 0) ApplyFilter();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PatientDialog(null) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void EditButton_Click(object sender, RoutedEventArgs e) => EditSelected();

    private void PatientsGrid_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (Session.CanManagePatients) EditSelected();
    }

    private void EditSelected()
    {
        if (PatientsGrid.SelectedItem is not Patient patient)
        {
            Msg.Info("Выберите пациента в таблице.", "Пациент не выбран");
            return;
        }
        var dialog = new PatientDialog(patient.PatientId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (PatientsGrid.SelectedItem is not Patient patient)
        {
            Msg.Info("Выберите пациента в таблице.", "Пациент не выбран");
            return;
        }
        try
        {
            using var db = new AppDbContext();
            if (db.Appointments.Any(a => a.PatientId == patient.PatientId))
            {
                Msg.Warning("У пациента есть записи на приём и медицинская история, поэтому удалить его нельзя.",
                            "Удаление невозможно");
                return;
            }
            if (!Msg.Confirm($"Удалить пациента «{patient.FullName}»? Операция необратима.", "Удаление пациента")) return;

            var entity = db.Patients.Find(patient.PatientId);
            if (entity != null)
            {
                db.Patients.Remove(entity);
                db.SaveChanges();
            }
            LoadData();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "удалить пациента");
        }
    }
}
