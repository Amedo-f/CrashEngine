using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// 2026-12-10
public sealed partial class CharacterController
{
    private const int MostHits = 0xB4;
    private const uint PickupKinds = 0x4000, AttackHitKinds = 0x15F000, DamageableNodeKinds = 0x5F000;
    private const uint CharacterNodes = 0x1000, DynamicSceneryNodes = 0x10;

    private static readonly ConvexHull SlamHull = ConvexHull.Box(new Vector3(-0.4f, -0.65f, -0.4f), new Vector3(0.4f, 0f, 0.8f)); // Amedo 2026-10-06
    private readonly List<object> _queryHits = new(); // Amedo 2026-12-10

    public Func<(Vector3 Min, Vector3 Max)>? InstanceBox;
    public Action<object>? Collect;
    public Func<bool>? IsPlayer_13F518; // Amedo 2026-12-10
    public Action<object>? TouchHook; // Amedo 2026-09-30
    public Action<object>? TouchBack; // Amedo 2026-10-05
    public Func<object, uint>? ComponentMaskOf;

    public delegate uint HullQuery(InstanceCell?[]? lists, ConvexHull hull, in Matrix4x4 matrix, uint kinds, InstanceSearch query, bool byPlace); // Amedo 2026-12-10
    public delegate ushort SphereQuery(InstanceCell?[]? cells, in Vector4 sphere, uint kinds, InstanceSearch query, bool boxTest); // Amedo 2026-12-10
    public HullQuery InstancesInHull = InstanceCell.ChunkInstancesInHull_1F17C8; // Amedo 2026-12-10
    public SphereQuery InstancesInSphere = CollisionWorld.ChunkInstancesInSphere_1F1778; // Amedo 2026-12-10

    // 2026-12-10
    private InstanceSearch? StartHitQuery() => StartQuery?.Invoke(MostHits, 1, 0, false);

    // 2026-12-10
    private void SlamAttack_130B80()
    {
        if ((MotionFlagsHigh & (1u << 22)) == 0 || Link is not { } link || !link.SlamWindow_15FC00()) return;
        if (StartHitQuery() is not { } query) return; // Amedo 2026-12-10
        if (Limbs.ExitMatrix(0, _getMatrix()) is not { } m) return; // Amedo 2026-10-06
        if (InstancesInHull(ChunkCells?.Invoke(), SlamHull, m, DamageableNodeKinds, query, false) != 0)
            TouchQuery_141470(query);
    }

    // 2026-12-10
    private void SpinAttack_130D40()
    {
        int kind = MotionState;
        if (kind is not (6 or 10) && kind != 13) return;
        if (StartHitQuery() is not { } query) return; // Amedo 2026-12-10
        var cells = ChunkCells?.Invoke();
        var m = _getMatrix();
        if ((MotionFlagsHigh & (1u << 21)) != 0)
        {
            if (InstancesInHull(cells, CarrySpinHull, m, AttackHitKinds, query, false) != 0) TouchQuery_141470(query);
            return;
        }
        if ((MotionFlagsHigh & (1u << 22)) != 0) return;
        uint attacked = InstancesInHull(cells, SpinHull, m, AttackHitKinds, query, false);
        uint touched = InstancesInHull(cells, StandHull, m, AttackHitKinds, query, false);
        if (attacked > 0 || touched > 0) TouchQuery_141470(query);
    }

