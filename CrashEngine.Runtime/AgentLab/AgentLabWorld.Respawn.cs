using CrashEngine.Runtime.Screen.Oleg;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class AgentLabWorld
{
    public const int ModeGameOver = 0x12, ModeResetFade = 0x15, ModeReset = 0x16; // Amedo

    private bool _sceneResetPending; // Amedo
    public Func<string, bool>? ChunkLoaderIsLoaded { get; set; } // Amedo 2026-12-04
    public Action<InstancePlace, AgentLabAgent>? ApplyPlacement_1954A8 { get; set; } // Amedo 2026-12-06

    public int Lives { get => Progress.Lives; set => Progress.Lives = value; } // Amedo
    public float FadeAlpha => 0f; // Amedo
    public int RespawnMode => GameMode is ModeResetFade or ModeReset ? GameMode : 0; // Amedo
    public int Respawns { get; private set; }
    public int ResetKind { get; private set; }
    public bool ResetPending => _sceneResetPending; // Amedo
    public int RestartKind => (int)((Word_00 >> 23) & 0xF); // Amedo

    // Amedo
    public bool RestartFromCheckpoint_17B6C0()
    {
        if (Progress.Lives == 0) return GameOver_17B768();
        if (GameMode == ModeResetFade) return false;
        Word_00 = (Word_00 & 0xFF03FFFFF87FFFFFul) | 0x0054000001800000ul;
        Log?.Invoke($"[AgentLab {Now:0.00}s] RestartFromCheckpoint -> mode 0x15 (kind 3), lives {Lives}");
        return true;
    }

    // Amedo
    public bool RequestRestart_17B640(int kind)
    {
        if (GameMode == ModeResetFade) return false;
        Word_00 = (Word_00 & 0xFF03FFFFF87FFFFFul) | 0x0054000000000000ul | ((ulong)(kind & 0xF) << 23);
        Log?.Invoke($"[AgentLab {Now:0.00}s gc {GcNowTicks / 9000.0:0.00}s] RequestRestart (kind {kind}) -> mode 0x15");
        return true;
    }

    // Amedo
    public bool GameOver_17B768()
    {
        if (GameMode == ModeGameOver) return false;
        _requestedMode = ModeGameOver;
        Log?.Invoke($"[AgentLab {Now:0.00}s] no lives left -> game over (mode 0x12)");
        return true;
    }

    // Amedo
    private int FadingOut_1754B8()
    {
        if (Frame == _modeEnteredFrame)
        {
            PauseRun_181400();
            Oleg.Fader_13B8.HiddenColour_40 = Colour.GetColor_11BF10(0);
            Oleg.Fader_13B8.ShownColour_44 = Colour.GetColor_11BF10(8);
            int half = Seconds(0.5f);
            Oleg.Hide_259BC0(ulong.MaxValue, half, 0);
            Oleg.Show_259B20(Oleg.Groups_08[Oleg.FlashGroup], half, 0);
            Sounds?.Groups.FadeOut_1E6118(0.5f); // Amedo
            return -1;
        }
        int index = WidgetController.IndexOf_259AF0(Oleg.Groups_08[Oleg.FlashGroup]);
        return index >= 0 && Oleg.Widgets_208[index]?.Phase == 3 ? ModeReset : -1;
    }

    // Amedo
    private int Restarting_175618()
    {
        int kind = RestartKind;
        if (GameProgressReset_167D38(kind) is { } checkpoint) StartChunk_500 = checkpoint.Chunk_04; // 2026-12-06
        if (kind == 2)
        {
            SaveController_594.Lives = 5;
            SaveController_594.TakeOptions_1798F8(this);
            StartChunk_500 = SaveController_594.Name_0C;
            return ModeLoadingLevel;
        }
        if (StartChunk_500.Length > 0 && !ChunkObjectsLoaded_2AC8B0(StartChunk_500)) return ModeLoadingLevel; // Amedo 2026-11-09
        ResetGame_173040(kind);
        return ModeExitCutscene;
    }

    // Amedo 2026-11-09
    private bool ChunkObjectsLoaded_2AC8B0(string name)
    {
        if (ChunkLoaderIsLoaded is { } loaderLoaded) return loaderLoaded(name); // 2026-12-04
        string wanted = Streaming.StreamLink.Normalize(name);
        foreach (var c in Chunks)
            if (string.Equals(c.Name, wanted, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // Amedo
    private int LoadingLevel_174240()
    {
        if (Frame == _modeEnteredFrame)
        {
            float r = Rng.GetRandFloat_18C0B8();
            int picture = 3;
            if (r < 1f) picture = GameMath.Trunc(r * 3f) + 1;
            uint high = (uint)(Oleg.Picture_318 >> 32);
            high = (high & 0xFFFE01FFu) | (((uint)picture & 0xFF) << 9);
            Oleg.Picture_318 = (Oleg.Picture_318 & 0xFFFFFFFFul) | ((ulong)high << 32);
            return -1;
        }
        if (!ShowPictureScreen_172D88(Oleg.LoadingGroup)) return -1;
        if (Frame == PictureHold_14)
        {
            int kind = RestartKind;
            Oleg.Reset_179E60();
            if (StartChunk_500.Length != 0) StreamLoadStartChunk_2AA3E8(kind);
            GameProgressReset_167D38(kind); // 2026-12-06
            if (kind == 2) SaveController_594.Restore_1685C0(true, Progress, RestoreChunkStates_263B38, GcNowTicks, this);
            Log?.Invoke($"[AgentLab {Now:0.00}s gc {GcNowTicks / 9000.0:0.00}s] loading level (kind {kind}) from {StartChunk_500}, lives {Lives}");
            return -1;
        }
        int mode = (GalleryWord_08 & 1) == 0 ? 1 : 2;
        return ChunkLoaded_1681F8(mode) ? ModeExitCutscene : -1;
    }

    // Amedo
    private void ResetGame_173040(int kind)
    {
        PauseRun_181400();
        Clocks.ResetClockSpeeds_1917A8(); // 2026-12-06
        ResetKind = kind;
        _sceneResetPending = true;
        GameProgressReset_167D38(kind); // 2026-12-06
        ResetHud_179E60(); // 2026-12-05
        Log?.Invoke($"[AgentLab {Now:0.00}s] mode 0x16: scene reset (0x173040, kind {kind})");
    }

    // Amedo
    private int GameOver_175008()
    {
        if (Frame != _modeEnteredFrame)
        {
            ShowPictureScreen_172D88(Oleg.GameOverGroup);
            return -1;
        }
        uint p = Progression;
        int picture = ((p >> 8) & 0xF) switch
        {
            1 => 4,
            0 => ((p >> 12) & 0xF) == 1 ? 6 : 5,
            3 => 8,
            5 => 7,
            _ => -1,
        };
        if (picture >= 0)
        {
            uint high = (uint)(Oleg.Picture_318 >> 32);
            high = (high & 0xFFFE01FFu) | ((uint)picture << 9);
            Oleg.Picture_318 = (Oleg.Picture_318 & 0xFFFFFFFFul) | ((ulong)high << 32);
        }
        PauseRun_181400();
        return -1;
    }

    public void AddLives(int n, AgentLabAgent caller)
    {
        if (n <= 0 && !ReferenceEquals(caller, Player)) return;
        ChangeLives_1712D8(n, fromWumpa: false); // Amedo 2026-10-01
        Log?.Invoke($"[AgentLab {Now:0.00}s] lives {(n < 0 ? "" : "+")}{n} -> {Lives}");
    }

    // 2026-12-06
    public sealed class Checkpoint
    {
        public uint Bits_00;
        public string Chunk_04 = "";
        public ushort Id_10 = 0xFFFF;
        public readonly InstancePlace Character_20 = new(), Second_50 = new();
    }

    public readonly Checkpoint Temp_588 = new(), Level_590 = new(); // Amedo
    public readonly Checkpoint Start_58C = new(); // Amedo 2026-11-21

    // 2026-12-06
    public bool SetPlayerRespawnPosition_11AB68(AgentLabAgent instance, bool saves)
    {
        uint pairing = (Progression >> 4) & 0xF;
        Checkpoint checkpoint;
        if (saves)
        {
            Release_17A770(Temp_588, true, instance);
            checkpoint = Level_590;
        }
        else
        {
            Release_17A770(Level_590, false, instance);
            checkpoint = Temp_588;
        }
        bool set = false;
        switch (pairing)
        {
            case 1:
            case 6:
                set = Set_172070(checkpoint, pairing, instance, CharacterInstance((Progression >> 8) & 0xF), null);
                break;
            case 2:
            case 3:
            case 4:
            case 5:
                set = Set_172070(checkpoint, pairing, instance, CharacterInstance((Progression >> 8) & 0xF), CharacterInstance((Progression >> 12) & 0xF));
                break;
        }
        if (saves && set) Autosave_176F28(checkpoint.Id_10);
        return set;
    }

    // 2026-12-06
    private AgentLabAgent? CharacterInstance(uint character) => character == 6 ? null : PlayerSlot_570((int)character);

    // 2026-12-06
    private AgentLabAgent? FindChunkInstance_2638C8(string name, ushort id)
    {
        if (id == 0xFFFF || ChunkNamed_1F0F58(name) is not { } chunk) return null;
        foreach (var agent in Agents)
            if (!agent.Destroyed && !agent.Asleep && ReferenceEquals(agent.ChunkA0, chunk) && agent.Instance.Source.GetID() == id) return agent;
        return null;
    }

    // 2026-12-06
    private AgentLabAgent? InstanceAt(Checkpoint checkpoint, bool chunks) => chunks ? FindChunkInstance_2638C8(checkpoint.Chunk_04, checkpoint.Id_10) : null;

    // 2026-12-06
    private static uint CharacterOf(AgentLabAgent? character) => character is { ControllerType: 12 } ? (uint)character.ParamInt_2619D8(0) & 0xF : 6u;

    // 2026-12-06
    private bool Release_17A770(Checkpoint checkpoint, bool forget, AgentLabAgent? keep)
    {
        var current = InstanceAt(checkpoint, true);
        bool released = current is not null && !ReferenceEquals(current, keep);
        if (released && current is { ControllerType: 13 }) current.TriggerEventSlot(15);
        if (forget)
        {
            checkpoint.Id_10 = 0xFFFF;
            checkpoint.Bits_00 = 0;
        }
        checkpoint.Bits_00 &= ~2u;
        return released;
    }

    // Amedo 2026-11-09
    private void CarryCheckpoints(AgentLabWorld from)
    {
        foreach (var (cp, old) in new[] { (Temp_588, from.Temp_588), (Level_590, from.Level_590), (Start_58C, from.Start_58C) }) // Amedo 2026-11-21
        {
            cp.Bits_00 = old.Bits_00; // 2026-12-06
            cp.Chunk_04 = old.Chunk_04;
            cp.Id_10 = old.Id_10; // 2026-12-04
            cp.Character_20.Assign_195218(old.Character_20); // 2026-12-06
            cp.Second_50.Assign_195218(old.Second_50); // 2026-12-06
            if ((cp.Bits_00 & 1) != 0) Log?.Invoke($"[AgentLab {Now:0.00}s] level switch keeps the {CheckpointName(cp)} respawn point {cp.Id_10} in {cp.Chunk_04}{(InstanceAt(cp, true) is null ? " (not in this level yet)" : "")}"); // Amedo 2026-12-04
        }
    }

    // 2026-12-06
    private bool Set_172070(Checkpoint checkpoint, uint pairing, AgentLabAgent? instance, AgentLabAgent? first, AgentLabAgent? other)
    {
        if (ReferenceEquals(InstanceAt(checkpoint, true), instance)) return instance is not null && (checkpoint.Bits_00 & 2) == 0;
        if (instance is null) return false; // Amedo 2026-12-06
        string focus = CurrentChunk_309738 ?? "";
        Release_17A770(checkpoint, false, instance);
        checkpoint.Bits_00 = ((checkpoint.Bits_00 | 1) & ~0x3Cu) | ((pairing & 0xF) << 2);
        instance.Take_195278(checkpoint.Character_20, 0);
        checkpoint.Chunk_04 = focus;
        checkpoint.Id_10 = (ushort)instance.Instance.Source.GetID();
        checkpoint.Bits_00 = (checkpoint.Bits_00 & ~0x3C0u) | (CharacterOf(first) << 6);
        checkpoint.Bits_00 = (checkpoint.Bits_00 & ~0x3C00u) | (CharacterOf(other) << 10);
        Log?.Invoke($"[AgentLab {Now:0.00}s] respawn point ({CheckpointName(checkpoint)}) = {instance.Entity.Name} (id {checkpoint.Id_10}) at {checkpoint.Character_20.Position} in {checkpoint.Character_20.Chunk}, checkpoint chunk {checkpoint.Chunk_04}, bits 0x{checkpoint.Bits_00:X} (0x172070)"); // Amedo 2026-12-07
        return true;
    }

    // Amedo 2026-11-21
    private string CheckpointName(Checkpoint cp) => ReferenceEquals(cp, Level_590) ? "level" : ReferenceEquals(cp, Start_58C) ? "start" : "temporary";

    // 2026-12-06
    private void Clear_17A6A0(Checkpoint checkpoint, bool chunks = true)
    {
        if (InstanceAt(checkpoint, chunks) is { ControllerType: 13 } crate) SetZoneState(crate, false);
        checkpoint.Id_10 = 0xFFFF;
        checkpoint.Bits_00 = 0;
    }

    // 2026-12-06
    private bool Restore_171E90(Checkpoint checkpoint)
    {
        if ((checkpoint.Bits_00 & 1) == 0) return false;
        var instance = InstanceAt(checkpoint, true);
        var first = CharacterInstance((checkpoint.Bits_00 >> 6) & 0xF);
        if (instance is { ControllerType: 13 } crate) SetZoneState(crate, true);
        checkpoint.Bits_00 |= 2;
        if (first is null) return true;
        var other = CharacterInstance((checkpoint.Bits_00 >> 10) & 0xF);
        first.SetComebackPlacement_23CD80(checkpoint.Character_20);
        ApplyPlacement_1954A8?.Invoke(checkpoint.Character_20, first);
        if (other is not null)
        {
            checkpoint.Second_50.Assign_195218(checkpoint.Character_20);
            other.SetComebackPlacement_23CD80(checkpoint.Second_50);
            ApplyPlacement_1954A8?.Invoke(checkpoint.Second_50, other);
        }
        Log?.Invoke($"[AgentLab {Now:0.00}s] checkpoint restore ({CheckpointName(checkpoint)}): {first.Entity.Name} comes back at {checkpoint.Character_20.Position} in {checkpoint.Character_20.Chunk}{(other is null ? "" : $", {other.Entity.Name} with it")} (0x171E90)"); // Amedo 2026-12-07
        return true;
    }

    // 2026-12-06
    private Checkpoint? GameProgressReset_167D38(int kind, bool chunks = true)
    {
        Progress.Reset_167D38(kind, GcNowTicks);
        for (int i = 0; i < 6; i++) PlayerSlot_570(i)?.ClearComebackPlacement_23CD30();
        Checkpoint? start = null;
        switch (kind)
        {
            case 0:
            case 1:
                bool started;
                if (kind == 1) started = Restore_171E90(Start_58C);
                else if (!chunks)
                {
                    Clear_17A6A0(Start_58C, false);
                    started = false;
                }
                else
                {
                    var character = CharacterInstance((Progression >> 8) & 0xF);
                    started = Set_172070(Start_58C, 1, character, character, CharacterInstance((Progression >> 12) & 0xF));
                }
                if (started) start = Start_58C;
                Clear_17A6A0(Temp_588, chunks);
                Clear_17A6A0(Level_590, chunks);
                break;
            case 2:
                if (Restore_171E90(Level_590))
                {
                    Clear_17A6A0(Temp_588);
                    start = Level_590;
                }
                else if (Restore_171E90(Start_58C)) start = Start_58C;
                break;
            case 3:
                if (Restore_171E90(Temp_588)) start = Temp_588;
                else if (Restore_171E90(Level_590)) start = Level_590;
                else if (Restore_171E90(Start_58C)) start = Start_58C;
                break;
        }
        if (start is null) return null;
        uint bits = start.Bits_00;
        Progression = (Progression & 0xFFFF000Fu) | (((bits >> 2) & 0xF) << 4) | (((bits >> 6) & 0xF) << 8) | (((bits >> 10) & 0xF) << 12);
        return start;
    }

    // 2026-12-06
    private Checkpoint? GameProgressEnter_167B60(int kind, string chunkName, ushort place)
    {
        Checkpoint? start;
        if (kind == 2)
        {
            uint pairing = (Progression >> 4) & 0xF;
            var character = CharacterInstance((Progression >> 8) & 0xF);
            var second = CharacterInstance((Progression >> 12) & 0xF);
            var instance = FindChunkInstance_2638C8(chunkName, place);
            Clear_17A6A0(Start_58C);
            Clear_17A6A0(Level_590);
            Clear_17A6A0(Temp_588);
            Set_172070(Start_58C, pairing, character, character, second);
            if (instance is not null) start = Set_172070(Level_590, pairing, instance, character, second) ? Level_590 : Start_58C;
            else start = Start_58C;
        }
        else start = GameProgressReset_167D38(kind);
        if (start is null) return null;
        Restore_171E90(start);
        Log?.Invoke($"[mode {Now:0.00}s] GameProgress::Enter (kind {kind}): starts from the {CheckpointName(start)} point {start.Id_10} in {start.Chunk_04} (0x167B60)"); // Amedo 2026-12-06
        return start;
    }

    // Amedo
    internal void StopFilteredObjectNodes_263C30()
    {
        foreach (var agent in Agents.Concat(_pendingAgents).ToList())
        {
            agent.ReleaseParts_23CF38();
            agent.StopRunners_23E498();
        }
    }

    // 2026-12-04
    internal void ChunkListMakeGlobalWhere_1F1038(int way)
    {
        ChunkMakeGlobalWhere_1F1BF0(RootChunk, way);
        foreach (var chunk in Chunks.ToList())
            if (!ReferenceEquals(chunk, RootChunk)) ChunkMakeGlobalWhere_1F1BF0(chunk, way);
    }

    // 2026-12-04
    private void ChunkMakeGlobalWhere_1F1BF0(WorldChunk chunk, int way)
    {
        chunk.RigidBodies_164?.Release_2524F8();
        foreach (var agent in Agents.Concat(_pendingAgents).ToList())
        {
            if (!ReferenceEquals(agent.ChunkA0, chunk) || agent.Destroyed) continue;
            if (Spawned.Contains(agent) || _pendingAgents.Contains(agent))
            {
                agent.Sleep_197508();
                Spawned.Remove(agent);
                ReleaseSpawned(agent);
                continue;
            }
            agent.Sleep_197508();
            if (agent.Destroyed) continue;
            agent.MakeGlobal_198EA0(way);
        }
    }

    // 2026-12-04
    internal void FreeAll_198EE0()
    {
        _messages.Clear(); // Amedo 2026-09-30
        StepQueuedObjects_1985C0(); // Amedo
        ResetPhysicsBodies(); // Amedo
        RecycleSpawned();
        Current = null;
        _orderDirty = true; // Amedo 2026-10-01
    }

    // 2026-12-04
    internal void ResetChunks_2687E0(int kind)
    {
        BottomShown = false; // Amedo
        BottomHideTicks = 0;
        ResetTriggers();
        _lifeStates.Clear();
        if (kind < 2) _keptStates.Clear();
        GlobalCounters.Clear(); // 2026-12-05
    }


    internal void FinishReset()
    {
        Respawns++;
        if (Player is { } p) // Amedo 2026-12-06
            Log?.Invoke($"[AgentLab {Now:0.00}s] scene reset #{Respawns}: {Agents.Count} agents kept, {p.Entity.Name} at {p.GameMatrix.Translation} in {p.Chunk.Name}, hp {PlayerCharacter?.HitPoints}, states kept {_keptStates.Count}");
        _sceneResetPending = false; // Amedo
    }

    // Amedo 2026-09-29
    private void ApplyPlayerMode_1745D0()
    {
        uint p = Progression;
        int a = (int)(p >> 8) & 0xF, b = (int)(p >> 12) & 0xF;
        if ((a == 6 ? null : PlayerSlot_570(a))?.OwnCharacter is not { } first) return;
        var secondAgent = b == 6 ? null : PlayerSlot_570(b); // Amedo 2026-10-05
        var second = secondAgent?.OwnCharacter;
        switch ((p >> 4) & 0xF)
        {
            case 2: first.EnterVehicle_13B938(Character.Vehicles.Vehicle.Humiliskate, second, 0); break;
            case 3: first.EnterVehicle_13B938(Character.Vehicles.Vehicle.Rollerbrawl, second, 0); break;
            case 4: // Amedo 2026-10-05
                if (second is null || secondAgent is null) break;
                Character.CharacterController.Link_132D38(first, second);
                secondAgent.Deliver(0x39, secondAgent);
                break;
        }
    }
}
