using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;
using static CrashEngine.Core.GameMath;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public sealed class WallCling : Vehicle
{
    public Matrix4x4 Matrix_E0; // 2026-12-14
    public Vector4 Velocity_120; // 2026-12-14
    private ConvexHull _box = null!;
    public Vector4 WallNormal_150; // 2026-12-14

    public WallCling(CharacterController owner) : base(owner, null, true) => Start_160880();

    public override int Kind => Kind7;
    public override bool HasBody => false; // 2026-12-14
    public override Vector3? Velocity => new Vector3(Velocity_120.X, Velocity_120.Y, Velocity_120.Z); // 2026-12-14

    // 2026-12-14
    public Vector3 WallNormal
    {
        get => new(WallNormal_150.X, WallNormal_150.Y, WallNormal_150.Z);
        set => WallNormal_150 = new Vector4(value, WallNormal_150.W);
    }

    // 2026-12-14
    private void Start_160880()
    {
        Matrix_E0 = Owner.GameMatrix;
        Velocity_120 = new Vector4(0f, 0f, 0f, 1f);
        _box = CharacterController.Box(1.8f, 0.29f);
        Start_14EF90();
    }

    public override bool UpdateFrames() => Place_160A70();

    // 2026-12-14
    private bool Place_160A70()
    {
        OtherMatrix_90 = Matrix_E0;
        AgentMatrix_50 = Matrix_E0;
        Frame = Matrix_E0;
        return true;
    }

    public override void Step(float dt) => Frame_160968(dt);

    // 2026-12-14
    private void Frame_160968(float seconds)
    {
        Move_150358(seconds);
        bool ended = Collide_150540(seconds);
        FaceWall_150910();
        PlaceRiders();
        if (ended) Owner.ExitVehicle_13BCF0(false);
        else Owner.TriggerSelf(0x22); // 2026-12-04
    }

    // 2026-12-14
    private void Move_150358(float seconds)
    {
        Velocity_120.Y = Ps2Sub(Velocity_120.Y, Ps2Mul(seconds, 4.5f));
        if (Velocity_120.Y < -4.5f) Velocity_120.Y = -4.5f;
        Matrix_E0.M41 = Ps2Add(Matrix_E0.M41, Ps2Mul(Velocity_120.X, seconds));
        Matrix_E0.M42 = Ps2Add(Matrix_E0.M42, Ps2Mul(Velocity_120.Y, seconds));
        Matrix_E0.M43 = Ps2Add(Matrix_E0.M43, Ps2Mul(Velocity_120.Z, seconds));
        float sx = Matrix_E0.M11, sy = Matrix_E0.M12, sz = Matrix_E0.M13;
        float wanted = Ps2Mul(Ps2Add(Ps2Mul(Owner.MoveX, sx), Ps2Mul(Owner.MoveZ, sz)), 6f);
        float along = Ps2Add(Ps2Add(Ps2Mul(sx, Velocity_120.X), Ps2Mul(sy, Velocity_120.Y)), Ps2Mul(sz, Velocity_120.Z));
        float steer = Ps2Sub(wanted, along);
        if (3f < steer) steer = 3f;
        else if (steer < -3f) steer = -3f;
        Velocity_120.X = Ps2Add(Velocity_120.X, Ps2Mul(Ps2Mul(Ps2Mul(sx, steer), seconds), 25f));
        Velocity_120.Y = Ps2Add(Velocity_120.Y, Ps2Mul(Ps2Mul(Ps2Mul(sy, steer), seconds), 25f));
        Velocity_120.Z = Ps2Add(Velocity_120.Z, Ps2Mul(Ps2Mul(Ps2Mul(sz, steer), seconds), 25f));
    }

    // 2026-12-14
    private bool Collide_150540(float seconds)
    {
        var collision = Owner.Collision;
        collision.BeginContacts_287FC0(); // 2026-12-08
        float vx = Velocity_120.X, vy = Velocity_120.Y, vz = Velocity_120.Z;
        float speed = Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(vx, vx), Ps2Mul(vy, vy)), Ps2Mul(vz, vz)));
        var reach = new Vector3(0f, 0f, Ps2Add(Ps2Mul(speed, seconds), 0.5f));
        var position = new Vector3(Matrix_E0.M41, Matrix_E0.M42, Matrix_E0.M43);
        collision.GatherTriangleContacts_284120(Owner.CollisionWorld, position, ref reach, _box); // 2026-12-08
        Owner.GatherInstancesBesidesSelf(collision, position, reach, 0x5B010u, _box); // 2026-12-08
        collision.Depenetrate_2849C8(position, out var push, true, true, true, Owner.BodyOf, out _); // 2026-12-08
        Matrix_E0.M41 = Ps2Add(Matrix_E0.M41, push.X);
        Matrix_E0.M42 = Ps2Add(Matrix_E0.M42, push.Y);
        Matrix_E0.M43 = Ps2Add(Matrix_E0.M43, push.Z);
        if (0.001f < Ps2Sqrt(Ps2Add(Ps2Add(Ps2Mul(push.X, push.X), Ps2Mul(push.Y, push.Y)), Ps2Mul(push.Z, push.Z))))
        {
            float inverse = InverseLength(push);
            if (0.707f < Ps2Mul(push.Y, inverse)) return true;
        }
        float fx = Matrix_E0.M31, fy = Matrix_E0.M32, fz = Matrix_E0.M33;
        var far = new Vector3(Ps2Add(Matrix_E0.M41, Ps2Mul(fx, 0.5f)), Ps2Add(Matrix_E0.M42, Ps2Mul(fy, 0.5f)), Ps2Add(Matrix_E0.M43, Ps2Mul(fz, 0.5f)));
        if (!collision.PointInsideSolidContact_283D08(0f, far, ContactKind.SphereBit)) return true; // 2026-12-08
        var near = new Vector3(Ps2Add(Matrix_E0.M41, Ps2Mul(fx, 0.02f)), Ps2Add(Matrix_E0.M42, Ps2Mul(fy, 0.02f)), Ps2Add(Matrix_E0.M43, Ps2Mul(fz, 0.02f)));
        if (!collision.PointInsideSolidContact_283D08(0f, near, ContactKind.SphereBit)) // 2026-12-08
        {
            Matrix_E0.M41 = near.X;
            Matrix_E0.M42 = near.Y;
            Matrix_E0.M43 = near.Z;
        }
        return false;
    }

    private void FaceWall_150910()
    {
        var z = new Vector3(Matrix_E0.M31, Matrix_E0.M32, Matrix_E0.M33);
        var n = WallNormal;
        // Amedo 2026-11-21
        var axis = new Vector3(Ps2Sub(Ps2Mul(z.Y, n.Z), Ps2Mul(z.Z, n.Y)), Ps2Sub(Ps2Mul(z.Z, n.X), Ps2Mul(z.X, n.Z)), Ps2Sub(Ps2Mul(z.X, n.Y), Ps2Mul(z.Y, n.X)));
        float kz = InverseLength(z);
        z = new Vector3(Ps2Mul(z.X, kz), Ps2Mul(z.Y, kz), Ps2Mul(z.Z, kz));
        if (!(5e-5f < Ps2Add(Ps2Add(Ps2Mul(axis.X, axis.X), Ps2Mul(axis.Y, axis.Y)), Ps2Mul(axis.Z, axis.Z)))) return;
        float ka = InverseLength(axis);
        axis = new Vector3(Ps2Mul(axis.X, ka), Ps2Mul(axis.Y, ka), Ps2Mul(axis.Z, ka));
        float dot = Ps2Add(Ps2Add(Ps2Mul(z.X, n.X), Ps2Mul(z.Y, n.Y)), Ps2Mul(z.Z, n.Z));
        var r = AxisAngle_18CEA8(axis, Acos_18B738(dot), false);
        var p = new Vector4(Matrix_E0.M41, Matrix_E0.M42, Matrix_E0.M43, Matrix_E0.M44); // 2026-12-14
        Matrix_E0 = Mul_18E5A0(Matrix_E0, r);
        Matrix_E0.M41 = p.X; Matrix_E0.M42 = p.Y; Matrix_E0.M43 = p.Z; Matrix_E0.M44 = p.W; // 2026-12-14
    }

    // 2026-12-10
    public override void Push_160168(Vector3 velocity, Matrix4x4? sourceNode) => Push_160B88(velocity, sourceNode);

    // 2026-12-10
    private void Push_160B88(Vector3 push, Matrix4x4? place)
    {
        if (place is not { } node) return;
        var turned = Rotate3_18E4B8(node, new Vector4(push, 1f));
        Velocity_120.X = Ps2Add(Velocity_120.X, turned.X); // 2026-12-14
        Velocity_120.Y = Ps2Add(Velocity_120.Y, turned.Y); // 2026-12-14
        Velocity_120.Z = Ps2Add(Velocity_120.Z, turned.Z); // 2026-12-14
    }

    // 2026-12-10
    private bool CanChangeChunk_160AE8(bool linkLoaded, in Matrix4x4 obj)
    {
        if (!linkLoaded)
        {
            var kept = KeptPosition_C0; // 2026-12-10
            Matrix_E0.M41 = kept.X; Matrix_E0.M42 = kept.Y; Matrix_E0.M43 = kept.Z; Matrix_E0.M44 = kept.W; // 2026-12-14
            Velocity_120 = new Vector4(0f, 0f, 0f, 1f); // 2026-12-14
            return false;
        }
        Matrix_E0 = TransformThroughLink_1E99A8(Matrix_E0, obj, true); // 2026-12-14
        Velocity_120 = TransformVectorThroughLink_1E9A60(Velocity_120, obj, false); // 2026-12-14
        return true;
    }

    // 2026-12-10
    public override void Transfer(Matrix4x4 obj) => CanChangeChunk_160AE8(true, obj);

    // 2026-12-10
    public override void RefuseUnloadedCrossing() => CanChangeChunk_160AE8(false, Matrix4x4.Identity);
}
