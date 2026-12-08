using System.Numerics;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Core;

// 2026-12-07
public sealed class PlaceTransform
{
    public const ulong Moved = 0x1, Turned = 0x2, MatrixMoved = 0x4, MatrixTurned = 0x8;
    private const float Epsilon = 5e-05f;
    private const float InverseEpsilon = 1e-10f;

    public Matrix4x4 Matrix;
    public Vector4 Position;
    public Vector4 Rotation;
    public ulong Bits;

    // 2026-12-07
    public PlaceTransform Construct_18AE40()
    {
        Matrix = Matrix4x4.Identity;
        Bits = Bits & ~Moved & ~Turned & ~MatrixMoved & ~MatrixTurned;
        Position = DefaultBoxMin_3234D0;
        Position.W = 1f;
        Rotation = new Vector4(0f, 0f, 0f, 1f);
        return this;
    }

    public void MarkMoved() => Bits = (Bits | Moved) & ~MatrixMoved;

    public void MarkTurned() => Bits = (Bits | Turned) & ~MatrixTurned;

    private void MarkPositionSynced() => Bits &= ~Moved & ~MatrixMoved;

    private void MarkRotationSynced() => Bits &= ~Turned & ~MatrixTurned;

    public void SyncPosition()
    {
        if ((Bits & MatrixMoved) == 0) return;
        Position = new Vector4(Matrix.M41, Matrix.M42, Matrix.M43, Matrix.M44);
        MarkPositionSynced();
    }

    public void SyncRotation()
    {
        if ((Bits & MatrixTurned) == 0) return;
        Rotation = AsVector(MatrixToQuat_186900(Matrix));
        MarkRotationSynced();
    }

    public bool MoveTo(Vector4 to)
    {
        if (to.X == Position.X && to.Y == Position.Y && to.Z == Position.Z) return false;
        MarkMoved();
        Position = to;
        return true;
    }

    public bool TurnTo(Vector4 to)
    {
        if (to.X == Rotation.X && to.Y == Rotation.Y && to.Z == Rotation.Z && to.W == Rotation.W) return false;
        MarkTurned();
        Rotation = to;
        return true;
    }

    public bool MoveBy(Vector4 move)
    {
        if (IsNoMove(move)) return false;
        SyncPosition();
        MarkMoved();
        Position = new Vector4(Ps2Add(Position.X, move.X), Ps2Add(Position.Y, move.Y), Ps2Add(Position.Z, move.Z), Position.W);
        return true;
    }

    // 2026-12-07
    public uint SetPlaceMatrix_18AF40(in Matrix4x4 matrix)
    {
        Matrix = matrix;
        Bits = (Bits & ~(Moved | Turned)) | MatrixMoved | MatrixTurned;
        return 1;
    }

    // 2026-12-07
    public void RotateAndTranslate_18AFA8()
    {
        if ((Bits & Turned) != 0)
        {
            Rotation = UnitRotation(Rotation);
            Matrix = WithRotation_18E620(Matrix, AsQuaternion(Rotation));
            Bits &= ~Turned;
        }
        if ((Bits & Moved) != 0)
        {
            Matrix.M41 = Position.X;
            Matrix.M42 = Position.Y;
            Matrix.M43 = Position.Z;
            Matrix.M44 = Position.W;
            Bits &= ~Moved;
        }
    }

    // Amedo 2026-12-07
    public Matrix4x4 Rebuilt()
    {
        var m = Matrix;
        if ((Bits & Turned) != 0) m = WithRotation_18E620(m, AsQuaternion(UnitRotation(Rotation)));
        if ((Bits & Moved) != 0)
        {
            m.M41 = Position.X;
            m.M42 = Position.Y;
            m.M43 = Position.Z;
            m.M44 = Position.W;
        }
        return m;
    }

    private static Vector4 UnitRotation(Vector4 q)
    {
        float lengthSquared = Ps2Add(Ps2Add(Ps2Add(Ps2Mul(q.X, q.X), Ps2Mul(q.Y, q.Y)), Ps2Mul(q.Z, q.Z)), Ps2Mul(q.W, q.W));
        float inverse = Ps2Rsqrt(1f, lengthSquared);
        return new Vector4(Ps2Mul(q.X, inverse), Ps2Mul(q.Y, inverse), Ps2Mul(q.Z, inverse), Ps2Mul(q.W, inverse));
    }

