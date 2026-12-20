using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

public partial class MedicalRecordDialog : Window
{
    private readonly int appointmentId;
    private decimal servicePrice;

    public MedicalRecordDialog(int appointmentId)
    {
        InitializeComponent();
        this.appointmentId = appointmentId;
        try
        {
            using var db = new AppDbContext();
            var a = db.Appointments.Include(x => x.Patient).Include(x => x.Doctor).Include(x => x.Service)
                .AsNoTracking().First(x => x.AppointmentId == appointmentId);
            servicePrice = a.Service.Price;
            HeaderText.Text = $"Пациент: {a.Patient.FullName}, {a.Patient.Age} лет\n" +
                              $"Врач: {a.Doctor.FullName}\n" +
                              $"Услуга: {a.Service.ServiceName} ({a.Service.Price:N2} ₽)\n" +
                              $"Приём: {a.AppointmentDateTime:dd.MM.yyyy HH:mm}";

            DiagnosisBox.ItemsSource = db.Diagnoses.AsNoTracking().OrderBy(d => d.IcdCode).ToList();
            var meds = new List<Medication> { new Medication { MedicationId = 0, MedicationName = "— без назначения —", ReleaseForm = "" } };
            meds.AddRange(db.Medications.AsNoTracking().OrderBy(m => m.MedicationName));
            MedicationBox.ItemsSource = meds;
            MedicationBox.SelectedIndex = 0;
            MethodBox.ItemsSource = db.PaymentMethods.AsNoTracking().ToList();
            MethodBox.SelectedIndex = 0;
            AmountBox.Text = servicePrice.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"));
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить данные приёма");
        }
    }

    private void Decimal_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = (TextBox)sender;
        string text = box.Text.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, e.Text);
        e.Handled = !Regex.IsMatch(text, @"^\d{0,8}([.,]\d{0,2})?$");
    }

    private void Integer_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = (TextBox)sender;
        string text = box.Text.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, e.Text);
        e.Handled = !Regex.IsMatch(text, @"^\d{0,3}$");
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (ComplaintsBox.Text.Trim().Length == 0)
        {
            Msg.Warning("Опишите жалобы пациента.");
            return;
        }
        if (DiagnosisBox.SelectedItem is not Diagnosis diagnosis)
        {
            Msg.Warning("Выберите диагноз из справочника МКБ-10.");
            return;
        }
        if (TreatmentBox.Text.Trim().Length == 0)
        {
            Msg.Warning("Укажите назначенное лечение.");
            return;
        }

        var medication = MedicationBox.SelectedItem as Medication;
        bool hasPrescription = medication != null && medication.MedicationId != 0;
        int days = 0;
        if (hasPrescription)
        {
            if (DosageBox.Text.Trim().Length == 0)
            {
                Msg.Warning("Для назначенного препарата укажите дозировку и схему приёма.");
                return;
            }
            if (!int.TryParse(DaysBox.Text, out days) || days <= 0)
            {
                Msg.Warning("Длительность курса должна быть целым числом дней больше нуля.");
                return;
            }
        }

        decimal amount = 0;
        if (PayBox.IsChecked == true)
        {
            if (!decimal.TryParse(AmountBox.Text.Trim().Replace('.', ','), NumberStyles.AllowDecimalPoint,
                                  CultureInfo.GetCultureInfo("ru-RU"), out amount) || amount <= 0)
            {
                Msg.Warning("Сумма оплаты должна быть больше нуля. Если оплата не принимается, снимите галочку.");
                return;
            }
            if (MethodBox.SelectedItem == null)
            {
                Msg.Warning("Выберите способ оплаты.");
                return;
            }
        }

        try
        {
            using var db = new AppDbContext();
            using var transaction = db.Database.BeginTransaction();

            var record = new MedicalRecord
            {
                AppointmentId = appointmentId,
                DiagnosisId = diagnosis.DiagnosisId,
                Complaints = ComplaintsBox.Text.Trim(),
                Examination = string.IsNullOrWhiteSpace(ExaminationBox.Text) ? null : ExaminationBox.Text.Trim(),
                Treatment = TreatmentBox.Text.Trim(),
                Recommendations = string.IsNullOrWhiteSpace(RecommendationsBox.Text) ? null : RecommendationsBox.Text.Trim(),
                CreatedAt = DateTime.Now
            };
            db.MedicalRecords.Add(record);
            db.SaveChanges();   // триггер БД переведёт запись в статус «Завершён»

            if (hasPrescription)
            {
                db.Prescriptions.Add(new Prescription
                {
                    MedicalRecordId = record.MedicalRecordId,
                    MedicationId = medication.MedicationId,
                    Dosage = DosageBox.Text.Trim(),
                    DurationDays = days
                });
            }
            if (PayBox.IsChecked == true)
            {
                db.Payments.Add(new Payment
                {
                    AppointmentId = appointmentId,
                    PaymentMethodId = ((PaymentMethod)MethodBox.SelectedItem).PaymentMethodId,
                    Amount = amount,
                    PaymentDate = DateTime.Now
                });
            }
            db.SaveChanges();
            transaction.Commit();

            Msg.Info("Медицинская запись сохранена, приём завершён.", "Готово");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить медицинскую запись");
        }
    }
}
