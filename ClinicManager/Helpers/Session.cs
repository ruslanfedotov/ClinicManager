using ClinicManager.Data;

namespace ClinicManager.Helpers;

/// <summary>Данные текущего пользователя (сессия).</summary>
public static class Session
{
    public const string AdminRole = "Администратор";
    public const string RegistrarRole = "Регистратор";
    public const string DoctorRole = "Врач";

    public static User CurrentUser { get; private set; }
    public static int? CurrentDoctorId { get; private set; }

    public static void Start(User user, int? doctorId)
    {
        CurrentUser = user;
        CurrentDoctorId = doctorId;
    }

    public static void End()
    {
        CurrentUser = null;
        CurrentDoctorId = null;
    }

    public static string RoleName => CurrentUser?.Role?.RoleName;
    public static bool IsAdmin => RoleName == AdminRole;
    public static bool IsRegistrar => RoleName == RegistrarRole;
    public static bool IsDoctor => RoleName == DoctorRole;
    /// <summary>Администратор и регистратор работают с пациентами и записями.</summary>
    public static bool CanManagePatients => IsAdmin || IsRegistrar;
}
