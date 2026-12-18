using System.Numerics;
using CrashEngine.Importer;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    // Amedo
    private sealed class Attachment
    {
        public Matrix4x4? Relative;
        public Vector3 SpringPoint;
        public AgentLabAgent? Child;
        public NavNode? Target;
        public AgentLabAgent? Holder;
        public int Exit = WholeBody;
        public bool ExitNode;
        public int HolderExit = WholeBody;
        public float Stiffness, Damping, Length;
        public ulong Flags;

        public int Mode
        {
            get => (int)(Flags & 0xF);
            set => Flags = (Flags & ~0xFUL) | ((ulong)value & 0xF);
        }

        public int Kind
        {
            get => (int)((Flags >> 4) & 7);
            set => Flags = (Flags & ~0x70UL) | (((ulong)value & 7) << 4);
        }

        public bool Hang => (Flags & HangFlag) != 0;

        // Amedo
        public Matrix4x4? Applied => (Flags & RelativeFlag) != 0 ? Relative : null;
    }

    private const int SpringMode = 4; // Amedo
    private const int KindInstance = 0, KindPosition = 1, KindSpring = 2; // Amedo
    private const ulong HangFlag = 0x2000000; // Amedo
    private const ulong HoldSettled = 0x1000000; // Amedo
    private const ulong RelativeFlag = 0x80; // Amedo

    // Amedo
    private bool Holds(Attachment n) => n.Child is { Destroyed: false } c && c._attachedTo == this;

    private const int WholeBody = 0xFF;
    private const int MaxAttachments = 16;

    private readonly List<Attachment> _attachments = new();
    private bool _pathAllocated; // Amedo
    private bool _pathFreed_20; // Amedo
    private AgentLabAgent? _attachedTo;

    // Amedo 2026-12-07
    private AgentLabAgent? _ref28
    {
        get => (Cell.Collision_10.LeftOut_18 as AgentCell)?.Agent;
        set => Cell.Collision_10.LeftOut_18 = value?.Cell;
    }

    // Amedo 2026-09-30
    private bool _busy
    {
        get => (AgentFlags & 0x100) != 0;
        set => AgentFlags = value ? AgentFlags | 0x100 : AgentFlags & ~0x100u;
    }

    public AgentLabAgent? AttachedTo => _attachedTo;
    public int AttachmentCount => _attachments.Count;

    // 2026-12-14
    internal bool HasParent_1979E8(AgentLabAgent? other)
    {
        var p = _attachedTo;
        while (p is not null && !ReferenceEquals(p, other)) p = p._attachedTo;
        return ReferenceEquals(p, other);
    }

    // Amedo
    internal void SetAttachedTo_28(AgentLabAgent? holder) => _ref28 = holder;

    // Amedo
    private Attachment ConstructAttachment_1924F0(AgentLabAgent? child) => new() { Child = child };

    // Amedo
    private static Attachment ConstructPositionAttachment_192628(NavNode target) =>
        new() { Flags = KindPosition << 4 | 1, Target = target };

    // Amedo
    private static void DestroyAttachment_1926A0(Attachment node)
    {
        if (node.Kind != KindInstance || node.Child is not { } child) return;
        child.AgentFlags &= ~0x40u;
        child._attachedTo = null;
        child._ref28 = null;
    }

    // 2026-12-18
    private void AttachToHolder_192768(Attachment node, bool relative, Matrix4x4? matrix, float push)
    {
        if (node.Child is not { } child) return;
        var holder = PlaceMatrix_18AFA8();
        if (matrix is { } m) child.GameMatrix = GameMath.Mul_18E5A0(m, holder);
        if (push != 0f) PushFromHolder_192768(child, push);
        if (!relative) return;
        node.Flags |= RelativeFlag;
        var placed = child.PlaceMatrix_18AFA8(); // 2026-12-19
        var inverse = GameMath.RigidInverse_18E808(holder); // 2026-12-19
        GameMath.PreMultiply_18CE28(ref inverse, placed); // 2026-12-19: PreMultiply (0x192B44)
        node.Relative = inverse;
    }

    // 2026-12-18
    private void AttachAtExitPoint_192B98(Attachment node, int exit, bool relative, Matrix4x4? matrix)
    {
        node.Exit = exit;
        node.ExitNode = HasExitNode_2952A0(exit);
        if (node.Child is not { } child) return;
        if (matrix is { } m) child.GameMatrix = GameMath.Mul_18E5A0(m, ExitAnchor_293B70(exit));
        if (!relative) return;
        node.Flags |= RelativeFlag;
        var held = child.PlaceMatrix_18AFA8();
        var inverse = GameMath.RigidInverse_18E808(ExitAnchor_293B70(exit)); // 2026-12-19
        GameMath.PreMultiply_18CE28(ref inverse, held); // 2026-12-19: PreMultiply (0x192CBC)
        node.Relative = inverse;
    }

    // Amedo
    private void SetAttachmentExitPoint_192EA0(Attachment node, int exit)
    {
        node.Exit = exit;
        if (exit != WholeBody) node.ExitNode = HasExitNode_2952A0(exit);
    }

    // Amedo
    private void HangFromHolder_192F10(Attachment node, AgentLabAgent child)
    {
        node.Child = child;
        node.Flags |= HangFlag;
        child._ref28 = this;
        child.AgentFlags |= 0x40;
        child._attachedTo = this;
        AgentFlags |= 0x80;
    }

    // Amedo
    private void HandOnVelocity_1931D0(Attachment node)
    {
        var v = Component5 is { } body ? body.Velocity : _velocity;
        if (node.Child is not { } child) return;
        child._prevVelocity = child._velocity; // Amedo
        child._velocity = v;
    }

    // Amedo
    private void MakeAttachmentMatrix_193388(Attachment node, bool atHolderPosition)
    {
        Matrix4x4 m;
        if (node.Kind == KindInstance)
        {
            m = Matrix4x4.Identity; // Amedo
            if (node.Child is { } child)
            {
                var childPlace = child.Place; // 2026-12-15
                childPlace.RotateAndTranslate_18AFA8(); // 2026-12-15
                m = childPlace.Matrix; // 2026-12-15
            }
        }
        else if (node.Kind == KindPosition) m = Matrix4x4.CreateTranslation(node.Target?.Position ?? Vector3.Zero);
        else m = Matrix4x4.Identity;
        var place = Place; // 2026-12-15
        Matrix4x4 holder; // 2026-12-15
        if (atHolderPosition) // 2026-12-15
        {
            place.SyncPosition(); // 2026-12-15
            holder = Matrix4x4.Identity; // 2026-12-15
            holder.M41 = place.Position.X; // 2026-12-15
            holder.M42 = place.Position.Y; // 2026-12-15
            holder.M43 = place.Position.Z; // 2026-12-15
            holder.M44 = place.Position.W; // 2026-12-15
        }
        else
        {
            place.RotateAndTranslate_18AFA8(); // 2026-12-15
            holder = place.Matrix; // 2026-12-15
        }
        var relative = GameMath.RigidInverse_18E808(holder); // 2026-12-18
        GameMath.PreMultiply_18CE28(ref relative, m); // 2026-12-18
        node.Relative = relative; // 2026-12-18
    }

    // 2026-12-18
    private bool UpdateAttachment_193518(Attachment node)
    {
        if ((node.Kind == KindInstance || node.Hang) && node.Child is { } held && (held.AgentFlags & 0x40) == 0) return false;
        var anchor = node.ExitNode ? ExitAnchor_293B70(node.Exit) : PlaceMatrix_18AFA8(); // 2026-12-18
        switch (node.Mode)
        {
            case 0:
            {
                if (node.Kind != KindInstance) return true;
                if (node.Child is not { } child) return false;
                var m = node.Applied is { } r ? GameMath.Mul_18E5A0(r, anchor) : anchor; // 2026-12-18
                if (child._wobble?.AttachedTurn is { } turn) m = GameMath.Mul_18E5A0(turn, m); // Amedo
                child.GameMatrix = m; // 2026-12-18
                HandOnVelocity_1931D0(node);
                return true;
            }
            case 1:
                if (node.Kind == KindInstance)
                {
                    if (node.Child is not { } child) return false;
                    var m = node.Applied is { } r ? GameMath.Mul_18E5A0(r, anchor) : anchor; // 2026-12-18
                    var place = child.Place; // 2026-12-18
                    place.SyncPosition(); // 2026-12-18
                    if (place.MoveTo(new Vector4(m.M41, m.M42, m.M43, m.M44))) child.PlaceMoved(); // 2026-12-18
                    HandOnVelocity_1931D0(node);
                }
                else if (node.Kind == KindPosition && node.Target is { } target)
                {
                    var m = GameMath.Mul_18E5A0(node.Relative ?? Matrix4x4.Identity, anchor); // 2026-12-18
                    target.Position = new Vector3(m.M41, m.M42, m.M43); // 2026-12-18
                }
                return true;
            case 2:
                UpdateHanging_194040(node, anchor); // 2026-12-18
                return true;
            case SpringMode:
                UpdateSpring_194608(node, anchor);
                return true;
            case 5:
                HoldInPlaceStep_193948(node); // 2026-12-04
                return true;
            case 6:
                HoldOnSpringStep_193B70(node, anchor);
                return true;
            default:
                return true;
        }
    }

    // 2026-12-18
    private static void UpdateHanging_194040(Attachment node, Matrix4x4 anchor)
    {
        if (node.Kind != KindInstance) return;
        if (node.Child is not { } child) return; // Amedo 2026-12-18: an instance attachment with no child (the original reads a place through null)
        var place = child.Place;
        place.SyncPosition();
        var at = place.Position;
        Vector4 point;
        float length = 0f;
        if (node.Applied is { } rel)
        {
            var m = GameMath.Mul_18E5A0(rel, anchor);
            point = new Vector4(m.M41, m.M42, m.M43, m.M44);
            length = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(rel.M41, rel.M41), GameMath.Ps2Mul(rel.M42, rel.M42)), GameMath.Ps2Mul(rel.M43, rel.M43)));
        }
        else point = new Vector4(anchor.M41, anchor.M42, anchor.M43, anchor.M44);
        var forward = new Vector4(GameMath.Ps2Sub(point.X, at.X), GameMath.Ps2Sub(point.Y, at.Y), GameMath.Ps2Sub(point.Z, at.Z), point.W);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, forward);
        forward = new Vector4(GameMath.Ps2Mul(forward.X, k), GameMath.Ps2Mul(forward.Y, k), GameMath.Ps2Mul(forward.Z, k), forward.W);
        place.RotateAndTranslate_18AFA8();
        var cm = place.Matrix;
        var up = new Vector4(GameMath.Ps2Add(cm.M21, GameMath.Ps2Mul(GameMath.Ps2Sub(anchor.M21, cm.M21), 0.1f)),
                             GameMath.Ps2Add(cm.M22, GameMath.Ps2Mul(GameMath.Ps2Sub(anchor.M22, cm.M22), 0.1f)),
                             GameMath.Ps2Add(cm.M23, GameMath.Ps2Mul(GameMath.Ps2Sub(anchor.M23, cm.M23), 0.1f)), 1f);
        float ku = GameMath.InvLength_11C030(2.4999998e-09f, up);
        up = new Vector4(GameMath.Ps2Mul(up.X, ku), GameMath.Ps2Mul(up.Y, ku), GameMath.Ps2Mul(up.Z, ku), 1f);
        float rx = -GameMath.Ps2Sub(GameMath.Ps2Mul(forward.Y, up.Z), GameMath.Ps2Mul(forward.Z, up.Y));
        float ry = -GameMath.Ps2Sub(GameMath.Ps2Mul(forward.Z, up.X), GameMath.Ps2Mul(forward.X, up.Z));
        float rz = -GameMath.Ps2Sub(GameMath.Ps2Mul(forward.X, up.Y), GameMath.Ps2Mul(forward.Y, up.X));
        var turned = new Matrix4x4(rx, ry, rz, 1f,
                                   GameMath.Ps2Sub(GameMath.Ps2Mul(forward.Y, rz), GameMath.Ps2Mul(forward.Z, ry)),
                                   GameMath.Ps2Sub(GameMath.Ps2Mul(forward.Z, rx), GameMath.Ps2Mul(forward.X, rz)),
                                   GameMath.Ps2Sub(GameMath.Ps2Mul(forward.X, ry), GameMath.Ps2Mul(forward.Y, rx)), 1f,
                                   forward.X, forward.Y, forward.Z, forward.W,
                                   0f, 0f, 0f, 1f);
        place.SyncRotation();
        if (place.TurnTo(PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(turned)))) child.PlaceMoved();
        point = new Vector4(GameMath.Ps2Sub(point.X, GameMath.Ps2Mul(forward.X, length)), GameMath.Ps2Sub(point.Y, GameMath.Ps2Mul(forward.Y, length)),
                            GameMath.Ps2Sub(point.Z, GameMath.Ps2Mul(forward.Z, length)), point.W);
        place.SyncPosition();
        if (place.MoveTo(point)) child.PlaceMoved();
    }

    // Amedo
    private bool AddToPath_194A58(Attachment node)
    {
        switch (node.Kind)
        {
            case KindInstance:
                if (node.Child is { } child && PathIndexOf_194C18(child) != -1) return false;
                _attachments.Add(node);
                if (node.Child is { TakesPackets: true } stopped) stopped.MotionStop_20E910(); // 2026-12-15
                return true;
            case KindPosition:
                if (_attachments.Any(n => n.Kind == KindPosition)) return false;
                _attachments.Add(node);
                return true;
            case KindSpring:
                _attachments.Add(node);
                return true;
            default:
                return true;
        }
    }

    // Amedo
    private int PathIndexOf_194C18(AgentLabAgent child) => _attachments.FindIndex(n => ReferenceEquals(n.Child, child));

    // Amedo
    private void RemoveFromPath_194CC0(int index, bool update)
    {
        var node = _attachments[index];
        if (update) UpdateAttachment_193518(node);
        DestroyAttachment_1926A0(node);
        _attachments.RemoveAt(index);
    }

    // Amedo
    private void ClearPath_194D80()
    {
        foreach (var node in _attachments) DestroyAttachment_1926A0(node);
        _attachments.Clear();
    }

    // Amedo
    private AgentLabAgent? UnslottedAttachment_194E10() => _attachments.FirstOrDefault(n => n.Exit == WholeBody)?.Child;

    // Amedo
    private AgentLabAgent? SlottedAttachment_194E70(int exit) => _attachments.FirstOrDefault(n => n.Exit == exit)?.Child;

    // Amedo
    private AgentLabAgent? TakeUnslotted_194EC8() => TakeAt(_attachments.FindIndex(n => n.Exit == WholeBody));

    // Amedo
    private AgentLabAgent? TakeSlotted_194F48(int exit) => TakeAt(_attachments.FindIndex(n => n.Exit == exit));

    private AgentLabAgent? TakeAt(int index)
    {
        if (index < 0) return null;
        var child = _attachments[index].Child;
        RemoveFromPath_194CC0(index, true);
        return child;
    }

    // Amedo
    private bool RemoveInstanceFromPath_194FC8(AgentLabAgent child, bool update)
    {
        int index = PathIndexOf_194C18(child);
        if (index == -1) return false;
        if (update) UpdateAttachment_193518(_attachments[index]);
        RemoveFromPath_194CC0(index, update);
        return true;
    }

    // Amedo
    private AgentLabAgent? UpdatePath_195048()
    {
        AgentLabAgent? failed = null;
        foreach (var node in _attachments)
            if (!UpdateAttachment_193518(node)) failed = node.Child;
        return failed;
    }

    // Amedo
    private bool LetGo_1957D8(AgentLabAgent? child)
    {
        if (child is null) return false;
        child._ref28 = null;
        FreeEmptyPath_195848();
        int index = IndexOfLinked_195708(child);
        return index != -1 && UnlinkAt_195748(index, false);
    }

    // Amedo
    private void FreeEmptyPath_195848()
    {
        if (!_pathAllocated || _attachments.Count != 0) return;
        _pathAllocated = false;
        _pathFreed_20 = true;
    }

    // Amedo
    private void HoldAttachmentOnSpring_1930B8(Attachment node, float length, float stiffness)
    {
        node.Damping = 0f;
        node.Stiffness = stiffness;
        node.Length = length;
        MakeAttachmentMatrix_193388(node, false); // 2026-12-15
        node.Mode = 6;
        if (node.Child is { } child)
        {
            child.AgentFlags |= 0x40;
            child._attachedTo = this;
            child._ref28 = this;
        }
        _ref28 = node.Child;
        node.Flags &= ~HoldSettled;
        var body = Component5;
        HandOnVelocity_1931D0(node);
        body?.Slow_291650(0.15f, 0.02f);
    }

    // 2026-12-18
    private void HoldOnSpringStep_193B70(Attachment node, Matrix4x4 anchor)
    {
        var child = node.Child!;
        if ((node.Flags & HoldSettled) == 0)
        {
            var (cmin, cmax) = child.CommittedBox;
            var c = BoxHalfSum_193B70(cmin, cmax);
            var (hmin, hmax) = CommittedBox;
            var h = BoxHalfSum_193B70(hmin, hmax);
            var m = PlaceMatrix_18AFA8();
            float z = node.Length;
            var target = new Vector3(
                GameMath.Ps2Add(h.X, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M11, 0f), GameMath.Ps2Mul(m.M21, 0f)), GameMath.Ps2Mul(m.M31, z))),
                GameMath.Ps2Add(h.Y, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M12, 0f), GameMath.Ps2Mul(m.M22, 0f)), GameMath.Ps2Mul(m.M32, z))),
                GameMath.Ps2Add(h.Z, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M13, 0f), GameMath.Ps2Mul(m.M23, 0f)), GameMath.Ps2Mul(m.M33, z))));
            float dx = GameMath.Ps2Sub(target.X, c.X), dy = GameMath.Ps2Sub(target.Y, c.Y), dz = GameMath.Ps2Sub(target.Z, c.Z);
            if (0.1f < GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dy, dy)), GameMath.Ps2Mul(dz, dz)))
            {
                var d = new Vector4(GameMath.Ps2Mul(dx, 0.5f), GameMath.Ps2Mul(dy, 0.5f), GameMath.Ps2Mul(dz, 0.5f), 0f);
                if (child.Place.MoveBy(d)) child.PlaceMoved();
                if (Place.MoveBy(new Vector4(-d.X, -d.Y, -d.Z, 0f))) PlaceMoved();
                MakeAttachmentMatrix_193388(node, false);
                if (!node.ExitNode) anchor = Place.Matrix;
            }
            else node.Flags |= HoldSettled;
        }
        child.GameMatrix = GameMath.Mul_18E5A0(node.Relative ?? Matrix4x4.Identity, anchor);
        HandOnVelocity_1931D0(node);
    }

    // 2026-12-18
    private static Vector3 BoxHalfSum_193B70(Vector3 min, Vector3 max) =>
        new(GameMath.Ps2Mul(GameMath.Ps2Add(min.X, max.X), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(min.Y, max.Y), 0.5f),
            GameMath.Ps2Mul(GameMath.Ps2Add(min.Z, max.Z), 0.5f));

    // Amedo
    private bool HoldOnSpring_196130(AgentLabAgent held, float length, float stiffness)
    {
        if (Add_195E48(held) is not { } node) return false;
        if (held._attachedTo is { _hasLinkList: true } previous) previous.UnlinkInstance_196520(held, update: true);
        HoldAttachmentOnSpring_1930B8(node, length, stiffness);
        return true;
    }

    // 2026-12-04
    private bool HoldInPlace_1961C8(float length, float stiffness)
    {
        if (Add_195E48(null) is not { } node) return false;
        HoldAttachmentInPlace_193258(node, length, stiffness);
        return true;
    }

    // 2026-12-04
    private void HoldAttachmentInPlace_193258(Attachment node, float length, float stiffness)
    {
        node.Damping = 0f;
        node.Stiffness = stiffness;
        node.Length = length;
        var place = Place; // 2026-12-15
        place.SyncPosition(); // 2026-12-15
        var position = place.Position; // 2026-12-15
        node.SpringPoint = new Vector3(position.X, position.Y, position.Z); // 2026-12-15
        var held = GameMath.QuatToMatrix_18E620(LocalRotation); // 2026-12-15
        held.M41 = position.X; // 2026-12-15
        held.M42 = position.Y; // 2026-12-15
        held.M43 = position.Z; // 2026-12-15
        held.M44 = position.W; // 2026-12-15
        node.Relative = held;
        node.Mode = 5;
        node.Flags &= ~HoldSettled;
    }

    // 2026-12-04
    private void HoldInPlaceStep_193948(Attachment node)
    {
        var held = node.Relative ?? Matrix4x4.Identity;
        if (Component5 is { } body)
        {
            body.SetMatrix_291460(held);
            return;
        }
        var place = Place; // 2026-12-18
        place.SyncPosition(); // 2026-12-18
        if (place.MoveTo(new Vector4(held.M41, held.M42, held.M43, held.M44))) PlaceMoved(); // 2026-12-18
        place.SyncRotation(); // 2026-12-18
        if (place.TurnTo(PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(held)))) PlaceMoved(); // 2026-12-18
    }

    // Amedo
    private Attachment? Add_195E48(AgentLabAgent? child)
    {
        if (!LinkInstance_195AC8(child, false)) return null;
        if (!_pathAllocated) // 2026-12-15
        {
            _pathAllocated = true;
            _pathFreed_20 = false;
        }
        if (_attachments.Count >= MaxAttachments) return null;
        var node = ConstructAttachment_1924F0(child);
        AddToPath_194A58(node);
        _pathFreed_20 = false;
        World.LastAttachment_82F8 = node;
        return node;
    }

    // Amedo
    private bool AttachInstance_196220(AgentLabAgent child, uint flags, Matrix4x4? matrix) =>
        AttachNode(child, WholeBody, flags, matrix, link: true);

    // Amedo
    internal bool HangOnExitPoint_195C78(AgentLabAgent child, int exit, uint flags, Matrix4x4? matrix, bool noLink) =>
        AttachNode(child, exit, flags, matrix, link: !noLink);

    private bool AttachNode(AgentLabAgent child, int exit, uint flags, Matrix4x4? matrix, bool link)
    {
        if (link && !LinkInstance_195AC8(child, false)) return false;
        if (!_pathAllocated)
        {
            _pathAllocated = true;
            _pathFreed_20 = false;
        }
        else if ((flags & 2) != 0)
        {
            var replaced = exit == WholeBody ? TakeUnslotted_194EC8() : TakeSlotted_194F48(exit);
            if (replaced is not null && (flags & 4) != 0)
            {
                replaced._attachedTo = null;
                replaced.AgentFlags &= ~0x40u;
                if (replaced.Pickup is { } pickup) pickup.Launch_109320(Vector3.Zero, -1f); // 2026-12-15
                else replaced.LaunchPhysics_22ECB0(Vector3.Zero, -1f);
            }
        }
        if (_attachments.Count >= MaxAttachments) return false;
        var node = ConstructAttachment_1924F0(child);
        if (exit == WholeBody) AttachToHolder_192768(node, (flags & 1) != 0, matrix, _attachPush1C);
        else AttachAtExitPoint_192B98(node, exit, (flags & 1) != 0, matrix);
        AddToPath_194A58(node);
        _pathFreed_20 = false;
        World.LastAttachment_82F8 = node;
        child._ref28 = this;
        child.AgentFlags |= 0x40;
        child._attachedTo = this;
        if ((flags & 8) != 0 && IndexOfLinked_195708(child) is var at and >= 0) _links[at] = (_links[at].Agent, (byte)(_links[at].Flags | 2));
        Trace($"attached {child.Entity.Name} at {(exit == WholeBody ? "body" : $"exit {exit}")}");
        return true;
    }

    // Amedo
    private bool AttachToAiPosition_196008(NavNode target)
    {
        if (!_pathAllocated)
        {
            _pathAllocated = true;
            _pathFreed_20 = false;
        }
        if (_attachments.Count >= MaxAttachments) return false;
        var node = ConstructPositionAttachment_192628(target);
        if (!AddToPath_194A58(node)) return false;
        _pathFreed_20 = false;
        node.SpringPoint = target.Position;
        target.Flags |= NavNode.Attached_30A71C;
        MakeAttachmentMatrix_193388(node, false); // 2026-12-15
        World.LastAttachment_82F8 = node;
        return true;
    }

    // Amedo
    internal bool UnlinkInstance_196520(AgentLabAgent child, bool update = false, bool force = false) // 2026-12-18
    {
        int index = IndexOfLinked_195708(child);
        if (index < 0) return false;
        bool detached = false;
        if (_pathAllocated && RemoveInstanceFromPath_194FC8(child, update))
        {
            child._ref28 = null;
            FreeEmptyPath_195848();
            detached = true;
        }
        UnlinkAt_195748(index, force);
        return detached;
    }

    // Amedo
    internal AgentLabAgent? DetachExitPoint_1965F8(int exit, bool keepLink = false)
    {
        if (!_pathAllocated || TakeSlotted_194F48(exit) is not { } child) return null;
        if (keepLink) child._ref28 = null;
        else LetGo_1957D8(child);
        return child;
    }

    // Amedo
    private AgentLabAgent? DetachUnslotted_196670()
    {
        if (!_pathAllocated) return null;
        var child = TakeUnslotted_194EC8();
        LetGo_1957D8(child);
        return child;
    }

    // Amedo
    private void UnlinkAll_1966F8()
    {
        if (_pathAllocated) ClearPath_194D80();
        ResetAttachmentsNode_195A78(); // 2026-12-14
    }

    // 2026-12-14
    private void ResetAttachmentsNode_195A78()
    {
        _pathAllocated = false;
        _pathFreed_20 = false;
        _attachments.Clear();
        _links.Clear();
        Array.Clear(_leftLinkFlags); // 2026-12-04
        _linkCursor = 0;
        _attachPush1C = 0f;
    }

    // Amedo
    private void ReleaseAttachmentsNode_196738(bool update, bool removeIfEmpty, bool clearOwner28)
    {
        if (clearOwner28) _ref28 = null;
        if (_pathAllocated)
        {
            for (int i = 0; i < _attachments.Count;)
            {
                var node = _attachments[i];
                switch (node.Kind)
                {
                    case KindInstance:
                        if (node.Child is { } child)
                        {
                            if (!UnlinkInstance_196520(child, update)) i++;
                        }
                        else
                        {
                            RemoveFromPath_194CC0(i, true);
                            UnlinkMissing_196B00();
                        }
                        break;
                    case KindPosition:
                        if (node.Target is { } target)
                        {
                            target.Position = SpringAnchor_193018(node);
                            target.Flags = (ushort)(target.Flags & ~NavNode.Attached_30A71C);
                        }
                        RemoveFromPath_194CC0(i, false);
                        UnlinkMissing_196B00();
                        break;
                    case KindSpring:
                        if (node.Hang && node.Child is { } hung)
                        {
                            if (!UnlinkInstance_196520(hung, update)) i++;
                        }
                        else
                        {
                            UnlinkMissing_196B00();
                            i++;
                        }
                        break;
                    default:
                        RemoveFromPath_194CC0(i, true);
                        UnlinkMissing_196B00();
                        break;
                }
                if (!_pathAllocated) break;
            }
            FreeEmptyPath_195848();
        }
        if (removeIfEmpty && _links.Count == 0 && AttachmentsListed) World.RemoveAttachments_197480(this); // 2026-12-18
    }

    // Amedo
    private bool FollowPath_196D58()
    {
        if (!_pathAllocated) return true;
        if (UpdatePath_195048() is not { } failed) return false; // 2026-12-02
        UnlinkInstance_196520(failed);
        return !_pathAllocated;
    }

    // Amedo
    internal void AttachmentsUpdate_196DB8()
    {
        if (FollowPath_196D58()) AgentFlags &= ~0x80u;
    }

    // Amedo
    internal void AttachmentsOf_196E20()
    {
        if (_hasLinkList) return;
        ResetAttachmentsNode_195A78(); // 2026-12-14
        _hasLinkList = true;
        World.RegisterAttachments_197188(this);
    }

    // Amedo
    internal void AttachmentsRemoved() => _hasLinkList = false;

    // Amedo
    private bool LostAllAttachments_229E60()
    {
        if (!_hasLinkList || !_pathFreed_20) return false;
        _pathFreed_20 = false;
        return true;
    }

    // Amedo
    internal void AttachmentsStep_1959D8()
    {
        if (!_hasLinkList) return;
        ReleaseAttachmentsNode_196738(false, false, true);
        UnlinkUnkept_196948();
        AgentFlags &= ~0x80u;
        AgentFlags &= ~0x40u;
        _attachedTo = null;
        _attachPush1C = 0f;
        _linkCursor = 0;
        if (NoneKept_195C28()) World.RemoveAttachments_197480(this);
    }

    // 2026-12-10
    internal Matrix4x4 ExitAnchor_293B70(int exit)
    {
        if (Anim is not { } anim || !ExitNodeKnown(exit)) return UnitRows(AnchorMatrix(exit)); // Amedo
        if (anim.KeptExitPoint(exit, out var kept)) return kept; // Amedo
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        Matrix4x4 m;
        if (BoundExitJoint_294DA8(exit) is { } joint)
        {
            var onJoint = GameMath.Mul_18E5A0(MeshDecoder.TwinMatToSys(Ogi!.ExitPoints[exit].Matrix), joint);
            m = GameMath.Mul_18E5A0(onJoint, place.Matrix);
        }
        else m = place.Matrix;
        m = NormalizedRows_293B70(m);
        anim.KeepExitPoint(exit, m); // Amedo
        return m;
    }

    // 2026-12-10
    private Matrix4x4? BoundExitJoint_294DA8(int exit)
    {
        if (Ogi is not { } ogi || exit >= ogi.ExitPoints.Count) return null;
        uint joint = ogi.ExitPoints[exit].ParentJointIndex & 0xFF;
        if (joint == 0xFF) return null;
        return JointsOf(ogi).TryGetValue((int)joint, out var transform) ? transform : null; // Amedo
    }

    // 2026-12-10
    private static Matrix4x4 NormalizedRows_293B70(Matrix4x4 m)
    {
        float inverse = GameMath.InvLength_11C030(2.4999998e-09f, m.M11, m.M12, m.M13);
        m.M11 = GameMath.Ps2Mul(m.M11, inverse);
        m.M12 = GameMath.Ps2Mul(m.M12, inverse);
        m.M13 = GameMath.Ps2Mul(m.M13, inverse);
        inverse = GameMath.InvLength_11C030(2.4999998e-09f, m.M21, m.M22, m.M23);
        m.M21 = GameMath.Ps2Mul(m.M21, inverse);
        m.M22 = GameMath.Ps2Mul(m.M22, inverse);
        m.M23 = GameMath.Ps2Mul(m.M23, inverse);
        inverse = GameMath.InvLength_11C030(2.4999998e-09f, m.M31, m.M32, m.M33);
        m.M31 = GameMath.Ps2Mul(m.M31, inverse);
        m.M32 = GameMath.Ps2Mul(m.M32, inverse);
        m.M33 = GameMath.Ps2Mul(m.M33, inverse);
        return m;
    }

    // Amedo
    internal Matrix4x4? ExitPoint_293B70(int exit) => HasExitNode_2952A0(exit) ? ExitAnchor_293B70(exit) : null;

    // Amedo 2026-10-04
    private static Matrix4x4 UnitRows(Matrix4x4 m)
    {
        var r0 = Unit(new Vector3(m.M11, m.M12, m.M13));
        var r1 = Unit(new Vector3(m.M21, m.M22, m.M23));
        var r2 = Unit(new Vector3(m.M31, m.M32, m.M33));
        return new Matrix4x4(r0.X, r0.Y, r0.Z, m.M14, r1.X, r1.Y, r1.Z, m.M24, r2.X, r2.Y, r2.Z, m.M34, m.M41, m.M42, m.M43, m.M44);
    }

    // Amedo 2026-10-04
    internal void AttachAtExit_195C78(AgentLabAgent child, int exit)
    {
        AttachmentsOf_196E20();
        HangOnExitPoint_195C78(child, exit, 0, null, noLink: true);
    }

    // Amedo
    private bool HasOgiAnimator_19DD30 => Ogi is { } ogi && !(ogi.Joints.Count == 1 && ogi.ExitPoints.Count == 0);

    // Amedo
    internal bool HasExitNode_2952A0(int exit) => GetGameNode_192118(3) is not null && ExitNodeKnown(exit); // 2026-12-19: the animation node looked up, then its exit table (inline in the original)

    // Amedo 2026-12-19: the same check without the node lookup (ours' own guards, where the original looks nothing up)
    private bool ExitNodeKnown(int exit) => exit >= 0 && HasOgiAnimator_19DD30 && GameObject is { } obj && exit < obj.ExitPointAmount;

    // 2026-12-19: GetGameNode (0x192118): the instance's node of a kind (its node list +0xD4 + 4 + 4 kind); ours: the field that
    // stands for it
    internal object? GetGameNode_192118(int kind) => kind switch
    {
        1 => ControllerType >= 0 ? this : null, // the agent node (+0x84 its agent; ours' mask bit 1)
        3 => HasOgiAnimator_19DD30 ? Ogi : null, // the animation node
        6 => _hasLinkList ? this : null, // the attachments node
        22 => World.CutsceneCamera, // the follow node (its camera); Amedo: ours' one camera, the world's
        >= 0 and < 32 => ((_controllerNode >> kind) & 1) != 0 ? this : null, // the controller node, its kind = the controller type
        _ => null,
    };

    private Matrix4x4 AnchorMatrix(int exit)
    {
        if (exit == WholeBody || !ExitNodeKnown(exit)) return LocalMatrix; // Amedo
        var ogi = Ogi; // Amedo 2026-09-30
        if (ogi is null || exit >= ogi.ExitPoints.Count) return LocalMatrix; // Amedo
        var e = ogi.ExitPoints[exit];
        var joints = JointsOf(ogi); // Amedo 2026-09-30
        var joint = joints.TryGetValue((int)e.ParentJointIndex, out var jw) ? jw : Matrix4x4.Identity;
        return MeshDecoder.TwinMatToSys(e.Matrix) * joint * LocalMatrix;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI, Dictionary<int, Matrix4x4>> RestJoints = new(); // Amedo 2026-09-30

    // Amedo 2026-09-30
    private Dictionary<int, Matrix4x4> JointsOf(Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyOGI ogi) =>
        Anim?.JointWorlds ?? RestJoints.GetValue(ogi, MeshDecoder.ComputeJointWorlds);

    private void SetObject(uint arg0, uint arg1)
    {
        switch (arg0 & 3)
        {
            case 1: _busy = true; break;
            case 2: _busy = false; break;
        }
        switch ((arg1 >> 2) & 3) // Amedo
        {
            case 1: MotionCarries_18 = true; break;
            case 2: MotionCarries_18 = false; break;
        }
        if (_physics?.Body is { } body)
        {
            body.Flags = (uint)Toggle(body.Flags, (arg0 >> 10) & 3, 0x20);
            body.Flags = (uint)Toggle(body.Flags, arg1 & 3, 0x40);
        }
        AgentFlags = Toggle(AgentFlags, (arg0 >> 2) & 3, 0x400); // Amedo 2026-09-27
        if (((arg0 >> 2) & 3) != 0) ApplyRendered(); // Amedo 2026-09-27
        AgentFlags = Toggle(AgentFlags, (arg0 >> 4) & 3, 0x10);
        switch ((arg0 >> 6) & 3) // Amedo
        {
            case 1: Wake_1974C8(); break;
            case 2:
                NodeSleep_58(); // 2026-12-18
                Sleep_197508();
                break;
        }
        switch ((arg1 >> 4) & 3) // Amedo
        {
            case 1: SetSolid_1A1200(true); break;
            case 2: SetSolid_1A1200(false); break;
        }
        if ((arg0 & 0x40000000) != 0) SetActivityRadius((arg0 >> 21) & 0xFF);
        if ((arg0 & 0x20000000) != 0) _animExtra = ((arg0 >> 13) & 0xFF) == 0xFF ? (ushort)0xFFFF : (ushort)(((arg0 >> 13) & 0xFF) * ((arg0 >> 13) & 0xFF)); // Amedo 2026-10-01
    }

    private static uint Toggle(uint flags, uint mode, uint bit) => mode switch
    {
        1 => flags | bit,
        2 => flags & ~bit,
        _ => flags,
    };

    // 2026-12-14
    private void SpinWithParent_24EE10(uint arg0, uint flags)
    {
        if (_attachedTo is not { } parent) return;
        var velocity = parent._velocity;
        var axis = Vector4.Zero;
        if ((flags & 0x38) != 0)
        {
            var pp = parent.Place;
            pp.RotateAndTranslate_18AFA8();
            var m = pp.Matrix;
            axis = (flags & 8) != 0 ? new Vector4(m.M11, m.M12, m.M13, m.M14)
                 : (flags & 0x10) != 0 ? new Vector4(m.M21, m.M22, m.M23, m.M24) : new Vector4(m.M31, m.M32, m.M33, m.M34);
        }
        float inv = GameMath.InvLength_11C030(2.4999998e-09f, axis);
        var unit = new Vector3(GameMath.Ps2Mul(axis.X, inv), GameMath.Ps2Mul(axis.Y, inv), GameMath.Ps2Mul(axis.Z, inv));
        float along = GameMath.Ps2Dot(unit, velocity);
        float elapsed = GameMath.Ps2Mul(StepTicks, World.Clocks.SecondsPerClockUnit_3097E0);
        int angle = GameMath.FromValue_11BFA0(GameMath.Ps2Mul(GameMath.Ps2Mul(along, BitConverter.UInt32BitsToSingle(arg0)), elapsed), 1);
        var place = Place;
        uint turned = (flags & 1) != 0 ? place.TurnPlaceAboutX_19A788(angle)
                    : (flags & 2) != 0 ? place.TurnPlaceAboutY_19A840(angle)
                    : (flags & 4) != 0 ? place.TurnPlaceAboutZ_19A8F8(angle) : 0;
        if (turned != 0) PlaceMoved();
    }

    // Amedo
    internal void ReleaseAttachments()
    {
        if (_hasLinkList) ReleaseAttachmentsNode_196738(false, false, false);
        AgentFlags &= ~0x40u;
        AgentFlags &= ~0x80u;
        _attachedTo = null;
    }

    // 2026-12-18
    private void DetachAll_1292D0()
    {
        if (!_hasLinkList) return;
        ReleaseAttachmentsNode_196738(true, true, false);
        AgentFlags &= ~0x80u;
    }

    // 2026-12-18
    private void AttachAllLinked_129250(uint w)
    {
        if (!_hasLinkList) return;
        if ((w & 1) != 0) AttachLinkedToSlot_196478((int)((w >> 1) & 0x3F), false);
        else AttachLinked_1963E8(false);
    }

    // 2026-12-18
    private void AttachLinked_1963E8(bool flag)
    {
        for (int i = 0; i < _links.Count; i++)
            if (_links[i].Agent is { } link) AttachInstance_196220(link, flag ? 1u : 0u, null);
    }

    // 2026-12-18
    private void AttachLinkedToSlot_196478(int slot, bool flag)
    {
        for (int i = 0; i < _links.Count; i++)
            if (_links[i].Agent is { } link) HangOnExitPoint_195C78(link, slot, flag ? 1u : 0u, null, false);
    }

    // Amedo
    private void DropAttachedObject(uint arg0)
    {
        int exit = (int)((arg0 >> 16) & 0xFF);
        int mode = (int)((arg0 >> 24) & 7);
        ushort message = (ushort)(arg0 & 0xFFFF);
        if ((AgentFlags & 0x80) == 0 || mode >= 4 || !_hasLinkList) return; // Amedo
        var child = exit != WholeBody ? DetachExitPoint_1965F8(exit) : DetachUnslotted_196670();
        if (child is null) return;
        if (_links.Count == 0) AgentFlags &= ~0x80u; // Amedo 2026-10-01
        if ((arg0 & 0x20000000) != 0) child._busy = false;
        child.AgentFlags &= ~0x40u; // Amedo
        child._attachedTo = null;
        Trace($"dropped {child.Entity.Name} from {(exit == WholeBody ? "body" : $"exit {exit}")}{(message != 0xFFFF ? $", message {message}" : "")}");
        if (child.ControllerType >= 0) // 2026-12-18
        {
            if (child.Pickup is null && (child.AgentFlags & 0x8000) != 0) child.Touched_22FC98(0.1f, this); // Amedo 2026-10-05
            bool crate = child.ControllerType == 13; // 2026-12-18
            if (mode == 1 || (mode == 3 && !crate)) // 2026-12-18
            {
                if (child.Pickup is { } pickup) pickup.Launch_109320(Vector3.Zero, -1f); // 2026-12-15
                else child.LaunchPhysics_22ECB0(Vector3.Zero, -1f);
            }
            else if (mode is 2 or 3 && crate) child.StartCrateFall(); // 2026-12-18
        }
        if (message != 0xFFFF) child.Deliver(message, this);
    }

    // Amedo 2026-10-06
    private void ThrowAttachedObject_24DD10(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);
        if ((AgentFlags & 0x80) == 0 || !_hasLinkList) return;
        int exit = (int)(w & 0xFF);
        var child = exit != WholeBody ? DetachExitPoint_1965F8(exit) : DetachUnslotted_196670(); // Amedo
        if (child is null) return;
        AgentFlags &= ~0x80u;
        if ((w & 0x80000000) != 0) child._busy = false;
        child.AgentFlags &= ~0x40u;
        child._attachedTo = null; // 2026-12-18
        if (child.ControllerType < 0) return; // 2026-12-18
        float g = RootController().FloatValueOf(Arg(5)); // 2026-12-18
        var target = SourcePosition((int)((w >> 12) & 0xFF), (int)((w >> 20) & 0xFF), (int)((w >> 8) & 0xF), (w & 0x20000000) != 0 ? new Vector3(F(1), F(2), F(3)) : null);
        if ((w & 0x40000000) != 0) target = World.Rng.JitterVector_23C848(target, F(7), 1f, 1f, 1f); // Amedo
        var p = child.SyncedPlacePosition(); // 2026-12-18
        float dx = GameMath.Ps2Sub(target.X, p.X), dz = GameMath.Ps2Sub(target.Z, p.Z), dy = GameMath.Ps2Sub(target.Y, p.Y); // 2026-12-18
        float hd = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz))); // 2026-12-18
        float speed = RootController().FloatValueOf(Arg(6)); // 2026-12-18
        float t = GameMath.Ps2Div(hd, speed); // 2026-12-18
        float gravity = 0f <= g ? g : 30f;
        float k = GameMath.Ps2Div(speed, hd); // 2026-12-18
        var v = new Vector3(GameMath.Ps2Mul(dx, k), GameMath.Ps2Div(GameMath.Ps2Add(dy, GameMath.Ps2Mul(GameMath.Ps2Mul(gravity, GameMath.Ps2Mul(t, 0.5f)), t)), t), GameMath.Ps2Mul(dz, k)); // 2026-12-18
        Trace($"throw {child.Entity.Name} to {target} v {v}");
        if (child.Pickup is { } pickup) pickup.Launch_109320(v, g); // 2026-12-15
        else child.LaunchPhysics_22ECB0(v, g);
    }

    // Amedo
    private void RequestAttachmentFocus_221D68(uint arg0)
    {
        int exit = (int)(arg0 & 0xFF);
        AgentLabAgent? child = null;
        if (_hasLinkList && _pathAllocated) child = exit != WholeBody ? SlottedAttachment_194E70(exit) : UnslottedAttachment_194E10();
        if (child is not null) FocusOn(child);
        else _hasFocusObject = _hasFocusPosition = false;
    }

    // Amedo
    private void DestroySpawnedAttachment_21FD48(uint arg0)
    {
        if (!_hasLinkList) return;
        int exit = (int)(arg0 & 0xFF);
        if (exit == WholeBody && (arg0 & 0x100) != 0)
        {
            DestroySpawnedLinks_196BB8(true);
            return;
        }
        var child = !_pathAllocated ? null : exit != WholeBody ? SlottedAttachment_194E70(exit) : UnslottedAttachment_194E10();
        if (child is null || child.InstanceId_154 == -1) return; // 2026-12-13
        if (exit != WholeBody) DetachExitPoint_1965F8(exit);
        else DetachUnslotted_196670();
        Trace($"destroyed spawned attachment {child.Entity.Name}");
        child.Sleep_197508(); // 2026-12-18
        child.NodeSleep_58(); // 2026-12-18
    }

    // 2026-12-18
    private void DestroySpawnedLinks_196BB8(bool destroy)
    {
        int i = 0;
        while (i < _links.Count)
        {
            var link = _links[i].Agent;
            if (link is null || link.InstanceId_154 == -1)
            {
                i++;
                continue;
            }
            UnlinkIndex_196CB0(i);
            if (!destroy)
            {
                i++;
                continue;
            }
            Trace($"destroyed spawned link {link.Entity.Name}");
            link.NodeSleep_58();
            link.Sleep_197508();
            if (i < _links.Count && ReferenceEquals(_links[i].Agent, link)) i++; // Amedo 2026-12-18
        }
    }

    // Amedo
    private AgentLabAgent? UnlinkIndex_196CB0(int index)
    {
        var child = _links[index].Agent;
        if (!_pathAllocated) return UnlinkAt_195748(index, false) ? child : null; // Amedo
        RemoveInstanceFromPath_194FC8(child!, true); // Amedo
        LetGo_1957D8(child);
        return child; // Amedo
    }

    // Amedo
    private void DestroyInstanceInBox_24F4B0()
    {
        var (min, max) = TreeBox;
        var hits = World.QueryBox_1ECFC0(min, max, 0x100, 1, 0, true, null, 0x20);
        if (hits.Count > 0) hits[0].Sleep_197508(); // 2026-12-18
    }

    // 2026-12-04
    internal void TriggerInstanceGone()
    {
        _destroyed = true;
        Entity.Active = false;
    }

    // Amedo 2026-10-01
    private void DestroySelf()
    {
        ReleaseRoute_20EFC8(); // Amedo
        ReleaseRigidBody_23DED8(); // Amedo
        _destroyed = true;
        Entity.Active = false;
        ClearTrails();
        if (World.Spawned.Contains(this)) _spawnedBy?.DropLinksTo(this);
        ReleaseAttachments();
        if (!_hasLinkList) return; // Amedo
        UnlinkAll_1966F8();
        World.RemoveAttachments_197480(this);
    }

    // Amedo
    private float AttachedAtExit(int exit) =>
        _hasLinkList && _pathAllocated && (exit == WholeBody ? UnslottedAttachment_194E10() : SlottedAttachment_194E70(exit)) is not null ? 1f : 0f;

    // Amedo
    private void AttachLinkedObject(PS2BehaviourCommand cmd)
    {
        var a = cmd.Arguments;
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint w = Arg(0);

        AgentLabAgent? owner = this, child;
        int sel = (int)((w >> 17) & 0xF);
        if (sel != 0xF)
        {
            if (GetGameNode_192118(6) is null) return; // 2026-12-19: my attachments node (0x24C77C)
            child = LinkAt(sel);
        }
        else
        {
            switch (w & 7)
            {
                case 0:
                    if ((w & 0x800000) != 0) { owner = FocusObject; child = this; } // Amedo 2026-09-29
                    else child = FocusObject;
                    break;
                case 1: child = AwakeSlot118(); break;
                case 2: child = CachedTemplate(); break;
                default: return;
            }
        }
        if (owner is null || child is null) return; // Amedo
        if (owner.GetGameNode_192118(1) is null || child.GetGameNode_192118(1) is null) return; // 2026-12-19: their agent nodes (0x24C8F0, 0x24C904)
        if ((child.AgentFlags & 0x40) != 0) return; // Amedo
        if (child.TakesPackets) child.StopPhysicsToAttach_24C948(); // 2026-12-18

        Matrix4x4? matrix = null;
        if ((w & 0x18000) != 0)
        {
            var m = (w & 0x10000) != 0 ? GameMath.RotXYZ_183220((int)Arg(5), (int)Arg(6), (int)Arg(7)) : Matrix4x4.Identity; // 2026-12-03
            m.M41 = F(1); m.M42 = F(2); m.M43 = F(3); m.M44 = F(4); // 2026-12-03
            matrix = m;
        }
        owner.AttachmentsOf_196E20();
        int exit = (int)((w >> 3) & 0xFF);
        bool attached = exit != WholeBody ? owner.HangOnExitPoint_195C78(child, exit, 1, matrix, false) : owner.AttachInstance_196220(child, 1, matrix);
        if (!attached) return;
        owner.AgentFlags |= 0x80; // Amedo 2026-09-30
        child._ref28 = owner;
        owner._ref28 = child;
        if ((w & 0x400000) != 0) child._busy = true;
        child._attachedTo = owner;
        child.AgentFlags |= 0x40;
        uint mode = (w >> 11) & 0xF;
        if (mode == 0) return;
        if (owner.GetGameNode_192118(6) is null) return; // 2026-12-19: its attachments node (0x24CB34)
        if (mode == 2 && World.LastAttachment_82F8 is Attachment last) last.Kind = KindInstance;
        SetLastAttachmentMode_196D30((int)mode);
    }

    // Amedo
    private void SetLastAttachmentMode_196D30(int mode)
    {
        if (World.LastAttachment_82F8 is Attachment last) last.Mode = mode;
        World.LastAttachment_82F8 = null;
    }

    // Amedo
    private void StopPhysicsToAttach_24C948()
    {
        if (_physics is { } ctrl)
        {
            ctrl.Body = null;
            if (ctrl.TerrainType >= 9) ctrl.Flags = (ctrl.Flags & ~(0xFUL << 36)) | (1UL << 36);
            if (ctrl.PairType >= 9) ctrl.Flags = (ctrl.Flags & ~(0xFUL << 32)) | (1UL << 32);
            if (_contactResponse is null) AgentFlags &= ~0x8000u;
        }
        ReleaseTrajectory_23DD80();
        ReleaseMotionBlock_23DDD0();
    }
}
