using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character.Vehicles;

// Amedo
public sealed class WallCling : Vehicle
{
    private Matrix4x4 _place;
    private Vector3 _velocity;
    public Vector3 WallNormal;
    private Matrix4x4 _driver = Matrix4x4.Identity;
    private readonly ConvexHull _box = CharacterController.Box(1.8f, 0.29f);

    public WallCling(CharacterController owner) : base(owner, null, true) => Start_160880();

    public override int Kind => Kind7;
    public override bool AllowsLook => true;
    public override Vector3? Velocity => _velocity;

    private void Start_160880()
    {
        _place = Owner.GameMatrix;
        _velocity = Vector3.Zero;
        Start_14EF90();
    }

    private void Start_14EF90()
    {
        Frame = Matrix4x4.Identity;
        _driver = Matrix4x4.Identity;
        Owner.Body5 = null;
        UpdateFrames();
    }

    public override bool UpdateFrames() => Place_160A70();

    private bool Place_160A70()
    {
        _driver = _place;
        Frame = _place;
        return true;
    }

    public override void Step(float dt) => Frame_160968(dt);

    private void Frame_160968(float dt)
    {
        Move_150358(dt);
        bool done = Collide_150540(dt);
        FaceWall_150910();
        if (UpdateFrames()) Owner.SetNode_18AF40(_driver);
        if (done) Owner.ExitVehicle_13BCF0(false);
        else Owner.TriggerSelf(0x22); // 2026-12-04
    }

    private void Move_150358(float dt)
    {
        float vy = _velocity.Y - dt * 4.5f;
        _velocity.Y = vy < -4.5f ? -4.5f : vy;
        var p = _place.Translation;
        p.X += _velocity.X * dt;
        p.Y += _velocity.Y * dt;
        p.Z += _velocity.Z * dt;
        _place.Translation = p;
        var x = new Vector3(_place.M11, _place.M12, _place.M13);
        float want = (Owner.MoveX * x.X + Owner.MoveZ * x.Z) * 6f;
        float have = x.X * _velocity.X + x.Y * _velocity.Y + x.Z * _velocity.Z;
        float d = want - have;
        if (3f < d) d = 3f;
        else if (d < -3f) d = -3f;
        var k = x * d;
        _velocity += k * dt * 25f;
    }

    private bool Collide_150540(float dt)
    {
        var collision = Owner.Collision;
        collision.BeginContacts_287FC0(); // 2026-12-08
        float speed = MathF.Sqrt(_velocity.X * _velocity.X + _velocity.Y * _velocity.Y + _velocity.Z * _velocity.Z);
        var mv = new Vector3(0f, 0f, speed * dt + 0.5f);
        var p = _place.Translation;
        collision.GatherTriangleContacts_284120(Owner.CollisionWorld, p, ref mv, _box); // 2026-12-08
        Owner.GatherInstancesBesidesSelf(collision, p, mv, 0x5B010u, _box); // 2026-12-08
        collision.Depenetrate_2849C8(p, out var push, true, true, true, Owner.BodyOf, out _); // 2026-12-08
        p += push;
        _place.Translation = p;
        if (0.001f < MathF.Sqrt(push.X * push.X + push.Y * push.Y + push.Z * push.Z))
        {
            var n = push * GameMath.InverseLength(push);
            if (0.707f < n.Y) return true;
        }
        var z = new Vector3(_place.M31, _place.M32, _place.M33);
        if (!collision.PointInsideSolidContact_283D08(0f, p + z * 0.5f, ContactKind.SphereBit)) return true; // 2026-12-08
        var near = p + z * 0.02f;
        if (!collision.PointInsideSolidContact_283D08(0f, near, ContactKind.SphereBit)) _place.Translation = near; // 2026-12-08
        return false;
    }

    private void FaceWall_150910()
    {
        var z = new Vector3(_place.M31, _place.M32, _place.M33);
        var n = WallNormal;
        // Amedo 2026-11-21
        var axis = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(z.Y, n.Z), GameMath.Ps2Mul(z.Z, n.Y)), GameMath.Ps2Sub(GameMath.Ps2Mul(z.Z, n.X), GameMath.Ps2Mul(z.X, n.Z)), GameMath.Ps2Sub(GameMath.Ps2Mul(z.X, n.Y), GameMath.Ps2Mul(z.Y, n.X)));
        float kz = GameMath.InverseLength(z);
        z = new Vector3(GameMath.Ps2Mul(z.X, kz), GameMath.Ps2Mul(z.Y, kz), GameMath.Ps2Mul(z.Z, kz));
        if (!(5e-5f < GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(axis.X, axis.X), GameMath.Ps2Mul(axis.Y, axis.Y)), GameMath.Ps2Mul(axis.Z, axis.Z)))) return;
        float ka = GameMath.InverseLength(axis);
        axis = new Vector3(GameMath.Ps2Mul(axis.X, ka), GameMath.Ps2Mul(axis.Y, ka), GameMath.Ps2Mul(axis.Z, ka));
        float dot = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(z.X, n.X), GameMath.Ps2Mul(z.Y, n.Y)), GameMath.Ps2Mul(z.Z, n.Z));
        var r = GameMath.AxisAngle_18CEA8(axis, GameMath.Acos_18B738(dot), false);
        var p = _place.Translation;
        _place = GameMath.Mul_18E5A0(_place, r);
        _place.Translation = p;
    }

    // 2026-12-10
    public override void Push_160168(Vector3 velocity, Matrix4x4? sourceNode) => Push_160B88(velocity, sourceNode);

    // 2026-12-10
    private void Push_160B88(Vector3 push, Matrix4x4? place)
    {
        if (place is not { } node) return;
        var turned = GameMath.Rotate3_18E4B8(node, new Vector4(push, 1f));
        _velocity = new Vector3(GameMath.Ps2Add(_velocity.X, turned.X), GameMath.Ps2Add(_velocity.Y, turned.Y), GameMath.Ps2Add(_velocity.Z, turned.Z));
    }

    // 2026-12-10
    private bool CanChangeChunk_160AE8(bool linkLoaded, in Matrix4x4 obj)
    {
        if (!linkLoaded)
        {
            var kept = KeptPosition_C0; // 2026-12-10
            _place.Translation = new Vector3(kept.X, kept.Y, kept.Z); // 2026-12-10
            _place.M44 = kept.W; // 2026-12-10
            _velocity = Vector3.Zero;
            return false;
        }
        _place = GameMath.Mul_18E5A0(_place, obj);
        var v = GameMath.TransformVectorThroughLink_1E9A60(new Vector4(_velocity, 1f), obj, false);
        _velocity = new Vector3(v.X, v.Y, v.Z);
        return true;
    }

    // 2026-12-10
    public override void Transfer(Matrix4x4 obj) => CanChangeChunk_160AE8(true, obj);

    // 2026-12-10
    public override void RefuseUnloadedCrossing() => CanChangeChunk_160AE8(false, Matrix4x4.Identity);

    public override void Destroy() => Owner.Body5 = null;
}
