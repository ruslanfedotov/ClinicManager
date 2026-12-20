using System.Windows;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

public class PatientHistoryRow
{
    public DateTime Date { get; set; }
    public string Doctor { get; set; }
    public string Service { get; set; }
    public string Status { get; set; }
    public string Diagnosis { get; set; }
}

public class PrescriptionRow
{
    public DateTime Date { get; set; }
    public string Medication { get; set; }
    public string Dosage { get; set; }
    public int Days { get; set; }
    public string Doctor { get; set; }
}

/// <summary>Карта пациента: персональные данные, история приёмов и назначения.</summary>
public partial class PatientCardWindow : Window
{
    private readonly int patientId;

    public PatientCardWindow(int patientId)
    {
        InitializeComponent();
        this.patientId = patientId;
        EditButton.Visibility = Session.CanManagePatients ? Visibility.Visible : Visibility.Collapsed;
        LoadData();
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            var p = db.Patients.AsNoTracking().FirstOrDefault(x => x.PatientId == patientId);
            if (p == null)
            {
                Msg.Error("Карта пациента не найдена. Возможно, пациент был удалён.");
                return;
            }

            Title = "Карта пациента — " + p.FullName;
            NameText.Text = p.FullName;
            BirthText.Text = $"Дата рождения: {p.BirthDate:dd.MM.yyyy} ({p.Age} лет), пол: {p.Gender}";
            PhoneText.Text = "Телефон: " + p.Phone;
            EmailText.Text = "Почта: " + (string.IsNullOrWhiteSpace(p.Email) ? "не указана" : p.Email);
            PolicyText.Text = "Полис ОМС: " + (string.IsNullOrWhiteSpace(p.PolicyNumber) ? "не указан" : p.PolicyNumber);
            AddressText.Text = "Адрес: " + (string.IsNullOrWhiteSpace(p.Address) ? "не указан" : p.Address);
            RegText.Text = $"В клинике с {p.RegistrationDate:dd.MM.yyyy}";

            var appointments = db.Appointments
                .Include(a => a.Doctor).Include(a => a.Service).Include(a => a.Status)
                .AsNoTracking().Where(a => a.PatientId == patientId)
                .OrderByDescending(a => a.AppointmentDateTime).ToList();
            var appointmentIds = appointments.Select(a => a.AppointmentId).ToList();
            var records = db.MedicalRecords.AsNoTracking().Where(r => appointmentIds.Contains(r.AppointmentId)).ToList();
            var diagnoses = db.Diagnoses.AsNoTracking().ToDictionary(d => d.DiagnosisId);
            var medications = db.Medications.AsNoTracking().ToDictionary(m => m.MedicationId);
            var recordIds = records.Select(r => r.MedicalRecordId).ToList();
            var prescriptions = db.Prescriptions.AsNoTracking().Where(x => recordIds.Contains(x.MedicalRecordId)).ToList();

            HistoryGrid.ItemsSource = appointments.Select(a =>
            {
                var record = records.FirstOrDefault(r => r.AppointmentId == a.AppointmentId);
                return new PatientHistoryRow
                {
                    Date = a.AppointmentDateTime,
                    Doctor = a.Doctor.FullName,
                    Service = a.Service.ServiceName,
                    Status = a.Status.StatusName,
                    Diagnosis = record == null ? "—" : diagnoses[record.DiagnosisId].Display
                };
            }).ToList();
            int done = appointments.Count(a => a.AppointmentStatusId == 3);
            HistoryTitle.Text = $"История приёмов (всего записей: {appointments.Count}, завершённых: {done})";

            PrescriptionsGrid.ItemsSource = prescriptions.Select(pr =>
            {
                var record = records.First(r => r.MedicalRecordId == pr.MedicalRecordId);
                var appointment = appointments.First(a => a.AppointmentId == record.AppointmentId);
                return new PrescriptionRow
                {
                    Date = appointment.AppointmentDateTime,
                    Medication = medications[pr.MedicationId].Display,
                    Dosage = pr.Dosage,
                    Days = pr.DurationDays,
                    Doctor = appointment.Doctor.FullName
                };
            }).OrderByDescending(r => r.Date).ToList();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить карту пациента");
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PatientDialog(patientId) { Owner = this };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
