using System.Data;
using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Dialogs;

/// <summary>Создание записи на приём по выделенным в расписании ячейкам.</summary>
public partial class SlotDialog : Window
{
    private const int Step = 15;

    public sealed class PatientItem
    {
        public int Id { get; set; }
        public string Display { get; set; }
    }

    public sealed class ServiceItem
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Minutes { get; set; }
        public decimal Price { get; set; }
        public string Display => $"{Name} — {Minutes} мин, {Price:N0} ₽";
    }

    private readonly int _doctorId;
    private readonly DateTime _date;
    private readonly int _cells;
    private readonly DateTime _workFrom, _workTo;
    private readonly List<(DateTime Start, DateTime End)> _busy;
    private readonly List<PatientItem> _patients = new();
    private readonly List<ServiceItem> _services = new();
    private bool _ready;

    public SlotDialog(int doctorId, string doctorName, string specialty, DateTime start, int cells,
                      DateTime workFrom, DateTime workTo, List<(DateTime Start, DateTime End)> busy)
    {
        InitializeComponent();
        _doctorId = doctorId;
        _date = start.Date;
        _cells = cells;
        _workFrom = workFrom;
        _workTo = workTo;
        _busy = busy;

        InfoText.Text = $"Врач: {doctorName} ({specialty})\nДата: {start:dd.MM.yyyy}\n" +
                        $"Выделено ячеек: {cells} ({cells * Step} мин), начало в {start:HH:mm}";

        try
        {
            LoadLists();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить списки пациентов и услуг");
        }

        PatientBox.ItemsSource = _patients;
        ServiceBox.ItemsSource = _services;

        // Время начала: все 15-минутные слоты рабочего времени врача (прошедшие не показываем)
        var times = new List<string>();
        for (var t = workFrom; t < workTo; t = t.AddMinutes(Step))
            if (t >= DateTime.Now) times.Add(t.ToString("HH:mm"));
        TimeBox.ItemsSource = times;
        TimeBox.SelectedItem = start.ToString("HH:mm");

        // Услуга по умолчанию: самая длинная из тех, что помещаются в выделенные ячейки
        var fit = _services.Where(s => s.Minutes <= cells * Step).OrderByDescending(s => s.Minutes).FirstOrDefault()
                  ?? _services.OrderBy(s => s.Minutes).FirstOrDefault();
        ServiceBox.SelectedItem = fit;

        _ready = true;
        UpdateHint();
        PatientBox.Focus();
    }

    private void LoadLists()
    {
        using var db = new AppDbContext();
        var con = db.Database.GetDbConnection();
        con.Open();

        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                @"SELECT PatientId, LastName + N' ' + FirstName + ISNULL(N' ' + MiddleName, N'') + N'  (' + CONVERT(nvarchar(10), BirthDate, 104) + N')'
                  FROM Patients ORDER BY LastName, FirstName, MiddleName";
            using var r = cmd.ExecuteReader();
            while (r.Read()) _patients.Add(new PatientItem { Id = r.GetInt32(0), Display = r.GetString(1) });
        }

        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                @"SELECT ServiceId, ServiceName, DurationMinutes, Price FROM Services
                  WHERE IsActive = 1 AND (SpecialtyId IS NULL OR SpecialtyId = (SELECT SpecialtyId FROM Doctors WHERE DoctorId = @doc))
                  ORDER BY CASE WHEN SpecialtyId IS NULL THEN 1 ELSE 0 END, ServiceName";
            SqlUtil.AddParam(cmd, "@doc", _doctorId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                _services.Add(new ServiceItem { Id = r.GetInt32(0), Name = r.GetString(1), Minutes = r.GetInt32(2), Price = r.GetDecimal(3) });
        }
    }

    private void Selection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) UpdateHint();
    }

    private void UpdateHint()
    {
        if (ServiceBox.SelectedItem is ServiceItem s && TimeBox.SelectedItem is string ts)
        {
            var start = _date + TimeSpan.Parse(ts);
            var end = start.AddMinutes(Cells(s) * Step);
            TimeHint.Text = $"Услуга займёт {s.Minutes} мин (ячеек: {Cells(s)}), приём закончится в {end:HH:mm}. " +
                            $"Рабочее время врача: {_workFrom:HH:mm}–{_workTo:HH:mm}.";
        }
        else TimeHint.Text = "";
    }

    private static int Cells(ServiceItem s) => Math.Max(1, (int)Math.Ceiling(s.Minutes / (double)Step));

    private PatientItem FindPatientByText()
    {
        string text = (PatientBox.Text ?? "").Trim();
        if (text.Length == 0) return null;
        var exact = _patients.Where(p => p.Display.Equals(text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (exact.Count == 1) return exact[0];
        var starts = _patients.Where(p => p.Display.StartsWith(text, StringComparison.CurrentCultureIgnoreCase)).ToList();
        return starts.Count == 1 ? starts[0] : null;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var patient = PatientBox.SelectedItem as PatientItem ?? FindPatientByText();
        if (patient == null)
        {
            Msg.Warning("Выберите пациента из списка (можно начать вводить фамилию). Нового пациента сначала добавьте на вкладке «Пациенты».", "Не все поля заполнены");
            return;
        }
        if (ServiceBox.SelectedItem is not ServiceItem service)
        {
            Msg.Warning("Выберите услугу.", "Не все поля заполнены");
            return;
        }
        if (TimeBox.SelectedItem is not string ts)
        {
            Msg.Warning("Выберите время начала приёма.", "Не все поля заполнены");
            return;
        }

        var start = _date + TimeSpan.Parse(ts);
        var end = start.AddMinutes(Cells(service) * Step);

        if (start < DateTime.Now)
        {
            Msg.Warning("Нельзя записать пациента на прошедшее время.", "Некорректное время");
            return;
        }
        if (end > _workTo)
        {
            Msg.Warning($"Услуга «{service.Name}» заканчивается в {end:HH:mm}, а врач принимает до {_workTo:HH:mm}. Выберите более раннее время или более короткую услугу.", "Не хватает времени");
            return;
        }
        foreach (var b in _busy)
        {
            if (start < b.End && b.Start < end)
            {
                Msg.Warning($"Это время пересекается с другой записью врача ({b.Start:HH:mm}–{b.End:HH:mm}). Выберите другое время или услугу покороче.", "Время занято");
                return;
            }
        }

        try
        {
            using var db = new AppDbContext();
            var con = db.Database.GetDbConnection();
            con.Open();
            using var cmd = con.CreateCommand();
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.CommandText = "sp_CreateAppointment";
            SqlUtil.AddParam(cmd, "@PatientId", patient.Id);
            SqlUtil.AddParam(cmd, "@DoctorId", _doctorId);
            SqlUtil.AddParam(cmd, "@ServiceId", service.Id);
            SqlUtil.AddParam(cmd, "@AppointmentDateTime", start);
            string comment = CommentBox.Text.Trim();
            SqlUtil.AddParam(cmd, "@PatientComment", comment.Length == 0 ? null : comment);
            var outId = cmd.CreateParameter();
            outId.ParameterName = "@NewAppointmentId";
            outId.DbType = DbType.Int32;
            outId.Direction = ParameterDirection.Output;
            cmd.Parameters.Add(outId);
            cmd.ExecuteNonQuery();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.Error(ex.Message, "Не удалось записать на приём");
        }
    }
}
