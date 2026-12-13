namespace CrashEngine.Core;

// 2026-12-10
public sealed class GameAnimation
{
    public uint ResourceBits_0, Id_4, Bits_8;
    public AnimationDataInformation Main_C = new(), BlendShapes_18 = new();

    public bool HasMain => (Bits_8 & 1) != 0;
    public bool HasBlendShapes => (Bits_8 & 2) != 0;
    public uint Frames => (Bits_8 >> 2) & 0xFFFF;
    public uint Rate => (Bits_8 >> 18) & 0x1F;
}

// 2026-12-10
public sealed class AnimationSettings
{
    public const uint Loops = 1, Queued = 2, Backward = 4, Continues = 8, StartsPartWay = 0x10, QueuedAlways = 0x20;

    public uint Bits_0;
    public float Start_4;
    public GameAnimation? Animation_8;
    public int BlendTime_C, Length_10;
}

// 2026-12-10
public sealed class OgiAnimator
{
    public const uint RootJoint = 0xFF, Animated = 1;

    public uint Bits_0;
    public JointAnimation? Root_8;
    public JointAnimation?[] ReactJoints_14 = [];
}

// 2026-12-10
public static class AnimationPlayback
{
    public const uint Started = 1, Ended = 2, StatusLoops = 4, Reversed = 8, BlendsIn = 0x10, StatusStartsPartWay = 0x200000;
    private const int FramesShift = 5;
    private const uint FramesMask = 0xFFFFu << FramesShift;

    public static readonly float SecondsPerClockUnit = BitConverter.UInt32BitsToSingle(0x38E90452);
    public static readonly float ClockUnitsPerSecond = BitConverter.UInt32BitsToSingle(0x460CA000);

    private static float Seconds(int units) => GameMath.Ps2Mul(GameMath.CvtSW(units), SecondsPerClockUnit);

    // 2026-12-10
    public static float CalculateProgress_293420(AnimationChain chain)
    {
        float longest = 0f;
        for (var status = chain.Main_4; status is not null; status = status.Next_2C)
        {
            float left = GameMath.Ps2Sub(Seconds(status.Length_14), Seconds(status.Time_18));
            float units = GameMath.Ps2Mul(GameMath.CvtSW(GameMath.Trunc(GameMath.Ps2Mul(left, ClockUnitsPerSecond))), SecondsPerClockUnit);
            if (longest < units)
            {
                longest = units;
            }
        }

        return 0f < longest ? longest : 0f;
    }

    // 2026-12-10
    public static void ProgressAnimation_2937A8(AnimationStatus status, int now, bool main)
    {
        if ((status.Bits_0 & Ended) == 0)
        {
            if ((status.Bits_0 & Started) != 0)
            {
                int began = status.Began_10;
                int length = status.Length_14;
                int time = now - began;
                status.Time_18 = time;
                if (!(time < length))
                {
                    if ((status.Bits_0 & StatusLoops) != 0)
                    {
                        int loops = GameMath.Trunc(GameMath.Ps2Div(Seconds(time), Seconds(length)));
                        int looped = length * loops;
                        status.Began_10 = began + looped;
                        status.Time_18 = time - looped;
                    }
                    else
                    {
                        status.Time_18 = length;
                        status.Bits_0 |= Ended;
                    }
                }
            }
            else
            {
                if ((status.Bits_0 & StatusStartsPartWay) != 0)
                {
                    float start = status.Start_C;
                    float seconds = Seconds(status.Length_14);
                    status.Began_10 = now - GameMath.Trunc(GameMath.Ps2Mul(GameMath.Ps2Mul(seconds, start), ClockUnitsPerSecond));
                }
                else
                {
                    status.Began_10 = now;
                }

                status.Bits_0 |= Started;
                if ((status.Bits_0 & BlendsIn) != 0)
                {
                    status.BlendStart_20 = now;
                }
            }
        }

        AnimationTrackReader.SetAnimationData_293498(status, main);
        if ((status.Bits_0 & BlendsIn) == 0)
        {
            return;
        }

        int elapsed = now - status.BlendStart_20;
        if (elapsed < status.BlendTime_24)
        {
            status.Weight_28 = GameMath.Ps2Div(Seconds(elapsed), Seconds(status.BlendTime_24));
        }
        else
        {
            status.Bits_0 &= ~BlendsIn;
            status.Weight_28 = 1f;
        }
    }

    // 2026-12-10
    public static void ClearAnimationStatuses_2977E0(AnimationChain chain, bool main)
    {
        if (main)
        {
            chain.Main_4 = null;
        }
        else
        {
            chain.BlendShapes_8 = null;
        }
    }

