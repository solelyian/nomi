using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Nomi;

public static class NumberModes
{
    public const string Words = "words";
    public const string Proportions = "proportions";
    public const string Figures = "figures";
    public static readonly string[] All = [Words, Proportions, Figures];
}

public sealed class Signal
{
    public int Accepted { get; set; }
    public int Dismissed { get; set; }
}

public sealed record Day(TimeSpan Start, TimeSpan LunchStart, TimeSpan LunchEnd, TimeSpan End)
{
    public static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    public static readonly Day Default = new(new(9, 0, 0), new(12, 30, 0), new(13, 30, 0), new(18, 0, 0));

    public IReadOnlyList<DayOfWeek> Workdays { get; init; } = Weekdays;

    public DateTimeOffset At(DateTimeOffset now, TimeSpan time) =>
        new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, now.Offset).Add(time);

    public double Available(DateTimeOffset now)
    {
        var end = At(now, End);
        var from = At(now, Start) > now ? At(now, Start) : now;
        var total = Math.Max(0, (end - from).TotalMinutes);
        var lunchStart = At(now, LunchStart) > from ? At(now, LunchStart) : from;
        var lunchEnd = At(now, LunchEnd) < end ? At(now, LunchEnd) : end;
        return Math.Max(0, total - Math.Max(0, (lunchEnd - lunchStart).TotalMinutes));
    }

    public DateTimeOffset NextStart(DateTimeOffset now)
    {
        var day = now.Date.AddDays(1);
        for (var i = 0; i < 7 && !Workdays.Contains(day.DayOfWeek); i++) day = day.AddDays(1);
        return new DateTimeOffset(day.Add(Start), now.Offset);
    }
    public bool Valid => Start < LunchStart && LunchStart < LunchEnd && LunchEnd < End;
}

public sealed class Profile
{
    public const int MuteAfter = 3;
    public string Language { get; set; } = "fr";
    public string Name { get; set; } = "";
    public string Theme { get; set; } = "system";
    public string Numbers { get; set; } = NumberModes.Words;
    public string Response { get; set; } = "steps";
    public bool Calm { get; set; } = true;
    public bool Chain { get; set; } = true;
    public string StepSize { get; set; } = "small";
    public TimeSpan DayStart { get; set; } = Day.Default.Start;
    public TimeSpan LunchStart { get; set; } = Day.Default.LunchStart;
    public TimeSpan LunchEnd { get; set; } = Day.Default.LunchEnd;
    public TimeSpan DayEnd { get; set; } = Day.Default.End;
    public string Spacing { get; set; } = "standard";
    public string Motion { get; set; } = "system";
    public string Contrast { get; set; } = "standard";
    public int TextScale { get; set; } = 100;
    public bool Sounds { get; set; }
    public bool Onboarded { get; set; }
    public string OnboardingStep { get; set; } = Onboarding.Steps[0];
    public List<DayOfWeek> WorkingDays { get; set; } = [.. Day.Weekdays];
    public bool TourShown { get; set; }
    public string? AgendaSource { get; set; }
    public bool CheckUpdates { get; set; } = true;
    public bool KeepRunning { get; set; } = true;
    public bool CaptureHotKey { get; set; } = true;
    public bool Notifications { get; set; } = true;
    public bool DueReminders { get; set; } = true;
    public string ReminderLead { get; set; } = ReminderLeads.Start;
    public bool TrayHintShown { get; set; }
    /// Consentement explicite capture d'écran + micro du Focus Call — demandé une
    /// fois, révocable ; jamais présumé. Tant qu'il est faux, aucun appel ne démarre.
    public bool FocusCallConsent { get; set; }
    public DateTimeOffset? UpdateChecked { get; set; }
    public string? LatestVersion { get; set; }
    public List<string> Corrections { get; set; } = [];
    public List<string> Dismissed { get; set; } = [];
    public List<string> Muted { get; set; } = [];
    public Dictionary<string, Signal> Signals { get; set; } = [];

    public Day Day
    {
        get
        {
            var day = new Day(DayStart, LunchStart, LunchEnd, DayEnd);
            return (day.Valid ? day : Day.Default) with { Workdays = WorkingDays.Count > 0 ? WorkingDays : Day.Weekdays };
        }
    }

