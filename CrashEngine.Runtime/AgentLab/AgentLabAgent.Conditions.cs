using System.Numerics;
using CrashEngine.Runtime.Physics;
using Twinsanity.TwinsanityInterchange.Common.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-26
public sealed partial class AgentLabAgent
{
    private float Evaluate(TwinBehaviourCondition c, Level ctx)
    {
        switch (c.ConditionIndex)
        {
            case 0: return 1f;
            case 1: return (AgentFlags & 0x10) != 0 ? 1f : 0f;
            case 2: ctx.Else = _body; return 0f;
            case 3: return World.Rng.GetRandFloat_18C0B8(); // Amedo
            case 5: return GameMath.Ps2Mul(World.NowTicks - TicksOf(ctx.EnterTime), World.Clocks.SecondsPerClockUnit_3097E0); // 2026-12-17
            case 7: return Anim is not { } ended || !(0f < ended.RemainingSeconds) ? 1f : 0f; // 2026-12-17
            case 8: return TakesPackets && _endReached ? 1f : 0f; // 2026-12-17
            case 13: return TakesPackets && _route is not null ? 1f : 0f; // 2026-12-17
            case 14: return TakesPackets && _keys.Count > 0 ? 1f : 0f; // 2026-12-17
            case 20: return InsideNode(RoutePoint_253588(RouteStep(false))) ? 1f : 0f; // 2026-12-17
            case 21: return InsideNode(RoutePoint_253588(RouteStep(true))) ? 1f : 0f; // 2026-12-17
            case 9: return MeToInitPosSqrDist_2518B8(); // Amedo
            case 10: return MeToFocusSqrDist();
            case 29: return HeightAboveFocus_226B30(); // Amedo
            case 45: return FocusObject is not null || _hasFocusObject || _hasFocusPosition ? 1f : 0f; // 2026-12-17
            case 48: return (AgentFlags & 0x40) != 0 ? 1f : 0f; // Amedo
            case 55: return AttachedAtExit(c.Parameter & 0xFF); // 2026-12-17
            case 65: return _busy ? 1f : 0f;
            case 118: return LinkCount;
            case 73: return _hasLinkList ? 1f : 0f; // Amedo 2026-10-05
            case 47: return Var(0) == c.Parameter ? 1f : 0f;
            case 50: return FreshMessage(c.CheckInterval) ? 1f : 0f; // Amedo 2026-09-28
            case 51: return Message == c.Parameter && FreshMessage(c.CheckInterval) ? 1f : 0f; // Amedo 2026-09-28
            case 56: return _hasFocusObject ? 1f : 0f;
            case 57: return _hasFocusPosition ? 1f : 0f;
            case 58: return Anim is { } left ? left.RemainingSeconds : 0f; // 2026-12-17
            case 67: return ((Instance.Source.StateFlags >> c.Parameter) & 1) != 0 ? 1f : 0f;
            case 91: return Counters.GetValueOrDefault(c.Parameter);
            case 109: return AtLastLink_229C98 ? 1f : 0f; // Amedo 2026-10-01
            case 92: return Counters.GetValueOrDefault(c.Parameter) == c.ReturnCheck ? c.ReturnCheck + c.ReturnCheck : 0f;
            case 152: return ReferenceEquals(ChunkA0, World.Player?.ChunkA0) ? 1f : 0f; // 2026-12-17
            case 160: return NavDistance_225450(); // Amedo 2026-10-05
            case 111: return SensorValue_22B140(); // Amedo 2026-10-05
            case 112: return TakesPackets ? FindSensor_23F910(2)?.Value ?? 0f : 0f; // 2026-12-18
            case 113: return TakesPackets ? FindSensor_23F910(1)?.Value ?? 0f : 0f; // 2026-12-18
            case 114: return Influence08; // 2026-12-18
            case 62: return GameMath.Ps2Dot(_velocity, _velocity); // 2026-12-18
            case 102: return TakesPackets ? _routeIndex & 0xFF : 0f; // 2026-12-18
            case 105: return _physics is { } bodyFlags && ((bodyFlags.Flags >> 32) & 0xF) != 0 ? 1f : 0f; // 2026-12-18
            case 518: return (Instance.Source.StateFlags & 8) == 0 ? 1f : 0f; // 2026-12-18
            case 569: return (Motion10 & 0x100) != 0 ? 1f : 0f; // 2026-12-18
            case 42: return RoutePoint_253588(RouteStep(false)) is { } headRoute && ExitPointPlace_23C900(c.Parameter & 0xFF, out var headAt, out var headDir) ? AxisAlongWay(headDir, headAt, headRoute.Position) : 0f; // 2026-12-18
            case 525: return MoveProbe_127E60(0f, c.ReturnCheck, false, c.ReturnCheck); // 2026-12-18
            case 526: return MoveProbe_127E60(0f, -c.ReturnCheck, true, c.ReturnCheck); // 2026-12-18
            case 527: return MoveProbe_127E60(-c.ReturnCheck, 0f, true, c.ReturnCheck); // 2026-12-18
            case 528: return MoveProbe_127E60(c.ReturnCheck, 0f, true, c.ReturnCheck); // 2026-12-18
            case 530: return CanFall_127D30(c.ReturnCheck); // 2026-12-18
            case 538: return PlayerToMyFocusSqrDist_1285F8(); // 2026-12-18
            case 541: return PlayerFacingMe_125B68(); // 2026-12-18
            case 553: return HeadLookingAtPlayer_127318(c.Parameter); // 2026-12-18
            case 543: return CanSeePlayer_126078(c.ReturnCheck); // 2026-12-18
            case 26: return CanSeeFocus_226560(c.ReturnCheck); // 2026-12-18
            case 25: return FocusAgentCanSeeMe_226848(c.ReturnCheck); // 2026-12-18
            case 41: return HeadCanSeeFocus_227988(c.Parameter, c.ReturnCheck); // 2026-12-18
            case 43: return FocusHeadLookingAtMe_2280E8(c.Parameter); // 2026-12-18
            case 44: return FocusHeadCanSeeMe_228320(c.Parameter, c.ReturnCheck); // 2026-12-18
            case 90: return GroundBelowFocusPosition_240458(); // 2026-12-18
            case 70: return SpeedTowardsNextKey_241318(c.Parameter); // 2026-12-18
            case 136: return FocusVisible_226090(c.ReturnCheck); // 2026-12-18
            case 582: return PlayerVisible_1264F0(c.ReturnCheck); // 2026-12-18
            case 584: return PlayerVisibleFromSide_126988(false); // 2026-12-18
            case 35: return MeFacingCamera_227068(); // 2026-12-18
            case 36: return CameraFacingMe_2271E8(); // 2026-12-18
            case 38: return ClearLineOfSightToCamera_227480(); // 2026-12-18
            case 635: return CameraForwardDistance_125830(); // 2026-12-18
            case 585: return PlayerVisibleFromSide_126988(true); // 2026-12-18
            case 141: return FocusOffAxisSqrDist_241A10(0); // 2026-12-18
            case 142: return FocusOffAxisSqrDist_241A10(1); // 2026-12-18
            case 143: return FocusOffAxisSqrDist_241A10(2); // 2026-12-18
            case 544: return PlayerCanSeeMe_1262B8(c.ReturnCheck); // 2026-12-18
            case 554: return HeadCanSeePlayer_1274A0(c.Parameter, c.ReturnCheck); // 2026-12-18
            case 556: return PlayerHeadCanSeeMe_127B10(c.Parameter, c.ReturnCheck); // 2026-12-18
            case 555: return PlayerHeadLookingAtMe_127990(c.Parameter); // 2026-12-18
            case 609: return SpeedAbovePlayer_128920(); // 2026-12-18
            case 552: return PlayedSlot() is { } heightOf ? GameMath.Ps2Sub(SyncedPlacePosition().Y, SyncedPosition(heightOf.Place).Y) : 0f; // 2026-12-18
            case 63: return FocusObject is { } focusHeld && (focusHeld.AgentFlags & 0x80) != 0 ? 1f : 0f; // 2026-12-18
            case 104: return TakesPackets && RoutePoint_253588(RouteStep(false)) is { } edgeStart ? GameMath.Ps2DistanceSq(SyncedPlacePosition(), edgeStart.Position) : 1e30f; // 2026-12-18
            case 107: return TakesPackets && RoutePoint_253588(RouteStep(true)) is { } edgeEnd ? GameMath.Ps2DistanceSq(SyncedPlacePosition(), edgeEnd.Position) : 1e30f; // 2026-12-18
            case 171: return Rank_8C != 0xFF && AgentLabWorld.TriggerRank_309D49 != 0xFF ? GameMath.CvtSW(Rank_8C - AgentLabWorld.TriggerRank_309D49) : 0f; // 2026-12-18
            case 629: return GameMath.CvtSW(AgentLabWorld.ScriptFlag_309560); // 2026-12-18
            case 86: return Impact_229220; // Amedo 2026-10-05
            case 159: return World.Music is not { Available: true } || World.Video.VideoReady_29E050() ? 1f : 0f; // 2026-12-03
            case 628: return PartnerDead_128C00() ? 1f : 0f;
            case 621: return CharacterHasHomeChunk_12C898(); // Amedo
            case 547: return EdgeNeedsJump() ? 1f : 0f;
            case 602: return EdgeHasFlag(0x100) ? 1f : 0f; // Amedo 2026-10-05
            case 619: return PlayerNearerAnotherKey();
            case 517: return MeToPlayerSqrDist_1284C0(); // 2026-12-17
            case 22: return MeFacingFocus(); // Amedo 2026-09-27
            case 24: return ClearLineOfSightToFocus_225E68(); // Amedo 2026-10-06
            case 40: return HeadLookingAtFocus_227758(c.Parameter); // Amedo 2026-10-06
            case 151: return FocusObject is { Rendered: true } ? 1f : 0f; // Amedo 2026-10-06
            case 127: return FocusObject is { } kindOf && kindOf.Instance.ObjectId != 0xFFFF && kindOf.RootController().ParamInt_2619D8(0) == c.Parameter ? 1f : 0f; // Amedo 2026-10-06
            case 545: return World.PlayerCharacter?.Gun is { } gunCharge ? gunCharge.Charge : -1f; // Amedo
            case 579: return World.PlayerCharacter?.Gun is { State: 6 } ? 1f : 0f; // Amedo
            case 581: return ShotHitMe_126708(); // Amedo
            case 633: return World.PlayerCharacter?.Gun is { } gunSecond ? gunSecond.SecondCount : 0f; // Amedo
            case 634: return World.PlayerCharacter?.Gun is { } gunAmmo ? gunAmmo.Ammo : 0f; // Amedo
            case 580: return World.PlayerCharacter is { Jump: { } jump } && jump.Phase is >= 12 and <= 14 ? 1f : 0f; // Amedo 2026-10-06
            case 46: return FocusObject is { } fa && (fa.Instance.ObjectId & 0x7FFF) == c.Parameter && fa.Instance.ObjectId != 0xFFFF ? 1f : 0f;
            case 52: return ((_keyCurrent + 1) & 0xFF) == c.Parameter ? 1f : 0f;
            case 132: return AtLastKey_22A658 ? 1f : 0f; // Amedo 2026-10-01
            case 137: return _keys.Count; // Amedo 2026-10-30
            case 66: return FocusObject is { _busy: true } ? 1f : 0f;
            case 68:
            case 69: return MeToKeySqrDist(c.Parameter);
            case 88:
            case 123: return AwakeSlot118() is { } s118 ? GameMath.Ps2DistanceSq(SyncedPlacePosition(), SyncedPosition(s118.Place)) : 1e30f; // 2026-12-17
            case 77: return AwakeSlot118() is not null ? 1f : 0f;
            case 79: return AwakeSlot118() is { } s79 && s79.Instance.ObjectId != 0xFFFF && (s79.Instance.ObjectId & 0x7FFF) == c.Parameter ? 1f : 0f; // Amedo 2026-10-05
            case 80: return AwakeSlot11C() is { } s80 && s80.Instance.ObjectId != 0xFFFF && (s80.Instance.ObjectId & 0x7FFF) == c.Parameter ? 1f : 0f; // 2026-12-17
            case 122: return AwakeSlot118() is not { } b118 || b118._busy ? 1f : 0f; // Amedo 2026-09-30
            case 126: return FocusAhead_225988(); // Amedo 2026-09-30
            case 128: return Side_2285C0(FocusTarget(), 1);
            case 129: return Side_2285C0(FocusTarget(), 0);
            case 130: return Side_2285C0(AwakeSlot118() is { } side1 ? SyncedPosition(side1.Place) : null, 1); // 2026-12-17
            case 78: return GotLinked_251A98(); // 2026-12-17
            case 124: return _attachedTo is not null ? 1f : 0f;
            case 53: return TouchingTerrain(c);
            case 147: return OnGround_228F58(); // Amedo 2026-09-30
            case 61: return IsResting_2290D8(); // Amedo
            case 75: return Cycle_22AC40(1); // Amedo
            case 76: return Cycle_22AC40(2); // Amedo
            case 103: return TakesPackets && _route is not null ? _routeIndex & 0xFF : 0f; // 2026-12-17
            case 117: return MessageOnce_22A028(c, ctx); // Amedo
            case 131: return Side_2285C0(AwakeSlot118() is { } side0 ? SyncedPosition(side0.Place) : null, 0); // 2026-12-17
            case 139: return FocusTarget() is { } fromStart ? GameMath.Ps2DistanceSq(fromStart, _initMatrix.Translation) : 0f; // 2026-12-17
            case 140: return AwakeSlot118() is { } above ? GameMath.Ps2Sub(SyncedPlacePosition().Y, SyncedPosition(above.Place).Y) : 0f; // 2026-12-17
            case 144: return SlotAlongAxisSq_2421D8(0); // Amedo
            case 145: return SlotAlongAxisSq_2421D8(1); // Amedo
            case 146: return SlotAlongAxisSq_2421D8(2); // Amedo
            case 148: return SlotAhead_2257E0(); // Amedo
            case 149: return SlotVisible_226360(c); // Amedo
            case 150: return SlotInViewCone_227C20(c); // Amedo
            case 154: return _keyCurrent != 0xFF && ((_keyCurrent + 1) & 1) == 0 ? 1f : 0f; // 2026-12-17
            case 155: return FocusTarget() is { } fromExit && JointPosition_22DA00(c.Parameter & 0xFF, out var exitAt) ? GameMath.Ps2DistanceSq(fromExit, exitAt) : 0f; // 2026-12-17
            case 157: return UpVectorX_251BB0(); // 2026-12-17
            case 158: return (ParamInt_2619D8(0) & 1) != 0 ? 0f : 1f; // Amedo
            case 161: return FocusObject is { } focusOne && ReferenceEquals(focusOne, AwakeSlot118()) ? 1f : 0f; // Amedo
            case 550: return EdgeHasFlag(8) ? 1f : 0f; // Amedo
            case 551: return EdgeHasFlag(0x10) ? 1f : 0f; // Amedo
            case 568: return PlayerInView_1276A0(c); // Amedo
            case 573: return PadInput_2B19D0(c.Parameter, 6); // Amedo
            case 574: return PadInput_2B19D0(c.Parameter, 7); // Amedo
            case 575: return PadInput_2B19D0(c.Parameter, 4); // Amedo
            case 616: return FocusToPlayerSqrDist_128810(); // 2026-12-17
            case 618: return BesidePlayer_125D38(); // Amedo
            case 172: return TimeSinceMark_229A70(); // 2026-12-17
            case 153: return RootController().GameObject is { } slots && c.Parameter < slots.BehaviourSlots.Count && slots.BehaviourSlots[c.Parameter] != 0xFFFF ? 1f : 0f; // Amedo 2026-09-30
            case 54: return TakesPackets && _physics is { } touched && touched.Has(PhysicsController.TouchedAgent) ? 1f : 0f; // 2026-12-17
            case 106: return _physics is { TerrainType: not 0 } ? 1f : 0f;
            case 162: return _physics?.Body is not null ? 1f : 0f;
            case 133: return InstanceId_154 != -1 ? 1f : 0f; // 2026-12-17
            case 617: return PlayedSlot()?.OwnCharacter is { Pushed: not null } ? 1f : 0f; // 2026-12-17
            case 623: return World.PlayerCharacter is { } weight && (weight.State70 & 0xF00ul) is 0x200 or 0x300 && ReferenceEquals(weight.StandingOn, this) ? 1f : 0f; // Amedo 2026-09-29
            case 630: return InWater ? 1f : 0f;
            case 72: return BoxAboveIsOverlapped_241538() ? 1f : 0f; // 2026-12-15
            case 589: return DamageKind(0x10000);
            case 590: return DamageKind(0x40000);
            case 591: return DamageKind(0x20);
            case 592: return DamageKind(0x1000000);
            case 636: return DamageKind(0x80000);
            case 524: return CreatureHitPoints;
            case 520: return AgentWasTouched_12A238(c.CheckInterval); // 2026-12-09
            case 521: return AgentWasSpun_12A2E8(c.CheckInterval); // 2026-12-09
            case 522: return AgentWasKneeDropped_12A510(c.CheckInterval); // 2026-12-09
            case 523: return AgentWasSlid_12A380(c.CheckInterval); // 2026-12-09
            case 534: return AgentWasAttacked_12A290(c.CheckInterval); // 2026-12-09
            case 535: return AttackedWithin_2628F0(4, c.CheckInterval) ? 1f : 0f; // 2026-12-14
            case 536: return AttackedWithin_2628F0(3, c.CheckInterval) ? 1f : 0f; // 2026-12-14
            case 537: return AttackedWithin_2628F0(5, c.CheckInterval) ? 1f : 0f; // 2026-12-14
            case 539: return ControllerType == 18 ? PayGatePart_14 & 0xFFF : 0f; // 2026-12-18
            case 532: return AgentWasHitByTiedPair_12A418(c.CheckInterval); // 2026-12-09
            case 120: return PositionY_22B940(); // 2026-12-17
            case 168: return LedgeDrop_2405F0(c.Parameter); // Amedo 2026-10-05
            case 169: return GameMath.CvtSW(World.CountedInstances_309D5C); // 2026-12-17
            case 170: return TakesPackets ? _countedValue174 : 0f; // 2026-12-17
            case 37: // Amedo 2026-10-05
            {
                var (bmin, bmax) = TreeBox;
                return World.InCameraFrustum_227380?.Invoke(GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(bmax, bmin), 0.5f), bmin)) == true ? 1f : 0f; // 2026-12-15
            }
            case 39: // Amedo
            {
                if (World.CameraObjectMatrix?.Invoke() is not { } cam || World.InCameraFrustum_227380 is not { } inFrustum) return 0f;
                var (bmin, bmax) = TreeBox;
                var center = GameMath.Ps2Add(GameMath.Ps2Mul(GameMath.Ps2Sub(bmax, bmin), 0.5f), bmin); // 2026-12-15
                if (!inFrustum(center)) return 0f;
                return ChunkA0?.Collision is { } col && col.SegmentCast(cam.Translation, center, 0x80, out _) ? 0f : 1f; // 2026-12-18
            }
            case 89: return _hasStoredPosition ? GameMath.Ps2DistanceSq(SyncedPlacePosition(), _storedPosition) : 1e30f; // 2026-12-17
            case 82: return _hasStoredPosition ? 1f : 0f; // Amedo 2026-09-28
            case 83: return TakesPackets && _foundCover_88 ? 1f : 0f; // 2026-12-14
            case 84: return TakesPackets && _noCover_88 ? 1f : 0f; // 2026-12-14
            case 85: return TakesPackets && _searchEnded_88 ? 1f : 0f; // 2026-12-14
            case 6: return World.RootLinksLoaded ? 1f : 0f; // Amedo 2026-09-30
            case 12: return World.IsZoneStateSet(this) ? 1f : 0f; // Amedo 2026-09-28
            case 125:
                if (_physics is not { } ev || (ev.State & PhysicsController.StateSurfaceEvent) == 0) return 0f;
                ev.State &= ~PhysicsController.StateSurfaceEvent;
                return 1f;
            case 138: return FocusToSlotSqrDist();
            case 60: return GameMath.CvtSW(World.GlobalCounters.GetValueOrDefault(c.Parameter)) == c.ReturnCheck ? GameMath.Ps2Add(c.ReturnCheck, c.ReturnCheck) : 0f; // 2026-12-17
            case 59: return GameMath.CvtSW(World.GlobalCounters.GetValueOrDefault(c.Parameter)); // 2026-12-17
            case 87: return TakesPackets && _physics is { } floor && (floor.State & PhysicsController.StateFloor) != 0 ? 1f : 0f; // 2026-12-17
            case 546: return RoutePointFlag(false, 2) ? 1f : 0f; // 2026-12-17
            case 175: return 0f;
            case 639: return (World.Progression >> 21) & 0x1F;
            case 637: return ((World.Progression >> 4) & 0xF) == 5 ? 1f : 0f;
            // Amedo 2026-09-27
            case 512: return World.PlayerCharacter is { } hp ? hp.HitPoints : 0f;
            case 587: return ReferenceEquals(this, World.Player) ? 1f : 0f; // Amedo 2026-09-28
            case 610: return DamageKind(0x80);
            case 611: return DamageKind(0x2);
            case 625: return DamageKind(0x2000000);
            case 626: return DamageKind(0x4);
            case 638: return DamageKind(0x400008);
            case 622: return 1f - PlayerHigh(25);
            case 514: return PlayerHigh(0);
            case 515: return PlayerFlag(Character.CharacterController.Grounded);
            case 557: return PlayerFlag(Character.CharacterController.Moving);
            case 558:
            case 560: return PlayerHigh(10);
            case 559: return PlayerHigh(11);
            case 561: return PlayerFlag(Character.CharacterController.Falling);
            case 562: return World.PlayerCharacter is { Carrying: true } ? 1f : 0f;
            case 563: return PlayerHigh(5);
            case 564: return World.PlayerCharacter is { MotionState: 9 } ? 1f : 0f;
            case 565: return World.PlayerCharacter is { MotionState: 6 or 10 } ? 1f : 0f;
            case 566: return World.PlayerCharacter is { MotionState: 8 or 12 } ? 1f : 0f;
            case 567: return PlayerHigh(1);
            case 570:
            case 571:
            case 572: return 0f;
            case 115: case 173: case 531: return 0f; // 2026-12-17
            case 11: return _keyCurrent == 0xFF ? 0f : GameMath.CvtSW(_keyCurrent + 1); // 2026-12-17
            case 156: return World.Video.State_8 == 5 ? 1f : 0f; // 2026-12-17
            case 174: return 1f; // 2026-12-17
            case 529: return GameMath.CvtSW((int)(World.Progress.Word_00 & 0x7F)); // 2026-12-17
            case 631: return GameMath.CvtSW((int)(World.Progress.Word_00 >> 26)); // 2026-12-17
            case 632: return GameMath.Ps2Mul(GameMath.CvtSW(World.Progress.WormTicks_7C), World.Clocks.SecondsPerClockUnit_3097E0); // 2026-12-17
            case 119: return SyncedPlacePosition().X; // 2026-12-17
            case 121: return SyncedPlacePosition().Z; // 2026-12-17
            case 576: return PadInput_2B19D0(c.Parameter, 19); // 2026-12-17
            case 595: return OwnCharacter?.Vehicle?.Kind == 2 ? 1f : 0f; // 2026-12-17
            case 597: return OwnCharacter?.Vehicle?.Kind == 4 ? 1f : 0f; // 2026-12-17
            case 624: return (World.Word_00 & 0x3F00000000000ul) == 0xC00000000000ul ? 1f : 0f; // 2026-12-17
            case 548: return _routePath is { } flyPath && (flyPath.Flags & 0x20) != 0 ? 1f : 0f; // 2026-12-17
            case 27: return RoutePoint_253588(RouteStep(false)) is { } faced ? FacingPoint(faced.Position, 0.8f) : 0f; // 2026-12-17
            case 28: return RoutePoint_253588(RouteStep(false)) is { } seen ? ClearLine(seen.Position, 0.8f) : 0f; // 2026-12-17
            case 81: return _storedPlace_F0 is not null ? 1f : 0f; // 2026-12-17
            case 642: return PlayedSlot()?.OwnCharacter is { Dead: true } ? 1f : 0f; // 2026-12-17
            case 644: return NonPlayerRequester_12C3C8() ? 1f : 0f; // Amedo 2026-10-05
            case 49: return (AgentFlags & 0x80) != 0 ? 1f : 0f; // Amedo 2026-10-05
            case 64: return LostAllAttachments_229E60() ? 1f : 0f; // Amedo
            case 627: return IsVehicleRollerbrawl_128CE8(World.PlayerCharacter) ? 1f : 0f; // Amedo 2026-10-05
            case 578: return OwnCharacter is { OnEdge: true } ? 1f : 0f;
            case 586: return OwnCharacter is { } own && (own.MotionFlagsHigh & (1u << 22)) != 0 ? 1f : 0f;
            case 577: // Amedo 2026-09-29
            case 593: return OwnCharacter?.Vehicle is not null ? 1f : 0f;
            case 594: return IsVehicleRollerbrawl_128CE8() ? 1f : 0f;
            case 596: return OwnCharacter?.Vehicle?.Kind == Character.Vehicles.Vehicle.Humiliskate ? 1f : 0f;
            case 598: return (OwnCharacter ?? World.PlayerCharacter)?.Vehicle?.Kind == Character.Vehicles.Vehicle.Hoverboard ? 1f : 0f;
            case 4: return Rendered ? 1f : 0f; // Amedo
            case 110: return GameMath.Ps2Sub(SyncedPlacePosition().Y, _initMatrix.Translation.Y); // 2026-12-17
            case 176: return World.RootLinksQueued ? 1f : 0f; // Amedo
            case 135: return _paths.Count & 0xFF; // Amedo
            case 134: return _pathAlong; // Amedo
            case 167: return SplineGap_225338(); // Amedo
            case 620: return SkateCrouch_12D0B0(); // Amedo
            case 533: return AgentWasHitByThrownCharacter_12A490(c.CheckInterval); // 2026-12-09
            case 74: return Cycle_22AC40(0); // Amedo
            case 94: return TakesPackets && _lookAt is { } la25 && (la25.A0 & 0x42000000) == 0x42000000 ? 1f : 0f; // 2026-12-17
            case 95: return TakesPackets && _lookAt is { } la26 && (la26.A0 & 0x44000000) == 0x44000000 ? 1f : 0f; // 2026-12-17
            case 93: return TakesPackets && _lookAt is { } la24 && (la24.A0 & 0x41000000) == 0x41000000 ? 1f : 0f; // 2026-12-18
            case 96: return TakesPackets && _lookAt is { } la27 && (la27.A0 & 0x48000000) == 0x48000000 ? 1f : 0f; // 2026-12-18
            case 97: return TakesPackets && _lookAt is { } la28 && (la28.A0 & 0x50000000) == 0x50000000 ? 1f : 0f; // 2026-12-18
            case 604: return RoutePointFlag(true, 0x10) ? 1f : 0f; // 2026-12-17
            case 603: return RoutePointFlag(true, 0x20) ? 1f : 0f; // 2026-12-17
            case 605: return RoutePointFlag(true, 0x40) ? 1f : 0f; // 2026-12-17
            case 613: return RoutePointFlag(true, 4) ? 1f : 0f; // 2026-12-17
            case 583: return RoutePointFlag(false, 1) ? 1f : 0f; // 2026-12-17
            case 599: case 606: return RoutePointFlag(false, 0x20) ? 1f : 0f; // 2026-12-17
            case 600: case 607: return RoutePointFlag(false, 0x10) ? 1f : 0f; // 2026-12-17
            case 601: case 608: return RoutePointFlag(false, 0x40) ? 1f : 0f; // 2026-12-17
            case 612: case 614: return RoutePointFlag(false, 4) ? 1f : 0f; // 2026-12-17
            case 615: return RoutePoint_253588(_routeIndex) is { } plain && (plain.Flags & 0x56) == 0 ? 1f : 0f; // 2026-12-17
            case 116: return TakesPackets && _physics is { } wall && (wall.State & PhysicsController.StateWall) != 0 ? 1f : 0f; // 2026-12-17
            case 108: return _physics?.RideObject_80 is not null ? 1f : 0f; // Amedo
            case 542: return ClearLineOfSightToPlayer_125F08(); // Amedo
            case 540: return FacingPlayer_125998(); // Amedo
            case 23: return FocusFacingMe_225BE8(); // Amedo
            case 163: case 164: case 165: case 166: return FocusObjectAwake_88() is { } counted && counted.Counters.GetValueOrDefault(c.ConditionIndex - 163) == c.ReturnCheck ? c.ReturnCheck + c.ReturnCheck : 0f; // 2026-12-17
            case 640: return World.PlayerCharacter?.Vehicle?.Value_D0 ?? 0f; // Amedo
            case 643: return ((World.Progression >> 16) & 0x1F) == c.Parameter ? 1f : 0f; // Amedo
            case 588: return DamageKind(0x20000); // Amedo
            case 641: return World.GameMode == 0xE ? 1f : 0f; // Amedo
            case 519: return CrateHasWumpa_12A738(); // 2026-12-09
            case 177: return Region.RegionProfile.Current.Region == Region.GameRegion.Pal ? FocusInSameChunk_Pal_2521F8() : 0f; // Amedo 2026-11-11
        }
        World.Unimplemented("condition", c.ConditionIndex, AgentLabWorld.ConditionName(c.ConditionIndex));
        return 0f;
    }

    // Amedo 2026-09-27

    private int _timer5C; // Amedo 2026-09-30

    private float PlayerFlag(int bit) => World.PlayerCharacter is { } p && (p.MotionFlags & bit) != 0 ? 1f : 0f; // Amedo 2026-09-27

    // Amedo 2026-09-28
    private float DamageKind(uint mask) => (LastDamageKind & mask) != 0 ? 1f : 0f; // Amedo 2026-09-28

    private static int TicksOf(double seconds) => (int)Math.Round(seconds * 9000.0); // Amedo

    // 2026-12-17
    private bool FreshMessage(float window)
    {
        int sent = double.IsNegativeInfinity(MessageTime) ? 0 : TicksOf(MessageTime);
        return World.NowTicks >= sent && GameMath.Ps2Mul(World.NowTicks - sent, World.Clocks.SecondsPerClockUnit_3097E0) <= window;
    }

    private float PlayerHigh(int bit) => World.PlayerCharacter is { } p && (p.MotionFlagsHigh & (1u << bit)) != 0 ? 1f : 0f; // Amedo 2026-09-27

    private float MeFacingFocus() => FocusTarget() is { } target ? FacingPoint(target, 0.8f) : 0f; // 2026-12-17

    // 2026-12-17
    private float FacingPoint(Vector3 to, float lift)
    {
        var mine = Place;
        mine.SyncPosition();
        var me = mine.Position;
        mine.RotateAndTranslate_18AFA8();
        var m = mine.Matrix;
        return FacingDot(me, new Vector4(to, 1f), m.M31, m.M32, m.M33, lift);
    }

    // 2026-12-17
    private float ClearLine(Vector3 to, float lift)
    {
        var here = SyncedPlacePosition();
        to.Y = GameMath.Ps2Add(to.Y, lift);
        here.Y = GameMath.Ps2Add(here.Y, lift);
        if (ChunkA0?.Collision is not { } world) return 1f;
        return world.SegmentCast(here, to, 0x80, out _) ? 0f : 1f;
    }

    // 2026-12-18
    private float MoveProbe_127E60(float x, float z, bool answerWhenHit, float reach)
    {
        var from = SyncedPlacePosition();
        from.Y = GameMath.Ps2Add(from.Y, 0.5f);
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var to = new Vector3(
            GameMath.Ps2Add(from.X, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M11, x), GameMath.Ps2Mul(m.M21, 0f)), GameMath.Ps2Mul(m.M31, z))),
            GameMath.Ps2Add(from.Y, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M12, x), GameMath.Ps2Mul(m.M22, 0f)), GameMath.Ps2Mul(m.M32, z))),
            GameMath.Ps2Add(from.Z, GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(m.M13, x), GameMath.Ps2Mul(m.M23, 0f)), GameMath.Ps2Mul(m.M33, z))));
        bool hit = ChunkA0?.Collision is { } world && world.SegmentCast(from, to, 0x40, out _);
        return hit == answerWhenHit ? GameMath.Ps2Add(reach, reach) : 0f;
    }

    // 2026-12-18
    private float CanFall_127D30(float depth)
    {
        var from = SyncedPlacePosition();
        from.Y = GameMath.Ps2Add(from.Y, 2f);
        var to = new Vector3(GameMath.Ps2Add(from.X, 0f), GameMath.Ps2Add(from.Y, -GameMath.Ps2Add(depth, 2f)), GameMath.Ps2Add(from.Z, 0f));
        if (ChunkA0?.Collision is { } world && world.SegmentCast(from, to, 0x40, out _)) return 0f;
        return GameMath.Ps2Add(GameMath.Ps2Add(depth, depth), 0.1f);
    }

    // Amedo 2026-09-30
    private Vector3? FocusTarget() => !_hasFocusObject ? FocusPosition // 2026-12-17
        : FocusIsCamera ? World.CameraObjectPosition?.Invoke() : FocusObject is { } o ? SyncedPosition(o.Place) : null;

    // 2026-12-09
    private bool AttackedWithin_262940(float window) => // 2026-12-09
        GameMath.Ps2Mul(World.NowTicks - TicksOf(LastHitTime), World.Clocks.SecondsPerClockUnit_3097E0) <= window;

    // 2026-12-17
    private float PositionY_22B940() => SyncedPlacePosition().Y;

    // 2026-12-17
    private AgentLabAgent? PlayedSlot()
    {
        int slot = (int)(World.Progression >> 8) & 0xF;
        return slot == 6 ? null : World.PlayerSlot_570(slot);
    }

    // 2026-12-17
    private float MeToPlayerSqrDist_1284C0()
    {
        if (World.Player is not { } player || !ReferenceEquals(ChunkA0, player.ChunkA0)) return 1e30f;
        var mine = SyncedPlacePosition();
        return GameMath.Ps2DistanceSq(mine, SyncedPosition(player.Place));
    }

    // 2026-12-18
    private float PlayerToMyFocusSqrDist_1285F8()
    {
        if (World.Player is not { } player) return 1e30f;
        var theirs = SyncedPosition(player.Place);
        return FocusOf(out var focus, out _) ? GameMath.Ps2DistanceSq(focus, theirs) : 1e30f;
    }

    // 2026-12-18
    private float PlayerFacingMe_125B68()
    {
        if (PlayedSlot() is not { } player) return 0f;
        var from = SyncedPosition(player.Place);
        var place = player.Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        return AxisToward(new Vector3(m.M31, m.M32, m.M33), from, SyncedPlacePosition(), 0.5f);
    }

    // 2026-12-18
    private static float AxisToward(in Vector3 axis, in Vector3 from, in Vector3 to, float lift) =>
        AxisTo(axis, from, new Vector3(to.X, GameMath.Ps2Add(to.Y, lift), to.Z));

    // 2026-12-18
    private static float AxisTo(in Vector3 axis, in Vector3 from, in Vector3 to)
    {
        float x = GameMath.Ps2Sub(to.X, from.X), y = GameMath.Ps2Sub(to.Y, from.Y), z = GameMath.Ps2Sub(to.Z, from.Z);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, x, y, z);
        return GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(axis.X, GameMath.Ps2Mul(x, k)), GameMath.Ps2Mul(axis.Y, GameMath.Ps2Mul(y, k))), GameMath.Ps2Mul(axis.Z, GameMath.Ps2Mul(z, k)));
    }

    // 2026-12-18
    private float MeFacingCamera_227068()
    {
        if (World.CameraObjectMatrix?.Invoke() is not { } cam) return 0f;
        var me = SyncedPlacePosition();
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        return AxisTo(new Vector3(m.M31, m.M32, m.M33), me, cam.Translation);
    }

    // 2026-12-18
    private float CameraFacingMe_2271E8() =>
        World.CameraObjectMatrix?.Invoke() is { } cam ? AxisAlongWay(new Vector3(cam.M31, cam.M32, cam.M33), cam.Translation, SyncedPlacePosition()) : 0f;

    // 2026-12-18
    private float ClearLineOfSightToCamera_227480()
    {
        if (World.CameraObjectMatrix?.Invoke() is not { } cam) return 0f;
        var me = SyncedPlacePosition();
        me.Y = GameMath.Ps2Add(me.Y, 0.8f);
        return ChunkA0?.Collision is { } world && world.SegmentCast(me, cam.Translation, 0x80, out _) ? 0f : 1f;
    }

    // 2026-12-18
    private float CameraForwardDistance_125830()
    {
        if (World.CameraObjectMatrix?.Invoke() is not { } cam || (AgentFlags & 0x200) != 0) return 0f;
        var me = SyncedPlacePosition();
        float x = GameMath.Ps2Sub(cam.M41, me.X), y = GameMath.Ps2Sub(cam.M42, me.Y), z = GameMath.Ps2Sub(cam.M43, me.Z);
        return GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, cam.M31), GameMath.Ps2Mul(y, cam.M32)), GameMath.Ps2Mul(z, cam.M33));
    }

    // 2026-12-18
    private float SeeAlong(in Vector3 axis, in Vector3 from, in Vector3 to, float cone)
    {
        if (!(cone < AxisTo(axis, from, to))) return 0f;
        return ChunkA0?.Collision is { } world && world.SegmentCast(from, to, 0x80, out _) ? 0f : GameMath.Ps2Add(cone, cone);
    }

    // 2026-12-18
    private float CanSeePlayer_126078(float cone)
    {
        if (PlayedSlot() is not { } player) return 0f;
        var me = SyncedPlacePosition();
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var them = SyncedPosition(player.Place);
        me.Y = GameMath.Ps2Add(me.Y, 0.5f);
        them.Y = GameMath.Ps2Add(them.Y, 0.5f);
        return SeeAlong(new Vector3(m.M31, m.M32, m.M33), me, them, cone);
    }

    // 2026-12-18
    private float PlayerCanSeeMe_1262B8(float cone)
    {
        if (PlayedSlot() is not { } player) return 0f;
        var them = SyncedPosition(player.Place);
        var place = player.Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var me = SyncedPlacePosition();
        them.Y = GameMath.Ps2Add(them.Y, 0.5f);
        me.Y = GameMath.Ps2Add(me.Y, 0.5f);
        return SeeAlong(new Vector3(m.M31, m.M32, m.M33), them, me, cone);
    }

    // 2026-12-18
    private float HeadCanSeePlayer_1274A0(int exit, float cone)
    {
        if (PlayedSlot() is not { } player || !ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir)) return 0f;
        var them = SyncedPosition(player.Place);
        if (player.OwnCharacter is not { } pc) return 0f;
        them.Y = GameMath.Ps2Add(them.Y, pc.StandHeight_C0);
        return SeeAlong(dir, head, them, cone);
    }

    // 2026-12-18
    private float PlayerHeadCanSeeMe_127B10(int exit, float cone)
    {
        if (PlayedSlot() is not { } player || !player.ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir)) return 0f;
        var me = SyncedPlacePosition();
        if (player.OwnCharacter is not { } pc) return 0f;
        me.Y = GameMath.Ps2Add(me.Y, (pc.MotionFlagsHigh & 1u) == 0 ? pc.StandHeight_C0 : pc.LowHeight_C0);
        return SeeAlong(dir, head, me, cone);
    }

    // 2026-12-18
    private float CanSeeFocus_226560(float cone)
    {
        if (!FocusOf(out var focus, out _)) return 0f;
        var me = SyncedPlacePosition();
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        focus.Y = GameMath.Ps2Add(focus.Y, 0.8f);
        me.Y = GameMath.Ps2Add(me.Y, 0.8f);
        return SeeAlong(new Vector3(m.M31, m.M32, m.M33), me, focus, cone);
    }

    // 2026-12-18
    private float FocusAgentCanSeeMe_226848(float cone)
    {
        Matrix4x4 m;
        Vector3 way;
        if (FocusIsCamera && World.CameraObjectMatrix?.Invoke() is { } camera) { m = camera; way = camera.Translation; }
        else if (FocusOf(out way, out var focus) && focus is not null)
        {
            var place = focus.Place;
            place.RotateAndTranslate_18AFA8();
            m = place.Matrix;
        }
        else return 0f;
        var me = SyncedPlacePosition();
        way.Y = GameMath.Ps2Add(way.Y, 0.8f);
        me.Y = GameMath.Ps2Add(me.Y, 0.8f);
        return SeeAlong(new Vector3(m.M31, m.M32, m.M33), way, me, cone);
    }

    // 2026-12-18
    private float HeadCanSeeFocus_227988(int exit, float cone)
    {
        if (!FocusOf(out var focus, out _) || !ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir)) return 0f;
        focus.Y = GameMath.Ps2Add(focus.Y, 0.8f);
        return SeeAlong(dir, head, focus, cone);
    }

    // 2026-12-18
    private float FocusHeadLookingAtMe_2280E8(int exit) =>
        FocusOf(out _, out var focus) && focus is not null && focus.ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir) ? AxisAlongWay(dir, head, SyncedPlacePosition()) : 0f;

    // 2026-12-18
    private float FocusHeadCanSeeMe_228320(int exit, float cone)
    {
        if (!FocusOf(out _, out var focus) || focus is null || !focus.ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir)) return 0f;
        var me = SyncedPlacePosition();
        me.Y = GameMath.Ps2Add(me.Y, 0.8f);
        return SeeAlong(dir, head, me, cone);
    }

    // 2026-12-18
    private static Vector3 BoxMiddle(AgentLabAgent who)
    {
        var (min, max) = who.TreeBox;
        return new Vector3(GameMath.Ps2Mul(GameMath.Ps2Add(min.X, max.X), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(min.Y, max.Y), 0.5f), GameMath.Ps2Mul(GameMath.Ps2Add(min.Z, max.Z), 0.5f));
    }

    // 2026-12-18
    private float VisibleAlong(Vector3 from, Vector3 to, AgentLabAgent? seen, float cone)
    {
        var move = new Vector3(GameMath.Ps2Sub(to.X, from.X), GameMath.Ps2Sub(to.Y, from.Y), GameMath.Ps2Sub(to.Z, from.Z));
        var query = World.StartQuery(0x80, 1, 0x10, true, this);
        bool hit = LineOfSight_141320(from, ref move, 0x80, query, PairMask_309D78);
        return hit && !ReferenceEquals(query.Instance_20, seen?.Cell) ? 0f : GameMath.Ps2Add(cone, cone);
    }

    // 2026-12-18
    private float FocusVisible_226090(float cone) =>
        FocusOf(out var from, out var focus) ? VisibleAlong(from, BoxMiddle(this), focus, cone) : 0f;

    // 2026-12-18
    private float PlayerVisible_1264F0(float cone)
    {
        if (PlayedSlot() is not { } player) return 0f;
        var theirs = BoxMiddle(player);
        return VisibleAlong(BoxMiddle(this), theirs, player, cone);
    }

    // 2026-12-18
    private float PlayerVisibleFromSide_126988(bool fromRight)
    {
        if ((AgentFlags & 0x200) == 0 || PlayedSlot() is not { } player) return 0f;
        var p = BoxMiddle(player);
        var m = BoxMiddle(this);
        if (!(GameMath.Ps2DistanceSq(m, p) < 625f)) return 0f;
        var (min, max) = TreeBox;
        float reach = CollisionWorld.GetBoxReach_1FF878(min, max);
        float dx = GameMath.Ps2Sub(p.X, m.X), dy = GameMath.Ps2Sub(p.Y, m.Y), dz = GameMath.Ps2Sub(p.Z, m.Z);
        float k = GameMath.InvLength_11C030(2.4999998e-09f, dx, dy, dz);
        dx = GameMath.Ps2Mul(dx, k);
        dy = GameMath.Ps2Mul(dy, k);
        dz = GameMath.Ps2Mul(dz, k);
        const float ux = 0f, uy = 1f, uz = 0f;
        var side = new Vector3(GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(uy, dz), GameMath.Ps2Mul(uz, dy)), reach),
            GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(uz, dx), GameMath.Ps2Mul(ux, dz)), reach),
            GameMath.Ps2Mul(GameMath.Ps2Sub(GameMath.Ps2Mul(ux, dy), GameMath.Ps2Mul(uy, dx)), reach));
        var query = World.StartQuery(0x80, 1, 0x10, true, this);
        var move = new Vector3(GameMath.Ps2Sub(p.X, m.X), GameMath.Ps2Sub(p.Y, m.Y), GameMath.Ps2Sub(p.Z, m.Z));
        if (!LineOfSight_141320(m, ref move, 0x80, query, CoverKinds_309D64)) return 0f;
        float far = GameMath.Ps2Mul(reach, 1.8f);
        if (!(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(move.X, move.X), GameMath.Ps2Mul(move.Y, move.Y)), GameMath.Ps2Mul(move.Z, move.Z)) < GameMath.Ps2Mul(far, far))) return 0f;
        var from = fromRight ? GameMath.Ps2Add(m, side) : GameMath.Ps2Sub(m, side);
        move = new Vector3(GameMath.Ps2Sub(p.X, from.X), GameMath.Ps2Sub(p.Y, from.Y), GameMath.Ps2Sub(p.Z, from.Z));
        if (!fromRight)
        {
            query.Bits_C &= ~InstanceSearch.Full;
            query.Count_4 = 0;
            query.Instance_20 = null;
            query.Distance_8 = InstanceCell.NoHitDistance;
        }
        bool hit = LineOfSight_141320(from, ref move, 0x80, query, CoverKinds_309D64);
        return !hit || ReferenceEquals(query.Instance_20, player.Cell) ? 1f : 0f;
    }

    // 2026-12-18
    private float GroundBelowFocusPosition_240458()
    {
        if (!_hasFocusPosition) return 10000f;
        var start = _focusPosition;
        var me = SyncedPlacePosition();
        start.Y = GameMath.Ps2Add(start.Y, 8f);
        var ray = new Vector3(0f, -16f, 0f);
        return LineOfSight_141320(start, ref ray, 0x40, World.StartQuery(0x40, 1, 0, true, null), CoverKinds_309D64) ? MathF.Abs(GameMath.Ps2Sub(GameMath.Ps2Add(ray.Y, 8f), me.Y)) : 10000f;
    }

    // 2026-12-18
    private float FocusOffAxisSqrDist_241A10(int row)
    {
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var axis = row == 0 ? new Vector3(m.M11, m.M12, m.M13) : row == 1 ? new Vector3(m.M21, m.M22, m.M23) : new Vector3(m.M31, m.M32, m.M33);
        var me = SyncedPlacePosition();
        if (!FocusOf(out var focus, out _)) return 0f;
        float x = GameMath.Ps2Sub(focus.X, me.X), y = GameMath.Ps2Sub(focus.Y, me.Y), z = GameMath.Ps2Sub(focus.Z, me.Z);
        float along = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(x, axis.X), GameMath.Ps2Mul(y, axis.Y)), GameMath.Ps2Mul(z, axis.Z));
        var foot = new Vector3(GameMath.Ps2Add(me.X, GameMath.Ps2Mul(axis.X, along)), GameMath.Ps2Add(me.Y, GameMath.Ps2Mul(axis.Y, along)), GameMath.Ps2Add(me.Z, GameMath.Ps2Mul(axis.Z, along)));
        return GameMath.Ps2DistanceSq(me, foot);
    }

    // 2026-12-18
    private float HeadLookingAtPlayer_127318(int exit) =>
        PlayedSlot() is { } player && ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir) ? AxisToward(dir, head, SyncedPosition(player.Place), 0.5f) : 0f;

    // 2026-12-18
    private float PlayerHeadLookingAtMe_127990(int exit) =>
        PlayedSlot() is { } player && player.ExitPointPlace_23C900(exit & 0xFF, out var head, out var dir) ? AxisToward(dir, head, SyncedPlacePosition(), 0.5f) : 0f;

    // 2026-12-17
    private float FocusToPlayerSqrDist_128810()
    {
        if (World.Player is not { } player) return 1e30f;
        var theirs = SyncedPosition(player.Place);
        return _hasFocusPosition ? GameMath.Ps2DistanceSq(_focusPosition, theirs) : 1e30f;
    }

    // 2026-12-17
    private float GotLinked_251A98()
    {
        if (AwakeSlot11C() is not { } held) return 0f;
        if (!held.Asleep) return 1f;
        _slot11C = null;
        return 0f;
    }

    // 2026-12-17
    private float UpVectorX_251BB0()
    {
        var place = Place;
        place.RotateAndTranslate_18AFA8();
        return place.Matrix.M22;
    }

    // 2026-12-17
    private float TimeSinceMark_229A70()
    {
        float spt = World.Clocks.SecondsPerClockUnit_3097E0;
        float seconds = GameMath.Ps2Mul(_timer5C, spt) != 0f ? GameMath.Ps2Mul(World.NowTicks - _timer5C, spt) : -1f;
        return seconds < 0f ? 0f : seconds;
    }

    // 2026-12-09
    private bool HitWithin_141748(float window) => LastHitType >= 6 && AttackedWithin_262940(window);

    // 2026-12-14
    private bool AttackedWithin_2628F0(int kind, float window) => LastHitType == kind && AttackedWithin_262940(window);

    // 2026-12-14
    private static float AxisAlongWay(in Vector3 axis, in Vector3 from, in Vector3 to) => AxisToward(axis, from, to, 0.8f); // 2026-12-18

    // 2026-12-09
    private float AgentWasTouched_12A238(float window) => AttackedWithin_262940(window) ? 1f : 0f;

    // 2026-12-09
    private float AgentWasAttacked_12A290(float window) => HitWithin_141748(window) ? 1f : 0f;

    // 2026-12-09
    private float AgentWasSpun_12A2E8(float window) => AttackedWithin_262940(window) && LastHitType is 6 or 10 ? 1f : 0f;

    // 2026-12-09
    private float AgentWasSlid_12A380(float window) => AttackedWithin_262940(window) && LastHitType is 8 or 12 ? 1f : 0f;

    // 2026-12-09
    private float AgentWasHitByTiedPair_12A418(float window) => AttackedWithin_262940(window) && LastHitType == 9 ? 1f : 0f;

    // 2026-12-09
    private float AgentWasHitByThrownCharacter_12A490(float window) => AttackedWithin_262940(window) && LastHitType is 13 or 14 ? 1f : 0f;

    // 2026-12-09
    private float AgentWasKneeDropped_12A510(float window) => AttackedWithin_262940(window) && LastHitType is 7 or 11 ? 1f : 0f;

    // 2026-12-09
    private float CrateHasWumpa_12A738() => HasCrateNode && 0 < _crateWumpa ? 1f : 0f;

    // Amedo 2026-10-06
    private float ClearLineOfSightToFocus_225E68() => FocusOf(out var focus, out _) ? ClearLine(focus, 0.8f) : 0f; // 2026-12-17

    // 2026-12-17
    private float Cycle_22AC40(int axis)
    {
        if (!TakesPackets || _wobble is not { } w) return 0f;
        return GameMath.Ps2Mul(GameMath.Ps2Mul(w.Phase[axis], BitConverter.Int32BitsToSingle(0x3BB40000)), BitConverter.Int32BitsToSingle(0x3B360B61));
    }


    // Amedo
    private AgentLabAgent? FocusObjectAwake_88()
    {
        if (!_hasFocusObject || _focusObject is null) return null;
        if (_focusObject.Destroyed || _focusObject.Asleep)
        {
            _focusObject = null;
            _hasFocusObject = _hasFocusPosition = false;
            return null;
        }
        return _focusObject;
    }

    // Amedo
    private float FocusFacingMe_225BE8()
    {
        Matrix4x4 m;
        Vector3 way; // 2026-12-14
        if (FocusIsCamera && World.CameraObjectMatrix?.Invoke() is { } camera) { m = camera; way = camera.Translation; } // 2026-12-14
        else if (FocusOf(out way, out var focus) && focus is not null) // 2026-12-14
        {
            var place = focus.Place; // 2026-12-14
            place.RotateAndTranslate_18AFA8(); // 2026-12-14
            m = place.Matrix; // 2026-12-14
        }
        else return 0f;
        return AxisAlongWay(new Vector3(m.M31, m.M32, m.M33), way, SyncedPlacePosition()); // 2026-12-14
    }

    // 2026-12-17
    private float FacingPlayer_125998()
    {
        if (PlayedSlot() is not { } player) return 0f;
        var mine = Place;
        mine.SyncPosition();
        var me = mine.Position;
        mine.RotateAndTranslate_18AFA8();
        var m = mine.Matrix;
        var theirs = player.Place;
        theirs.SyncPosition();
        return FacingDot(me, theirs.Position, m.M31, m.M32, m.M33);
    }

    // Amedo
    private float ClearLineOfSightToPlayer_125F08() => PlayedSlot() is { } player ? ClearLine(SyncedPosition(player.Place), 0.5f) : 0f; // 2026-12-17

    // Amedo 2026-10-06
    private float HeadLookingAtFocus_227758(int exit)
    {
        if (!FocusOf(out var way, out _) || !ExitPointPlace_23C900(exit & 0xFF, out var position, out var direction)) return 0f; // 2026-12-14
        return AxisAlongWay(direction, position, way); // 2026-12-14
    }

    // Amedo 2026-09-30
    private float FocusAhead_225988()
    {
        if (!FocusOf(out var way, out _)) return 0f; // 2026-12-14
        var here = SyncedPlacePosition(); // 2026-12-14
        var place = Place; // 2026-12-14
        place.RotateAndTranslate_18AFA8(); // 2026-12-14
        var m = place.Matrix; // 2026-12-14
        float x = GameMath.Ps2Sub(way.X, here.X), y = GameMath.Ps2Sub(way.Y, here.Y), z = GameMath.Ps2Sub(way.Z, here.Z); // 2026-12-14
        float k = GameMath.InvLength_11C030(2.4999998e-09f, x, y, z); // 2026-12-14
        return GameMath.Ps2Add(GameMath.Ps2Mul(m.M31, GameMath.Ps2Mul(x, k)), GameMath.Ps2Mul(m.M33, GameMath.Ps2Mul(z, k))); // 2026-12-14
    }

    // Amedo 2026-09-30
    private float Side_2285C0(Vector3? target, int mode)
    {
        if (target is not { } t) return 0f;
        var mine = Place; // 2026-12-17
        mine.SyncPosition();
        var me = mine.Position;
        mine.RotateAndTranslate_18AFA8();
        var m = mine.Matrix;
        float r = FacingDot(me, new Vector4(t, 1f), m.M11, m.M12, m.M13, 0f);
        if (mode == 1) return r < 0f ? 0f : MathF.Abs(r);
        if (mode == 0) return r <= 0f ? MathF.Abs(r) : 0f;
        return MathF.Abs(r);
    }

    private float FocusToSlotSqrDist() // Amedo 2026-09-27
    {
        var focus = FocusTarget(); // 2026-12-17
        if (AwakeSlot118() is not { } slot) return 0f;
        var s = SyncedPosition(slot.Place);
        return focus is { } f ? GameMath.Ps2DistanceSq(s, f) : 0f;
    }

    private float MeToKeySqrDist(int parameter)
    {
        if (!TakesPackets) return 0f; // 2026-12-17
        var owner = _controller ?? this;
        Vector3? key = parameter is 0 or 0xFF ? owner.Key(owner._keyCurrent) : owner.Key(parameter - 1);
        return key is { } k ? GameMath.Ps2DistanceSq(SyncedPlacePosition(), k) : 0f; // 2026-12-17
    }

    // 2026-12-18
    private float SpeedAbovePlayer_128920()
    {
        if (PlayedSlot() is not { OwnCharacter: { } c }) return 0f;
        var theirs = c.Vehicle is { } v ? v.Velocity ?? Vector3.Zero : c.Velocity;
        return GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.Ps2Dot(_velocity, _velocity)), GameMath.Ps2Sqrt(GameMath.Ps2Dot(theirs, theirs)));
    }

    // 2026-12-18
    private float SpeedTowardsNextKey_241318(int parameter)
    {
        if (!TakesPackets) return 0f;
        Vector3? key;
        if (parameter is 0 or 0xFF)
        {
            int next = (_keyCurrent + 1) & 0xFF;
            if (_keyLast < next) next = _keyFirst;
            key = Key(next);
        }
        else key = Key(parameter - 1);
        if (key is not { } k) return 0f;
        var me = SyncedPlacePosition();
        float x = GameMath.Ps2Sub(k.X, me.X), y = GameMath.Ps2Sub(k.Y, me.Y), z = GameMath.Ps2Sub(k.Z, me.Z);
        float inv = GameMath.InvLength_11C030(2.4999998e-09f, x, y, z);
        var v = _physics?.Body is { } body ? body.Velocity : _velocity;
        return GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(v.X, GameMath.Ps2Mul(x, inv)), GameMath.Ps2Mul(v.Y, GameMath.Ps2Mul(y, inv))), GameMath.Ps2Mul(v.Z, GameMath.Ps2Mul(z, inv)));
    }

    // Amedo 2026-10-05
    private bool NonPlayerRequester_12C3C8()
    {
        var requester = _channel == 0 ? Requester : _otherChannel?.Requester;
        if (requester is null || ReferenceEquals(requester, World.Player)) return false;
        if ((requester.ComponentMask & (1u << 12)) == 0) return false;
        return ((World.Progression >> 4) & 0xF) == AgentLabWorld.PlayerModeSingle;
    }

    // Amedo

    // Amedo
    private float IsResting_2290D8()
    {
        if (_physics is { Body: { } body })
            return GameMath.Ps2Dot(body.Velocity, body.Velocity) < 0.05f && GameMath.Ps2Dot(body.Spin, body.Spin) < 0.05f ? 1f : 0f; // 2026-12-14
        if (_contactResponse is not null) return 1f;
        return GameMath.Ps2Dot(_velocity, _velocity) < 0.001f ? 1f : 0f; // 2026-12-14
    }

    // Amedo
    // Amedo
    private float MeToInitPosSqrDist_2518B8()
    {
        return GameMath.Ps2DistanceSq(SyncedPlacePosition(), _initMatrix.Translation); // 2026-12-17
    }

    private static float MessageOnce_22A028(TwinBehaviourCondition c, Level ctx)
    {
        if (ctx.Value_1A != c.Parameter) return 0f;
        ctx.Value_1A = 0xFFFF;
        return 1f;
    }

    // Amedo
    private float SlotAlongAxisSq_2421D8(int row)
    {
        var place = Place; // 2026-12-17
        place.RotateAndTranslate_18AFA8();
        var m = place.Matrix;
        var me = SyncedPosition(place);
        if (AwakeSlot118() is not { } slot) return 0f;
        var s = SyncedPosition(slot.Place);
        var axis = row == 0 ? new Vector3(m.M11, m.M12, m.M13) : row == 1 ? new Vector3(m.M21, m.M22, m.M23) : new Vector3(m.M31, m.M32, m.M33);
        float dx = GameMath.Ps2Sub(s.X, me.X), dy = GameMath.Ps2Sub(s.Y, me.Y), dz = GameMath.Ps2Sub(s.Z, me.Z);
        float along = GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(dx, axis.X), GameMath.Ps2Mul(dy, axis.Y)), GameMath.Ps2Mul(dz, axis.Z));
        var at = new Vector3(GameMath.Ps2Add(me.X, GameMath.Ps2Mul(axis.X, along)), GameMath.Ps2Add(me.Y, GameMath.Ps2Mul(axis.Y, along)),
            GameMath.Ps2Add(me.Z, GameMath.Ps2Mul(axis.Z, along)));
        return GameMath.Ps2DistanceSq(me, at);
    }

    // Amedo
    private float SlotAhead_2257E0()
    {
        if (AwakeSlot118() is not { } slot) return 0f;
        var s = slot.SyncedPlacePosition(); // 2026-12-14
        var me = SyncedPlacePosition(); // 2026-12-14
        var place = Place; // 2026-12-14
        place.RotateAndTranslate_18AFA8(); // 2026-12-14
        var m = place.Matrix; // 2026-12-14
        return AxisAlongWay(new Vector3(m.M31, m.M32, m.M33), me, s); // 2026-12-14
    }

    // 2026-12-18
    private float SlotVisible_226360(TwinBehaviourCondition c) =>
        AwakeSlot118() is { } slot ? VisibleAlong(slot.SyncedPlacePosition(), BoxMiddle(this), slot, c.ReturnCheck) : 0f;

    // 2026-12-18
    private float SlotInViewCone_227C20(TwinBehaviourCondition c)
    {
        if (AwakeSlot118() is not { } slot) return 0f;
        var target = slot.SyncedPlacePosition();
        if (!ExitPointPlace_23C900(c.Parameter & 0xFF, out var head, out var dir)) return 0f;
        target.Y = GameMath.Ps2Add(target.Y, 0.8f);
        return SeeAlong(dir, head, target, c.ReturnCheck);
    }

    // Amedo
    private float PlayerInView_1276A0(TwinBehaviourCondition c)
    {
        int slotIndex = (int)(World.Progression >> 8) & 0xF;
        if (slotIndex == 6 || World.PlayerSlot_570(slotIndex) is not { } player) return 0f;
        if (!ExitPointPlace_23C900(c.Parameter & 0xFF, out var pos, out var dir)) return 0f;
        var p = player.SyncedPlacePosition(); // 2026-12-18
        if (!(GameMath.Ps2DistanceSq(pos, p) < 1600f)) return 0f; // 2026-12-18
        _ = player.GetGameNode_192118(12); // 2026-12-19: the player's character node (0x1277D8), its part read inline
        if (player.OwnCharacter is not { } pc) return 0f; // Amedo
        float height = (pc.MotionFlagsHigh & 1u) == 0 ? pc.StandHeight_C0 : pc.LowHeight_C0;
        var move = new Vector3(GameMath.Ps2Sub(p.X, pos.X), GameMath.Ps2Sub(GameMath.Ps2Add(p.Y, height), pos.Y), GameMath.Ps2Sub(p.Z, pos.Z)); // 2026-12-18
        var n = GameMath.Ps2Mul(move, GameMath.InverseLength(move)); // 2026-12-18
        if (!(c.ReturnCheck < GameMath.Ps2Dot(dir, n))) return 0f; // 2026-12-18
        var query = World.StartQuery(0x80, 1, 0x10, true, this); // 2026-12-07
        bool hit = LineOfSight_141320(pos, ref move, 0x80, query, 0x15B010); // 2026-12-07
        return !hit || ReferenceEquals(HitAgent(query), player) ? c.ReturnCheck + c.ReturnCheck : 0f; // 2026-12-07
    }

    // 2026-12-17
    private float BesidePlayer_125D38()
    {
        if (PlayedSlot() is not { } player) return 0f;
        var theirs = player.Place;
        theirs.SyncPosition();
        var p = theirs.Position;
        theirs.RotateAndTranslate_18AFA8();
        var pm = theirs.Matrix;
        var mine = Place;
        mine.SyncPosition();
        return FacingDot(p, mine.Position, pm.M11, pm.M12, pm.M13);
    }

    // 2026-12-17
    private static float FacingDot(Vector4 from, Vector4 to, float rx, float ry, float rz, float lift = 0.5f)
    {
        float dx = GameMath.Ps2Sub(to.X, from.X), dy = GameMath.Ps2Sub(lift == 0f ? to.Y : GameMath.Ps2Add(to.Y, lift), from.Y), dz = GameMath.Ps2Sub(to.Z, from.Z);
        float r = GameMath.InvLength_11C030(2.4999998e-09f, dx, dy, dz);
        dx = GameMath.Ps2Mul(dx, r);
        dy = GameMath.Ps2Mul(dy, r);
        dz = GameMath.Ps2Mul(dz, r);
        return GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(rx, dx), GameMath.Ps2Mul(ry, dy)), GameMath.Ps2Mul(rz, dz));
    }

    // Amedo
    private float PadInput_2B19D0(int pad, int input) => pad == 1 && World.Pad1 is { } p ? p.GetButtonPressure_2B19D0(input) : 0f;
}
