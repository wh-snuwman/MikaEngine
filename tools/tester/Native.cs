using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MikaEngine.Tester;

/// 화면에 나타나지 않는 윈도우 데스크톱. 여기서 띄운 창은 보이지도, 최소화되지도, 입력을 뺏지도 않는다.
sealed class HiddenDesktop : IDisposable
{
    public readonly string Name = "MikaTest" + Guid.NewGuid().ToString("N")[..8];
    readonly IntPtr handle;
    readonly IntPtr job;
    readonly bool caged;

    /// caged면 낮은 권한으로 띄운다. 다른 프로그램을 켜지 못하고, Open으로 연 폴더 말고는 사용자의 파일을 쓰지 못한다.
    /// 파일을 읽거나 인터넷을 쓰는 것까지 막지는 못한다
    public HiddenDesktop(bool caged = false)
    {
        this.caged = caged;
        IntPtr rule = 0, ask = 0;
        try
        {
            if (caged)
            {
                // 낮은 권한의 프로그램도 여기에는 창을 만들 수 있게 한다
                using var me = WindowsIdentity.GetCurrent();
                if (!ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:(A;;GA;;;{me.User})(A;;GA;;;SY)S:(ML;;NW;;;LW)", 1, out rule, 0)) throw new Win32Exception();
                ask = Marshal.AllocHGlobal(Marshal.SizeOf<Security>());
                Marshal.StructureToPtr(new Security { Size = Marshal.SizeOf<Security>(), Descriptor = rule }, ask, false);
            }
            handle = CreateDesktopW(Name, null, IntPtr.Zero, 0, 0x10000000, ask);
            if (handle == IntPtr.Zero) throw new Win32Exception();
        }
        finally
        {
            if (ask != 0) Marshal.FreeHGlobal(ask);
            if (rule != 0) LocalFree(rule);
        }
        // 시험 프로그램이 갑자기 꺼져도 띄운 편집기가 남지 않게 한 묶음으로 두고, 쓰던 컴퓨터가 느려지지 않게 우선순위를 낮춘다
        job = CreateJobObjectW(IntPtr.Zero, null);
        var limit = new JobLimit { Flags = 0x2000 | 0x20 | (caged ? 0x8 : 0), Priority = 0x4000, Active = caged ? 1 : 0 };
        if (job == 0 || !SetInformationJobObject(job, 9, ref limit, Marshal.SizeOf<JobLimit>()))
        {
            var why = new Win32Exception();
            Dispose();
            throw why;
        }
    }
    /// 가둔 프로그램이 이 폴더에는 쓸 수 있게 한다. 뒤에 넣는 파일에도 이어진다
    public static void Open(string folder)
    {
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW("S:(ML;OICI;NW;;;LW)", 1, out var rule, 0)) throw new Win32Exception();
        try
        {
            if (!GetSecurityDescriptorSacl(rule, out _, out var label, out _)) throw new Win32Exception();
            int bad = SetNamedSecurityInfoW(folder, 1, 0x10, 0, 0, 0, label);
            if (bad != 0) throw new Win32Exception(bad);
        }
        finally { LocalFree(rule); }
    }
    /// 이 프로그램의 권한을 낮춘 사본
    static IntPtr Low()
    {
        IntPtr mine = 0, low = 0, sid = 0;
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x1 | 0x2 | 0x8 | 0x80, out mine)) throw new Win32Exception();
            if (!DuplicateTokenEx(mine, 0, 0, 2, 1, out low)) throw new Win32Exception();
            if (!ConvertStringSidToSidW("S-1-16-4096", out sid)) throw new Win32Exception();
            var label = new Label { Sid = sid, Attributes = 0x20 };
            if (!SetTokenInformation(low, 25, ref label, Marshal.SizeOf<Label>())) throw new Win32Exception();
            return low;
        }
        catch { if (low != 0) CloseHandle(low); throw; }
        finally
        {
            if (sid != 0) LocalFree(sid);
            if (mine != 0) CloseHandle(mine);
        }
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
        IntPtr size = 0, list = 0, one = 0, token = 0;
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
            // 가둘 때는 콘솔을 아예 만들지 않는다. 콘솔 창구(conhost)도 프로그램 하나로 세기 때문이다
            var line = new StringBuilder($"\"{exe}\" {args}");
            int how = (caged ? 0x8 : 0x08000000) | 0x400 | 0x80000 | 0x4;
            if (caged) token = Low();
            if (!(caged ? CreateProcessAsUserW(token, null, line, 0, 0, true, how, block, folder, ref start, out var info)
                : CreateProcessW(null, line, 0, 0, true, how, block, folder, ref start, out info))) throw new Win32Exception();
            // 묶음에 넣지 못했으면 깨우지 않고 끝낸다
            if (!AssignProcessToJobObject(job, info.Process) || ResumeThread(info.Thread) < 0)
            {
                var why = new Win32Exception();
                TerminateProcess(info.Process, 1);
                CloseHandle(info.Thread);
                CloseHandle(info.Process);
                read.Dispose();
                throw why;
            }
            CloseHandle(info.Thread);
            return new Child(info.Process, info.ProcessId, read);
        }
        finally
        {
            write.Dispose();
            Marshal.FreeHGlobal(block);
            if (list != 0) { DeleteProcThreadAttributeList(list); Marshal.FreeHGlobal(list); }
            if (one != 0) Marshal.FreeHGlobal(one);
            if (token != 0) CloseHandle(token);
        }
    }

    public void Dispose()
    {
        if (job != 0) CloseHandle(job);
        CloseDesktop(handle);
    }

    struct Security { public int Size; public IntPtr Descriptor; public int Inherit; }
    struct Label { public IntPtr Sid; public int Attributes; }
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
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, int version, out IntPtr rule, IntPtr size);
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ConvertStringSidToSidW(string text, out IntPtr sid);
    [DllImport("advapi32", SetLastError = true)] static extern bool GetSecurityDescriptorSacl(IntPtr rule, out bool present, out IntPtr list, out bool byDefault);
    [DllImport("advapi32", CharSet = CharSet.Unicode)] static extern int SetNamedSecurityInfoW(string name, int kind, int what, IntPtr owner, IntPtr group, IntPtr access, IntPtr label);
    [DllImport("advapi32", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
    [DllImport("advapi32", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr token, int access, IntPtr security, int level, int kind, out IntPtr copy);
    [DllImport("advapi32", SetLastError = true)] static extern bool SetTokenInformation(IntPtr token, int kind, ref Label label, int size);
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessAsUserW(IntPtr token, string? app, StringBuilder line, IntPtr ps, IntPtr ts, bool inherit, int flags, IntPtr env, string folder, ref StartupEx start, out ProcessInfo info);
    [DllImport("kernel32")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr at);
    [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr process, int code);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObjectW(IntPtr security, string? name);
    [DllImport("kernel32", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int kind, ref JobLimit limit, int size);
    [DllImport("kernel32", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, ref Security security, int size);
    [DllImport("kernel32")] static extern bool SetHandleInformation(SafeFileHandle h, int mask, int flags);
    [DllImport("kernel32", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);
    [DllImport("kernel32", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, int flags, IntPtr what, IntPtr value, IntPtr size, IntPtr before, IntPtr returned);
    [DllImport("kernel32")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string? app, StringBuilder line, IntPtr ps, IntPtr ts, bool inherit, int flags, IntPtr env, string folder, ref StartupEx start, out ProcessInfo info);
    [DllImport("kernel32", SetLastError = true)] static extern int ResumeThread(IntPtr thread);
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