    // 2026-12-10
    private void Pickups_130EE8()
    {
        const float TouchRadius = 1.0f, AttractRadius = 1.5f;
        if (InstanceBox is null) return; // Amedo 2026-12-10
        var (min, max) = InstanceBox();
        var middle = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Add(min.X, max.X), 0.5f),
                                 GameMath.Ps2Mul(GameMath.Ps2Add(min.Y, max.Y), 0.5f),
                                 GameMath.Ps2Mul(GameMath.Ps2Add(min.Z, max.Z), 0.5f));
        var cells = ChunkCells?.Invoke();
        if (MotionState is not (6 or 10) && StartHitQuery() is { } touch)
        {
            if (InstancesInSphere(cells, new Vector4(middle, TouchRadius), PickupKinds, touch, true) != 0)
                TouchQuery_141470(touch);
        }
        if (IsPlayer_13F518?.Invoke() != true) return;
        if (StartHitQuery() is not { } attract) return; // Amedo 2026-12-10
        if (InstancesInSphere(cells, new Vector4(middle, AttractRadius), PickupKinds, attract, true) == 0) return;
        OwnersOf(attract);
        foreach (var owner in _queryHits) Collect?.Invoke(owner); // Amedo 2026-10-06
    }

    // Amedo 2026-12-10
    private void OwnersOf(InstanceSearch query)
    {
        _queryHits.Clear();
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is { } cell && !cell.Gone && cell.Owner is { } owner) _queryHits.Add(owner);
    }

    // 2026-12-10
    private void TouchQuery_141470(InstanceSearch query)
    {
        OwnersOf(query); // Amedo 2026-12-10
        foreach (var owner in _queryHits) SendTouch_1320A8(owner, 0f);
    }

    // 2026-12-10
    internal void TouchSide_13FDE0(object owner) => SendTouch_1320A8(owner, 0f);

    // 2026-12-10
    private void DispatchTouches_135960()
    {
        var solid = Collision.Solid_20;
        for (int index = 0; index < solid.Count_1200; index++)
        {
            var r = solid.Contacts_0[index];
            if ((r.Kind_10 & ContactKind.Hull) == 0 || r.Instance_8 is not { } owner) continue;
            bool told = false;
            if ((r.Kind_10 & ContactKind.StoodOn) != 0)
            {
                SendTouch_1320A8(owner, 1f);
                told = true;
            }
            if ((r.Kind_10 & ContactKind.Ground) != 0)
            {
                SendTouch_1320A8(owner, -1f);
                told = true;
            }
            if (told) continue;
            if ((r.Kind_10 & ContactKind.Touched) != 0) SendTouch_1320A8(owner, 0f);
            if ((r.Kind_10 & ContactKind.PushRefused) != 0) SendTouch_1320A8(owner, 0f);
            if ((r.Kind_10 & ContactKind.PushedOut) != 0) SendTouch_1320A8(owner, 0f);
        }
    }

    // 2026-12-10
    private void SendTouch_1320A8(object owner, float normalY)
    {
        uint kinds = TouchClass_131ED0(owner);
        if (kinds == 0) return;
        int kind = TouchType_131FB0(normalY);
        if (kind == 0xF)
        {
            Touch?.Invoke(owner, 4, kinds);
            Touch?.Invoke(owner, 6, kinds);
        }
        else if (kind == 0x10)
        {
            Touch?.Invoke(owner, 5, kinds);
            Touch?.Invoke(owner, 6, kinds);
        }
        else Touch?.Invoke(owner, kind, kinds);
        if (kinds == CharacterNodes) TouchBack?.Invoke(owner);
        if (((InstanceFlagsOf?.Invoke(owner) ?? 0u) & 0x8000) != 0) TouchHook?.Invoke(owner);
    }

    // Amedo
    private void SendAttack_1327D8(object owner, float dirY)
    {
        uint cls = 0;
        if (!ReferenceEquals(owner, Self) && ComponentMaskOf is { } maskOf)
        {
            uint m = maskOf(owner);
            if ((m & 0x1000) != 0) cls = 0x1000;
            else if ((m & 0x2000) != 0) cls = 0x2000;
            else if ((m & 0x4000) != 0) cls = 0x4000;
            else if ((m & 0x100000) != 0) cls = 0x100000;
            else if ((m & 0x8000) != 0) cls = 0x8000;
            else if ((m & 0x10000) != 0) cls = 0x10000;
            else if ((m & 0x20000) != 0) cls = 0x20000;
            else if ((m & 0x40000) != 0) cls = 0x40000;
        }
        if (cls != 0) Touch?.Invoke(owner, dirY == -1f ? 4 : dirY == 1f ? 5 : 3, cls);
        if (InstanceFlagsOf is { } flagsOf && (flagsOf(owner) & 0x8000) != 0) TouchHook?.Invoke(owner);
    }

    // Amedo 2026-10-05
    internal uint TouchClass_131ED0(object owner)
    {
        if (ReferenceEquals(owner, Self)) return 0;
        uint m = ComponentMaskOf?.Invoke(owner) ?? 0u; // Amedo 2026-12-10
        if ((m & CharacterNodes) != 0)
            return Link?.Follower_15FE98() is { } follower && ReferenceEquals(follower.Self, owner) ? 0u : CharacterNodes;
        if ((m & 0x2000) != 0) return 0x2000;
        if ((m & 0x4000) != 0) return 0x4000;
        if ((m & 0x100000) != 0) return 0x100000;
        if ((m & 0x8000) != 0) return 0x8000;
        if ((m & 0x10000) != 0) return 0x10000;
        if ((m & 0x20000) != 0) return 0x20000;
        if ((m & 0x40000) != 0) return 0x40000;
        return (m & DynamicSceneryNodes) != 0 ? DynamicSceneryNodes : 0u;
    }

    // 2026-12-10
    public int TouchType_131FB0(float normalY)
    {
        if ((MotionFlagsHigh & (1u << 22)) != 0) return 9;
        int kind = MotionState;
        if (kind is 7 or 8 or (>= 10 and < 15)) return kind;
        if (normalY == -1f && Velocity.Y < -1f) return kind == 6 ? 0xF : 4;
        if (normalY == 1f && 0f <= Velocity.Y) return kind == 6 ? 0x10 : 5;
        return kind == 6 ? 6 : 3;
    }
}
