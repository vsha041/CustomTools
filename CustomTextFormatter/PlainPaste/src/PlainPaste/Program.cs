using System.ComponentModel;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

internal static class Program
{
    // "Local" means one per signed-in user, not one per computer.
    private const string MutexName = @"Local\PlainPaste.Running";

    /// <summary>0 = done, 1 = it didn't work, 2 = wrong options.</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.System);
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());

        var command = CommandLine.Parse(args);
        if (command.Help || command.Unknown is not null)
        {
            var problem = command.Unknown is null ? "" : $"Unknown option: {command.Unknown}\n\n";
            MessageBox.Show(problem + CommandLine.Usage, "PlainPaste");
            return command.Unknown is null ? 0 : 2;
        }

        if (command.Uninstall) return Uninstall();
        if (command.Exit) return CloseRunningApp() ? 0 : 1;
        if (command.Convert) return ConvertOnce(command);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        if (!isFirst)
        {
            // Windows only lets the running copy come to the front if this one, just started, allows it.
            AllowSetForegroundWindow(ASFW_ANY);
            Broadcast(TrayApp.ShowOptionsMessage);
            return 0;
        }

        using var app = new TrayApp(SettingsStore.ForCurrentUser(), StartupEntry.ForThisApp(), !command.NoIcon);
        Application.Run(app);
        return 0;
    }

    private static int ConvertOnce(CommandLine command)
    {
        var exitCode = 1;
        var window = new MessageWindow();
        using var context = new ApplicationContext();
        // The work waits now and then, so it needs a message loop to come back to this thread.
        SynchronizationContext.Current!.Post(async _ =>
        {
            try
            {
                exitCode = await ConvertAsync();
            }
            catch (Win32Exception)
            {
                // Reported through the exit code.
            }
            finally
            {
                context.ExitThread();
            }
        }, null);
        Application.Run(context);
        window.DestroyHandle();
        return exitCode;

        async Task<int> ConvertAsync()
        {
            var target = GetForegroundWindow();
            if (await Converter.ConvertAsync(window.Handle) == ConvertResult.Busy) return 1;
            var done = !command.Paste
                || await Converter.PasteAsync(target, SettingsStore.ForCurrentUser().Load().PasteTiming);
            if (command.Sound) Sound.Play(wait: true);
            return done ? 0 : 1;
        }
    }

    private static int Uninstall()
    {
        try
        {
            if (!CloseRunningApp()) throw new IOException("PlainPaste is still running.");
            StartupEntry.ForThisApp().Disable();
            SettingsStore.ForCurrentUser().Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"PlainPaste could not be removed completely: {e.Message}", "PlainPaste");
            return 1;
        }
        MessageBox.Show("The settings and the startup entry are gone. You can now delete PlainPaste.exe.", "PlainPaste");
        return 0;
    }

    private static bool CloseRunningApp()
    {
        Broadcast(TrayApp.ExitMessage);
        for (var attempt = 0; attempt < 30; attempt++)
        {
            if (!Mutex.TryOpenExisting(MutexName, out var mutex)) return true;
            mutex.Dispose();
            Thread.Sleep(100);
        }
        return false;
    }

    private static void Broadcast(uint message) => PostMessageW(HWND_BROADCAST, message, 0, 0);
}
