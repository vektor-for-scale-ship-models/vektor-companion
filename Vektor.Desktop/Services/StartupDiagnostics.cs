using System.Runtime.InteropServices;
using System.Text;

namespace Vektor.Desktop.Services;

/// <summary>
/// Keeps startup failures observable even though the desktop project is a WinExe.
/// A failed startup is written to LocalApplicationData/Vektor2/logs/startup.log and,
/// on Windows desktop, surfaced in a native error dialog instead of disappearing.
/// </summary>
public static class StartupDiagnostics
{
    private static readonly object Gate = new();
    private static string _phase = "Process entry";

    public static string CurrentPhase
    {
        get { lock (Gate) return _phase; }
    }

    public static void SetPhase(string phase)
    {
        if (string.IsNullOrWhiteSpace(phase)) return;
        lock (Gate) _phase = phase.Trim();
    }

    public static void RegisterGlobalHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error)
                Write(error, "Unhandled AppDomain exception");
            else
                WriteMessage($"Unhandled AppDomain exception: {args.ExceptionObject}");
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Write(args.Exception, "Unobserved task exception");
        };
    }

    public static void ReportFatal(Exception error, bool showUserMessage)
    {
        var logPath = Write(error, "Fatal startup exception");
        if (!showUserMessage) return;

        var message = new StringBuilder()
            .AppendLine($"{AppInfo.ProductName} could not start.")
            .AppendLine()
            .AppendLine($"Startup phase: {CurrentPhase}")
            .AppendLine($"Error: {error.GetBaseException().Message}")
            .AppendLine()
            .Append("Details were written to:")
            .AppendLine()
            .Append(logPath ?? "the application startup log")
            .ToString();

        if (OperatingSystem.IsWindows())
        {
            try
            {
                _ = MessageBox(IntPtr.Zero, message, $"{AppInfo.ProductName} - Startup error", 0x00000010u);
                return;
            }
            catch
            {
                // Fall through to stderr if native UI cannot be shown.
            }
        }

        try { Console.Error.WriteLine(message); }
        catch { }
    }

    private static string? Write(Exception error, string category)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"[{DateTimeOffset.Now:O}] {category}");
        builder.AppendLine($"Startup phase: {CurrentPhase}");
        builder.AppendLine($"OS: {RuntimeInformation.OSDescription}");
        builder.AppendLine($"Process architecture: {RuntimeInformation.ProcessArchitecture}");
        builder.AppendLine($"Framework: {RuntimeInformation.FrameworkDescription}");
        builder.AppendLine($"Base directory: {AppContext.BaseDirectory}");
        builder.AppendLine();
        builder.AppendLine(error.ToString());
        builder.AppendLine(new string('-', 80));
        return WriteRaw(builder.ToString());
    }

    private static string? WriteMessage(string message) =>
        WriteRaw($"[{DateTimeOffset.Now:O}] {message}{Environment.NewLine}{new string('-', 80)}{Environment.NewLine}");

    private static string? WriteRaw(string text)
    {
        try
        {
            var appData = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.Create);
            var directory = Path.Combine(appData, "Vektor2", "logs");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "startup.log");
            lock (Gate) File.AppendAllText(path, text, Encoding.UTF8);
            return path;
        }
        catch
        {
            return null;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);
}
