using CrashEngine.Core;
using CrashEngine.Importer;
using CrashEngine.Runtime;
using TwinTrigger = Twinsanity.TwinsanityInterchange.Common.TwinTrigger;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;

namespace CrashLauncher;

// Amedo 2026-11-30
public sealed partial class GameScene : Scene
{
    private int _playEditsSeen, _playerCameraSeen;
    private readonly TwinTrigger _zoneBoxScratch = new();
    private readonly Dictionary<object, byte[]> _zoneBytesSeen = new(ReferenceEqualityComparer.Instance);

    private void BeginPlayEdits()
    {
        CommitInspectorEdit(force: true);
        _undoStack.MarkPlay();
        _playEditsSeen = _undoStack.Version;
        _playerCameraSeen = _playerCameraVersion;
        _zoneBytesSeen.Clear();
        if (Roots.FirstOrDefault(r => r.Has<ChunkSource>()) is { } chunk)
            foreach (var e in AllEntities(chunk))
                if (e.Get<CameraMarker>() is { } c) _zoneBytesSeen[c.Source] = InspectorUndoData.ItemBytes(c.Source);
    }

    private void KeepPlayEdits()
    {
        if (!Simulating) return;
        CommitInspectorEdit(force: true);
        _undoStack.KeepPlay();
        GetGameProject()?.Save();
        _browser.Log("Play Scene: the changes made while playing are kept.");
    }

    private void EndPlayEdits()
    {
        CommitInspectorEdit(force: true);
        int n = _undoStack.RollBackPlay();
        if (n > 0) _browser.Log($"Play Scene: {n} change(s) made while playing went back to how they were before Play (Save Chunk while playing keeps them).");
        _playerCameraSettled = false;
    }

    private void RefreshPlayEdits(SceneSimulation sim)
    {
        bool all = _undoStack.Version != _playEditsSeen;
        if (all || _playerCameraVersion != _playerCameraSeen)
        {
            _playerCameraSeen = _playerCameraVersion;
            sim.SetPlayerCameraValues(GetGameProject()?.PlayerCamera?.Clone());
        }
        if (all)
        {
            _playEditsSeen = _undoStack.Version;
            if (Roots.FirstOrDefault(r => r.Has<ChunkSource>()) is { } chunk)
                foreach (var e in AllEntities(chunk))
                    if (e.Get<CameraMarker>() is { } c)
                    {
                        var bytes = InspectorUndoData.ItemBytes(c.Source);
                        bool changed = !_zoneBytesSeen.TryGetValue(c.Source, out var seen) || !seen.AsSpan().SequenceEqual(bytes);
                        if (changed) _zoneBytesSeen[c.Source] = bytes;
                        RefreshPlayZone(sim, e, c, changed);
                    }
        }
        else if (_selected?.Get<CameraMarker>() is { } selected) RefreshPlayZone(sim, _selected, selected, false);
    }

    private void RefreshPlayZone(SceneSimulation sim, Entity marker, CameraMarker zone, bool subCameras)
    {
        var data = zone.Source.CamTrigger;
        var box = _zoneBoxScratch;
        box.Position = data.Position;
        box.Rotation = data.Rotation;
        box.Scale = data.Scale;
        WriteTriggerBox(marker, box);
        sim.RefreshCameraZone(zone.Source, V4(box.Position), V4(box.Rotation), V4(box.Scale), subCameras);
    }

    private static System.Numerics.Vector4 V4(TwinVec4 v) => new(v.X, v.Y, v.Z, v.W);
}
