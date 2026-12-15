namespace CrashEngine.Core;

// Amedo 2026-12-11
public sealed class WorkerGang
{
    public static WorkerGang Shared => _shared ??= new WorkerGang(Math.Clamp(Environment.ProcessorCount - 2, 0, 7));
    private static WorkerGang? _shared;

    private readonly SemaphoreSlim _start = new(0);
    private readonly ManualResetEventSlim _done = new(false);
    private readonly int _helpers;
    private Action<int>? _body;
    private int _count, _next, _left, _busy;
    private Exception? _error;

    public int Helpers => _helpers;

    // Amedo 2026-12-11
    public WorkerGang(int helpers)
    {
        _helpers = helpers;
        for (int i = 0; i < helpers; i++)
            new Thread(Loop) { IsBackground = true, Name = $"CrashEngine worker {i + 1}" }.Start();
    }

    // Amedo 2026-12-11
    public void For(int count, Action<int> body, int perThread = 1)
    {
        if (count <= 0) return;
        int helpers = Math.Min(_helpers, count / Math.Max(1, perThread) - 1);
        if (helpers <= 0 || Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            for (int i = 0; i < count; i++) body(i);
            return;
        }
        try
        {
            _body = body;
            _count = count;
            _next = 0;
            _error = null;
            _left = helpers + 1;
            _done.Reset();
            _start.Release(helpers);
            Work();
            if (Interlocked.Decrement(ref _left) != 0) _done.Wait();
            _body = null;
            if (_error is { } e) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw();
        }
        finally { Volatile.Write(ref _busy, 0); }
    }

    // Amedo 2026-12-11
    private void Work()
    {
        var body = _body!;
        for (int i; (i = Interlocked.Increment(ref _next) - 1) < _count;)
        {
            try { body(i); }
            catch (Exception e) { Interlocked.CompareExchange(ref _error, e, null); }
        }
    }

    // Amedo 2026-12-11
    private void Loop()
    {
        FloatMode.UseEeMode(); // Amedo 2026-12-14
        while (true)
        {
            _start.Wait();
            Work();
            if (Interlocked.Decrement(ref _left) == 0) _done.Set();
        }
    }
}
