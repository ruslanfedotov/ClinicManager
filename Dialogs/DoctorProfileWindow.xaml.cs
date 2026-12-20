using System.Windows;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

public class ScheduleRow
{
    public string Day { get; set; }
    public string Hours { get; set; }
}

public class UpcomingRow
{
    public DateTime Date { get; set; }
    public string Patient { get; set; }
    public string Service { get; set; }
    public string Status { get; set; }
}

/// <summary>Анкета врача: данные, расписание и ближайшие записи.</summary>
public partial class DoctorProfileWindow : Window
{
    private static readonly string[] DayNames =
        { "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота", "Воскресенье" };

    private readonly int doctorId;

    public DoctorProfileWindow(int doctorId)
    {
        InitializeComponent();
        this.doctorId = doctorId;
        EditButton.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        LoadData();
    }

    private void LoadData()
    {
        try
        {
            using var db = new AppDbContext();
            var d = db.Doctors.Include(x => x.Specialty).Include(x => x.Cabinet)
                .AsNoTracking().FirstOrDefault(x => x.DoctorId == doctorId);
            if (d == null)
            {
                Msg.Error("Анкета врача не найдена. Возможно, запись была удалена.");
                return;
            }

            Title = "Анкета врача — " + d.FullName;
            NameText.Text = d.FullName;
            SpecialtyText.Text = d.Specialty.SpecialtyName;
            CabinetText.Text = $"Кабинет: {d.Cabinet.CabinetNumber} ({d.Cabinet.Floor} этаж)";
            PhoneText.Text = "Телефон: " + d.Phone;
            StatusText.Text = "Статус: " + d.StatusText;
            HireText.Text = "Принят на работу: " + d.HireDate.ToString("dd.MM.yyyy");
            int years = DateTime.Today.Year - d.HireDate.Year;
            if (d.HireDate.Date > DateTime.Today.AddYears(-years)) years--;
            ExperienceText.Text = $"Стаж в клинике: {years} лет";
            DoneText.Text = "Завершённых приёмов: " + db.Appointments.Count(a => a.DoctorId == doctorId && a.AppointmentStatusId == 3);

            ScheduleGrid.ItemsSource = db.DoctorSchedules.AsNoTracking()
                .Where(s => s.DoctorId == doctorId).OrderBy(s => s.WeekDay).ToList()
                .Select(s => new ScheduleRow
                {
                    Day = DayNames[s.WeekDay - 1],
                    Hours = $"{s.StartTime:hh\\:mm} – {s.EndTime:hh\\:mm}"
                }).ToList();

            DateTime from = DateTime.Today;
            UpcomingGrid.ItemsSource = db.Appointments.Include(a => a.Patient).Include(a => a.Service).Include(a => a.Status)
                .AsNoTracking()
                .Where(a => a.DoctorId == doctorId && a.AppointmentDateTime >= from &&
                            (a.AppointmentStatusId == 1 || a.AppointmentStatusId == 2))
                .OrderBy(a => a.AppointmentDateTime).Take(15).ToList()
                .Select(a => new UpcomingRow
                {
                    Date = a.AppointmentDateTime,
                    Patient = a.Patient.FullName,
                    Service = a.Service.ServiceName,
                    Status = a.Status.StatusName
                }).ToList();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить анкету врача");
        }
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new DoctorDialog(doctorId) { Owner = this };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
