using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private NavRoute? _route; // Amedo
    // 2026-12-18: the node's waypoints (+0x124): GetInstanceNodeFromObject 0x12DCF0 gives them to characters, creatures, generic objects and grabbables (ObjectNode::Initialise 0x22EB88)
    private bool HasWaypoints_124 => GameObject?.Type is Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Character
        or Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Creature
        or Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.GenericObject
        or Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Grabbable;
    private NavPath? _routePath; // Amedo
    private int _routeIndex = 0xFF;
    private float _logicalRadius = 2f; // 2026-12-02

    private NavNode? RouteNode(int index) => _route is { } r && index >= 0 && index < r.Count ? World.PathFinder.PositionAt_253588(r, index) : null; // Amedo

    // 2026-12-17
    private NavNode? RoutePoint_253588(int index) => _route is { } r ? World.PathFinder.PositionAt_253588(r, index) : null;

    // 2026-12-17
    private int RouteStep(bool previous)
    {
        if (!previous) return _routeIndex;
        int index = (_routeIndex - 1) & 0xFF;
        return index == 0xFF ? 0 : index;
    }

    // 2026-12-17
    private bool RoutePointFlag(bool previous, ushort mask) => RoutePoint_253588(RouteStep(previous)) is { } point && (point.Flags & mask) != 0;

    private NavNode? EdgeEndNode() => RouteNode(_routeIndex - 1 >= 0 ? _routeIndex - 1 : 0);

    private bool EdgeNeedsJump() => EdgeHasFlag(4);

    // Amedo
    private bool EdgeHasFlag(ushort bit) => _route is not null && !_endReached && _routePath is { } path && (path.Flags & bit) != 0;

    // Amedo
    private void SetRoute_20EB48(NavRoute route)
    {
        if (_route is { } old) World.PathFinder.Leave_253718(old);
        _route = route;
        _routeIndex = (route.Count - 1) & 0xFF;
        _routePath = World.PathFinder.PathTo_2535D0(route, _routeIndex);
        World.PathFinder.Occupy_253660(route);
    }

    // Amedo
    private void ReleaseRoute_20EFC8()
    {
        _routeIndex = 0xFF;
        if (_route is null) return;
        World.PathFinder.Leave_253718(_route);
        _routePath = null;
        _route = null;
    }

    // 2026-12-14
    private void ClearRoute_20EAD8()
    {
        _routeIndex = 0xFF;
        _keyCurrent = 0;
        if (_route is not null) World.PathFinder.Leave_253718(_route);
        _pathAlong = 0f;
        _endReached = false;
        _route = null;
        _routePath = null;
    }

    // Amedo
    private void PreviousRouteStep_20EEB0()
    {
        if (_route is null) return;
        _routeIndex = (_routeIndex - 1) & 0xFF;
        if (_routeIndex == 0xFF)
        {
            _routeIndex = 0;
            _endReached = true;
        }
        _routePath = World.PathFinder.PathTo_2535D0(_route, _routeIndex);
    }

    // Amedo
    private void NextRouteStep_20EF40()
    {
        if (_route is null) return;
        if (_endReached)
        {
            _routeIndex = 1;
            _endReached = false;
        }
        else _routeIndex = (_routeIndex + 1) & 0xFF;
        if (_routeIndex == _route.Count) _routeIndex = (_routeIndex - 1) & 0xFF;
        _routePath = World.PathFinder.PathTo_2535D0(_route, _routeIndex);
    }

    // Amedo
    private void RestartRoute_20EF20()
    {
        if (_route is null) return;
        _routePath = null;
        _routeIndex = 0;
    }

    private void GetShortRoute(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        ulong flags = Arg(5) | ((ulong)Arg(6) << 32);

        ReleaseRoute_20EFC8(); // Amedo
        _endReached = false;

        var start = SyncedPlacePosition(); // 2026-12-18
        if ((flags & 0x100000000) != 0)
        {
            float ahead = RootController().FloatValueOf(Arg(11)); // 2026-12-18
            Place.RotateAndTranslate_18AFA8(); // 2026-12-18
            var m = Place.Matrix; // 2026-12-18
            start = GameMath.Ps2Add(start, GameMath.Ps2Mul(new Vector3(m.M31, m.M32, m.M33), ahead)); // 2026-12-18
        }
        var offset = new Vector3(F(1), F(2), F(3));
        var dest = SourcePosition((int)(flags & 0xFF), (int)((flags >> 8) & 0xFF), (int)((flags >> 28) & 0xF),
                                  (flags & 0x2000000) != 0 ? offset : null);

        var nav = Chunk.Nav; // Amedo 2026-09-28
        ushort fromNeed = (ushort)(Arg(13) >> 16), fromSkip = (ushort)(Arg(14) & 0xFFFF); // Amedo
        ushort toNeed = (ushort)(Arg(12) >> 16), toSkip = (ushort)(Arg(13) & 0xFFFF);
        var from = (fromNeed | fromSkip) != 0 ? nav.Nearest_23BC80(start, out _, fromNeed, fromSkip) : nav.NearestIndex_23BBB8(start, out _); // 2026-12-14
        var to = (toNeed | toSkip) != 0 ? nav.Nearest_23BC80(dest, out _, toNeed, toSkip) : nav.NearestIndex_23BBB8(dest, out _); // 2026-12-14
        if (from is null || to is null) return;
        if (F(15) > 0f && GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.Ps2DistanceSq(from.Position, start)), from.Radius) > F(15)) return; // 2026-12-18
        if (F(16) > 0f && GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.Ps2DistanceSq(to.Position, dest)), to.Radius) > F(16)) return; // 2026-12-18

        var req = new NavRequest // Amedo
        {
            StartPos = (ushort)from.Index,
            GoalPos = (ushort)to.Index,
            StartNav = (ushort)nav.Index,
            GoalNav = (ushort)nav.Index,
        };
        if ((flags & 0x4000000) != 0) req.Flags = 4;
        else
        {
            if ((flags & 0x400000) != 0) req.Flags |= 2;
            if ((flags & 0x200000000) == 0) req.Flags |= 0x200000;
            if ((flags & 0x1000000000) == 0) req.Flags |= 0x1000000;
            if ((flags & 0x20000) == 0) req.Flags |= 0x20000 | 0x40000 | 0x80000;
            else
            {
                if ((flags & 0x80000) == 0) req.Flags |= 0x40000;
                if ((flags & 0x40000) == 0) req.Flags |= 0x80000;
            }
            if ((flags & 0x800000000) == 0) req.Flags |= 0x800000;
            if ((flags & 0x400000000) == 0) req.Flags |= 0x400000;
            if ((flags & 0x100000) == 0) req.Flags |= 0x100000;
            if ((flags & 0x1000000) != 0) req.Flags |= 8;
            if ((flags & 0x800000) != 0) { req.Flags |= 0x10; req.Value14 = RootController().FloatValueOf(Arg(8)); } // 2026-12-18
            if ((flags & 0x8000000) != 0) req.Flags |= 0x20;
        }
        var pf = World.PathFinder;
        pf.Start_1200 = start;
        pf.Dest_1210 = dest;
        pf.Mid_1220 = GameMath.Ps2Mul(GameMath.Ps2Add(dest, start), 0.5f); // 2026-12-18
        pf.Radius2_1230 = GameMath.Ps2DistanceSq(start, pf.Mid_1220); // 2026-12-18
        if ((flags & 0x800000) != 0) pf.SetNearFocusWeight_251CA8(req.Value14);
        if (pf.Search_242868(req) is not { } route) return;
        SetRoute_20EB48(route);
        Trace($"route: {route.Count} nodes (request 0x{req.Flags:X})");
    }

    private bool InsideNode(NavNode? node)
    {
        if (node is null) return false;
        var (min, max) = TreeBox; // 2026-12-15
        float Mid(float lo, float hi) => GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(hi, lo), 0.5f), lo); // 2026-12-17
        float px = Mid(min.X, max.X), py = Mid(min.Y, max.Y), pz = Mid(min.Z, max.Z);
        var at = node.Position;
        if (GameMath.Ps2Add(at.Y, 3.7f) < py || py < GameMath.Ps2Sub(at.Y, 0.8f)) return false;
        float dx = GameMath.Ps2Sub(px, at.X), dz = GameMath.Ps2Sub(pz, at.Z);
        return GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz)) < GameMath.Ps2Mul(node.Radius, node.Radius);
    }

    // 2026-12-03
    private static Vector3 ScaleUnit_11C030(Vector3 v, float scale)
    {
        float k = GameMath.InvLength_11C030(2.4999998e-09f, v.X, v.Y, v.Z);
        return new Vector3(GameMath.Ps2Mul(GameMath.Ps2Mul(v.X, k), scale), GameMath.Ps2Mul(GameMath.Ps2Mul(v.Y, k), scale), GameMath.Ps2Mul(GameMath.Ps2Mul(v.Z, k), scale));
    }


    // 2026-12-03
    private bool RouteStepPosition_20AF58(ref Vector3 position, bool current, float corner, float toward, float scatter, float sideways, float lift)
    {
        if (_route is null) return false;
        if ((current ? RouteNode(_routeIndex) : EdgeEndNode()) is not { } step) return false;
        var point = step.Position;
        float room = GameMath.Ps2Sub(step.Radius, _logicalRadius);
        var place = Place; // 2026-12-18
        place.SyncPosition(); // 2026-12-18
        var here = new Vector3(place.Position.X, place.Position.Y, place.Position.Z); // 2026-12-18
        bool moved = false;
        if (corner != 0f && RouteNode(current ? (_routeIndex >= 1 ? _routeIndex - 1 : -1) : (_routeIndex >= 2 ? _routeIndex - 2 : -1)) is { } back)
        {
            var mid = GameMath.Ps2Mul(GameMath.Ps2Add(ScaleUnit_11C030(GameMath.Ps2Sub(back.Position, point), 1f), ScaleUnit_11C030(GameMath.Ps2Sub(here, point), 1f)), 0.5f);
            point = GameMath.Ps2Add(point, ScaleUnit_11C030(mid, GameMath.Ps2Mul(room, corner)));
            moved = true;
        }
        if (scatter != 0f)
        {
            float x = World.Rng.GetRandFloat__18C130(1f);
            float z = World.Rng.GetRandFloat__18C130(1f);
            point = GameMath.Ps2Add(point, ScaleUnit_11C030(new Vector3(x, 0f, z), GameMath.Ps2Mul(room, scatter)));
            moved = true;
        }
        if (0f < sideways || 0f < lift || 0f < toward)
        {
            var d = GameMath.Ps2Sub(here, point);
            float k = GameMath.InvLength_11C030(2.4999998e-09f, d.X, d.Y, d.Z);
            var way = new Vector3(GameMath.Ps2Mul(d.X, k), point.Y, GameMath.Ps2Mul(d.Z, k));
            var move = GameMath.Ps2Mul(GameMath.Ps2Mul(way, room), toward);
            var across = new Vector3(GameMath.Ps2Sub(GameMath.Ps2Mul(way.Y, 0f), GameMath.Ps2Mul(way.Z, 1f)),
                                     GameMath.Ps2Sub(GameMath.Ps2Mul(way.Z, 0f), GameMath.Ps2Mul(way.X, 0f)),
                                     GameMath.Ps2Sub(GameMath.Ps2Mul(way.X, 1f), GameMath.Ps2Mul(way.Y, 0f)));
            move = GameMath.Ps2Add(move, GameMath.Ps2Mul(GameMath.Ps2Mul(across, room), sideways));
            move = GameMath.Ps2Add(move, GameMath.Ps2Mul(GameMath.Ps2Mul(Vector3.UnitY, 4.5f), lift));
            point = GameMath.Ps2Add(point, move);
            moved = true;
        }
        if (moved)
        {
            var at = step.Position;
            float dx = GameMath.Ps2Sub(at.X, point.X), dz = GameMath.Ps2Sub(at.Z, point.Z);
            if (GameMath.Ps2Mul(room, room) < GameMath.Ps2Add(GameMath.Ps2Mul(dx, dx), GameMath.Ps2Mul(dz, dz)))
                point = GameMath.Ps2Add(ScaleUnit_11C030(GameMath.Ps2Sub(point, at), room), at);
        }
        position = point;
        return true;
    }

    private void NowMoveForwards(uint valueWord)
    {
        float step = GameMath.Ps2Mul(RootController().FloatValueOf(valueWord), World.FrameSeconds_309D04); // 2026-12-14
        if (Place.MovePlaceLocally_19A430(new Vector4(0f, 0f, step, 1f)) == 0) return; // 2026-12-07
        ShowPlace(); // Amedo 2026-12-07
        MarkMoved_197048(); // 2026-12-07
    }

    // 2026-12-18
    private void NowStrafe_2224D0(uint valueWord, bool left)
    {
        float value = RootController().FloatValueOf(valueWord);
        float step = GameMath.Ps2Mul(left ? -value : value, World.FrameSeconds_309D04);
        if (Place.MovePlaceLocally_19A430(new Vector4(step, 0f, 0f, 1f)) == 0) return;
        ShowPlace(); // Amedo
        MarkMoved_197048();
    }

    // 2026-12-18
    private void NowTurn_2156F8(uint angleWord, bool left)
    {
        float frame = World.FrameSeconds_309D04;
        int angle = GameMath.Trunc(GameMath.Ps2Mul(GameMath.CvtSW(RootController().AngleValue_209320(angleWord)), left ? -frame : frame));
        if (angle == 0) return;
        var place = Place;
        place.SyncRotation();
        place.MarkTurned();
        place.Rotation = PlaceTransform.AsVector(GameMath.Mul_18D558(GameMath.RotationY_18D620(angle), PlaceTransform.AsQuaternion(place.Rotation)));
        ShowPlace(); // Amedo
        MarkMoved_197048();
    }
}
