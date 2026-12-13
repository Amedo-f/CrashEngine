using CrashEngine.Core;

namespace CrashEngine.Runtime.Audio;

// Amedo 2026-10-06
public sealed class SoundGroups
{
    private static readonly float[] DuckLevels_2FB228 = [0.25f, 0.25f, 0.25f, 1f];
    private static readonly float LevelUnit = BitConverter.Int32BitsToSingle(0x39000000); // 2026-12-11

    private readonly SoundMixer _mixer;
    private readonly ushort[] _levels_3D6BA0 = [0x1000, 0x1000, 0x1000, 0x1000, 0x1000, 0x1000, 0x1000, 0x1000]; // 2026-12-11
    private readonly float[] _scale_3D6B90 = [1f, 1f, 1f, 1f]; // 2026-12-11
    private int _duckState_309ACC; // 2026-12-11
    private float _duckRamp_309AD0; // 2026-12-11
    private float _fadeTime_309AC0, _fade_309AC4; // Amedo

    public SoundGroups(SoundMixer mixer) => _mixer = mixer;

    public int DuckState => _duckState_309ACC;
    public float Scale(int index) => _scale_3D6B90[index];
    public float MasterFade => _fadeTime_309AC0 > 0f ? _fade_309AC4 : 1f; // Amedo

    // 2026-12-11
    public static uint GroupOf_1E5DF0(int category) => category switch { 1 => 0x20000u, 2 => 0x30000u, 3 => 0x40000u, _ => 0x10000u };

    // 2026-12-11
    private static uint GroupFlag(int g) => g switch { 1 => 0x20000u, 2 => 0x30000u, 3 => 0x40000u, _ => 0x10000u };

    public void DuckStart_1E58D8()
    {
        _duckState_309ACC = 1;
        _duckRamp_309AD0 = 1f;
    }

    public void DuckEnd_1E58F0()
    {
        _duckState_309ACC = 3;
        _duckRamp_309AD0 = 1f;
    }

    // 2026-12-11
    public void Update_1DEEE0(float dt)
    {
        if (_duckState_309ACC == 0 || _duckState_309ACC == 2) return;
        if (0f < _duckRamp_309AD0)
        {
            float ramp = GameMath.Ps2Sub(_duckRamp_309AD0, GameMath.Ps2Div(dt, _duckRamp_309AD0));
            _duckRamp_309AD0 = ramp;
            if (ramp < 0f) _duckRamp_309AD0 = 0f;
        }
        float f = _duckRamp_309AD0;
        if (_duckState_309ACC == 3) f = GameMath.Ps2Sub(1f, f);
        for (int g = 0; g < 4; g++)
        {
            float duck = DuckLevels_2FB228[g];
            _scale_3D6B90[g] = GameMath.Ps2Add(duck, GameMath.Ps2Mul(GameMath.Ps2Sub(1f, duck), f));
            float level = Level_1E60A8(g);
            SetLevel_1E5FE8(g, level, level);
        }
        if (_duckRamp_309AD0 == 0f) _duckState_309ACC = _duckState_309ACC != 1 ? 0 : 2;
    }

    // Amedo
    public void FadeOut_1E6118(float duration)
    {
        _fadeTime_309AC0 = duration;
        _fade_309AC4 = 1f;
    }

    // 2026-12-11
    public void UpdateFade_1DFFD8(float dt)
    {
        if (!(0f < _fadeTime_309AC0)) return;
        float fade = GameMath.Ps2Sub(_fade_309AC4, GameMath.Ps2Div(dt, _fadeTime_309AC0));
        _fade_309AC4 = fade;
        if (fade < 0f) _fade_309AC4 = 0f;
        for (int g = 0; g < 4; g++)
        {
            float l = GameMath.Ps2Mul(_levels_3D6BA0[g * 2 + 1], _fade_309AC4);
            float r = GameMath.Ps2Mul(_levels_3D6BA0[g * 2], _fade_309AC4);
            _mixer.SetGroup_1E7CB8(GroupFlag(g), (uint)GameMath.Trunc(l), (uint)GameMath.Trunc(r));
        }
    }

    // 2026-12-11
    public void ResetLevels_1DFDD0()
    {
        _fadeTime_309AC0 = 0f;
        for (int g = 0; g < 4; g++) _mixer.SetGroup_1E7CB8(GroupFlag(g), _levels_3D6BA0[g * 2 + 1], _levels_3D6BA0[g * 2]);
        for (int g = 0; g < 4; g++)
        {
            _scale_3D6B90[g] = 1f;
            float level = Level_1E60A8(g);
            SetLevel_1E5FE8(g, level, level);
        }
    }

    // 2026-12-11
    public float Level_1E60A8(int g) => GameMath.Ps2Add(GameMath.Ps2Mul(_levels_3D6BA0[g * 2 + 1], LevelUnit), GameMath.Ps2Mul(_levels_3D6BA0[g * 2], LevelUnit));

    // 2026-12-11
    public void SetLevel_1E5FE8(int g, float left, float right)
    {
        float r = GameMath.Ps2Mul(right, 4096f), l = GameMath.Ps2Mul(left, 4096f);
        float scale = _scale_3D6B90[g];
        _levels_3D6BA0[g * 2] = (ushort)GameMath.Trunc(r);
        _levels_3D6BA0[g * 2 + 1] = (ushort)GameMath.Trunc(l);
        _mixer.SetGroup_1E7CB8(GroupFlag(g), (uint)GameMath.Trunc(GameMath.Ps2Mul(l, scale)), (uint)GameMath.Trunc(GameMath.Ps2Mul(r, scale)));
    }
}
