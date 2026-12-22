using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MikaEngine.Tester;

/// 화면에 나타나지 않는 윈도우 데스크톱. 여기서 띄운 창은 보이지도, 최소화되지도, 입력을 뺏지도 않는다.
sealed class HiddenDesktop : IDisposable
{
    public readonly string Name = "MikaTest" + Guid.NewGuid().ToString("N")[..8];
    readonly IntPtr handle;
    readonly IntPtr job;

    public HiddenDesktop()
    {
        handle = CreateDesktopW(Name, null, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (handle == IntPtr.Zero) throw new Win32Exception();
        // 시험 프로그램이 갑자기 꺼져도 띄운 편집기가 남지 않게 한 묶음으로 두고, 쓰던 컴퓨터가 느려지지 않게 우선순위를 낮춘다
        job = CreateJobObjectW(IntPtr.Zero, null);
        var limit = new JobLimit { Flags = 0x2000 | 0x20, Priority = 0x4000 };
        SetInformationJobObject(job, 9, ref limit, Marshal.SizeOf<JobLimit>());
    }

    public Child Start(string exe, string args, string folder, IDictionary<string, string>? extra = null)
    {
        var inherit = new Security { Size = Marshal.SizeOf<Security>(), Inherit = 1 };
        if (!CreatePipe(out var read, out var write, ref inherit, 1 << 16)) throw new Win32Exception();
        SetHandleInformation(read, 1, 0);
        var env = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables()) env[(string)e.Key] = (string)e.Value!;
        if (extra != null) foreach (var (k, v) in extra) env[k] = v;
        IntPtr block = Marshal.StringToHGlobalUni(string.Concat(env.Select(e => $"{e.Key}={e.Value}\0")) + "\0");
        IntPtr size = 0, list = 0, one = 0;
        try
        {
            // 출력 통로 하나만 물려준다. 다 물려주면 동시에 띄운 다른 시험의 통로가 섞여 끝을 알 수 없다
            InitializeProcThreadAttributeList(0, 1, 0, ref size);
            list = Marshal.AllocHGlobal(size);
            if (!InitializeProcThreadAttributeList(list, 1, 0, ref size)) throw new Win32Exception();
            one = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(one, write.DangerousGetHandle());
            if (!UpdateProcThreadAttribute(list, 0, 0x20002, one, IntPtr.Size, 0, 0)) throw new Win32Exception();
            var start = new StartupEx();
            start.Info.Size = Marshal.SizeOf<StartupEx>();
            start.Info.Desktop = "WinSta0\\" + Name;
            start.Info.Flags = 0x100;
            start.Info.Out = start.Info.Err = write.DangerousGetHandle();
            // 콘솔 없음, 유니코드 환경, 넓힌 시작 정보, 멈춘 채 시작(묶음에 넣은 뒤 깨운다)
            if (!CreateProcessW(null, new StringBuilder($"\"{exe}\" {args}"), 0, 0, true, 0x08000000 | 0x400 | 0x80000 | 0x4, block, folder, ref start, out var info)) throw new Win32Exception();
            AssignProcessToJobObject(job, info.Process);
            ResumeThread(info.Thread);
            CloseHandle(info.Thread);
            return new Child(info.Process, info.ProcessId, read);
        }
        finally
        {
            write.Dispose();
            Marshal.FreeHGlobal(block);
            if (list != 0) { DeleteProcThreadAttributeList(list); Marshal.FreeHGlobal(list); }
            if (one != 0) Marshal.FreeHGlobal(one);
        }
    }

    public void Dispose()
    {
        CloseHandle(job);
        CloseDesktop(handle);
    }

    struct Security { public int Size; public IntPtr Descriptor; public int Inherit; }
    struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup
    {
        public int Size; public string? Reserved, Desktop, Title;
        public int X, Y, W, H, CharsX, CharsY, Fill, Flags; public short Show, Extra; public IntPtr ExtraData, In, Out, Err;
    }
    struct StartupEx { public Startup Info; public IntPtr List; }
    struct JobLimit
    {
        public long ProcessTime, JobTime; public int Flags; public nint Least, Most; public int Active; public nint Affinity; public int Priority, Scheduling;
        public ulong R1, R2, R3, R4, R5, R6; public nuint ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }

    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, string? device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32")] static extern bool CloseDesktop(IntPtr h);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr security, string? name);
    [DllImport("kernel32")] static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimit limit, int size);
    [DllImport("kernel32")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, ref Security security, int size);
    [DllImport("kernel32")] static extern bool SetHandleInformation(SafeFileHandle h, int mask, int flags);
    [DllImport("kernel32", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, int flags, IntPtr what, IntPtr value, IntPtr size, IntPtr before, IntPtr returned);
    [DllImport("kernel32")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string? app, StringBuilder line, IntPtr ps, IntPtr ts, bool inherit, int flags, IntPtr env, string folder, ref StartupEx start, out ProcessInfo info);
    [DllImport("kernel32")] static extern int ResumeThread(IntPtr thread);
    [DllImport("kernel32")] internal static extern bool CloseHandle(IntPtr h);
}

/// 숨은 데스크톱에서 도는 프로그램 하나
sealed class Child(IntPtr process, int id, SafeFileHandle output) : IDisposable
{
    public int Id => id;
    public readonly StreamReader Output = new(new FileStream(output, FileAccess.Read), new UTF8Encoding(false));
    public bool Wait(int ms) => WaitForSingleObject(process, ms) == 0;
    public int ExitCode { get { GetExitCodeProcess(process, out int code); return code; } }
    public void Kill() { try { using var p = Process.GetProcessById(id); p.Kill(true); } catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { } }
    public void Dispose() { if (!Wait(0)) Kill(); Output.Dispose(); HiddenDesktop.CloseHandle(process); }

    [DllImport("kernel32")] static extern int WaitForSingleObject(IntPtr h, int ms);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
}
