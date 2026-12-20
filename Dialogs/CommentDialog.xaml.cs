using System.Windows;
using ClinicManager.Data;
using ClinicManager.Helpers;

namespace ClinicManager.Dialogs;

/// <summary>Редактирование комментария администратора к записи на приём.</summary>
public partial class CommentDialog : Window
{
    private readonly int appointmentId;

    public CommentDialog(Appointment appointment)
    {
        InitializeComponent();
        appointmentId = appointment.AppointmentId;
        InfoText.Text = $"Пациент: {appointment.Patient.FullName}\nПриём: {appointment.AppointmentDateTime:dd.MM.yyyy HH:mm}, {appointment.Doctor.FullName}";
        PatientCommentBox.Text = string.IsNullOrWhiteSpace(appointment.PatientComment) ? "— не указан —" : appointment.PatientComment;
        AdminCommentBox.Text = appointment.AdminComment;
        AdminCommentBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            using var db = new AppDbContext();
            var entity = db.Appointments.Find(appointmentId);
            if (entity == null)
            {
                Msg.Error("Запись не найдена. Возможно, она была удалена.");
                return;
            }
            entity.AdminComment = string.IsNullOrWhiteSpace(AdminCommentBox.Text) ? null : AdminCommentBox.Text.Trim();
            db.SaveChanges();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить комментарий");
        }
    }
}
