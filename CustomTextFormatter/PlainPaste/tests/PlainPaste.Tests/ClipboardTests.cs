using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using static PlainPaste.NativeMethods;

namespace PlainPaste.Tests;

/// <summary>Uses the real Windows clipboard functions, but on a private clipboard (see below).</summary>
public class ClipboardTests
{
    private static readonly uint Html = RegisterClipboardFormatW("HTML Format");
    private static readonly uint Rtf = RegisterClipboardFormatW("Rich Text Format");
    private static readonly uint HistoryMarker = RegisterClipboardFormatW("CanIncludeInClipboardHistory");
    private static readonly uint ExcludeMarker =
        RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing");

    [Test]
    public void KeepsTheTextAndDropsTheFormatting() => PrivateClipboard.Run(window =>
    {
        const string text = "Kia ora\r\n\tnaïve 😀 “quotes”";
        Put(window, (CF_UNICODETEXT, Text(text)), (Html, "<b>x</b>"u8.ToArray()), (Rtf, "{\\rtf1 x}"u8.ToArray()));

        Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.Converted));

        Assert.That(Encoding.Unicode.GetString(Get(window, CF_UNICODETEXT)!).TrimEnd('\0'), Is.EqualTo(text));
        Assert.That(IsClipboardFormatAvailable(Html), Is.False);
        Assert.That(IsClipboardFormatAvailable(Rtf), Is.False);
        Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.AlreadyPlain));
    });

    [Test]
    public void LeavesContentWithoutTextAlone() => PrivateClipboard.Run(window =>
    {
        var image = RegisterClipboardFormatW("PNG");
        Put(window, (image, [1, 2, 3, 4]));
        Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.NoText));
        Assert.That(Get(window, image)!.Take(4), Is.EqualTo(new byte[] { 1, 2, 3, 4 }));
    });

    [Test]
    public void AnEmptyClipboardIsFine() => PrivateClipboard.Run(window =>
    {
        Put(window);
        Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.NoText));
    });

    [Test]
    public void KeepsPasswordManagerMarkers() => PrivateClipboard.Run(window =>
    {
        Put(window, (CF_UNICODETEXT, Text("secret")), (Html, [1]), (HistoryMarker, new byte[4]), (ExcludeMarker, [1]));
        Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.Converted));
        Assert.That(IsClipboardFormatAvailable(Html), Is.False);
        Assert.That(Get(window, HistoryMarker)!.Take(4), Is.EqualTo(new byte[4]));
        Assert.That(IsClipboardFormatAvailable(ExcludeMarker), Is.True);
    });

    [Test]
    public void ReportsBusyWhileAnotherWindowHasTheClipboardOpen() => PrivateClipboard.Run(window =>
    {
        var other = new MessageWindow();
        Assert.That(OpenClipboard(other.Handle), Is.True);
        try
        {
            Assert.That(PlainTextClipboard.TryConvert(window), Is.EqualTo(ConvertResult.Busy));
        }
        finally
        {
            CloseClipboard();
            other.DestroyHandle();
        }
    });

    private static byte[] Text(string text) => Encoding.Unicode.GetBytes(text + '\0');

    private static void Put(nint window, params (uint Format, byte[] Data)[] items)
    {
        Assert.That(OpenClipboard(window), Is.True);
        EmptyClipboard();
        foreach (var (format, data) in items)
        {
            var memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)data.Length);
            Marshal.Copy(data, 0, GlobalLock(memory), data.Length);
            GlobalUnlock(memory);
            Assert.That(SetClipboardData(format, memory), Is.Not.Zero);
        }
        CloseClipboard();
    }

    private static byte[]? Get(nint window, uint format)
    {
        Assert.That(OpenClipboard(window), Is.True);
        try
        {
            var memory = GetClipboardData(format);
            if (memory == 0) return null;
            var data = new byte[(int)GlobalSize(memory)];
            Marshal.Copy(GlobalLock(memory), data, 0, data.Length);
            GlobalUnlock(memory);
            return data;
        }
        finally
        {
            CloseClipboard();
        }
    }
}

/// <summary>
/// Every Windows "window station" has its own clipboard. Running the tests in a new one keeps them away
/// from what the person at this computer has copied.
/// </summary>
internal static class PrivateClipboard
{
    private const uint AllAccess = 0x000F037F;
    private const uint DesktopAllAccess = 0x000F01FF;

    public static void Run(Action<nint> test)
    {
        ExceptionDispatchInfo? failure = null;
        var original = GetProcessWindowStation();
        var station = CreateWindowStationW(null, 0, AllAccess, 0);
        if (station == 0) throw new Win32Exception();
        if (!SetProcessWindowStation(station)) throw new Win32Exception();
        try
        {
            var desktop = CreateDesktopW("Tests", 0, 0, 0, DesktopAllAccess, 0);
            if (desktop == 0) throw new Win32Exception();
            var thread = new Thread(() =>
            {
                try
                {
                    if (!SetThreadDesktop(desktop)) throw new Win32Exception();
                    var window = new MessageWindow();
                    try { test(window.Handle); }
                    finally { window.DestroyHandle(); }
                }
                catch (Exception e)
                {
                    failure = ExceptionDispatchInfo.Capture(e);
                }
            });
            // Not an STA thread: those start with a hidden window, and then can't change desktop any more.
            thread.Start();
            thread.Join();
            CloseDesktop(desktop);
        }
        finally
        {
            SetProcessWindowStation(original);
            CloseWindowStation(station);
        }
        failure?.Throw();
    }

    [DllImport("user32.dll")]
    private static extern nint GetProcessWindowStation();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetProcessWindowStation(nint station);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowStationW(string? name, uint flags, uint access, nint security);

    [DllImport("user32.dll")]
    private static extern bool CloseWindowStation(nint station);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint access, nint security);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(nint desktop);

    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(nint desktop);
}
