using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

public partial class AppointmentsView : UserControl
{
    private List<Appointment> loaded = new List<Appointment>();
    private bool ready;

    public AppointmentsView()
    {
        InitializeComponent();

        RegistrarPanel.Visibility = Session.CanManagePatients ? Visibility.Visible : Visibility.Collapsed;
        AdminPanel.Visibility = Session.IsAdmin ? Visibility.Visible : Visibility.Collapsed;
        DoctorButtonPanel.Visibility = (Session.IsDoctor || Session.IsAdmin) ? Visibility.Visible : Visibility.Collapsed;
        // Врач видит только свои записи, поэтому фильтр по врачу ему не нужен
        DoctorPanel.Visibility = Session.IsDoctor ? Visibility.Collapsed : Visibility.Visible;

        FromPicker.SelectedDate = DateTime.Today.AddDays(-30);
        ToPicker.SelectedDate = DateTime.Today.AddDays(30);

        try
        {
            using var db = new AppDbContext();
            var doctors = new List<Doctor> { new Doctor { DoctorId = 0, LastName = "Все врачи" } };
            doctors.AddRange(db.Doctors.AsNoTracking().OrderBy(d => d.LastName));
            DoctorBox.ItemsSource = doctors;
            DoctorBox.SelectedIndex = 0;

            var statuses = new List<AppointmentStatus> { new AppointmentStatus { AppointmentStatusId = 0, StatusName = "Все статусы" } };
            statuses.AddRange(db.AppointmentStatuses.AsNoTracking().OrderBy(s => s.AppointmentStatusId));
            StatusBox.ItemsSource = statuses;
            StatusBox.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить справочники");
        }

        ready = true;
        LoadData();
    }