    // 2026-12-07
    public void SyncPlacePosition_19A3D8() => SyncPosition();

    // 2026-12-07
    public uint Reset_199BE0()
    {
        SyncPlacePosition_19A3D8();
        if (IsNoMove(Position) && IsNoTurn(Rotation)) return 0;
        Bits = (Bits | Moved | Turned) & ~MatrixMoved & ~MatrixTurned;
        Position = DefaultBoxMin_3234D0;
        Position.W = 1f;
        Rotation = new Vector4(0f, 0f, 0f, 1f);
        return 1;
    }

    // 2026-12-07
    public uint MovePlaceLocally_19A430(Vector4 offset)
    {
        if (IsNoMove(offset)) return 0;
        RotateAndTranslate_18AFA8();
        SyncPosition();
        MarkMoved();
        var m = Matrix;
        Position.X = Ps2Add(Position.X, Ps2Add(Ps2Add(Ps2Mul(m.M11, offset.X), Ps2Mul(m.M21, offset.Y)), Ps2Mul(m.M31, offset.Z)));
        Position.Y = Ps2Add(Position.Y, Ps2Add(Ps2Add(Ps2Mul(m.M12, offset.X), Ps2Mul(m.M22, offset.Y)), Ps2Mul(m.M32, offset.Z)));
        Position.Z = Ps2Add(Position.Z, Ps2Add(Ps2Add(Ps2Mul(m.M13, offset.X), Ps2Mul(m.M23, offset.Y)), Ps2Mul(m.M33, offset.Z)));
        return 1;
    }

    // 2026-12-07
    public uint TurnPlace_19A5B8(Vector4 rotation)
    {
        if (IsNoTurn(rotation)) return 0;
        StartTurn();
        Rotation = TurnPlaceRotation_19A5B8(rotation, Rotation);
        return 1;
    }

    // 2026-12-07
    public static Vector4 TurnPlaceRotation_19A5B8(Vector4 rotation, Vector4 own)
    {
        if (IsNoTurn(rotation)) return own;
        var turned = Mul_18D558(AsQuaternion(rotation), AsQuaternion(own));
        float inverse = QuatInvLength_11C0B8(turned, 0f, InverseEpsilon);
        return new Vector4(Ps2Mul(turned.X, inverse), Ps2Mul(turned.Y, inverse), Ps2Mul(turned.Z, inverse), Ps2Mul(turned.W, inverse));
    }

    // 2026-12-07
    public uint TurnPlaceAboutX_19A788(int angle) => TurnPlaceAbout(angle, 0);

    // 2026-12-07
    public uint TurnPlaceAboutY_19A840(int angle) => TurnPlaceAbout(angle, 1);

    // 2026-12-07
    public uint TurnPlaceAboutZ_19A8F8(int angle) => TurnPlaceAbout(angle, 2);

    private uint TurnPlaceAbout(int angle, int axis)
    {
        if (angle == 0) return 0;
        StartTurn();
        var turn = axis switch
        {
            0 => RotationX_18D590(angle),
            1 => RotationY_18D620(angle),
            _ => RotationZ_18D6B0(angle),
        };
        Rotation = AsVector(Mul_18D558(AsQuaternion(Rotation), turn));
        return 1;
    }

    private void StartTurn()
    {
        SyncRotation();
        MarkTurned();
    }

    private static bool IsNoMove(Vector4 v) => MathF.Abs(v.X) <= Epsilon && MathF.Abs(v.Y) <= Epsilon && MathF.Abs(v.Z) <= Epsilon;

    private static bool IsNoTurn(Vector4 r) =>
        IsNoMove(r) && (MathF.Abs(Ps2Sub(r.W, 1f)) <= Epsilon || MathF.Abs(Ps2Add(r.W, 1f)) <= Epsilon);

    public static Quaternion AsQuaternion(Vector4 v) => new(v.X, v.Y, v.Z, v.W);

    public static Vector4 AsVector(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}
