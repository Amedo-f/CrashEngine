using System.Numerics;
using System.Runtime.Intrinsics;

namespace CrashEngine.Core;

public class Transform
{
    public Vector3    Position = Vector3.Zero;
    public Quaternion Rotation = Quaternion.Identity;
    public Vector3    Scale    = Vector3.One;

    public Transform? Parent { get; internal set; }

    public Matrix4x4? LocalMatrix;

    public Matrix4x4 Local =>
        LocalMatrix ??
        (Matrix4x4.CreateScale(Scale)
        * Matrix4x4.CreateFromQuaternion(Rotation)
        * Matrix4x4.CreateTranslation(Position));

    public Matrix4x4 World
    {
        get
        {
            if (_cacheEpoch != 0 && _worldEpoch == _cacheEpoch && Environment.CurrentManagedThreadId == _cacheThread) return _world; // Amedo
            bool caching = _cacheEpoch != 0 && Environment.CurrentManagedThreadId == _cacheThread; // Amedo 2026-12-10
            var local = caching ? RenderLocal() : Local; // Amedo 2026-12-10
            var world = Parent is null ? local : local * Parent.World;
            if (caching) // Amedo
            {
                _world = world;
                _worldEpoch = _cacheEpoch;
            }
            return world;
        }
    }

    // Amedo 2026-12-10
    private Vector3 _localPosition, _localScale;
    private Quaternion _localRotation;
    private Matrix4x4 _local;
    private bool _localKept;

    // Amedo 2026-12-10
    private Matrix4x4 RenderLocal()
    {
        if (LocalMatrix is { } given) return given;
        if (_localKept && SameBits(Position.AsVector128(), _localPosition.AsVector128()) && SameBits(Scale.AsVector128(), _localScale.AsVector128())
            && SameBits(Lanes(Rotation), Lanes(_localRotation))) return _local;
        _local = Local;
        (_localPosition, _localRotation, _localScale, _localKept) = (Position, Rotation, Scale, true);
        return _local;
    }

    private static bool SameBits(Vector128<float> a, Vector128<float> b) => a.AsInt32() == b.AsInt32(); // Amedo 2026-12-10
    private static Vector128<float> Lanes(Quaternion q) => Vector128.Create(q.X, q.Y, q.Z, q.W); // Amedo 2026-12-10

    // Amedo
    private static int _cacheEpoch, _nextEpoch, _cacheThread;
    private int _worldEpoch;
    private Matrix4x4 _world;

    public static bool CacheWhileRendering { get; set; } = true; // Amedo

    // Amedo
    internal static void BeginRenderCache()
    {
        if (!CacheWhileRendering) return;
        _cacheThread = Environment.CurrentManagedThreadId;
        _cacheEpoch = ++_nextEpoch;
    }

    internal static void EndRenderCache() => _cacheEpoch = 0; // Amedo

    public Vector3 Forward => GameMath.Normalize(Vector3.Transform(-Vector3.UnitZ, Rotation));
    public Vector3 Right   => GameMath.Normalize(Vector3.Transform( Vector3.UnitX, Rotation));
    public Vector3 Up      => GameMath.Normalize(Vector3.Transform( Vector3.UnitY, Rotation));
}