    private void LoadData()
    {
        if (!ready) return;
        if (FromPicker.SelectedDate == null || ToPicker.SelectedDate == null) return;
        if (FromPicker.SelectedDate > ToPicker.SelectedDate)
        {
            Msg.Warning("Начало периода не может быть позже его окончания. Измените даты.", "Неверный период");
            return;
        }
        try
        {
            DateTime from = FromPicker.SelectedDate.Value.Date;
            DateTime to = ToPicker.SelectedDate.Value.Date.AddDays(1);
            using var db = new AppDbContext();
            var query = db.Appointments
                .Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d.Specialty)
                .Include(a => a.Service).Include(a => a.Status).Include(a => a.CancellationReason)
                .AsNoTracking()
                .Where(a => a.AppointmentDateTime >= from && a.AppointmentDateTime < to);
            if (Session.IsDoctor)
            {
                int myId = Session.CurrentDoctorId ?? -1;
                query = query.Where(a => a.DoctorId == myId);
            }
            loaded = query.OrderBy(a => a.AppointmentDateTime).ToList();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить записи на приём");
        }
    }

    private void ApplyFilter()
    {
        int doctorId = (DoctorBox.SelectedItem as Doctor)?.DoctorId ?? 0;
        int statusId = (StatusBox.SelectedItem as AppointmentStatus)?.AppointmentStatusId ?? 0;
        string text = SearchBox.Text.Trim().ToLower();

        var result = loaded.Where(a =>
            (doctorId == 0 || a.DoctorId == doctorId) &&
            (statusId == 0 || a.AppointmentStatusId == statusId) &&
            (text.Length == 0 ||
             (a.Patient.FullName + " " + a.Service.ServiceName + " " + a.PatientComment + " " + a.AdminComment)
                .ToLower().Contains(text))).ToList();

        // Нумерация записей в списке всегда начинается с 1
        for (int i = 0; i < result.Count; i++) result[i].RowNumber = i + 1;

        AppointmentsGrid.ItemsSource = result;
        CountText.Text = $"Записей: {result.Count}. Двойной щелчок по пациенту открывает карту пациента, по врачу — анкету врача.";
    }

    private void Period_Changed(object sender, SelectionChangedEventArgs e) => LoadData();
    private void Filter_Changed(object sender, SelectionChangedEventArgs e) { if (ready) ApplyFilter(); }
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) { if (ready) ApplyFilter(); }

    private Appointment GetSelected()
    {
        if (AppointmentsGrid.SelectedItem is Appointment a) return a;
        Msg.Info("Выберите запись в таблице.", "Запись не выбрана");
        return null;
    }

    /// <summary>Двойной щелчок по ячейке «Пациент» или «Врач» открывает карту пациента или анкету врача.</summary>
    private void AppointmentsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        DependencyObject node = e.OriginalSource as DependencyObject;
        while (node != null && node is not DataGridCell)
        {
            node = (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }
        if (node is not DataGridCell cell || cell.DataContext is not Appointment appointment) return;

        string header = cell.Column?.Header?.ToString();
        if (header == "Пациент")
        {
            new PatientCardWindow(appointment.PatientId) { Owner = Window.GetWindow(this) }.ShowDialog();
            LoadData();
        }
        else if (header == "Врач")
        {
            new DoctorProfileWindow(appointment.DoctorId) { Owner = Window.GetWindow(this) }.ShowDialog();
            LoadData();
        }
    }

    private void NewButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new AppointmentDialog { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        if (a.AppointmentStatusId != 1)
        {
            Msg.Warning("Подтвердить можно только запись со статусом «Запланирован».", "Действие недоступно");
            return;
        }
        SetStatus(a.AppointmentId, 2);
    }

    private void NoShowButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        if (a.AppointmentStatusId != 1 && a.AppointmentStatusId != 2)
        {
            Msg.Warning("Отметить неявку можно только для активной записи.", "Действие недоступно");
            return;
        }
        if (a.AppointmentDateTime > DateTime.Now)
        {
            Msg.Warning("Время приёма ещё не наступило, отметить неявку нельзя.", "Действие недоступно");
            return;
        }
        if (Msg.Confirm($"Отметить неявку пациента «{a.Patient.FullName}»?", "Неявка пациента"))
            SetStatus(a.AppointmentId, 5);
    }

    private void SetStatus(int appointmentId, int statusId)
    {
        try
        {
            using var db = new AppDbContext();
            var entity = db.Appointments.Find(appointmentId);
            if (entity != null)
            {
                entity.AppointmentStatusId = statusId;
                db.SaveChanges();
            }
            LoadData();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "изменить статус записи");
        }
    }

    /// <summary>Отмена записи: пользователь обязательно выбирает причину.</summary>
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        if (a.AppointmentStatusId != 1 && a.AppointmentStatusId != 2)
        {
            Msg.Warning("Отменить можно только запланированную или подтверждённую запись.", "Действие недоступно");
            return;
        }
        var dialog = new StatusDialog(a, true) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    /// <summary>Администратор может вручную изменить статус любой записи.</summary>
    private void ChangeStatusButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        var dialog = new StatusDialog(a, false) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void AdminCommentButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        var dialog = new CommentDialog(a) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }

    private void RecordButton_Click(object sender, RoutedEventArgs e)
    {
        var a = GetSelected();
        if (a == null) return;
        if (a.AppointmentStatusId != 1 && a.AppointmentStatusId != 2)
        {
            Msg.Warning("Медицинскую запись можно создать только для активной записи (статус «Запланирован» или «Подтверждён»).",
                        "Действие недоступно");
            return;
        }
        try
        {
            using var db = new AppDbContext();
            if (db.MedicalRecords.Any(r => r.AppointmentId == a.AppointmentId))
            {
                Msg.Info("Для этого приёма медицинская запись уже создана.", "Приём завершён");
                return;
            }
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "проверить медицинскую запись");
            return;
        }
        var dialog = new MedicalRecordDialog(a.AppointmentId) { Owner = Window.GetWindow(this) };
        if (dialog.ShowDialog() == true) LoadData();
    }
}
