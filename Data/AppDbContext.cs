using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Data;

public class AppDbContext : DbContext
{
    public const string ConnectionString =
        "Server=.\\SQLEXPRESS;Database=ClinicDB;Trusted_Connection=True;TrustServerCertificate=True;";

    public DbSet<Role> Roles { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<Specialty> Specialties { get; set; }
    public DbSet<Cabinet> Cabinets { get; set; }
    public DbSet<Doctor> Doctors { get; set; }
    public DbSet<Patient> Patients { get; set; }
    public DbSet<DoctorSchedule> DoctorSchedules { get; set; }
    public DbSet<ServiceCategory> ServiceCategories { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<AppointmentStatus> AppointmentStatuses { get; set; }
    public DbSet<CancellationReason> CancellationReasons { get; set; }
    public DbSet<Appointment> Appointments { get; set; }
    public DbSet<Diagnosis> Diagnoses { get; set; }
    public DbSet<MedicalRecord> MedicalRecords { get; set; }
    public DbSet<Medication> Medications { get; set; }
    public DbSet<Prescription> Prescriptions { get; set; }
    public DbSet<PaymentMethod> PaymentMethods { get; set; }
    public DbSet<Payment> Payments { get; set; }
    public DbSet<RevenueRow> RevenueRows { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        options.UseSqlServer(ConnectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppointmentStatus>().Property(s => s.AppointmentStatusId).ValueGeneratedNever();
        modelBuilder.Entity<RevenueRow>().HasNoKey();

        // Связь «статус записи» названа Status, поэтому внешний ключ указываем явно
        modelBuilder.Entity<Appointment>()
            .HasOne(a => a.Status).WithMany().HasForeignKey(a => a.AppointmentStatusId);

        modelBuilder.Entity<Doctor>()
            .HasOne<User>().WithMany().HasForeignKey(d => d.UserId);
    }
}
