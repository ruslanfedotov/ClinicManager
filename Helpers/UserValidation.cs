using System.Text.RegularExpressions;

namespace ClinicManager.Helpers;

/// <summary>Общие проверки логина и пароля для регистрации и редактирования пользователей.</summary>
public static class UserValidation
{
    public const int MinPasswordLength = 6;

    /// <summary>Возвращает текст ошибки или null, если логин корректен.</summary>
    public static string CheckLogin(string login)
    {
        if (string.IsNullOrWhiteSpace(login)) return "Укажите логин.";
        if (login.Length < 3) return "Логин должен содержать не менее 3 символов.";
        if (!Regex.IsMatch(login, @"^[\p{L}\p{N}._-]+$"))
            return "Логин может содержать только буквы, цифры и символы . _ - (без пробелов).";
        return null;
    }

    /// <summary>Возвращает текст ошибки или null, если пароль корректен.</summary>
    public static string CheckPassword(string password, string repeat)
    {
        if (password.Length < MinPasswordLength) return $"Пароль должен содержать не менее {MinPasswordLength} символов.";
        if (password != repeat) return "Пароль и его повтор не совпадают.";
        return null;
    }
}
