using System.Numerics;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-29
public sealed partial class AgentLabAgent
{
    internal AgentLabAgent? CameraCodeObject(int code) => CodeObject(code);

    internal Vector3? CameraCodePosition(int code) => CodePosition(code, out var p) ? p : null;

    internal PathSpline? PathAt(int index) => index < _paths.Count ? _paths[index] : null;

    public bool LocalBox(out Vector4 min, out Vector4 max)
    {
        min = max = new Vector4(0f, 0f, 0f, 1f);
        if (Ogi?.BoundingBox is not { Length: >= 2 } bb) return false;
        min = new Vector4(bb[0].X, bb[0].Y, bb[0].Z, bb[0].W);
        max = new Vector4(bb[1].X, bb[1].Y, bb[1].Z, bb[1].W);
        return true;
    }

    private void CutsceneCamera(int op, List<uint> a)
    {
        if (World.CutsceneCamera is not { } cam)
        {
            World.Unimplemented("command", op, "cutscene camera without a game camera");
            return;
        }
        switch (op)
        {
            case 594: cam.ToggleCutsceneCamera_111520(a); break;
            case 592: cam.CameraSaveParams_1111D8(a); break; // 2026-12-16
            case 595: cam.CutsceneTargets_1118C8(this, a); break;
            case 591: cam.CutsceneShot_110360(a); break;
            case 626: // Amedo
            case 627:
            case 628:
            case 629: // 2026-12-18
            case 560:
            case 652: cam.CameraNode_1201B8(op, a); break; // Amedo
            case 559: // Amedo
                cam.SetCamera_10F1D0(a, word => RootController().AngleValue_209320(word)); // 2026-12-16
                break;
        }
    }
}
