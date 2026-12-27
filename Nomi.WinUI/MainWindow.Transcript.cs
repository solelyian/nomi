using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Nomi;

// Live transcription: the microphone feeds the local Whisper model, each utterance lands here timestamped. Nothing leaves the PC.
public sealed partial class MainWindow
{
    private sealed record TranscriptLine(TimeSpan At, string Text);

    private readonly List<TranscriptLine> transcriptLines = [];
    private Microphone? transcriptMic;
    private CancellationTokenSource? transcriptRun;
    private DispatcherTimer? transcriptTicker;
    private DateTimeOffset? transcriptStarted;
    private TextBlock? transcriptClock;
    private bool transcriptRunning;
    private int transcriptSegments;
    private bool transcriptBusy => transcriptSegments > 0;
    private string transcriptMessage = "";

    private readonly List<Border> transcriptWave = [];

    private void BuildTranscript()
    {
        TranscriptBody.Children.Clear();
        var titles = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 6) };
        titles.Children.Add(Heading(T("transcript")));
        var intro = Text(T("transcriptIntro"), tier.Body, "NomiInk2");
        intro.TextWrapping = TextWrapping.WrapWholeWords;
        intro.MaxWidth = tier.Body * 48;
        intro.HorizontalAlignment = HorizontalAlignment.Left;
        titles.Children.Add(intro);
        TranscriptBody.Children.Add(titles);

        var grid = new Grid { ColumnSpacing = 22 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var ready = Microphone.Available;
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var record = new Button
        {
            Width = 72, Height = 72, CornerRadius = new CornerRadius(36), Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = Palette("NomiAccent"), Foreground = Palette("NomiAccentInk"), VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = ready, Content = new FontIcon { Glyph = transcriptRunning ? "\uE71A" : "\uE720", FontSize = 28 }
        };
        foreach (var state in new[] { "PointerOver", "Pressed" })
        {
            record.Resources[$"ButtonBackground{state}"] = Palette("NomiAccentHi");
            record.Resources[$"ButtonForeground{state}"] = Palette("NomiAccentInk");
            record.Resources[$"ButtonBorderBrush{state}"] = clear;
        }
        var action = transcriptRunning ? "transcriptStop" : speech.HasModel ? "transcriptStart" : "transcriptDownload";
        AutomationProperties.SetName(record, T(action));
        AutomationProperties.SetAutomationId(record, speech.HasModel || transcriptRunning ? "TranscriptToggle" : "TranscriptDownload");
        ToolTipService.SetToolTip(record, T(action));
        record.Click += async (_, _) =>
        {
            if (speech.HasModel || transcriptRunning) await TranscriptToggle();
            else await TranscriptDownload();
        };
        grid.Children.Add(record);

        var side = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var status = !ready ? T("micUnavailable")
            : transcriptRunning ? T(transcriptBusy ? "transcriptTranscribing" : "transcriptListening")
            : !speech.HasModel ? T("transcriptNeedModel")
            : T(transcriptLines.Count > 0 ? "transcriptStopped" : "transcriptIdle");
        var brow = Brow(status, ready ? "NomiAccent" : "NomiInk3");
        transcriptClock = null;
        if (transcriptRunning)
        {
            transcriptClock = Text(transcriptStarted is { } at ? Clock((Now - at).TotalSeconds) : "", tier.Label, "NomiInk2");
            transcriptClock.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
            transcriptClock.VerticalAlignment = VerticalAlignment.Center;
            brow.Children.Add(transcriptClock);
        }
        side.Children.Add(brow);
        var wave = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Height = 48, Margin = new Thickness(0, 3, 0, 2) };
        AutomationProperties.SetAccessibilityView(wave, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        transcriptWave.Clear();
        for (var index = 0; index < 56; index++)
        {
            var bar = new Border { Width = 5, Height = 6, CornerRadius = new CornerRadius(3), Background = Palette(transcriptRunning ? "NomiAccent" : "NomiLineStrong"), VerticalAlignment = VerticalAlignment.Center };
            transcriptWave.Add(bar);
            wave.Children.Add(bar);
        }
        side.Children.Add(wave);
        if (transcriptMessage.Length > 0)
        {
            var message = Text(transcriptMessage, tier.Label, "NomiAccent");
            message.TextWrapping = TextWrapping.WrapWholeWords;
            message.Margin = new Thickness(0, 0, 0, 10);
            side.Children.Add(message);
        }
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var summarize = Chip(T("transcriptSummarize"), "NomiChip", null, "TranscriptSummarize");
        summarize.Click += async (_, _) => await AskTranscript("transcriptSummarizePrompt");
        var tasks = Chip(T("transcriptTasks"), "NomiChip", null, "TranscriptTasks");
        tasks.Click += async (_, _) => await AskTranscript("transcriptTasksPrompt");
        summarize.IsEnabled = tasks.IsEnabled = transcriptLines.Count > 0 && !transcriptRunning && !transcriptBusy;
        actions.Children.Add(summarize);
        actions.Children.Add(tasks);
        HeroButtons(actions);
        side.Children.Add(actions);
        Grid.SetColumn(side, 1);
        grid.Children.Add(side);
        TranscriptBody.Children.Add(LitCard(grid, "TranscriptControl", T("transcript"), new Thickness(24, 20, 24, 20)));

        if (transcriptLines.Count == 0)
        {
            var empty = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, Padding = new Thickness(20, 34, 20, 34) };
            var orbit = new Grid { Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Center };
            orbit.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Stroke = Palette("NomiLineStrong"), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 3, 3 } });
            orbit.Children.Add(new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 18, Height = 18, Fill = Palette("NomiAccent") });
            empty.Children.Add(orbit);
            var title = Text(T("transcriptEmptyTitle"), tier.Body);
            title.FontWeight = FontWeights.SemiBold;
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(0, 4, 0, 0);
            AutomationProperties.SetHeadingLevel(title, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
            empty.Children.Add(title);
            var note = Text(T("transcriptEmpty"), tier.Label, "NomiInk2");
            note.TextAlignment = TextAlignment.Center;
            note.TextWrapping = TextWrapping.WrapWholeWords;
            note.MaxWidth = tier.Body * 36;
            empty.Children.Add(note);
            var none = new Border { Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Child = empty };
            Mark(none, "TranscriptLines", T("transcriptLines"));
            TranscriptBody.Children.Add(none);
            return;
        }
        var lines = new StackPanel { Spacing = 4 };
        AutomationProperties.SetName(lines, string.Format(CultureInfo.CurrentCulture, T("transcriptSegments"), transcriptLines.Count));
        foreach (var line in transcriptLines)
        {
            var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var at = Text(Stamp(line.At), 12, "NomiInk3");
            at.FontFamily = (FontFamily)Application.Current.Resources["NomiMono"];
            at.Margin = new Thickness(0, 2, 0, 0);
            row.Children.Add(at);
            var body = Text(line.Text, tier.Body);
            body.TextWrapping = TextWrapping.WrapWholeWords;
            Grid.SetColumn(body, 1);
            row.Children.Add(body);
            lines.Children.Add(row);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(12, 4, 12, 4) };
        var copy = Chip(T("transcriptCopy"), "NomiChip", null, "TranscriptCopy");
        copy.Click += (_, _) => transcriptMessage = CopyResponse(TranscriptText());
        var save = Chip(T("transcriptSave"), "NomiChip", null, "TranscriptSave");
        save.Click += async (_, _) => await TranscriptSave();
        var wipe = Chip(T("transcriptClear"), "NomiGhost", null, "TranscriptClear");
        wipe.Click += (_, _) => { transcriptLines.Clear(); transcriptMessage = ""; RefreshTranscript(); };
        buttons.Children.Add(copy);
        buttons.Children.Add(save);
        buttons.Children.Add(wipe);
        lines.Children.Add(buttons);
        var card = new Border { Background = Palette("NomiSurface"), BorderBrush = Palette("NomiLine"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(8), Child = lines };
        Mark(card, "TranscriptLines", T("transcriptLines"));
        TranscriptBody.Children.Add(card);
    }

    private static string Stamp(TimeSpan at) => at.ToString(at.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss", CultureInfo.InvariantCulture);

    private async Task AskTranscript(string prompt)
    {
        if (transcriptLines.Count == 0) return;
        var name = $"{T("transcriptLines")}.txt";
        var text = TranscriptText();
        var draft = nomiDocuments.Where(document => document.Name != name).ToList();
        nomiDocuments.Clear();
        var budget = DocumentText.MaxTotal - System.Text.Encoding.UTF8.GetByteCount(T(prompt)) - 1_000;
        var cut = Math.Min(text.Length, DocumentText.MaxCharacters);
        while (cut > 0 && System.Text.Encoding.UTF8.GetByteCount(text.AsSpan(0, cut)) > budget) cut -= Math.Max(1, cut / 20);
        if (cut > 0 && char.IsHighSurrogate(text[cut - 1])) cut--;
        nomiDocuments.Add(new AttachedDocument(name, text[..cut], cut < text.Length));
        var sending = SendNomi(T(prompt));
        nomiDocuments.RemoveAll(document => document.Name == name);
        nomiDocuments.InsertRange(0, draft);
        if (view == "nomi") BuildNomi();
        await sending;
    }

    private string TranscriptText() =>
        string.Join("\n", transcriptLines.Select(line => $"[{line.At:hh\\:mm\\:ss}] {line.Text}"));

    private void RefreshTranscript()
    {
        if (view == "transcript") BuildTranscript();
    }

    private async Task TranscriptDownload()
    {
        transcriptMessage = T("transcriptLoading");
        RefreshTranscript();
        await PrepareSpeech(true);
        transcriptMessage = speech.HasModel ? "" : T("speech-missing");
        RefreshTranscript();
    }

    private async Task TranscriptToggle()
    {
        if (transcriptRunning) { TranscriptStop(); return; }
        transcriptMessage = "";
        if (!Microphone.Available)
        {
            transcriptMessage = T("micUnavailable");
            RefreshTranscript();
            return;
        }
        if (!speech.HasModel)
        {
            transcriptMessage = T("transcriptNeedModel");
            RefreshTranscript();
            return;
        }
        transcriptMessage = T("transcriptLoading");
        RefreshTranscript();
        try { await speech.PrepareAsync(false, null, CancellationToken.None); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            transcriptMessage = Label(error is InferenceException known ? known.Message : "speech-missing");
            RefreshTranscript();
            return;
        }
        transcriptMessage = "";
        transcriptRun?.Cancel();
        transcriptRun = new CancellationTokenSource();
        if (transcriptMic is null)
        {
            transcriptMic = new Microphone();
            transcriptMic.SpeechStarted += () => DispatcherQueue.TryEnqueue(() => { if (transcriptRunning) RefreshTranscript(); });
            transcriptMic.Utterance += samples => DispatcherQueue.TryEnqueue(async () => await TranscriptSegment(samples));
            transcriptMic.Failed += _ => DispatcherQueue.TryEnqueue(() => { transcriptMessage = T("micError"); TranscriptStop(); });
        }
        transcriptStarted = Now;
        transcriptRunning = transcriptMic.Start();
        if (!transcriptRunning) transcriptMessage = T("micUnavailable");
        else
        {
            transcriptTicker ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            transcriptTicker.Tick -= TranscriptTick;
            transcriptTicker.Tick += TranscriptTick;
            transcriptTicker.Start();
        }
        RefreshTranscript();
    }

    private void TranscriptTick(object? sender, object args)
    {
        if (transcriptClock is not null && transcriptStarted is { } at)
            transcriptClock.Text = Clock((Now - at).TotalSeconds);
        if (transcriptRunning && motion)
            foreach (var bar in transcriptWave) bar.Height = 6 + Random.Shared.Next(0, transcriptBusy ? 8 : 36);
    }

    private async Task TranscriptSegment(float[] samples)
    {
        if (transcriptStarted is null)
        {
            Array.Clear(samples);
            return;
        }
        try
        {
            transcriptSegments++;
            RefreshTranscript();
            var text = await speech.TranscribeAsync(samples, language, transcriptRun?.Token ?? CancellationToken.None);
            if (text.Length > 0 && transcriptStarted is { } started) transcriptLines.Add(new(Now - started, text));
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (error is not InferenceException) StartupDiagnostics.Write($"Transcript speech: {error.GetType().Name} (0x{error.HResult:X8})");
        }
        finally
        {
            transcriptSegments--;
            Array.Clear(samples);
        }
        RefreshTranscript();
    }

    private void TranscriptStop()
    {
        transcriptRunning = false;
        transcriptTicker?.Stop();
        var tail = transcriptMic?.Finish();
        transcriptMic?.Stop();
        if (tail is { Length: > 0 } rest) _ = TranscriptSegment(rest);
        if (focusState == "idle") _ = speech.UnloadAsync();
        RefreshTranscript();
        BuildRail();
    }

    private async Task TranscriptSave()
    {
        var picker = new FileSavePicker { SuggestedFileName = $"transcription-{Now:yyyy-MM-dd-HHmm}" };
        picker.FileTypeChoices.Add("Text", [".txt"]);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        StorageFile? file;
        try { file = await picker.PickSaveFileAsync(); }
        catch (Exception error) when (error is not OutOfMemoryException) { return; }
        if (file is null) return;
        try
        {
            await Windows.Storage.FileIO.WriteTextAsync(file, TranscriptText());
            transcriptMessage = T("transcriptSaved");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            transcriptMessage = T("transcriptSaveError");
        }
        RefreshTranscript();
    }
}
