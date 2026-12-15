using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Streaming;

// Amedo 2026-09-28
public sealed class WallHull
{
    public Vector3[] Corners { get; } = new Vector3[4];
    public Vector4 Plane { get; private set; }
    public Matrix4x4 Edges { get; private set; } // 2026-12-06

    public static WallHull Build_1EBCE0(in Vector3 c0, in Vector3 c1, in Vector3 c2, in Vector3 c3)
    {
        var w = new WallHull();
        w.Corners[0] = c0; w.Corners[1] = c1; w.Corners[2] = c2; w.Corners[3] = c3;
        w.Plane = GameMath.PlaneFromTriangle_185DC0(c0, c2, c1);
        float x = 0f, y = 0f, z = 0f; // 2026-12-06
        foreach (var c in w.Corners) // 2026-12-06
        {
            x = GameMath.Ps2Add(x, c.X);
            y = GameMath.Ps2Add(y, c.Y);
            z = GameMath.Ps2Add(z, c.Z);
        }
        var middle = new Vector3(GameMath.Ps2Mul(x, 0.25f), GameMath.Ps2Mul(y, 0.25f), GameMath.Ps2Mul(z, 0.25f)); // 2026-12-06
        var along = new Vector4(w.Plane.X, w.Plane.Y, w.Plane.Z, 1f); // 2026-12-06
        Span<Vector4> planes = stackalloc Vector4[4]; // 2026-12-06
        for (int i = 0; i < 4; i++)
        {
            GameMath.PlaneThroughEdge_186050(out planes[i], new Vector4(w.Corners[i], 1f), new Vector4(w.Corners[(i + 1) & 3], 1f), along);
            if (GameMath.PlaneSideOf_18D1D8(planes[i], middle) == 3) planes[i] = -planes[i]; // 2026-12-06
        }
        w.Edges = new Matrix4x4(planes[0].X, planes[1].X, planes[2].X, planes[3].X, planes[0].Y, planes[1].Y, planes[2].Y, planes[3].Y, // 2026-12-06
                                planes[0].Z, planes[1].Z, planes[2].Z, planes[3].Z, planes[0].W, planes[1].W, planes[2].W, planes[3].W);
        return w;
    }

    // 2026-12-06
    public bool Contains_1EC0C8(in Vector4 p) // 2026-12-14
    {
        float d = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(Plane.X, p.X), GameMath.Ps2Mul(Plane.Y, p.Y)), GameMath.Ps2Mul(Plane.Z, p.Z)), Plane.W);
        if (!(d < 2f) || !(0f < d)) return false;
        if (GameMath.PlaneSideOf_18D1D8(Plane, new Vector3(p.X, p.Y, p.Z)) != 1) return false; // 2026-12-14
        var sides = GameMath.TransformByRows_18E530(Edges, p); // 2026-12-14
        return 0f <= sides.X && 0f <= sides.Y && 0f <= sides.Z && 0f <= sides.W;
    }

    // 2026-12-06
    public static void PortalPlanes_1EBF38(WallHull wall, Vector3 eye, Span<Vector4> planes)
    {
        var c = wall.Corners;
        var center = c[0];
        for (int i = 1; i < 4; i++) center = new Vector3(GameMath.Ps2Add(center.X, c[i].X), GameMath.Ps2Add(center.Y, c[i].Y), GameMath.Ps2Add(center.Z, c[i].Z)); // 2026-12-06
        center = new Vector3(GameMath.Ps2Mul(center.X, 0.25f), GameMath.Ps2Mul(center.Y, 0.25f), GameMath.Ps2Mul(center.Z, 0.25f)); // 2026-12-06
        planes[0] = GameMath.FacePlaneTowards_200E98(GameMath.PlaneFromTriangle_185DC0(c[0], c[1], c[2]), center);
        for (int i = 0; i < 4; i++)
            planes[i + 1] = GameMath.FacePlaneTowards_200E98(GameMath.PlaneFromTriangle_185DC0(eye, c[i], c[(i + 1) % 4]), center);
        planes[5] = GameMath.PlaneFromTriangle_185DC0(eye, c[3], c[0]);
    }
}
