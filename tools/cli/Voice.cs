using System.Runtime.InteropServices;
using Whisper.net;

namespace MikaEngine.Cli;

/// 마이크로 말한 것을 이 PC의 Whisper로 받아쓴다. 소리는 밖으로 나가지도 저장되지도 않는다
sealed class Voice
{
    const int Rate = 16000;
    public const string FileName = "ggml-large-v3-turbo-q5_0.bin";
    public const string Source = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/" + FileName;
    public static string Model => Environment.GetEnvironmentVariable("MIKA_CLI_MODEL") is { Length: > 0 } set ? set : Path.Combine(Engine.Home, ".mika", "models", FileName);

    // 모델은 한 번만 불러온다. 앞선 받아쓰기가 끝나기 전에 다시 켜도 겹쳐 쓰지 않게 문을 둔다
    static readonly SemaphoreSlim gate = new(1, 1);
    static WhisperFactory? factory;
    static WhisperProcessor? quick, full;

    /// 지금까지 받아쓴 글
    public volatile string Text = "";
    public volatile bool Ready;             // 모델을 다 불러왔다
    public volatile string Error = "";
    public bool Ending => ending;
    public bool Done => work.IsCompleted;
    /// 요즘의 소리 크기. 0..1
    public float[] Levels { get { lock (queue) return [.. levels]; } }
    /// 말소리를 한 번이라도 들었다
    public volatile bool Heard;

    volatile bool ending, cancelled;
    float noise = 0.002f;
    readonly List<(float[] Samples, bool Voiced)> queue = [];
    readonly Queue<float> levels = new();
    readonly Task work, capture;

    public Voice()
    {
        string wav = Environment.GetEnvironmentVariable("MIKA_CLI_VOICE") ?? "";      // 시험에서는 마이크 대신 wav 파일을 듣는다
        capture = Task.Factory.StartNew(() => Capture(wav), TaskCreationOptions.LongRunning);
        work = Task.Run(Listen);
    }
    public void End() => ending = true;
    public void Cancel() => (cancelled, ending) = (true, true);

    void Hear(float[] samples)
    {
        double sum = 0;
        foreach (float v in samples) sum += v * v;
        float rms = (float)Math.Sqrt(sum / Math.Max(1, samples.Length));
        // 주변 소음의 3배를 넘으면 말소리로 본다. 작게 잡히는 마이크도 들을 수 있다
        noise = Math.Clamp(Math.Min(noise * 1.02f, rms), 0.0005f, 0.01f);
        bool voiced = rms > Math.Max(0.004f, noise * 3);
        if (voiced) Heard = true;
        lock (queue)
        {
            queue.Add((samples, voiced));
            levels.Enqueue(Math.Clamp((float)Math.Sqrt(rms) * 2.5f - 0.1f, 0, 1));
            while (levels.Count > 16) levels.Dequeue();
        }
    }

    async Task Listen()
    {
        try
        {
            await gate.WaitAsync();
            try
            {
                if (factory == null)
                {
                    factory = WhisperFactory.FromPath(Model);
                    quick = Build(768);
                    full = Build(0);
                    // 처음 한 번은 그래픽 카드 준비에 몇 초가 걸린다
                    await foreach (var _ in quick.ProcessAsync(new float[Rate])) { }
                }
            }
            finally { gate.Release(); }
            Ready = true;

            var sound = new List<float>();
            string kept = "";
            bool speech = false, fresh = false;
            int quiet = 0, seen = 0;
            while (!cancelled)
            {
                bool last = ending;
                if (last) await capture;
                lock (queue)
                {
                    foreach (var (samples, voiced) in queue)
                    {
                        sound.AddRange(samples);
                        if (voiced) (speech, fresh, quiet) = (true, true, 0);
                        else quiet += samples.Length;
                    }
                    queue.Clear();
                }
                // 말하기 전의 조용한 부분은 버린다
                if (!speech && sound.Count > Rate / 2) sound.RemoveRange(0, sound.Count - Rate / 2);
                bool pause = quiet >= Rate * 8 / 10 || sound.Count >= Rate * 18;
                if (speech && (fresh && sound.Count - seen >= Rate / 2 || (pause || last) && fresh))
                {
                    fresh = false;
                    seen = sound.Count;
                    string said = await Write(sound);
                    if (!cancelled) Text = Join(kept, said);
                }
                // 말이 잠깐 멎으면 거기까지를 굳히고 새로 듣는다
                if (speech && pause)
                {
                    (kept, speech, fresh, seen, quiet) = (Text, false, false, 0, 0);
                    sound.Clear();
                }
                if (last) break;
                await Task.Delay(50);
            }
        }
        catch (Exception e) { Error = e.Message; ending = true; }
    }
    static string Join(string a, string b) => a == "" ? b : b == "" ? a : a + " " + b;

