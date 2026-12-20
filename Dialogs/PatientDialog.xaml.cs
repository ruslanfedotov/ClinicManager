using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;

namespace ClinicManager.Dialogs;

public partial class PatientDialog : Window
{
    private readonly int? patientId;

    public PatientDialog(int? id)
    {
        InitializeComponent();
        patientId = id;
        Title = id == null ? "Новый пациент" : "Редактирование пациента";
        BirthDatePicker.DisplayDateEnd = DateTime.Today;

        if (id != null) LoadPatient(id.Value);
    }

    private void LoadPatient(int id)
    {
        try
        {
            using var db = new AppDbContext();
            var p = db.Patients.Find(id);
            if (p == null) return;
            LastNameBox.Text = p.LastName;
            FirstNameBox.Text = p.FirstName;
            MiddleNameBox.Text = p.MiddleName;
            BirthDatePicker.SelectedDate = p.BirthDate;
            GenderBox.SelectedIndex = p.Gender == "Ж" ? 1 : 0;
            PhoneBox.Text = p.Phone;
            EmailBox.Text = p.Email;
            PolicyBox.Text = p.PolicyNumber;
            AddressBox.Text = p.Address;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить данные пациента");
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string lastName = LastNameBox.Text.Trim();
        string firstName = FirstNameBox.Text.Trim();
        string phone = PhoneBox.Text.Trim();
        string email = EmailBox.Text.Trim();
        string policy = PolicyBox.Text.Trim();

        if (lastName.Length == 0 || firstName.Length == 0)
        {
            Msg.Warning("Укажите фамилию и имя пациента.");
            return;
        }
        if (BirthDatePicker.SelectedDate == null)
        {
            Msg.Warning("Укажите дату рождения пациента.");
            return;
        }
        if (BirthDatePicker.SelectedDate.Value.Date > DateTime.Today)
        {
            Msg.Warning("Дата рождения не может быть в будущем.");
            return;
        }
        if (GenderBox.SelectedItem == null)
        {
            Msg.Warning("Выберите пол пациента.");
            return;
        }
        if (Regex.Replace(phone, @"\D", "").Length < 10)
        {
            Msg.Warning("Телефон должен содержать не менее 10 цифр. Пример: +7 912 345-67-89.");
            return;
        }
        if (email.Length > 0 && !Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            Msg.Warning("Электронная почта указана неверно. Пример: name@mail.ru.");
            return;
        }
        if (policy.Length > 0 && !Regex.IsMatch(policy, @"^\d{16}$"))
        {
            Msg.Warning("Номер полиса ОМС должен состоять ровно из 16 цифр.");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            if (policy.Length > 0 && db.Patients.Any(p => p.PolicyNumber == policy && p.PatientId != (patientId ?? 0)))
            {
                Msg.Warning("Пациент с таким номером полиса уже зарегистрирован.");
                return;
            }

            Patient patient;
            if (patientId == null)
            {
                patient = new Patient { RegistrationDate = DateTime.Today };
                db.Patients.Add(patient);
            }
            else
            {
                patient = db.Patients.Find(patientId.Value);
                if (patient == null)
                {
                    Msg.Error("Пациент не найден. Возможно, он был удалён другим пользователем.");
                    return;
                }
            }

            patient.LastName = lastName;
            patient.FirstName = firstName;
            patient.MiddleName = string.IsNullOrWhiteSpace(MiddleNameBox.Text) ? null : MiddleNameBox.Text.Trim();
            patient.BirthDate = BirthDatePicker.SelectedDate.Value.Date;
            patient.Gender = ((ComboBoxItem)GenderBox.SelectedItem).Content.ToString();
            patient.Phone = phone;
            patient.Email = email.Length == 0 ? null : email;
            patient.PolicyNumber = policy.Length == 0 ? null : policy;
            patient.Address = string.IsNullOrWhiteSpace(AddressBox.Text) ? null : AddressBox.Text.Trim();
            db.SaveChanges();

            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить данные пациента");
        }
    }
}
