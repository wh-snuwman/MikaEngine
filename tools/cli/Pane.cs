using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MikaEngine.Cli;

/// 엔진 창 안의 터미널. 보이지 않는 콘솔에서 프로그램을 돌리고, 화면을 줄 단위로 편집기(src\editor\term.mika)에 보낸다.
///   mikaengine --pane 알림파일 ai|shell 폴더 가로 세로
/// 알림 파일에 포트와 암호를 적어 두면 편집기가 그 포트로 와서 암호부터 보낸다. 이 컴퓨터 안에서만 되고, 편집기가 끊으면 함께 끝난다.
///   편집기로: L 줄 토막들 | C 칸 줄 보임 | H 맨위줄 전체줄 | V 고른글 | O 폴더 | X 코드 | E (한 번에 보낸 것의 끝)
///   편집기가: T 글 | P 붙여넣을글 | K 키 바꿈키 | Z 가로 세로 | W 줄수 | Y 칸 줄 칸 줄
/// 글의 줄바꿈과 역슬래시는 \n, \\ 로 적는다.
static class Pane
{
    public static async Task<int> Run(string[] args)
    {
        if (args.Length < 6) return 2;
        string note = Path.GetFullPath(args[1]), folder = Path.GetFullPath(args[3]);
        // 사본으로 돌린다. 원본이 비어 있어야 엔진을 켜 둔 채로도 새로 빌드할 수 있다
        string self = Environment.ProcessPath!, rooms = Path.Combine(Path.GetDirectoryName(note)!, "pane");
        if (!string.Equals(Path.GetDirectoryName(self), rooms, StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(rooms);
            string mine = Path.Combine(rooms, $"mikaengine-{File.GetLastWriteTimeUtc(self).Ticks:x}.exe");
            foreach (string old in Directory.GetFiles(rooms, "*.exe")) if (old != mine) try { File.Delete(old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (!File.Exists(mine))
            {
                string part = mine + "." + Environment.ProcessId;
                File.Copy(self, part);
                try { File.Move(part, mine); } catch (IOException) { File.Delete(part); }      // 다른 창이 먼저 만들었다
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(mine, args) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.CurrentDirectory })?.Dispose();
            return 0;
        }
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        string pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        File.WriteAllText(note + ".new", $"{((IPEndPoint)listener.LocalEndpoint).Port} {pass}");
        File.Move(note + ".new", note, true);
        using var late = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync(late.Token);
                client.NoDelay = true;
                using var read = new StreamReader(client.GetStream(), new UTF8Encoding(false));
                // 암호를 모르는 쪽에는 아무 말도 하지 않고 끊는다. 웹 페이지가 보내는 HTTP도 여기서 걸린다
                string? first = null;
                try { first = await read.ReadLineAsync(late.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(3), late.Token); } catch (Exception e) when (e is IOException or TimeoutException) { }
                if (first == null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(first), Encoding.UTF8.GetBytes(pass))) continue;
                listener.Stop();
                using var room = new Room(client, read, note + ".ask", args[2] == "ai", folder, Math.Clamp(int.Parse(args[4]), 20, 400), Math.Clamp(int.Parse(args[5]), 3, 200));
                return await room.Go();
            }
        }
        catch (OperationCanceledException) { return 1; }
        finally { listener.Stop(); File.Delete(note); File.Delete(note + ".ask"); }
    }

    /// PowerShell을 켤 때 돌릴 색 입히기. 사용자의 프로필이 프롬프트를 바꿔 두었으면 그것을 쓴다. 명령줄에 넣으므로 큰따옴표를 쓰지 않는다
    static string Colours(string temp)
    {
        // 파일 목록의 이름에 종류마다 색을 넣는 표시 형식
        string view = Path.Combine(temp, "files.format.ps1xml");
        try { File.WriteAllText(view, files, new UTF8Encoding(true)); } catch (IOException) { }      // 다른 창이 쓰는 중이면 그것을 쓴다
        // mikaengine open 폴더 를 어디서나 쓸 수 있게 한다
        string me = Environment.ProcessPath!.Replace("'", "''");
        return $"function global:mikaengine {{ & '{me}' @args }}\n" + """
            $e = [string][char]27
            if ([string]$function:prompt -match 'executionContext.SessionState.Path.CurrentLocation') {
                function global:prompt {
                    $e = [string][char]27; $ok = $?; $at = [string]$executionContext.SessionState.Path.CurrentLocation; $leaf = Split-Path $at -Leaf; $up = $at.Substring(0, $at.Length - $leaf.Length)
                    $mark = if ($ok) { '[38;2;192;132;252m' } else { '[38;2;224;85;97m' }
                    $e + '[38;2;90;200;220mPS ' + $e + '[38;2;125;130;145m' + $up + $e + '[1;38;2;110;170;255m' + $leaf + $e + '[0m' + $e + $mark + ('>' * ($nestedPromptLevel + 1)) + $e + '[0m '
                }
            }
            try {
                $c = @{ Command = '[38;2;240;205;110m'; Parameter = '[38;2;90;200;220m'; String = '[38;2;140;200;120m'; Number = '[38;2;230;160;100m'; Variable = '[38;2;192;132;252m'; Operator = '[38;2;150;155;170m'; Keyword = '[38;2;215;120;200m'; Type = '[38;2;110;170;255m'; Member = '[38;2;110;170;255m'; Comment = '[38;2;110;115;130m'; Error = '[38;2;224;85;97m' }
                foreach ($k in @($c.Keys)) { $c[$k] = $e + $c[$k] }
                Set-PSReadLineOption -Colors $c -ErrorAction Stop
            } catch { }
            try { $host.PrivateData.ErrorBackgroundColor = $host.UI.RawUI.BackgroundColor; $host.PrivateData.WarningBackgroundColor = $host.UI.RawUI.BackgroundColor } catch { }
            try {
                Update-FormatData -PrependPath 'VIEW' -ErrorAction Stop
                # 화면에 내보내는 동안만 켠다. ls > 파일 에는 색이 섞이지 않는다
                function global:Out-Default {
                    [CmdletBinding()] param([switch]$Transcript, [Parameter(ValueFromPipeline = $true)][psobject]$InputObject)
                    begin { $global:MikaShows = $false; $out = { Microsoft.PowerShell.Core\Out-Default @PSBoundParameters }.GetSteppablePipeline($MyInvocation.CommandOrigin); $out.Begin($PSCmdlet) }
                    process { $global:MikaShows = $true; try { $out.Process($_) } finally { $global:MikaShows = $false } }
                    end { $global:MikaShows = $true; try { $out.End() } finally { $global:MikaShows = $false } }
                }
            } catch { }
            Remove-Variable e, c, k -ErrorAction SilentlyContinue
            """.Replace("VIEW", view.Replace("'", "''"));
    }
    const string files = """
        <?xml version="1.0" encoding="utf-8"?>
        <Configuration><ViewDefinitions><View><Name>children</Name>
        <ViewSelectedBy><TypeName>System.IO.DirectoryInfo</TypeName><TypeName>System.IO.FileInfo</TypeName></ViewSelectedBy>
        <GroupBy><ScriptBlock>Split-Path $_.FullName</ScriptBlock><Label>폴더</Label></GroupBy>
        <TableControl><TableHeaders>
        <TableColumnHeader><Label>Mode</Label><Width>7</Width></TableColumnHeader>
        <TableColumnHeader><Label>LastWriteTime</Label><Width>18</Width><Alignment>right</Alignment></TableColumnHeader>
        <TableColumnHeader><Label>Length</Label><Width>12</Width><Alignment>right</Alignment></TableColumnHeader>
        <TableColumnHeader><Label>Name</Label></TableColumnHeader>
        </TableHeaders><TableRowEntries><TableRowEntry><Wrap/><TableColumnItems>
        <TableColumnItem><PropertyName>Mode</PropertyName></TableColumnItem>
        <TableColumnItem><ScriptBlock>$_.LastWriteTime.ToString('yyyy-MM-dd HH:mm')</ScriptBlock></TableColumnItem>
        <TableColumnItem><ScriptBlock>if (-not $_.PSIsContainer) { $_.Length }</ScriptBlock></TableColumnItem>
        <TableColumnItem><ScriptBlock>
        $ink = if ($_.PSIsContainer) { '1;38;2;110;170;255' } else { switch -Regex ($_.Extension) {
            '^\.(mika|py|cs|js|ts|cpp|c|h|ps1|sh)$' { '38;2;192;132;252'; break }
            '^\.(exe|bat|cmd|com|msi)$' { '38;2;140;200;120'; break }
            '^\.(png|jpe?g|bmp|gif|webp|ico|svg|wav|mp3|mp4)$' { '38;2;215;120;200'; break }
            '^\.(json|txt|md|xml|ya?ml|toml|ini|csv)$' { '38;2;240;205;110'; break }
            '^\.(zip|7z|rar|gz|mikaproj)$' { '38;2;224;85;97'; break }
            default { '0' } } }
        # 파일이나 다른 명령으로 보낼 때는 글자만 준다
        if ($global:MikaShows) { [string][char]27 + '[' + $ink + 'm' + $_.Name + [char]27 + '[0m' } else { $_.Name }
        </ScriptBlock></TableColumnItem>
        </TableColumnItems></TableRowEntry></TableRowEntries></TableControl></View></ViewDefinitions></Configuration>
        """;

    sealed class Room : IDisposable
    {
        readonly TcpClient client;
        readonly StreamReader read;
        readonly StreamWriter write;
        readonly string ask;
        readonly Grid grid;
        readonly IntPtr console;
        readonly FileStream keys, screen;
        readonly Child child;
        readonly SemaphoreSlim news = new(0, 1);
        readonly object gate = new();
        readonly List<string> extra = [];       // 화면 말고 보낼 것
        string[] sent = [];
        string cursor = "", span = "";
        int up;                                 // 위로 올려 본 줄 수
        bool over;

        public Room(TcpClient client, StreamReader read, string ask, bool ai, string folder, int wide, int high)
        {
            (this.client, this.read, this.ask, grid) = (client, read, ask, new Grid(wide, high));
            write = new StreamWriter(client.GetStream(), new UTF8Encoding(false), 65536) { NewLine = "\n" };
            Check(CreatePipe(out var inRead, out var inWrite, 0, 0));
            Check(CreatePipe(out var outRead, out var outWrite, 0, 0));
            int hr = CreatePseudoConsole((ushort)wide | high << 16, inRead, outWrite, 0, out console);
            if (hr != 0) throw new Win32Exception(hr);
            inRead.Dispose();
            outWrite.Dispose();
            (keys, screen) = (new FileStream(inWrite, FileAccess.Write, 0), new FileStream(outRead, FileAccess.Read, 0));
            grid.Answer = Type;
            File.Delete(ask);
            string shell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            child = ai ? new(console, $"\"{Environment.ProcessPath}\" \"{folder}\"", Environment.CurrentDirectory, ask) : new(console, $"\"{shell}\" -NoLogo -NoExit -Command \"{Colours(Path.GetDirectoryName(ask)!)}\"", folder, ask);
        }
        public void Dispose()
        {
            child.Kill();
            // 닫는 동안 콘솔이 남은 화면을 마저 쓴다. 그것을 읽는 스레드가 아직 돌고 있어야 끝난다
            ClosePseudoConsole(console);
            keys.Dispose();
            screen.Dispose();
        }
        /// 편집기는 엔진 폴더 안의 게임을 projects/이름 처럼 적는다
        static string Near(string folder)
        {
            string near = Path.GetRelativePath(Environment.CurrentDirectory, Path.GetFullPath(folder));
            return near.StartsWith("..") || Path.IsPathRooted(near) ? folder : near.Replace('\\', '/');
        }
        void Type(string text)
        {
            try { keys.Write(Encoding.UTF8.GetBytes(text)); keys.Flush(); } catch (IOException) { }
        }
        void Wake() { try { news.Release(); } catch (SemaphoreFullException) { } }

        public async Task<int> Go()
        {
            new Thread(Watch) { IsBackground = true }.Start();
            var hears = Task.Run(Hear);
            var gone = Task.Run(() => { child.Wait(); Thread.Sleep(150); lock (gate) { over = true; extra.Add($"X {child.Code}"); } Wake(); });
            try
            {
                while (!hears.IsCompleted)
                {
                    await news.WaitAsync(200);
                    // 글이 쏟아질 때 한 줄마다 보내지 않고 모아서 보낸다
                    await Task.Delay(8);
                    if (File.Exists(ask))
                        try { string to = File.ReadAllText(ask); File.Delete(ask); lock (gate) extra.Add("O " + Pack(Near(to))); } catch (IOException) { }
                    await Show();
                    if (over) break;
                }
                // 끝난 뒤에도 편집기가 읽을 때까지 잠깐 기다린다
                if (over) await Task.WhenAny(hears, Task.Delay(2000));
            }
            catch (IOException) { }     // 편집기가 닫혔다
            return 0;
        }
        void Watch()
        {
            var bytes = new byte[65536];
            var chars = new char[65536];
            var utf = Encoding.UTF8.GetDecoder();
            try
            {
                for (int n; (n = screen.Read(bytes)) > 0;)
                {
                    int got = utf.GetChars(bytes, 0, n, chars, 0);
                    lock (gate)
                    {
                        int was = grid.Count + grid.Dropped;
                        grid.Feed(new string(chars, 0, got));
                        // 위를 보고 있으면 새 줄이 와도 보던 곳에 머문다
                        if (up > 0) up = Math.Min(up + grid.Count + grid.Dropped - was, grid.Top);
                    }
                    Wake();
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { }
        }
        async Task Hear()
        {
            try { while (await read.ReadLineAsync() is { } line) if (line.Length > 0) { Do(line[0], line.Length > 2 ? line[2..] : ""); Wake(); } }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { }
            Wake();
        }
        void Do(char what, string rest)
        {
            int[] n = what is 'K' or 'Z' or 'W' or 'Y' ? [.. rest.Split(' ').Select(p => int.TryParse(p, out int v) ? v : 0), 0, 0, 0, 0] : [];
            lock (gate)
                switch (what)
                {
                    case 'T': up = 0; Type(Clean(Unpack(rest))); break;
                    case 'P':
                        up = 0;
                        string text = Clean(Unpack(rest).Replace("\r\n", "\n"));
                        Type(grid.Pasting ? "\x1b[200~" + text.Replace('\n', '\r') + "\x1b[201~" : text.Replace('\n', '\r'));
                        break;
                    case 'K': up = 0; Type(Key(n[0], n[1])); break;
                    case 'Z':
                        int wide = Math.Clamp(n[0], 20, 400), high = Math.Clamp(n[1], 3, 200);
                        if (wide == grid.Wide && high == grid.High) break;
                        grid.Resize(wide, high);
                        up = 0;
                        ResizePseudoConsole(console, (ushort)wide | high << 16);
                        break;
                    case 'W': up = Math.Clamp(up + n[0], 0, grid.Top); break;
                    case 'Y': extra.Add("V " + Pack(grid.Copy(n[0], n[1] - grid.Dropped, n[2], n[3] - grid.Dropped))); break;
                }
        }
        async Task Show()
        {
            var all = new List<string>();
            lock (gate)
            {
                all.AddRange(extra);
                extra.Clear();
                if (sent.Length != grid.High) sent = new string[grid.High];
                for (int y = 0; y < grid.High; y++)
                {
                    string now = Grid.Runs(grid.Row(grid.Top - up + y));
                    if (now != sent[y]) all.Add($"L {y} {sent[y] = now}");
                }
                string at = $"C {grid.X} {grid.Y + up} {(grid.Shown && grid.Y + up < grid.High ? 1 : 0)}", all2 = $"H {grid.Top - up + grid.Dropped} {grid.Count} {up}";
                if (at != cursor) all.Add(cursor = at);
                if (all2 != span) all.Add(span = all2);
            }
            if (all.Count == 0) return;
            foreach (string l in all) await write.WriteLineAsync(l);
            await write.WriteLineAsync("E");
            await write.FlushAsync();
        }
    }
    static string Pack(string s) => s.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n").Replace("\0", "");
    static string Unpack(string s)
    {
        var b = new StringBuilder();
        for (int i = 0; i < s.Length; i++) b.Append(s[i] != '\\' || i + 1 == s.Length ? s[i] : s[++i] == 'n' ? '\n' : s[i]);
        return b.ToString();
    }
    /// 붙여 넣은 글에 숨은 제어 문자는 뺀다
    static string Clean(string s) => string.Concat(s.Where(c => c >= ' ' && c != '\x7f' || c is '\n' or '\t'));

    /// GLFW 키 번호와 바꿈키(1 Shift, 2 Ctrl, 4 Alt)를 터미널 입력으로. 콘솔이 알아듣는 win32 형식이면 Ctrl+Enter 같은 것도 구별된다
    static string Key(int k, int with)
    {
        int vk = k switch
        {
            256 => 27, 257 or 335 => 13, 258 => 9, 259 => 8, 260 => 45, 261 => 46, 262 => 39, 263 => 37, 264 => 40, 265 => 38, 266 => 33, 267 => 34, 268 => 36, 269 => 35,
            >= 290 and <= 301 => k - 290 + 112, >= 48 and <= 57 or >= 65 and <= 90 or 32 => k,
            45 => 0xBD, 61 => 0xBB, 91 => 0xDB, 92 => 0xDC, 93 => 0xDD, 47 => 0xBF, _ => 0,
        };
        if (vk == 0) return "";
        bool shift = (with & 1) != 0, ctrl = (with & 2) != 0, alt = (with & 4) != 0;
        int c = vk switch { 27 => 27, 13 => ctrl ? 10 : 13, 9 => 9, 8 => ctrl ? 127 : 8, 32 => ctrl ? 0 : 32, >= 65 and <= 90 => ctrl ? vk - 64 : shift ? vk : vk + 32, 0xDB when ctrl => 27, 0xDC when ctrl => 28, 0xDD when ctrl => 29, _ => 0 };
        int state = (shift ? 0x10 : 0) | (ctrl ? 8 : 0) | (alt ? 2 : 0) | (vk is >= 33 and <= 46 ? 0x100 : 0);
        uint scan = MapVirtualKeyW((uint)vk, 0);
        return $"\x1b[{vk};{scan};{c};1;{state};1_\x1b[{vk};{scan};{c};0;{state};1_";
    }

    /// 보이지 않는 콘솔에서 도는 프로그램. 작업(job)으로 묶어서, 이 프로그램이 꺼지면 그 안에서 켠 것도 모두 끝난다
    sealed class Child
    {
        readonly IntPtr process, job;
        public Child(IntPtr console, string command, string folder, string ask)
        {
            job = CreateJobObjectW(0, 0);
            var rule = new Rule { Flags = 0x2000 };
            Check(SetInformationJobObject(job, 9, ref rule, Marshal.SizeOf<Rule>()));
            nint size = 0;
            InitializeProcThreadAttributeList(0, 1, 0, ref size);
            IntPtr list = Marshal.AllocHGlobal(size);
            try
            {
                Check(InitializeProcThreadAttributeList(list, 1, 0, ref size));
                Check(UpdateProcThreadAttribute(list, 0, 0x20016, console, IntPtr.Size, 0, 0));
                var start = new Start { Size = Marshal.SizeOf<Start>(), Flags = 0x100, List = list };
                Environment.SetEnvironmentVariable("MIKA_PANE", ask);
                // 이 터미널은 색을 보인다. 엔진을 켠 프로그램이 잠깐 넣어 둔 NO_COLOR는 물려주지 않고, 사용자가 윈도우에 정해 둔 것만 따른다
                if (Environment.GetEnvironmentVariable("NO_COLOR", EnvironmentVariableTarget.User) == null && Environment.GetEnvironmentVariable("NO_COLOR", EnvironmentVariableTarget.Machine) == null)
                    Environment.SetEnvironmentVariable("NO_COLOR", null);
                // Ctrl+C를 무시하는 설정은 물려받는다. 엔진을 켠 프로그램이 그랬더라도 여기서는 듣게 한다
                SetConsoleCtrlHandler(0, false);
                // 멈춘 채로 만들어 작업에 넣은 다음 돌린다
                Check(CreateProcessW(null, new StringBuilder(command), 0, 0, false, 0x80000 | 0x4 | 0x400, 0, folder, ref start, out var made));
                process = made.Process;
                Check(AssignProcessToJobObject(job, process));
                ResumeThread(made.Thread);
                CloseHandle(made.Thread);
            }
            finally { Marshal.FreeHGlobal(list); }
        }
        public void Wait() => WaitForSingleObject(process, -1);
        public int Code => GetExitCodeProcess(process, out int code) ? code : -1;
        public void Kill() => TerminateJobObject(job, 1);
    }
    static void Check(bool ok) { if (!ok) throw new Win32Exception(); }

    [StructLayout(LayoutKind.Sequential)]
    struct Start
    {
        public int Size; public IntPtr A, Desktop, Title; public int X, Y, W, H, CX, CY, Fill, Flags; public short Show, B; public IntPtr C, In, Out, Error, List;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Made { public IntPtr Process, Thread; public int Id, ThreadId; }
    [StructLayout(LayoutKind.Sequential)]
    struct Rule { public long A, B; public int Flags; public nuint C, D; public int E; public nuint F; public int G, H; public ulong I, J, K, L, M, N; public nuint O, P, Q, R; }
    [DllImport("kernel32", SetLastError = true)] static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, nint security, int size);
    [DllImport("kernel32")] static extern int CreatePseudoConsole(int size, SafeFileHandle input, SafeFileHandle output, int flags, out IntPtr console);
    [DllImport("kernel32")] static extern int ResizePseudoConsole(IntPtr console, int size);
    [DllImport("kernel32")] static extern void ClosePseudoConsole(IntPtr console);
    [DllImport("kernel32", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref nint size);
    [DllImport("kernel32", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr list, int flags, nint what, IntPtr value, nint size, nint a, nint b);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string? app, StringBuilder command, nint a, nint b, bool inherit, int flags, nint env, string folder, ref Start start, out Made made);
    [DllImport("kernel32", SetLastError = true)] static extern IntPtr CreateJobObjectW(nint a, nint name);
    [DllImport("kernel32", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int what, ref Rule rule, int size);
    [DllImport("kernel32", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32")] static extern bool TerminateJobObject(IntPtr job, int code);
    [DllImport("kernel32")] static extern int ResumeThread(IntPtr thread);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32")] static extern int WaitForSingleObject(IntPtr handle, int wait);
    [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr process, out int code);
    [DllImport("kernel32")] static extern bool SetConsoleCtrlHandler(nint handler, bool add);
    [DllImport("user32")] static extern uint MapVirtualKeyW(uint code, uint kind);
}