    public void Normalize()
    {
        if (!Languages.Known(Language)) Language = Languages.Default;
        if (Theme is not ("system" or "light" or "dark")) Theme = "system";
        if (!ReminderLeads.All.Contains(ReminderLead)) ReminderLead = ReminderLeads.Start;
        if (!NumberModes.All.Contains(Numbers)) Numbers = NumberModes.Words;
        if (Response is not ("steps" or "summary")) Response = "steps";
        if (StepSize is not ("small" or "medium")) StepSize = "small";
        if (Spacing is not ("standard" or "airy")) Spacing = "standard";
        if (Motion is not ("system" or "reduced")) Motion = "system";
        if (Contrast is not ("standard" or "strong")) Contrast = "standard";
        TextScale = Math.Clamp((int)Math.Round(TextScale / 5.0) * 5, 90, 130);
        if (!Day.Valid || !new Day(DayStart, LunchStart, LunchEnd, DayEnd).Valid)
            (DayStart, LunchStart, LunchEnd, DayEnd) = (Day.Default.Start, Day.Default.LunchStart, Day.Default.LunchEnd, Day.Default.End);
        Corrections = Corrections.Where(item => !string.IsNullOrWhiteSpace(item)).Select(item => item.Trim()).Distinct().Take(20).ToList();
        Dismissed = Dismissed.Distinct().TakeLast(200).ToList();
        Muted = Muted.Distinct().ToList();
        WorkingDays = WorkingDays.Where(Enum.IsDefined).Distinct().Order().ToList();
        if (WorkingDays.Count == 0) WorkingDays = [.. Day.Weekdays];
        if (!Onboarding.Steps.Contains(OnboardingStep)) OnboardingStep = Onboarding.Steps[0];
        if (AgendaSource is { } source && !Nomi.AgendaSource.Valid(source)) AgendaSource = null;
    }

    public void Record(string kind, bool accepted, string? id = null)
    {
        if (!Signals.TryGetValue(kind, out var signal)) Signals[kind] = signal = new Signal();
        if (accepted) signal.Accepted++;
        else signal.Dismissed++;
        if (id is not null && !Dismissed.Contains(id)) Dismissed.Add(id);
        if (!accepted && signal.Dismissed >= MuteAfter && signal.Dismissed >= signal.Accepted * 3 && !Muted.Contains(kind)) Muted.Add(kind);
        if (accepted) Muted.Remove(kind);
    }

    public void Resume(string kind)
    {
        Muted.Remove(kind);
        Signals.Remove(kind);
    }
}

public sealed class ProfileStore(string? file = null)
{
    public string Path { get; } = file ?? System.IO.Path.Combine(SecureFile.Folder, "profile.json");

    public Profile Load()
    {
        try
        {
            var text = SecureFile.Read(Path);
            var profile = text is null ? new Profile() : JsonSerializer.Deserialize<Profile>(text) ?? new Profile();
            profile.Normalize();
            return profile;
        }
        catch (JsonException)
        {
            SecureFile.SetAside(Path);
            return new Profile();
        }
    }

    public void Save(Profile profile)
    {
        profile.Normalize();
        SecureFile.Write(Path, JsonSerializer.Serialize(profile));
    }
}

public static class SecureFile
{
    private static readonly byte[] Magic = "NOMI1"u8.ToArray();
    private static readonly byte[] Entropy = "Nyne.Nomi.local.v1"u8.ToArray();

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nyne", "Nomi");

    public static bool Encrypts => OperatingSystem.IsWindows();

    public static bool IsEncrypted(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            using var stream = File.OpenRead(path);
            var head = new byte[Magic.Length];
            return stream.Read(head, 0, head.Length) == head.Length && head.AsSpan().SequenceEqual(Magic);
        }
        catch (IOException) { return false; }
    }

    private static readonly HashSet<string> Held = new(StringComparer.OrdinalIgnoreCase);

    public static string? Read(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var bytes = File.ReadAllBytes(path);
                if (!bytes.AsSpan().StartsWith(Magic)) return Encoding.UTF8.GetString(bytes);
                if (!OperatingSystem.IsWindows()) return null;
                var plain = ProtectedData.Unprotect(bytes[Magic.Length..], Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch (CryptographicException)
            {
                SetAside(path);
                return null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (attempt < 3) { Thread.Sleep(80); continue; }
                StartupDiagnostics.Write($"Local file could not be read and is kept: {Path.GetFileName(path)}");
                lock (Held) Held.Add(path);
                return null;
            }
        }
    }

    // A file that cannot be understood is kept beside the new one instead of being overwritten by an empty list.
    public static void SetAside(string path)
    {
        StartupDiagnostics.Write($"Unreadable local file set aside: {Path.GetFileName(path)}");
        try { if (File.Exists(path)) File.Move(path, path + ".unreadable", true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { lock (Held) Held.Add(path); }
    }

    public static void Write(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bool held;
            lock (Held) held = Held.Contains(path);
            if (held)
            {
                if (File.Exists(path)) File.Copy(path, path + ".unreadable", true);
                lock (Held) Held.Remove(path);
            }
            var plain = Encoding.UTF8.GetBytes(text);
            var data = OperatingSystem.IsWindows()
                ? [.. Magic, .. ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser)]
                : plain;
            var temporary = path + ".tmp";
            File.WriteAllBytes(temporary, data);
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException)
        {
            StartupDiagnostics.Write($"Local file not saved: {Path.GetFileName(path)} ({error.GetType().Name})");
        }
    }

    public static void Delete(string path)
    {
        foreach (var file in new[] { path, path + ".tmp", path + ".unreadable" })
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}

public static class Readable
{
    private static string L(string language, string key) => Catalog.Label(language, key);

    public static string Figures(double minutes)
    {
        var total = (int)Math.Round(Math.Max(0, minutes));
        return total < 60 ? $"{total} min" : total % 60 == 0 ? $"{total / 60} h" : $"{total / 60} h {total % 60:00}";
    }