    // 2026-12-10
    public static void ContinueAnimationStatus_2978E0(AnimationStatus status, AnimationStatus from)
    {
        if ((from.Bits_0 & Started) == 0)
        {
            return;
        }

        float share = GameMath.Ps2Div(Seconds(from.Time_18), Seconds(from.Length_14));
        status.Start_C = share;
        if ((status.Bits_0 & Reversed) != (from.Bits_0 & Reversed))
        {
            status.Start_C = GameMath.Ps2Sub(1f, share);
        }

        status.Bits_0 &= ~Started;
        status.Bits_0 |= StatusStartsPartWay;
    }

    // 2026-12-10
    public static bool SameAnimations_297978(AnimationStatus status, AnimationStatus other)
    {
        if (status.Main_4 is null ? other.Main_4 is not null
                                  : other.Main_4 is null || status.Main_4.Information_0 != other.Main_4.Information_0)
        {
            return false;
        }

        if (status.BlendShapes_8 is null)
        {
            return other.BlendShapes_8 is null;
        }

        return other.BlendShapes_8 is not null && status.BlendShapes_8.Information_0 == other.BlendShapes_8.Information_0;
    }

    // 2026-12-10
    public static void ProgressAnimationChain_2932F8(AnimationChain chain, bool main, int now)
    {
        var first = main ? chain.Main_4 : chain.BlendShapes_8;
        for (var status = first; status is not null;)
        {
            var next = status.Next_2C;
            ProgressAnimation_2937A8(status, now, main);
            status = next;
        }

        AnimationStatus? previous = null;
        for (var status = first; status is not null;)
        {
            var next = status.Next_2C;
            bool gone;
            if (next is null)
            {
                var data = main ? status.Main_4 : status.BlendShapes_8;
                gone = (status.Bits_0 & BlendsIn) == 0 && data is null;
            }
            else
            {
                gone = (next.Bits_0 & BlendsIn) == 0;
            }

            if (gone)
            {
                if (previous is not null)
                {
                    previous.Next_2C = next;
                }
                else if (main)
                {
                    chain.Main_4 = next;
                }
                else
                {
                    chain.BlendShapes_8 = next;
                }
            }
            else
            {
                previous = status;
            }

            status = next;
        }
    }

    // 2026-12-10
    public static void ProgressJointChains_294980(JointAnimation joint, int now, uint detail, AnimationChain? parentChain)
    {
        uint own = joint.Joint_54!.DetailLevel;
        var chain = joint.Chain_5C;
        if (chain is not null)
        {
            chain.Next_0 = parentChain;
            ProgressAnimationChain_2932F8(chain, true, now);
            ProgressAnimationChain_2932F8(chain, false, now);
            if (chain.Main_4 is not null || chain.BlendShapes_8 is not null)
            {
                parentChain = joint.Chain_5C;
            }
            else
            {
                joint.Chain_5C = null;
            }
        }

        if (own < detail)
        {
            return;
        }

        for (var child = 0; child < joint.ChildCount; child++)
        {
            ProgressJointChains_294980(joint.Children_64[child]!, now, detail, parentChain);
        }
    }

    // 2026-12-10
    public static void ProgressAnimator_298798(OgiAnimator animator, int now, uint detail) =>
        ProgressJointChains_294980(animator.Root_8!, now, detail, null);

    // 2026-12-10
    public static AnimationSettings ConstructAnimationSettings_297740(float speed, AnimationSettings settings, GameAnimation? animation)
    {
        settings.Start_4 = 0f;
        settings.Animation_8 = animation;
        settings.BlendTime_C = 0;
        settings.Bits_0 = 0;
        float seconds;
        if (animation is not null)
        {
            seconds = GameMath.Ps2Div(GameMath.Ps2Div(GameMath.CvtSW((int)animation.Frames), GameMath.CvtSW((int)animation.Rate)), speed);
        }
        else
        {
            seconds = settings.Start_4;
        }

        settings.Length_10 = GameMath.Trunc(GameMath.Ps2Mul(seconds, ClockUnitsPerSecond));
        return settings;
    }

    // 2026-12-10
    public static AnimationStatus ConstructAnimationStatus_2936C0(AnimationStatus status, GameAnimation? animation, int length, int blendTime)
    {
        bool blends = blendTime != 0;
        status.Length_14 = length;
        status.Weight_28 = 1f;
        status.BlendTime_24 = blendTime;
        status.Next_2C = null;
        status.Bits_0 = blends ? BlendsIn : 0u;
        status.Time_18 = 0;
        status.Began_10 = 0;
        status.BlendStart_20 = 0;
        if (animation is null)
        {
            status.Main_4 = null;
            status.BlendShapes_8 = null;
            if (!blends)
            {
                status.Bits_0 |= Ended;
            }

            return status;
        }

        status.Bits_0 = (status.Bits_0 & ~FramesMask) | (animation.Frames << FramesShift);
        status.Main_4 = animation.HasMain ? new AnimationData { Information_0 = animation.Main_C } : null;
        status.BlendShapes_8 = animation.HasBlendShapes ? new AnimationData { Information_0 = animation.BlendShapes_18 } : null;
        return status;
    }

