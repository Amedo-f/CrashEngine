namespace CrashEngine.Runtime.AgentLab;

// 2026-12-03
public sealed class VideoController
{
    private const ulong Waiting_20000000000 = 0x20000000000ul;
    private const ulong Skippable_80000000000 = 0x80000000000ul;
    private const ulong Speech_100000000000 = 0x100000000000ul;
    private const ulong Accepted_200000000000 = 0x200000000000ul;

    private readonly AgentLabWorld _world;
    public ulong Flags_0;
    public int State_8;
    public int Previous_C;
    public int Retries_10;
    private bool _owner_64;

    public VideoController(AgentLabWorld world) => _world = world;

    private bool OwnerStopped => _owner_64 && !_world.ChunkClocksRunning;

    // 2026-12-03
    public bool QueueMovie_29DF38(int track, bool loop, string who)
    {
        bool accepted = _world.Music?.Begin(1, track, 1f, 1f, 0f, who, autoStart: false, loop: loop, category: 3) == true;
        Flags_0 = accepted ? Flags_0 | Accepted_200000000000 : Flags_0 & ~Accepted_200000000000;
        if (accepted)
        {
            State_8 = 1;
            Flags_0 = (Flags_0 | Speech_100000000000) & ~Waiting_20000000000;
            _owner_64 = true;
        }
        return accepted;
    }

    // 2026-12-03
    public bool VideoReady_29E050() => (Flags_0 & Speech_100000000000) != 0 && _world.Music is { } music && music.IsReady_1E52D8(1); // 2026-12-11

    // 2026-12-03
    public bool StartQueuedMovie_29E088()
    {
        if ((Flags_0 & Accepted_200000000000) == 0) return false;
        _owner_64 = true;
        return PlayPrepared_1E52D8();
    }

    // 2026-12-03
    private bool PlayPrepared_1E52D8()
    {
        if (_world.Music is { } music && music.IsReady_1E52D8(1)) // 2026-12-11
        {
            Flags_0 &= ~Waiting_20000000000;
            music.Play_1E5220(1, 1f, 1f, 0f); // 2026-12-11
            State_8 = 3;
            Flags_0 &= ~Accepted_200000000000;
            return true;
        }
        Flags_0 |= Waiting_20000000000;
        Retries_10++;
        return false;
    }

    // 2026-12-03
    public void Update_29E408()
    {
        switch (State_8)
        {
            case 1: UpdateQueued_29AA48(); break;
            case 3: UpdatePlaying_29A8D0(); break;
            case 4: UpdatePaused_29E6A8(); break;
        }
    }

    // 2026-12-03
    private void UpdateQueued_29AA48()
    {
        if ((Flags_0 & Waiting_20000000000) == 0 || (Flags_0 & Speech_100000000000) == 0 || (Flags_0 & Accepted_200000000000) == 0) return;
        PlayPrepared_1E52D8();
    }

    // 2026-12-03
    private void UpdatePlaying_29A8D0()
    {
        if (OwnerStopped)
        {
            State_8 = 4;
            return;
        }
        if ((Flags_0 & Speech_100000000000) == 0) return;
        if (_world.Music?.IsPlaying_1E5310(1) == true) return;
        StopCutscene_29A4A0();
        State_8 = 5;
        Flags_0 &= ~Speech_100000000000;
    }

    // 2026-12-03
    private void UpdatePaused_29E6A8()
    {
        if (OwnerStopped) State_8 = Previous_C;
    }

    // 2026-12-03
    public void Pause_29E680()
    {
        Previous_C = State_8;
        State_8 = 4;
    }

    // 2026-12-03
    public void Resume_29E698() => State_8 = Previous_C;

    // 2026-12-03
    public void Skip_29AE00()
    {
        if ((Flags_0 & Skippable_80000000000) == 0) return;
        _world.Unimplemented("video", 0x29AE00, "skip a track cutscene (command 181 player, unused on both discs)");
    }

    // 2026-12-03
    public void Reset_29DD48()
    {
        StopCutscene_29A4A0();
        State_8 = 0;
        Flags_0 &= ~Speech_100000000000;
        Previous_C = 0;
    }

    // 2026-12-03
    private void StopCutscene_29A4A0()
    {
        StopCutsceneMusic_29E390(); // 2026-12-11
        Retries_10 = 0;
        _owner_64 = false;
    }

    // 2026-12-11
    private void StopCutsceneMusic_29E390() => _world.Music?.End_1E5290(1, 0f);
}