    static WhisperProcessor Build(int context)
    {
        var b = factory!.CreateBuilder().WithLanguage("ko").WithNoContext().WithPrompt("게임을 만드는 대화입니다. 장면, 플레이어, 적, 보스, 점수.");
        if (context > 0) b = b.WithAudioContextSize(context);
        return b.Build();
    }
    static async Task<string> Write(List<float> sound)
    {
        await gate.WaitAsync();
        try
        {
            var said = new System.Text.StringBuilder();
            // 짧은 말은 앞부분만 계산해 빨리 끝낸다
            await foreach (var part in (sound.Count <= Rate * 13 ? quick! : full!).ProcessAsync(sound.ToArray()))
                if (part.NoSpeechProbability < 0.6f) said.Append(part.Text);
            return said.ToString().Trim();
        }
        finally { gate.Release(); }
    }

    // ---- 마이크 ----
    unsafe void Capture(string wav)
    {
        if (wav != "") { Replay(wav); return; }
        var format = new Format { Tag = 1, Channels = 1, SamplesPerSec = Rate, BytesPerSec = Rate * 2, Align = 2, Bits = 16 };
        if (waveInOpen(out IntPtr mic, -1, ref format, 0, 0, 0) != 0) { Error = "마이크를 열지 못했어요. 윈도우 설정의 소리 입력과 마이크 사용 권한을 확인하세요"; ending = true; return; }
        const int count = 16, bytes = Rate / 10 * 2;
        var heads = (Header*)NativeMemory.AllocZeroed(count, (nuint)sizeof(Header));
        var data = (byte*)NativeMemory.Alloc(count * bytes);
        try
        {
            for (int i = 0; i < count; i++)
            {
                heads[i] = new Header { Data = data + i * bytes, Length = bytes };
                waveInPrepareHeader(mic, heads + i, sizeof(Header));
                waveInAddBuffer(mic, heads + i, sizeof(Header));
            }
            waveInStart(mic);
            for (int next = 0; !ending;)
            {
                if ((heads[next].Flags & 1) == 0) { Thread.Sleep(15); continue; }
                var samples = new float[heads[next].Recorded / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = ((short*)heads[next].Data)[i] / 32768f;
                Hear(samples);
                heads[next].Flags &= ~1u;
                waveInAddBuffer(mic, heads + next, sizeof(Header));
                next = (next + 1) % count;
            }
        }
        finally
        {
            waveInReset(mic);
            for (int i = 0; i < count; i++) waveInUnprepareHeader(mic, heads + i, sizeof(Header));
            waveInClose(mic);
            NativeMemory.Free(heads);
            NativeMemory.Free(data);
        }
    }
    void Replay(string wav)
    {
        var all = File.ReadAllBytes(wav);
        for (int at = 44; at < all.Length && !ending; at += Rate / 5)
        {
            var samples = new float[Math.Min(Rate / 5, all.Length - at) / 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(all, at + i * 2) / 32768f;
            Hear(samples);
            Thread.Sleep(100);
        }
        while (!ending) { Hear(new float[Rate / 10]); Thread.Sleep(100); }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format { public ushort Tag, Channels; public int SamplesPerSec, BytesPerSec; public ushort Align, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)]
    unsafe struct Header { public byte* Data; public uint Length, Recorded; public nint User; public uint Flags, Loops; public nint Next, Reserved; }
    [DllImport("winmm")] static extern int waveInOpen(out IntPtr handle, int device, ref Format format, nint callback, nint instance, int flags);
    [DllImport("winmm")] static extern unsafe int waveInPrepareHeader(IntPtr h, Header* head, int size);
    [DllImport("winmm")] static extern unsafe int waveInUnprepareHeader(IntPtr h, Header* head, int size);
    [DllImport("winmm")] static extern unsafe int waveInAddBuffer(IntPtr h, Header* head, int size);
    [DllImport("winmm")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm")] static extern int waveInClose(IntPtr h);
}
