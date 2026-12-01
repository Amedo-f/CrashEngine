using CrashEngine.Core;
using CrashEngine.Importer;
using ImGuiNET;
using Twinsanity.TwinsanityInterchange.Common;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code;
using BaseTwinSection = Twinsanity.TwinsanityInterchange.Implementations.Base.BaseTwinSection;

namespace CrashLauncher;

// Amedo 2026-11-29
public sealed partial class GameScene
{
    private bool _editSignalLastFrame;
    private int _memoUndoSeen = -1;
    private readonly Dictionary<(ChunkSource, PS2AnyObject, uint), bool> _runsBehaviourMemo = new();
    private readonly Dictionary<(uint, Entity), List<(Entity Entity, string Kind, uint SourceId)>> _conditionSourcesMemo = new();
    private readonly Dictionary<(InstanceData, PS2AnyObject, BaseTwinSection?, BaseTwinSection?), (List<int> Lines, bool TextMaster)> _textLinesMemo = new();
    private readonly Dictionary<(BaseTwinSection, uint), (PS2AnySound? Snd, int SectionId, string Label)> _soundMemo = new();
    private readonly Dictionary<(object, uint), int> _ogiPartsMemo = new();
    private readonly Dictionary<Entity, List<TwinShader>> _shadersMemo = new();
    private readonly Dictionary<Entity, (List<MeshRenderer> Renderers, int Vertices, int Triangles)> _meshTotalsMemo = new();
    private (Entity Root, Dictionary<(BaseTwinSection, ushort), Entity> ById)? _instanceEntitiesMemo; // Amedo 2026-11-29

    private void TickInspectorMemo()
    {
        if (_editSignalLastFrame) ForgetInspectorMemo();
        _editSignalLastFrame = EditSignal();
    }

    private bool EditSignal()
    {
        var io = ImGui.GetIO();
        bool signal = io.InputQueueCharacters.Size > 0 || io.MouseWheel != 0f || io.MouseWheelH != 0f || _undoStack.Count != _memoUndoSeen;
        _memoUndoSeen = _undoStack.Count;
        for (int button = 0; !signal && button < (int)ImGuiMouseButton.COUNT; button++)
            signal = ImGui.IsMouseClicked((ImGuiMouseButton)button) || ImGui.IsMouseReleased((ImGuiMouseButton)button);
        bool keyHeld = false;
        for (var key = ImGuiKey.NamedKey_BEGIN; !signal && key < ImGuiKey.NamedKey_END; key++)
        {
            signal = ImGui.IsKeyPressed(key, false) || ImGui.IsKeyReleased(key);
            keyHeld |= ImGui.IsKeyDown(key);
        }
        if (!signal && ImGui.IsAnyItemActive()) signal = io.MouseDelta.X != 0f || io.MouseDelta.Y != 0f || keyHeld;
        return signal;
    }

    private void ForgetInspectorMemo()
    {
        _runsBehaviourMemo.Clear();
        _conditionSourcesMemo.Clear();
        _textLinesMemo.Clear();
        _soundMemo.Clear();
        _ogiPartsMemo.Clear();
        _shadersMemo.Clear();
        _meshTotalsMemo.Clear();
        _instanceEntitiesMemo = null;
    }

    private TValue Kept<TKey, TValue>(Dictionary<TKey, TValue> memo, TKey key, Func<GameScene, TKey, TValue> work) where TKey : notnull
    {
        if (!memo.TryGetValue(key, out var value)) memo[key] = value = work(this, key);
        return value;
    }

    private bool ObjectRunsBehaviourShown(ChunkSource src, PS2AnyObject obj, uint sharedId) =>
        Kept(_runsBehaviourMemo, (src, obj, sharedId), static (s, k) => s.ObjectRunsBehaviour(k.Item1, k.Item2, k.Item3));

    private List<(Entity Entity, string Kind, uint SourceId)> ConditionSourcesShown(uint targetInstanceId, Entity excludeSelf) => Simulating
        ? GetConditionSources(targetInstanceId, excludeSelf)
        : Kept(_conditionSourcesMemo, (targetInstanceId, excludeSelf), static (s, k) => s.GetConditionSources(k.Item1, k.Item2));

    private List<int> TextLinesShown(InstanceData inst, PS2AnyObject? obj, BaseTwinSection? localBehaviours, BaseTwinSection? globalBehaviours, out bool textMaster)
    {
        if (obj is null) return TextLinesOf(inst, obj, localBehaviours, globalBehaviours, out textMaster);
        (var lines, textMaster) = Kept(_textLinesMemo, (inst, obj, localBehaviours, globalBehaviours),
            static (s, k) => (s.TextLinesOf(k.Item1, k.Item2, k.Item3, k.Item4, out bool master), master));
        return lines;
    }

    private (PS2AnySound? Snd, int SectionId, string Label) SoundShown(BaseTwinSection? codeSec, uint sid) => codeSec is null
        ? FindSoundAnySection(codeSec, sid)
        : Kept(_soundMemo, (codeSec, sid), static (_, k) => FindSoundAnySection(k.Item1, k.Item2));

    private int OgiPartCountShown(object tablesHandle, uint ogiId) =>
        Kept(_ogiPartsMemo, (tablesHandle, ogiId), static (_, k) => MeshDecoder.GetObjectMeshPartsByOgi(k.Item1, k.Item2)?.Count ?? 0);

    private List<TwinShader> ShadersShown(Entity e) => Simulating ? EntityShaders(e) : Kept(_shadersMemo, e, static (_, k) => EntityShaders(k));

    private (List<MeshRenderer> Renderers, int Vertices, int Triangles) MeshTotalsShown(Entity e) =>
        Simulating ? MeshTotalsOf(e) : Kept(_meshTotalsMemo, e, static (_, k) => MeshTotalsOf(k));

    private Entity? InstanceEntityShown(Entity? chunkRoot, BaseTwinSection section, ushort instanceId) // Amedo 2026-11-29
    {
        if (chunkRoot is null) return null;
        if (Simulating) return FirstWithInstanceId(chunkRoot, section, instanceId);
        if (_instanceEntitiesMemo is not { } memo || !ReferenceEquals(memo.Root, chunkRoot))
        {
            var byId = new Dictionary<(BaseTwinSection, ushort), Entity>();
            foreach (var x in AllEntities(chunkRoot))
                if (x.Get<InstanceData>() is { } data && data.Source.GetID() <= ushort.MaxValue) byId.TryAdd((data.Section, (ushort)data.Source.GetID()), x); // Amedo 2026-11-29
            _instanceEntitiesMemo = memo = (chunkRoot, byId);
        }
        return memo.ById.GetValueOrDefault((section, instanceId));
    }

    private static Entity? FirstWithInstanceId(Entity x, BaseTwinSection section, ushort instanceId) // Amedo 2026-11-29
    {
        if (x.Get<InstanceData>() is { } data && ReferenceEquals(data.Section, section) && data.Source.GetID() == instanceId) return x; // Amedo 2026-11-29
        var children = x.Children;
        for (int i = 0; i < children.Count; i++)
            if (FirstWithInstanceId(children[i], section, instanceId) is { } found) return found;
        return null;
    }
}
