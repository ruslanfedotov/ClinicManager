using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClinicManager.Data;
using ClinicManager.Helpers;

namespace ClinicManager.Dialogs;

public partial class ServiceDialog : Window
{
    private readonly int? serviceId;

    public ServiceDialog(int? id)
    {
        InitializeComponent();
        serviceId = id;
        Title = id == null ? "Новая услуга" : "Редактирование услуги";
        try
        {
            using var db = new AppDbContext();
            CategoryBox.ItemsSource = db.ServiceCategories.OrderBy(c => c.CategoryName).ToList();
            var specialties = new List<Specialty> { new Specialty { SpecialtyId = 0, SpecialtyName = "Любая" } };
            specialties.AddRange(db.Specialties.OrderBy(s => s.SpecialtyName));
            SpecialtyBox.ItemsSource = specialties;
            SpecialtyBox.SelectedIndex = 0;

            if (id != null)
            {
                var s = db.Services.Find(id.Value);
                if (s != null)
                {
                    NameBox.Text = s.ServiceName;
                    foreach (ServiceCategory c in CategoryBox.Items) if (c.ServiceCategoryId == s.ServiceCategoryId) CategoryBox.SelectedItem = c;
                    foreach (Specialty sp in SpecialtyBox.Items) if (sp.SpecialtyId == (s.SpecialtyId ?? 0)) SpecialtyBox.SelectedItem = sp;
                    PriceBox.Text = s.Price.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"));
                    DurationBox.Text = s.DurationMinutes.ToString();
                    ActiveBox.IsChecked = s.IsActive;
                }
            }
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить данные услуги");
        }
    }

    // Разрешаем вводить только число с запятой/точкой и не более двух знаков после неё
    private void Decimal_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = (TextBox)sender;
        string text = box.Text.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, e.Text);
        e.Handled = !Regex.IsMatch(text, @"^\d{0,8}([.,]\d{0,2})?$");
    }

    private void Integer_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = (TextBox)sender;
        string text = box.Text.Remove(box.SelectionStart, box.SelectionLength).Insert(box.SelectionStart, e.Text);
        e.Handled = !Regex.IsMatch(text, @"^\d{0,4}$");
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            Msg.Warning("Укажите наименование услуги.");
            return;
        }
        if (CategoryBox.SelectedItem == null)
        {
            Msg.Warning("Выберите категорию услуги.");
            return;
        }
        if (!decimal.TryParse(PriceBox.Text.Trim().Replace('.', ','), NumberStyles.AllowDecimalPoint,
                              CultureInfo.GetCultureInfo("ru-RU"), out decimal price) || price < 0)
        {
            Msg.Warning("Стоимость должна быть числом не меньше нуля, например 1500 или 1500,50.");
            return;
        }
        if (!int.TryParse(DurationBox.Text.Trim(), out int duration) || duration <= 0)
        {
            Msg.Warning("Длительность должна быть целым числом минут больше нуля.");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            if (db.Services.Any(s => s.ServiceName == name && s.ServiceId != (serviceId ?? 0)))
            {
                Msg.Warning("Услуга с таким названием уже есть в прейскуранте.");
                return;
            }
            Service service;
            if (serviceId == null)
            {
                service = new Service();
                db.Services.Add(service);
            }
            else
            {
                service = db.Services.Find(serviceId.Value);
                if (service == null)
                {
                    Msg.Error("Услуга не найдена. Возможно, запись была удалена.");
                    return;
                }
            }
            int specId = ((Specialty)SpecialtyBox.SelectedItem).SpecialtyId;
            service.ServiceName = name;
            service.ServiceCategoryId = ((ServiceCategory)CategoryBox.SelectedItem).ServiceCategoryId;
            service.SpecialtyId = specId == 0 ? null : specId;
            service.Price = price;
            service.DurationMinutes = duration;
            service.IsActive = ActiveBox.IsChecked == true;
            db.SaveChanges();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сохранить услугу");
        }
    }
}