    // 2026-12-10
    public static void PlayAnimationOnChain_293108(AnimationChain chain, bool main, AnimationSettings settings, bool queues)
    {
        var playing = main ? chain.Main_4 : chain.BlendShapes_8;
        var status = ConstructAnimationStatus_2936C0(new AnimationStatus(), settings.Animation_8, settings.Length_10, settings.BlendTime_C);
        if ((settings.Bits_0 & AnimationSettings.Loops) != 0)
        {
            status.Bits_0 |= StatusLoops;
        }

        if ((settings.Bits_0 & AnimationSettings.Backward) != 0)
        {
            status.Bits_0 |= Reversed;
        }

        if ((settings.Bits_0 & AnimationSettings.StartsPartWay) != 0)
        {
            status.Start_C = settings.Start_4;
            status.Bits_0 |= StatusStartsPartWay;
        }

        if (!queues || (settings.Bits_0 & AnimationSettings.Queued) == 0)
        {
            ClearAnimationStatuses_2977E0(chain, main);
            if (main)
            {
                chain.Main_4 = status;
            }
            else
            {
                chain.BlendShapes_8 = status;
            }

            return;
        }

        if (playing is null)
        {
            if (main)
            {
                chain.Main_4 = status;
            }
            else
            {
                chain.BlendShapes_8 = status;
            }

            return;
        }

        var last = playing;
        while (last.Next_2C is not null)
        {
            last = last.Next_2C;
        }

        if ((settings.Bits_0 & AnimationSettings.QueuedAlways) == 0 &&
            (last.Bits_0 & StatusLoops) != 0 == ((settings.Bits_0 & AnimationSettings.Loops) != 0) &&
            (last.Bits_0 & Reversed) != 0 == ((settings.Bits_0 & AnimationSettings.Backward) != 0) && SameAnimations_297978(last, status))
        {
            return;
        }

        last.Next_2C = status;
        if ((settings.Bits_0 & AnimationSettings.Continues) != 0)
        {
            ContinueAnimationStatus_2978E0(status, last);
        }
    }

    // 2026-12-10
    public static JointAnimation? NamedJoint(OgiAnimator animator, uint joint) =>
        (joint & 0xFF) == OgiAnimator.RootJoint ? animator.Root_8
        : (joint & 0xFF) < animator.ReactJoints_14.Length ? animator.ReactJoints_14[joint & 0xFF] : null;

    // 2026-12-10
    public static void PlayOgiAnimation_298450(OgiAnimator animator, AnimationSettings settings, uint joint)
    {
        if (NamedJoint(animator, joint) is not { } named)
        {
            return;
        }

        var chain = named.Chain_5C;
        if (chain is null)
        {
            if (settings.Animation_8 is not null)
            {
                chain = new AnimationChain();
                named.Chain_5C = chain;
            }

            if (chain is null)
            {
                return;
            }
        }

        bool queues = (animator.Bits_0 & OgiAnimator.Animated) != 0;
        PlayAnimationOnChain_293108(chain, true, settings, queues);
        PlayAnimationOnChain_293108(chain, false, settings, queues);
    }

    // 2026-12-10
    public static void StopOgiAnimation_298518(OgiAnimator animator, int blendTime, uint joint)
    {
        var settings = new AnimationSettings { BlendTime_C = blendTime, Start_4 = 0f, Animation_8 = null, Length_10 = 0, Bits_0 = 0 };
        PlayOgiAnimation_298450(animator, settings, joint);
    }

    // 2026-12-10
    public static float GetAnimationProgress_2985F8(OgiAnimator animator, uint joint)
    {
        if ((joint & 0xFF) == OgiAnimator.RootJoint)
        {
            var chain = animator.Root_8!.Chain_5C;
            return chain is not null ? CalculateProgress_293420(chain) : 0f;
        }

        for (var animation = NamedJoint(animator, joint); animation is not null; animation = animation.Parent_60)
        {
            float left = animation.Chain_5C is not null ? CalculateProgress_293420(animation.Chain_5C) : 0f;
            if (0f < left)
            {
                return left;
            }
        }

        return 0f;
    }
}
