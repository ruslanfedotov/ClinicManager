using System.Data;
using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

public partial class AppointmentDialog : Window
{
    private List<Service> allServices = new List<Service>();

    public AppointmentDialog()
    {
        InitializeComponent();
        DateBox.DisplayDateStart = DateTime.Today;
        DateBox.SelectedDate = DateTime.Today;
        LoadLookups();
    }

    private void LoadLookups()
    {
        try
        {
            using var db = new AppDbContext();
            object selectedPatient = PatientBox.SelectedItem;
            PatientBox.ItemsSource = db.Patients.AsNoTracking().OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToList();
            DoctorBox.ItemsSource = db.Doctors.Include(d => d.Specialty).AsNoTracking()
                .Where(d => d.IsActive).OrderBy(d => d.LastName).ToList();
            allServices = db.Services.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.ServiceName).ToList();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить справочники");
        }
    }

    private void NewPatientButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new PatientDialog(null) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            LoadLookups();
            // Новый пациент добавляется последним по дате регистрации — выбираем его
            var patients = (List<Patient>)PatientBox.ItemsSource;
            PatientBox.SelectedItem = patients.OrderByDescending(p => p.PatientId).FirstOrDefault();
        }
    }

    // При смене врача показываем только услуги его специальности и общие услуги
    private void DoctorBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var doctor = DoctorBox.SelectedItem as Doctor;
        ServiceBox.ItemsSource = doctor == null
            ? new List<Service>()
            : allServices.Where(s => s.SpecialtyId == null || s.SpecialtyId == doctor.SpecialtyId).ToList();
        RefreshTimes();
    }

    private void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e) => RefreshTimes();

    /// <summary>Формирует список свободных получасовых слотов по расписанию врача.</summary>
    private void RefreshTimes()
    {
        if (TimeBox == null || TimeHint == null) return;
        TimeBox.ItemsSource = null;
        TimeHint.Text = "";
        var doctor = DoctorBox.SelectedItem as Doctor;
        DateTime? date = DateBox.SelectedDate;
        if (doctor == null || date == null) return;

        try
        {
            using var db = new AppDbContext();
            // Понедельник = 1 … воскресенье = 7
            byte weekDay = (byte)(((int)date.Value.DayOfWeek + 6) % 7 + 1);
            var schedule = db.DoctorSchedules.FirstOrDefault(s => s.DoctorId == doctor.DoctorId && s.WeekDay == weekDay);
            if (schedule == null)
            {
                TimeHint.Text = "Врач не принимает в выбранный день. Выберите другую дату.";
                return;
            }

            DateTime day = date.Value.Date;
            DateTime nextDay = day.AddDays(1);
            var busy = db.Appointments
                .Where(a => a.DoctorId == doctor.DoctorId && a.AppointmentStatusId != 4 &&
                            a.AppointmentDateTime >= day && a.AppointmentDateTime < nextDay)
                .Select(a => a.AppointmentDateTime).ToList();

            var times = new List<string>();
            for (TimeSpan t = schedule.StartTime; t + TimeSpan.FromMinutes(30) <= schedule.EndTime; t += TimeSpan.FromMinutes(30))
            {
                DateTime slot = day + t;
                if (slot < DateTime.Now || busy.Contains(slot)) continue;
                times.Add(t.ToString(@"hh\:mm"));
            }
            TimeBox.ItemsSource = times;
            TimeHint.Text = times.Count == 0
                ? "На эту дату свободного времени нет. Выберите другую дату."
                : $"Приём: {schedule.StartTime:hh\\:mm}–{schedule.EndTime:hh\\:mm}, свободно слотов: {times.Count}.";
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "получить расписание врача");
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (PatientBox.SelectedItem is not Patient patient)
        {
            Msg.Warning("Выберите пациента из списка. Если его нет, нажмите «+ Новый» и зарегистрируйте пациента.");
            return;
        }
        if (DoctorBox.SelectedItem is not Doctor doctor)
        {
            Msg.Warning("Выберите врача.");
            return;
        }
        if (ServiceBox.SelectedItem is not Service service)
        {
            Msg.Warning("Выберите услугу.");
            return;
        }
        if (DateBox.SelectedDate == null || TimeBox.SelectedItem == null)
        {
            Msg.Warning("Выберите дату и свободное время приёма.");
            return;
        }

        TimeSpan time = TimeSpan.Parse(TimeBox.SelectedItem.ToString());
        DateTime when = DateBox.SelectedDate.Value.Date + time;
        string comment = string.IsNullOrWhiteSpace(CommentBox.Text) ? null : CommentBox.Text.Trim();

        try
        {
            using var db = new AppDbContext();
            var newId = new SqlParameter("@NewAppointmentId", SqlDbType.Int) { Direction = ParameterDirection.Output };
            // Все бизнес-правила (расписание, занятость слота) проверяет хранимая процедура
            db.Database.ExecuteSqlRaw(
                "EXEC sp_CreateAppointment @PatientId, @DoctorId, @ServiceId, @AppointmentDateTime, @PatientComment, @NewAppointmentId OUTPUT",
                new SqlParameter("@PatientId", SqlDbType.Int) { Value = patient.PatientId },
                new SqlParameter("@DoctorId", SqlDbType.Int) { Value = doctor.DoctorId },
                new SqlParameter("@ServiceId", SqlDbType.Int) { Value = service.ServiceId },
                new SqlParameter("@AppointmentDateTime", SqlDbType.DateTime2) { Value = when },
                new SqlParameter("@PatientComment", SqlDbType.NVarChar, 300) { Value = (object)comment ?? DBNull.Value },
                newId);

            Msg.Info("Пациент записан на приём.", "Запись создана");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "создать запись");
            RefreshTimes();
        }
    }
}
