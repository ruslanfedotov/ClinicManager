using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ClinicManager.Data;
using ClinicManager.Dialogs;
using ClinicManager.Helpers;
using Microsoft.EntityFrameworkCore;

namespace ClinicManager.Views;

/// <summary>
/// Расписание на день: сверху врачи, слева время, внутри сетка по 15 минут.
/// Мышью выделяются свободные ячейки врача — открывается окно создания записи.
/// </summary>
public partial class ScheduleView : UserControl
{
    private const int RowH = 24;       // высота одной ячейки (15 минут), px
    private const int Step = 15;       // шаг сетки, минут
    private const double HeaderH = 58;

    private sealed class DocCol
    {
        public int Id;
        public string Name, Spec, Cabinet;
        public TimeSpan? From, To;
        public int RowFrom = -1, RowTo = -1;   // рабочие ячейки: [RowFrom; RowTo)
    }

    private sealed class Appt
    {
        public int Id, DoctorId, Minutes, Status;
        public DateTime Start;
        public string Patient, Service, Comment;
        public int Cells => Math.Max(1, (int)Math.Ceiling(Minutes / (double)Step));
    }

    private static readonly Dictionary<int, string> StatusNames = new()
    {
        [1] = "Запланирован", [2] = "Подтверждён", [3] = "Завершён", [5] = "Неявка"
    };

    private readonly List<DocCol> _cols = new();
    private readonly List<Appt> _appts = new();
    private bool[,] _occ = new bool[0, 0];
    private DateTime _date = DateTime.Today;
    private TimeSpan _dayStart = TimeSpan.FromHours(8);
    private int _rows;
    private double _colW = 170;
    private bool _ready;
    private readonly bool _canCreate = !Session.IsDoctor;

    // выделение мышью
    private bool _dragging;
    private int _selCol, _selA, _selB;
    private Border _selBox;

