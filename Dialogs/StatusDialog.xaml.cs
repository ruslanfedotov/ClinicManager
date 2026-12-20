using System.Data;
using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

/// <summary>
/// Окно отмены записи (cancelOnly = true, нужно выбрать причину)
/// или ручного изменения статуса администратором (cancelOnly = false).
/// </summary>
public partial class StatusDialog : Window
{
    private const int CancelledStatusId = 4;
    private readonly Appointment appointment;
    private readonly bool cancelOnly;

    public StatusDialog(Appointment appointment, bool cancelOnly)
    {
        InitializeComponent();
        this.appointment = appointment;
        this.cancelOnly = cancelOnly;

        Title = cancelOnly ? "Отмена записи" : "Изменение статуса записи";
        SaveButton.Content = cancelOnly ? "Отменить запись" : "Сохранить";
        InfoText.Text = $"Пациент: {appointment.Patient.FullName}\n" +
                        $"Приём: {appointment.AppointmentDateTime:dd.MM.yyyy HH:mm}, {appointment.Doctor.FullName}\n" +
                        $"Текущий статус: {appointment.Status.StatusName}";
        HintText.Text = cancelOnly
            ? "Выберите причину отмены. Она сохранится в записи, а время приёма освободится."
            : "Статус «Завершён» устанавливается автоматически после оформления медицинской записи врачом.";

        try
        {
            using var db = new AppDbContext();
            var statuses = db.AppointmentStatuses.AsNoTracking().OrderBy(s => s.AppointmentStatusId).ToList();
            ReasonBox.ItemsSource = db.CancellationReasons.AsNoTracking().OrderBy(r => r.CancellationReasonId).ToList();

            if (cancelOnly)
            {
                var cancelled = statuses.Where(s => s.AppointmentStatusId == CancelledStatusId).ToList();
                StatusBox.ItemsSource = cancelled;
                StatusBox.SelectedIndex = 0;
                StatusBox.IsEnabled = false;
            }
            else
            {
                StatusBox.ItemsSource = statuses;
                StatusBox.SelectedItem = statuses.FirstOrDefault(s => s.AppointmentStatusId == appointment.AppointmentStatusId);
                if (appointment.CancellationReasonId != null)
                {
                    foreach (CancellationReason r in ReasonBox.Items)
                        if (r.CancellationReasonId == appointment.CancellationReasonId) ReasonBox.SelectedItem = r;
                }
            }
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить справочники");
        }
    }

    // Поле «Причина отмены» показывается только для статуса «Отменён»
    private void StatusBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var status = StatusBox.SelectedItem as AppointmentStatus;
        ReasonPanel.Visibility = status != null && status.AppointmentStatusId == CancelledStatusId
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (StatusBox.SelectedItem is not AppointmentStatus status)
        {
            Msg.Warning("Выберите статус записи.");
            return;
        }
        var reason = ReasonBox.SelectedItem as CancellationReason;
        if (status.AppointmentStatusId == CancelledStatusId && reason == null)
        {
            Msg.Warning("Выберите причину отмены записи из списка.", "Не указана причина");
            return;
        }
        if (!cancelOnly && status.AppointmentStatusId == appointment.AppointmentStatusId &&
            (status.AppointmentStatusId != CancelledStatusId || reason?.CancellationReasonId == appointment.CancellationReasonId))
        {
            Msg.Info("Статус не изменился.", "Нет изменений");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            object reasonValue = reason != null ? reason.CancellationReasonId : DBNull.Value;
            if (cancelOnly)
            {
                db.Database.ExecuteSqlRaw("EXEC sp_CancelAppointment @AppointmentId, @CancellationReasonId",
                    new SqlParameter("@AppointmentId", SqlDbType.Int) { Value = appointment.AppointmentId },
                    new SqlParameter("@CancellationReasonId", SqlDbType.Int) { Value = reasonValue });
            }
            else
            {
                db.Database.ExecuteSqlRaw("EXEC sp_ChangeAppointmentStatus @AppointmentId, @NewStatusId, @CancellationReasonId",
                    new SqlParameter("@AppointmentId", SqlDbType.Int) { Value = appointment.AppointmentId },
                    new SqlParameter("@NewStatusId", SqlDbType.Int) { Value = status.AppointmentStatusId },
                    new SqlParameter("@CancellationReasonId", SqlDbType.Int)
                    { Value = status.AppointmentStatusId == CancelledStatusId ? reasonValue : DBNull.Value });
            }
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, cancelOnly ? "отменить запись" : "изменить статус записи");
        }
    }
}
