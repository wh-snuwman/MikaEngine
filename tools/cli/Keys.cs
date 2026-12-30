using System.Runtime.InteropServices;

namespace MikaEngine.Cli;

/// 윈도우의 클립보드와 음성 입력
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
    /// 윈도우 음성 입력(Win+H)을 연다. 받아쓴 글은 지금 창의 입력 줄에 그대로 들어온다
    public static bool Dictate()
    {
        var keys = new Input[] { Key(0x5B, false), Key(0x48, false), Key(0x48, true), Key(0x5B, true) };
        return SendInput(keys.Length, keys, Marshal.SizeOf<Input>()) == keys.Length;
        static Input Key(ushort vk, bool up) => new() { Type = 1, Vk = vk, Flags = up ? 2u : 0u };
    }
    // 64비트 INPUT 구조체(40바이트)
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input { [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(12)] public uint Flags; }
    [DllImport("user32")] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32")] static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("user32")] static extern uint SendInput(int count, Input[] inputs, int size);
    [DllImport("kernel32")] static extern IntPtr GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32")] static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(IntPtr h);
}
