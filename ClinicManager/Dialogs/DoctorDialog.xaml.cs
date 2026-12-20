using System.Text.RegularExpressions;
using System.Windows;
using ClinicManager.Data;
using ClinicManager.Helpers;

namespace ClinicManager.Dialogs;

public partial class DoctorDialog : Window
{
    private readonly int? doctorId;

    public DoctorDialog(int? id)
    {
        InitializeComponent();
        doctorId = id;
        Title = id == null ? "Новый врач" : "Редактирование врача";
        HireDatePicker.DisplayDateEnd = DateTime.Today;
        try
        {
            using var db = new AppDbContext();
            SpecialtyBox.ItemsSource = db.Specialties.OrderBy(s => s.SpecialtyName).ToList();
            CabinetBox.ItemsSource = db.Cabinets.OrderBy(c => c.CabinetNumber).ToList();

            if (id != null)
            {
                var d = db.Doctors.Find(id.Value);
                if (d != null)
                {
                    LastNameBox.Text = d.LastName;
                    FirstNameBox.Text = d.FirstName;
                    MiddleNameBox.Text = d.MiddleName;
                    SpecialtyBox.SelectedValue = null;
                    foreach (Specialty s in SpecialtyBox.Items) if (s.SpecialtyId == d.SpecialtyId) SpecialtyBox.SelectedItem = s;
                    foreach (Cabinet c in CabinetBox.Items) if (c.CabinetId == d.CabinetId) CabinetBox.SelectedItem = c;
                    PhoneBox.Text = d.Phone;
                    HireDatePicker.SelectedDate = d.HireDate;
                    ActiveBox.IsChecked = d.IsActive;
                }
            }
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить данные врача");
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (LastNameBox.Text.Trim().Length == 0 || FirstNameBox.Text.Trim().Length == 0)
        {
            Msg.Warning("Укажите фамилию и имя врача.");
            return;
        }
        if (SpecialtyBox.SelectedItem == null || CabinetBox.SelectedItem == null)
        {
            Msg.Warning("Выберите специальность и кабинет врача.");
            return;
        }
        if (Regex.Replace(PhoneBox.Text, @"\D", "").Length < 10)
        {
            Msg.Warning("Телефон должен содержать не менее 10 цифр.");
            return;
        }
        if (HireDatePicker.SelectedDate == null)
        {
            Msg.Warning("Укажите дату приёма на работу.");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            Doctor doctor;
            if (doctorId == null)
            {
                doctor = new Doctor();
                db.Doctors.Add(doctor);
            }
            else
            {
                doctor = db.Doctors.Find(doctorId.Value);
                if (doctor == null)
                {
                    Msg.Error("Врач не найден. Возможно, запись была удалена.");
                    return;
                }
            }
            doctor.LastName = LastNameBox.Text.Trim();
            doctor.FirstName = FirstNameBox.Text.Trim();
            doctor.MiddleName = string.IsNullOrWhiteSpace(MiddleNameBox.Text) ? null : MiddleNameBox.Text.Trim();
            doctor.SpecialtyId = ((Specialty)SpecialtyBox.SelectedItem).SpecialtyId;
            doctor.CabinetId = ((Cabinet)CabinetBox.SelectedItem).CabinetId;
            doctor.Phone = PhoneBox.Text.Trim();
            doctor.HireDate = HireDatePicker.SelectedDate.Value.Date;
            doctor.IsActive = ActiveBox.IsChecked == true;
            db.SaveChanges();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить данные врача");
        }
    }
}