    public ScheduleView()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            if (_ready) return;
            _ready = true;
            DatePick.SelectedDate = DateTime.Today;   // вызовет Reload
        };
    }

    // ---------- Навигация по датам ----------

    private void DatePick_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Reload(true);
    }

    private void PrevDay_Click(object sender, RoutedEventArgs e) => ShiftDay(-1);
    private void NextDay_Click(object sender, RoutedEventArgs e) => ShiftDay(1);
    private void ShiftDay(int d) => DatePick.SelectedDate = (DatePick.SelectedDate ?? DateTime.Today).AddDays(d);
    private void Today_Click(object sender, RoutedEventArgs e)
    {
        if (DatePick.SelectedDate == DateTime.Today) Reload(true);
        else DatePick.SelectedDate = DateTime.Today;
    }
    private void Refresh_Click(object sender, RoutedEventArgs e) => Reload(false);

    // ---------- Загрузка данных ----------

    private void Reload(bool resetScroll)
    {
        _date = (DatePick.SelectedDate ?? DateTime.Today).Date;
        double keepV = BodyScroll.VerticalOffset, keepH = BodyScroll.HorizontalOffset;
        try
        {
            LoadData();
        }
        catch (Exception ex)
        {
            Msg.DbError(ex, "загрузить расписание");
            return;
        }
        Render();
        if (resetScroll) ScrollToWork();
        else Dispatcher.InvokeAsync(() =>
        {
            BodyScroll.ScrollToVerticalOffset(keepV);
            BodyScroll.ScrollToHorizontalOffset(keepH);
        }, DispatcherPriority.Loaded);
    }

    private void LoadData()
    {
        _cols.Clear();
        _appts.Clear();
        int weekDay = ((int)_date.DayOfWeek + 6) % 7 + 1;   // понедельник = 1

        using var db = new AppDbContext();
        var con = db.Database.GetDbConnection();
        con.Open();

        // Врачи (врач видит только себя)
        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                @"SELECT d.DoctorId, d.LastName + N' ' + d.FirstName + ISNULL(N' ' + d.MiddleName, N''), sp.SpecialtyName, c.CabinetNumber
                  FROM Doctors d
                  JOIN Specialties sp ON sp.SpecialtyId = d.SpecialtyId
                  JOIN Cabinets c ON c.CabinetId = d.CabinetId
                  WHERE d.IsActive = 1" + (Session.IsDoctor ? " AND d.DoctorId = @doc" : "") +
                @" ORDER BY d.LastName, d.FirstName";
            if (Session.IsDoctor) SqlUtil.AddParam(cmd, "@doc", Session.CurrentDoctorId ?? 0);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                _cols.Add(new DocCol { Id = r.GetInt32(0), Name = r.GetString(1), Spec = r.GetString(2), Cabinet = r.GetString(3) });
        }

        // Расписание приёма на выбранный день недели
        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                @"SELECT DoctorId, CONVERT(varchar(5), StartTime, 108), CONVERT(varchar(5), EndTime, 108)
                  FROM DoctorSchedules WHERE WeekDay = @wd";
            SqlUtil.AddParam(cmd, "@wd", weekDay);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var col = _cols.FirstOrDefault(c => c.Id == r.GetInt32(0));
                if (col == null) continue;
                col.From = TimeSpan.Parse(r.GetString(1));
                col.To = TimeSpan.Parse(r.GetString(2));
            }
        }

        // Записи на день (отменённые не показываем)
        using (var cmd = con.CreateCommand())
        {
            cmd.CommandText =
                @"SELECT a.AppointmentId, a.DoctorId, a.AppointmentDateTime, s.DurationMinutes,
                         p.LastName + N' ' + LEFT(p.FirstName, 1) + N'.' + ISNULL(LEFT(p.MiddleName, 1) + N'.', N''),
                         s.ServiceName, a.AppointmentStatusId, a.PatientComment
                  FROM Appointments a
                  JOIN Patients p ON p.PatientId = a.PatientId
                  JOIN Services s ON s.ServiceId = a.ServiceId
                  WHERE a.AppointmentDateTime >= @d1 AND a.AppointmentDateTime < @d2 AND a.AppointmentStatusId <> 4";
            SqlUtil.AddParam(cmd, "@d1", _date);
            SqlUtil.AddParam(cmd, "@d2", _date.AddDays(1));
            using var r = cmd.ExecuteReader();
            while (r.Read())
                _appts.Add(new Appt
                {
                    Id = r.GetInt32(0), DoctorId = r.GetInt32(1), Start = r.GetDateTime(2), Minutes = r.GetInt32(3),
                    Patient = r.GetString(4), Service = r.GetString(5), Status = r.GetInt32(6),
                    Comment = r.IsDBNull(7) ? null : r.GetString(7)
                });
        }
    }

    // ---------- Отрисовка ----------

    private static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);

    private void Render()
    {
        HeaderCanvas.Children.Clear();
        TimeCanvas.Children.Clear();
        BodyCanvas.Children.Clear();
        _selBox = null;
        _dragging = false;
        DayText.Text = _date.ToString("dddd, d MMMM yyyy", new System.Globalization.CultureInfo("ru-RU"));

        if (_cols.Count == 0)
        {
            HeaderCanvas.Width = 0; BodyCanvas.Width = 0; BodyCanvas.Height = 0; TimeCanvas.Height = 0;
            _occ = new bool[0, 0];
            HintText.Text = Session.IsDoctor
                ? "Для вашей учётной записи не найдена карточка врача."
                : "Нет работающих врачей.";
            return;
        }

        // Границы шкалы времени: от самого раннего начала до самого позднего окончания (по часам)
        var starts = new List<TimeSpan>();
        var ends = new List<TimeSpan>();
        foreach (var dc in _cols.Where(x => x.From.HasValue)) { starts.Add(dc.From.Value); ends.Add(dc.To.Value); }
        foreach (var a in _appts)
        {
            starts.Add(a.Start.TimeOfDay);
            ends.Add(a.Start.TimeOfDay + TimeSpan.FromMinutes(a.Cells * Step));
        }
        var min = starts.Count > 0 ? starts.Min() : TimeSpan.FromHours(8);
        var max = ends.Count > 0 ? ends.Max() : TimeSpan.FromHours(20);
        _dayStart = TimeSpan.FromHours(Math.Floor(min.TotalHours));
        double endHour = Math.Min(24, Math.Ceiling(max.TotalHours));
        if (endHour <= _dayStart.TotalHours) endHour = _dayStart.TotalHours + 1;
        _rows = (int)((endHour - _dayStart.TotalHours) * 60 / Step);

        foreach (var dc in _cols.Where(x => x.From.HasValue))
        {
            dc.RowFrom = (int)Math.Round((dc.From.Value - _dayStart).TotalMinutes / Step);
            dc.RowTo = (int)Math.Round((dc.To.Value - _dayStart).TotalMinutes / Step);
        }

        double viewW = BodyScroll.ActualWidth - SystemParameters.VerticalScrollBarWidth - 2;
        _colW = viewW > 0 ? Math.Max(170, viewW / _cols.Count) : 170;
        double W = _cols.Count * _colW;
        double H = _rows * RowH;

        HeaderCanvas.Width = W + SystemParameters.VerticalScrollBarWidth;
        BodyCanvas.Width = W;
        BodyCanvas.Height = H;
        TimeCanvas.Height = H + SystemParameters.HorizontalScrollBarHeight;

        var gridStrong = B("#B8CACB");
        var gridLight = B("#E1EAEB");
        var offBrush = B("#EDF0F0");

        // Заголовки врачей и фон колонок
        for (int i = 0; i < _cols.Count; i++)
        {
            var c = _cols[i];
            var head = new Border
            {
                Width = _colW, Height = HeaderH, BorderBrush = Brushes.White, BorderThickness = new Thickness(0, 0, 1, 0),
                Padding = new Thickness(6, 3, 6, 3),
                ToolTip = $"{c.Name}\n{c.Spec}, кабинет {c.Cabinet}",
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = c.Name, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12,
                                        TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 34 },
                        new TextBlock { Text = $"{c.Spec} · каб. {c.Cabinet}", Foreground = B("#CDEBED"), FontSize = 11,
                                        TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                }
            };
            Canvas.SetLeft(head, i * _colW);
            HeaderCanvas.Children.Add(head);

            AddRect(BodyCanvas, i * _colW, 0, _colW, H, offBrush);
            if (c.RowFrom >= 0)
                AddRect(BodyCanvas, i * _colW, c.RowFrom * RowH, _colW, (c.RowTo - c.RowFrom) * RowH, Brushes.White);
            else
            {
                var t = new TextBlock { Text = "Не принимает", Foreground = B("#8A9A9C"), FontStyle = FontStyles.Italic, Width = _colW, TextAlignment = TextAlignment.Center };
                Canvas.SetLeft(t, i * _colW); Canvas.SetTop(t, 8);
                BodyCanvas.Children.Add(t);
            }
        }

        // Линии сетки и подписи времени
        for (int r = 0; r <= _rows; r++)
        {
            double y = r * RowH;
            BodyCanvas.Children.Add(new Line { X1 = 0, X2 = W, Y1 = y, Y2 = y, Stroke = r % 4 == 0 ? gridStrong : gridLight, StrokeThickness = 1, IsHitTestVisible = false });
            if (r < _rows)
            {
                var time = _dayStart + TimeSpan.FromMinutes(r * Step);
                bool hour = r % 4 == 0;
                var lbl = new TextBlock
                {
                    Text = $"{(int)time.TotalHours:00}:{time.Minutes:00}", Width = 54, TextAlignment = TextAlignment.Right,
                    FontSize = hour ? 12 : 10, FontWeight = hour ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = hour ? Brushes.Black : B("#7A8A8C")
                };
                Canvas.SetTop(lbl, y + (hour ? 3 : 5));
                TimeCanvas.Children.Add(lbl);
            }
        }
        for (int i = 0; i <= _cols.Count; i++)
            BodyCanvas.Children.Add(new Line { X1 = i * _colW, X2 = i * _colW, Y1 = 0, Y2 = H, Stroke = gridStrong, StrokeThickness = 1, IsHitTestVisible = false });

        // Записи
        _occ = new bool[_cols.Count, _rows];
        foreach (var a in _appts)
        {
            int ci = _cols.FindIndex(c => c.Id == a.DoctorId);
            if (ci < 0) continue;
            int row0 = (int)((a.Start.TimeOfDay - _dayStart).TotalMinutes / Step);
            for (int k = 0; k < a.Cells; k++)
                if (row0 + k >= 0 && row0 + k < _rows) _occ[ci, row0 + k] = true;

            string bg, br;
            switch (a.Status)
            {
                case 2: bg = "#D5F0DA"; br = "#2E8B57"; break;
                case 3: bg = "#E3E6E6"; br = "#8A9A9C"; break;
                case 5: bg = "#F6D5D0"; br = "#B3402F"; break;
                default: bg = "#D6EAF8"; br = "#2E86C1"; break;
            }
            var end = a.Start.AddMinutes(a.Cells * Step);
            string statusName = StatusNames.TryGetValue(a.Status, out var sn) ? sn : "";
            string tip = $"{a.Patient}\n{a.Service}\n{a.Start:HH:mm}–{end:HH:mm}\nСтатус: {statusName}" +
                         (string.IsNullOrWhiteSpace(a.Comment) ? "" : $"\nКомментарий: {a.Comment}");

            UIElement content;
            if (a.Cells == 1)
                content = new TextBlock { Text = $"{a.Start:HH:mm} {a.Patient} — {a.Service}", FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
            else
                content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = $"{a.Start:HH:mm}–{end:HH:mm}  {a.Patient}", FontWeight = FontWeights.SemiBold, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = a.Service, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                };

            var block = new Border
            {
                Width = _colW - 4, Height = a.Cells * RowH - 2, Background = B(bg), BorderBrush = B(br), BorderThickness = new Thickness(1, 1, 1, 1),
                CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 1, 4, 1), Child = content, ToolTip = tip
            };
            Canvas.SetLeft(block, ci * _colW + 2);
            Canvas.SetTop(block, row0 * RowH + 1);
            BodyCanvas.Children.Add(block);
        }

        // Линия текущего времени
        if (_date == DateTime.Today)
        {
            double y = (DateTime.Now.TimeOfDay - _dayStart).TotalMinutes / Step * RowH;
            if (y >= 0 && y <= H)
                BodyCanvas.Children.Add(new Line { X1 = 0, X2 = W, Y1 = y, Y2 = y, Stroke = Brushes.Red, StrokeThickness = 2, IsHitTestVisible = false });
        }

        HintText.Text = _canCreate
            ? "Чтобы создать запись, выделите мышью свободные ячейки в колонке врача (каждая ячейка — 15 минут). Время и услугу можно изменить в открывшемся окне."
            : "Показано ваше расписание. Записывает пациентов регистратор; приём оформляется на вкладке «Список записей».";
    }

    private static void AddRect(Canvas canvas, double x, double y, double w, double h, Brush fill)
    {
        var r = new Rectangle { Width = w, Height = h, Fill = fill, IsHitTestVisible = false };
        Canvas.SetLeft(r, x);
        Canvas.SetTop(r, y);
        canvas.Children.Add(r);
    }

    private void ScrollToWork()
    {
        double y = 0;
        if (_cols.Count > 0)
        {
            if (_date == DateTime.Today)
                y = Math.Max(0, ((DateTime.Now.TimeOfDay - _dayStart).TotalMinutes / Step - 4) * RowH);
            else
            {
                var firstRows = _cols.Where(c => c.RowFrom >= 0).Select(c => c.RowFrom).ToList();
                if (firstRows.Count > 0) y = Math.Max(0, (firstRows.Min() - 1) * RowH);
            }
        }
        Dispatcher.InvokeAsync(() =>
        {
            BodyScroll.ScrollToVerticalOffset(y);
            BodyScroll.ScrollToHorizontalOffset(0);
        }, DispatcherPriority.Loaded);
    }

    private void BodyScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        HeaderScroll.ScrollToHorizontalOffset(e.HorizontalOffset);
        TimeScroll.ScrollToVerticalOffset(e.VerticalOffset);
    }

    private double _lastWidth;
    private void BodyScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_ready || Math.Abs(e.NewSize.Width - _lastWidth) < 1) return;
        _lastWidth = e.NewSize.Width;
        if (_cols.Count > 0) Render();
    }

    // ---------- Выделение ячеек мышью ----------

    private bool InRange(int ci, int row) => ci >= 0 && ci < _cols.Count && row >= 0 && row < _rows;
    private bool IsWorking(int ci, int row) => _cols[ci].RowFrom >= 0 && row >= _cols[ci].RowFrom && row < _cols[ci].RowTo;
    private bool IsPast(int row) => _date.Add(_dayStart).AddMinutes(row * Step) < DateTime.Now;
    private bool IsFree(int ci, int row) => InRange(ci, row) && IsWorking(ci, row) && !_occ[ci, row] && !IsPast(row);

    private void Body_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_cols.Count == 0) return;
        if (!_canCreate) { HintText.Text = "Записывать пациентов может регистратор или администратор."; return; }
        var pos = e.GetPosition(BodyCanvas);
        int ci = (int)(pos.X / _colW), row = (int)(pos.Y / RowH);
        if (!InRange(ci, row)) return;
        if (!IsWorking(ci, row)) { HintText.Text = "Врач не принимает в это время."; return; }
        if (_occ[ci, row]) { HintText.Text = "Эта ячейка уже занята записью."; return; }
        if (IsPast(row)) { HintText.Text = "Нельзя записать пациента на прошедшее время."; return; }

        HintText.Text = "";
        _dragging = true;
        _selCol = ci;
        _selA = _selB = row;
        BodyCanvas.CaptureMouse();
        UpdateSelection();
        e.Handled = true;
    }

    private void Body_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        int row = Math.Clamp((int)(e.GetPosition(BodyCanvas).Y / RowH), 0, _rows - 1);
        int dir = Math.Sign(row - _selA);
        int b = _selA;
        for (int r = _selA + dir; dir != 0 && (dir > 0 ? r <= row : r >= row); r += dir)
        {
            if (!IsFree(_selCol, r)) break;   // упёрлись в занятую ячейку или конец приёма
            b = r;
        }
        if (b != _selB) { _selB = b; UpdateSelection(); }
    }

    private void Body_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        BodyCanvas.ReleaseMouseCapture();

        int lo = Math.Min(_selA, _selB), hi = Math.Max(_selA, _selB);
        if (_selBox != null) { BodyCanvas.Children.Remove(_selBox); _selBox = null; }

        var col = _cols[_selCol];
        var start = _date.Add(_dayStart).AddMinutes(lo * Step);
        var busy = _appts.Where(a => a.DoctorId == col.Id)
                         .Select(a => (Start: a.Start, End: a.Start.AddMinutes(a.Cells * Step)))
                         .ToList();

        var dlg = new SlotDialog(col.Id, col.Name, col.Spec, start, hi - lo + 1,
                                 _date.Add(col.From.Value), _date.Add(col.To.Value), busy)
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true) Reload(false);
    }

    private void UpdateSelection()
    {
        if (_selBox == null)
        {
            _selBox = new Border
            {
                Background = B("#990E7C86"), BorderBrush = B("#0E7C86"), BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(3), IsHitTestVisible = false,
                Child = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(4, 1, 4, 1), TextTrimming = TextTrimming.CharacterEllipsis }
            };
            BodyCanvas.Children.Add(_selBox);
        }
        int lo = Math.Min(_selA, _selB), hi = Math.Max(_selA, _selB), n = hi - lo + 1;
        Canvas.SetLeft(_selBox, _selCol * _colW + 1);
        Canvas.SetTop(_selBox, lo * RowH + 1);
        _selBox.Width = _colW - 2;
        _selBox.Height = n * RowH - 2;
        var t = _date.Add(_dayStart).AddMinutes(lo * Step);
        ((TextBlock)_selBox.Child).Text = $"{t:HH:mm}–{t.AddMinutes(n * Step):HH:mm} ({n * Step} мин)";
    }
}