    public static string Duration(double minutes, string mode, string language)
    {
        var value = Math.Max(0, minutes);
        if (mode == NumberModes.Figures) return Figures(value);
        if (mode == NumberModes.Proportions)
        {
            if (value < 8) return L(language, "rdFewMinutes");
            var quarters = (int)Math.Max(1, Math.Round(value / 15));
            return L(language, quarters switch
            {
                <= 8 => $"rdQuarter{quarters}",
                <= 11 => "rdQuarter11",
                <= 14 => "rdQuarter14",
                _ => "rdQuarterMore"
            });
        }
        return L(language, value switch
        {
            < 1 => "rdNothing",
            <= 10 => "rdVeryShort",
            <= 25 => "rdShort",
            <= 50 => "rdMedium",
            <= 100 => "rdLong",
            <= 200 => "rdHalfDay",
            _ => "rdMostDay"
        });
    }

    public static string Fraction(double ratio, string language) => L(language, ratio switch
    {
        <= 0.02 => "rfNone",
        < 0.18 => "rfSmall",
        < 0.29 => "rfQuarter",
        < 0.42 => "rfThird",
        < 0.58 => "rfHalf",
        < 0.71 => "rfTwoThirds",
        < 0.86 => "rfThreeQuarters",
        < 0.98 => "rfAlmost",
        <= 1.02 => "rfAll",
        _ => "rfMore"
    });

    public static string Clock(DateTimeOffset time, DateTimeOffset now, string mode, string language, Day day)
    {
        if (mode == NumberModes.Figures) return time.ToString(language == "fr" ? "H' h 'mm" : "HH:mm", CultureInfo.InvariantCulture);
        var t = time.TimeOfDay;
        if (time.Date != now.Date)
        {
            var part = L(language, t < day.LunchStart ? "rcMorning" : t < day.End ? "rcAfternoon" : "rcEvening");
            if (time.Date == now.Date.AddDays(1)) return string.Format(L(language, "rcTomorrow"), part);
            if (time.Date == now.Date.AddDays(-1)) return string.Format(L(language, "rcYesterday"), part);
            var culture = Languages.Get(language).Culture;
            return time.Date < now.Date
                ? time.ToString(culture.DateTimeFormat.MonthDayPattern, culture)
                : string.Format(L(language, "rcWeekday"), time.ToString("dddd", culture), part);
        }
        if (Math.Abs((time - now).TotalMinutes) <= 5) return L(language, "rcNow");
        if (t < day.Start) return L(language, "rcEarly");
        if (t >= day.LunchStart && t < day.LunchEnd) return L(language, "rcLunch");
        if (t > day.End) return L(language, (t - day.End).TotalMinutes > 120 ? "rcLateEvening" : "rcAfterDay");
        var morning = t < day.LunchStart;
        var (from, to) = morning ? (day.Start, day.LunchStart) : (day.LunchEnd, day.End);
        var share = (t - from).TotalMinutes / Math.Max(1, (to - from).TotalMinutes);
        var period = morning ? "Morning" : "Afternoon";
        if (mode == NumberModes.Proportions)
        {
            var step = (int)Math.Round(share * 4) switch { 0 => "Start", 1 => "Quarter", 2 => "Half", 3 => "ThreeQuarters", _ => "End" };
            return L(language, $"rc{step}{period}");
        }
        if (!morning && (t - day.LunchEnd).TotalMinutes <= 45) return L(language, "rcAfterLunch");
        if (morning && (day.LunchStart - t).TotalMinutes <= 30) return L(language, "rcBeforeLunch");
        if (!morning && (day.End - t).TotalMinutes <= 30) return L(language, "rcBeforeEnd");
        return L(language, (share < 0.34 ? "rcEarly" : share < 0.67 ? "rcMid" : "rcLate") + period);
    }

    public static string Span(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, string mode, string language, Day day) =>
        mode == NumberModes.Figures
            ? $"{start.ToString("HH:mm", CultureInfo.InvariantCulture)} – {end.ToString("HH:mm", CultureInfo.InvariantCulture)}"
            : Clock(start, now, mode, language, day);

    public static string Pace(double ratio, string language) => L(language, ratio switch
    {
        < 0.85 => "rpFaster",
        <= 1.15 => "rpOnTarget",
        <= 1.5 => "rpLonger",
        _ => "rpMuchLonger"
    });

    public static string Instruction(string mode, string language)
    {
        var exact = L(language, "rxExact");
        return mode switch
        {
            NumberModes.Words => $"Number display preference: words. Express times as landmarks of the day (before lunch, mid-afternoon, end of the day), durations as everyday words (a short while, a medium stretch) and amounts or percentages as plain comparisons. Never change a value. Finish with one short line starting with {exact} that lists every exact figure used.",
            NumberModes.Proportions => $"Number display preference: proportions. Express times as positions within the morning or afternoon, durations as fractions of an hour, and amounts or percentages as fractions of a whole (a quarter, about two thirds). Never change a value. Finish with one short line starting with {exact} that lists every exact figure used.",
            _ => ""
        };
    }
}
