using System.Data;
using System.Windows;
using System.Windows.Controls;
using ClinicManager.Data;
using ClinicManager.Helpers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

public partial class ReportsView : UserControl
{
    public ReportsView()
    {
        InitializeComponent();
        ToPicker.SelectedDate = DateTime.Today;
        FromPicker.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e)
    {
        if (FromPicker.SelectedDate == null || ToPicker.SelectedDate == null)
        {
            Msg.Warning("Укажите начало и конец периода отчёта.");
            return;
        }
        if (FromPicker.SelectedDate > ToPicker.SelectedDate)
        {
            Msg.Warning("Начало периода не может быть позже его окончания.", "Неверный период");
            return;
        }

        try
        {
            using var db = new AppDbContext();
            // Данные формирует хранимая процедура sp_RevenueReport
            var rows = db.RevenueRows.FromSqlRaw("EXEC sp_RevenueReport @DateFrom, @DateTo",
                new SqlParameter("@DateFrom", SqlDbType.Date) { Value = FromPicker.SelectedDate.Value.Date },
                new SqlParameter("@DateTo", SqlDbType.Date) { Value = ToPicker.SelectedDate.Value.Date }).ToList();
            ReportGrid.ItemsSource = rows;
            TotalText.Text = $"Всего приёмов: {rows.Sum(r => r.VisitsCount)}      Общая выручка: {rows.Sum(r => r.Revenue):N2} ₽";
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "сформировать отчёт");
        }
    }
}
