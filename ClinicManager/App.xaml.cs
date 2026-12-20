using System.Windows;
using System.Windows.Markup;

namespace ClinicManager;

public partial class App : Application
{
    static App()
    {
        // Русская культура для DatePicker, форматов даты и чисел
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("ru-RU")));
    }

    public App()
    {
        // Приложение не должно аварийно завершаться: любая необработанная ошибка показывается пользователю
        DispatcherUnhandledException += (sender, e) =>
        {
            Helpers.Msg.Error("В работе приложения возникла непредвиденная ошибка:\n" + e.Exception.Message +
                              "\n\nПовторите действие. Если ошибка повторяется, обратитесь к администратору.");
            e.Handled = true;
        };
    }
}
