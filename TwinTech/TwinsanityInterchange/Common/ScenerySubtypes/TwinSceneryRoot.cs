using System;
using System.Collections.Generic;
using System.IO;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SM;

namespace Twinsanity.TwinsanityInterchange.Common.ScenerySubtypes
{
    public class TwinSceneryRoot : TwinSceneryNode
    {
        public UInt32 UnkUInt;

        public override Int32 GetLength()
        {
            return base.GetLength() + 4;
        }

        public override void Read(BinaryReader reader, Int32 length)
        {
            UnkUInt = reader.ReadUInt32();
            base.Read(reader, length);
        }

        public override void Read(BinaryReader reader, Int32 length, IList<TwinSceneryBaseType> sceneries)
        {
            base.Read(reader, length, sceneries);
        }

        public override void Write(BinaryWriter writer)
        {
            writer.Write(UnkUInt);
            base.Write(writer);
        }

        public override ITwinScenery.SceneryType GetObjectIndex()
        {
            return ITwinScenery.SceneryType.Root;
        }

        // Amedo 2026-12-20
        public static TwinSceneryRoot CreateEmpty(Int32 lights, Single half)
        {
            var root = new TwinSceneryRoot { UnkUInt = 5 };
            for (var i = 0; i < root.SceneryTypes.Length; ++i) root.SceneryTypes[i] = ITwinScenery.SceneryType.None;
            root.UnkVec1 = new Vector4(0f, 0f, 0f, MathF.Sqrt(3f) * half);
            root.UnkVec2 = new Vector4(-half, -half, -half, 1f);
            root.UnkVec3 = new Vector4(half, half, half, 1f);
            root.UnkVec4 = new Vector4(half, half, half, 1f);
            for (var i = 0; i < lights && i < root.LightsEnabler.Length; ++i) root.LightsEnabler[i] = true;
            return root;
        }
    }
}
