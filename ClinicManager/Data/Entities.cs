using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicManager.Data;

public class Role
{
    public int RoleId { get; set; }
    public string RoleName { get; set; }
}

public class User
{
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public Role Role { get; set; }
    public string Login { get; set; }
    public byte[] PasswordHash { get; set; }
    public string FullName { get; set; }
    public bool IsActive { get; set; }
}

public class Specialty
{
    public int SpecialtyId { get; set; }
    public string SpecialtyName { get; set; }
}

public class Cabinet
{
    public int CabinetId { get; set; }
    public string CabinetNumber { get; set; }
    public int Floor { get; set; }
}

public class Doctor
{
    public int DoctorId { get; set; }
    public int? UserId { get; set; }
    public string LastName { get; set; }
    public string FirstName { get; set; }
    public string MiddleName { get; set; }
    public int SpecialtyId { get; set; }
    public Specialty Specialty { get; set; }
    public int CabinetId { get; set; }
    public Cabinet Cabinet { get; set; }
    public string Phone { get; set; }
    [Column(TypeName = "date")]
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; }

    [NotMapped]
    public string FullName => $"{LastName} {FirstName} {MiddleName}".Trim();
    [NotMapped]
    public string StatusText => IsActive ? "Работает" : "Не работает";
    [NotMapped]
    public string ListName => Specialty == null ? FullName : $"{FullName} — {Specialty.SpecialtyName}";
}

public class Patient
{
    public int PatientId { get; set; }
    public string LastName { get; set; }
    public string FirstName { get; set; }
    public string MiddleName { get; set; }
    [Column(TypeName = "date")]
    public DateTime BirthDate { get; set; }
    [Column(TypeName = "nchar(1)")]
    public string Gender { get; set; }
    public string Phone { get; set; }
    public string Email { get; set; }
    public string Address { get; set; }
    [Column(TypeName = "nchar(16)")]
    public string PolicyNumber { get; set; }
    [Column(TypeName = "date")]
    public DateTime RegistrationDate { get; set; }

    [NotMapped]
    public string FullName => $"{LastName} {FirstName} {MiddleName}".Trim();
    [NotMapped]
    public int Age
    {
        get
        {
            var today = DateTime.Today;
            int age = today.Year - BirthDate.Year;
            if (BirthDate.Date > today.AddYears(-age)) age--;
            return age;
        }
    }
}

public class DoctorSchedule
{
    public int DoctorScheduleId { get; set; }
    public int DoctorId { get; set; }
    public byte WeekDay { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
}

public class ServiceCategory
{
    public int ServiceCategoryId { get; set; }
    public string CategoryName { get; set; }
}

public class Service
{
    public int ServiceId { get; set; }
    public int ServiceCategoryId { get; set; }
    public ServiceCategory ServiceCategory { get; set; }
    public int? SpecialtyId { get; set; }
    public Specialty Specialty { get; set; }
    public string ServiceName { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }
    public int DurationMinutes { get; set; }
    public bool IsActive { get; set; }

    [NotMapped]
    public string ListName => $"{ServiceName} ({Price:N0} ₽)";
    [NotMapped]
    public string SpecialtyText => Specialty == null ? "Любая" : Specialty.SpecialtyName;
    [NotMapped]
    public string StatusText => IsActive ? "Да" : "Нет";
}

public class AppointmentStatus
{
    public int AppointmentStatusId { get; set; }
    public string StatusName { get; set; }
}

public class Appointment
{
    public int AppointmentId { get; set; }
    public int PatientId { get; set; }
    public Patient Patient { get; set; }
    public int DoctorId { get; set; }
    public Doctor Doctor { get; set; }
    public int ServiceId { get; set; }
    public Service Service { get; set; }
    public DateTime AppointmentDateTime { get; set; }
    public int AppointmentStatusId { get; set; }
    public AppointmentStatus Status { get; set; }
    public int? CancellationReasonId { get; set; }
    public CancellationReason CancellationReason { get; set; }
    public string PatientComment { get; set; }
    public string AdminComment { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Порядковый номер в текущем списке (с 1), в базе не хранится.</summary>
    [NotMapped]
    public int RowNumber { get; set; }
}

public class CancellationReason
{
    public int CancellationReasonId { get; set; }
    public string ReasonName { get; set; }
}

public class Diagnosis
{
    public int DiagnosisId { get; set; }
    public string IcdCode { get; set; }
    public string DiagnosisName { get; set; }
    [NotMapped]
    public string Display => $"{IcdCode} — {DiagnosisName}";
}

public class MedicalRecord
{
    public int MedicalRecordId { get; set; }
    public int AppointmentId { get; set; }
    public int DiagnosisId { get; set; }
    public string Complaints { get; set; }
    public string Examination { get; set; }
    public string Treatment { get; set; }
    public string Recommendations { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class Medication
{
    public int MedicationId { get; set; }
    public string MedicationName { get; set; }
    public string ReleaseForm { get; set; }
    [NotMapped]
    public string Display => $"{MedicationName}, {ReleaseForm}";
}

public class Prescription
{
    public int PrescriptionId { get; set; }
    public int MedicalRecordId { get; set; }
    public int MedicationId { get; set; }
    public string Dosage { get; set; }
    public int DurationDays { get; set; }
}

public class PaymentMethod
{
    public int PaymentMethodId { get; set; }
    public string MethodName { get; set; }
}

public class Payment
{
    public int PaymentId { get; set; }
    public int AppointmentId { get; set; }
    public int PaymentMethodId { get; set; }
    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; }
}

/// <summary>Строка отчёта по выручке (результат хранимой процедуры sp_RevenueReport).</summary>
public class RevenueRow
{
    public string SpecialtyName { get; set; }
    public string DoctorFullName { get; set; }
    public int VisitsCount { get; set; }
    [Column(TypeName = "decimal(38,2)")]
    public decimal Revenue { get; set; }
}
