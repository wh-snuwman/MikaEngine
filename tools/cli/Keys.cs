using System.Runtime.InteropServices;

namespace MikaEngine.Cli;

/// 윈도우의 클립보드
static class Desk
{
    public static string Paste()
    {
        if (!OpenClipboard(0)) return "";
        try
        {
            IntPtr h = GetClipboardData(13), p = h == 0 ? 0 : GlobalLock(h);
            if (p == 0) return "";
            try { return Marshal.PtrToStringUni(p) ?? ""; }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }
    public static void Copy(string text)
    {
        if (!OpenClipboard(0)) return;
        try
        {
            EmptyClipboard();
            IntPtr h = GlobalAlloc(2, (nuint)(text.Length + 1) * 2), p = GlobalLock(h);
            if (p == 0) return;
            Marshal.Copy((text + '\0').ToCharArray(), 0, p, text.Length + 1);
            GlobalUnlock(h);
            SetClipboardData(13, h);
        }
        finally { CloseClipboard(); }
    }
    [DllImport("user32")] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32")] static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("kernel32")] static extern IntPtr GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32")] static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(IntPtr h);
}
