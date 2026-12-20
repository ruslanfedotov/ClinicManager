using System.Windows;

namespace ClinicManager.Helpers;

/// <summary>Окна сообщений с понятными заголовками и пиктограммами.</summary>
public static class Msg
{
    public static void Info(string text, string caption = "Информация")
        => MessageBox.Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Warning(string text, string caption = "Проверьте данные")
        => MessageBox.Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Warning);

    public static void Error(string text, string caption = "Ошибка")
        => MessageBox.Show(text, caption, MessageBoxButton.OK, MessageBoxImage.Error);

    public static bool Confirm(string text, string caption = "Подтверждение")
        => MessageBox.Show(text, caption, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>Показывает ошибку работы с БД; сообщения хранимых процедур выводятся как есть.</summary>
    public static void DbError(Exception ex, string action = "выполнить операцию")
    {
        Exception inner = ex;
        while (inner.InnerException != null) inner = inner.InnerException;

        // Сообщения хранимых процедур (THROW 5xxxx) понятны пользователю и показываются как есть
        if (inner is Microsoft.Data.SqlClient.SqlException sql && sql.Number >= 50000)
        {
            Warning(inner.Message, "Операция невозможна");
            return;
        }
        Error($"Не удалось {action}.\n\n{inner.Message}\n\nПроверьте подключение к SQL Server и повторите попытку.");
    }
}
