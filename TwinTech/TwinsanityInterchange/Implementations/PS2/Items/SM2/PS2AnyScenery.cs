using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Twinsanity.TwinsanityInterchange.Common.Lights;
using Twinsanity.TwinsanityInterchange.Common.ScenerySubtypes;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SM;

namespace Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.SM2
{
    public class PS2AnyScenery : BaseTwinItem, ITwinScenery
    {
        public Boolean HasLighting { get; set; }
        public String Name { get; set; }
        public UInt32 FogColor { get; set; }
        public Byte UnkByte { get; set; }
        public UInt32 SkydomeID { get; set; }
        public List<AmbientLight> AmbientLights { get; set; }
        public List<DirectionalLight> DirectionalLights { get; set; }
        public List<PointLight> PointLights { get; set; }
        public List<NegativeLight> NegativeLights { get; set; }
        public List<TwinSceneryBaseType> Sceneries { get; set; }
        private Byte[]? _lightTable; // Amedo
        private (Int32 A, Int32 D, Int32 P, Int32 N) _lightTableCounts; // Amedo

        // Amedo
        public Boolean LightTableKept => _lightTable is not null && _lightTableCounts == (AmbientLights.Count, DirectionalLights.Count, PointLights.Count, NegativeLights.Count);

        // Amedo
        public (Int32 Type, Int32 Index) LightAt(Int32 bit)
        {
            if (LightTableKept) return (BitConverter.ToInt32(_lightTable!, bit * 8 + 4), BitConverter.ToInt32(_lightTable!, bit * 8));
            if (bit < AmbientLights.Count) return (0, bit);
            bit -= AmbientLights.Count;
            if (bit < DirectionalLights.Count) return (1, bit);
            bit -= DirectionalLights.Count;
            if (bit < PointLights.Count) return (2, bit);
            bit -= PointLights.Count;
            return bit < NegativeLights.Count ? (3, bit) : (-1, -1);
        }

        public PS2AnyScenery()
        {
            AmbientLights = new List<AmbientLight>();
            DirectionalLights = new List<DirectionalLight>();
            PointLights = new List<PointLight>();
            NegativeLights = new List<NegativeLight>();
            Sceneries = new List<TwinSceneryBaseType>();
        }

        public override Int32 GetLength()
        {
            return 4 + 4 + Name.Length + 4 + 4 + 1 +
                (SkydomeID != 0 ? 4 : 0) +
                0x400 + 4 * 5 + (HasLighting ? AmbientLights.Sum(a => a.GetLength()) +
                    DirectionalLights.Sum(d => d.GetLength()) + PointLights.Sum(p => p.GetLength()) +
                    NegativeLights.Sum(n => n.GetLength()) : 0) +
                WrittenSceneries.Sum(s => s.GetLength()); // Amedo 2026-12-20
        }

        public override void Read(BinaryReader reader, Int32 length)
        {
            var flags = reader.ReadUInt32();
            {
                HasLighting = (flags & 0x20000) != 0;
            }
            var NameLen = reader.ReadInt32();
            Name = new String(reader.ReadChars(NameLen));
            FogColor = reader.ReadUInt32();
            var sceneryType = reader.ReadInt32();
            UnkByte = reader.ReadByte();
            if ((flags & 0x10000) != 0)
            {
                SkydomeID = reader.ReadUInt32();
            }
            if (HasLighting)
            {
                _lightTable = reader.ReadBytes(0x400); // Amedo
                reader.ReadInt32(); // Total lights amount
                var ambientLights = reader.ReadInt32();
                var dirLights = reader.ReadInt32();
                var pointLights = reader.ReadInt32();
                var negativeLights = reader.ReadInt32();
                _lightTableCounts = (ambientLights, dirLights, pointLights, negativeLights); // Amedo
                // GetLength methods can be used here since all these classes have static length
                for (var i = 0; i < ambientLights; ++i)
                {
                    var ambient = new AmbientLight();
                    ambient.Read(reader, ambient.GetLength());
                    AmbientLights.Add(ambient);
                }
                for (var i = 0; i < dirLights; ++i)
                {
                    var directional = new DirectionalLight();
                    directional.Read(reader, directional.GetLength());
                    DirectionalLights.Add(directional);
                }
                for (var i = 0; i < pointLights; ++i)
                {
                    var point = new PointLight();
                    point.Read(reader, point.GetLength());
                    PointLights.Add(point);
                }
                for (var i = 0; i < negativeLights; ++i)
                {
                    var negative = new NegativeLight();
                    negative.Read(reader, negative.GetLength());
                    NegativeLights.Add(negative);
                }
            }
            if (sceneryType == 0x160A)
            {
                var root = new TwinSceneryRoot();
                Sceneries.Add(root);
                root.Read(reader, length, Sceneries);
            }
        }

        public override void Write(BinaryWriter writer)
        {
            UInt32 newFlags = 0x20000; // Amedo 2026-12-20
            if (SkydomeID != 0)
            {
                newFlags |= 0x10000;
            }
            writer.Write(newFlags);
            writer.Write(Name.Length);
            writer.Write(Name.ToCharArray());
            writer.Write(FogColor);
            writer.Write(0x160A); // Amedo 2026-12-20
            writer.Write(UnkByte);
            if ((newFlags & 0x10000) != 0)
            {
                writer.Write(SkydomeID);
            }
            if (!HasLighting) // Amedo 2026-12-20
            {
                writer.Write(ITwinScenery.GetReservedBlob(), 0, 0x400);
                for (var i = 0; i < 5; ++i) writer.Write(0);
            }
            else
            {
                if (LightTableKept) writer.Write(_lightTable!); // Amedo
                else
                {
                for (var i = 0; i < AmbientLights.Count; ++i)
                {
                    writer.Write(i);
                    writer.Write((Int32)LightIdentifier.Ambient);
                }
                for (var i = 0; i < DirectionalLights.Count; ++i)
                {
                    writer.Write(i);
                    writer.Write((Int32)LightIdentifier.Directional);
                }
                for (var i = 0; i < PointLights.Count; i++)
                {
                    writer.Write(i);
                    writer.Write((Int32)LightIdentifier.Point);
                }
                for (var i = 0; i < NegativeLights.Count; ++i)
                {
                    writer.Write(i);
                    writer.Write((Int32)LightIdentifier.Negative);
                }
                writer.Write(ITwinScenery.GetReservedBlob(), 0, 0x400 - (8 * (AmbientLights.Count + DirectionalLights.Count + PointLights.Count + NegativeLights.Count)));
                }
                var totalLightCount = AmbientLights.Count + DirectionalLights.Count + PointLights.Count + NegativeLights.Count;
                writer.Write(totalLightCount);
                writer.Write(AmbientLights.Count);
                writer.Write(DirectionalLights.Count);
                writer.Write(PointLights.Count);
                writer.Write(NegativeLights.Count);
                foreach (var l in AmbientLights)
                {
                    l.Write(writer);
                }
                foreach (var l in DirectionalLights)
                {
                    l.Write(writer);
                }
                foreach (var l in PointLights)
                {
                    l.Write(writer);
                }
                foreach (var l in NegativeLights)
                {
                    l.Write(writer);
                }
            }
            foreach (var s in WrittenSceneries) // Amedo 2026-12-20
            {
                s.Write(writer);
            }
        }

        // Amedo 2026-12-20
        public const Single EmptyRootHalf = 1024f;

        private IEnumerable<TwinSceneryBaseType> WrittenSceneries => Sceneries.Count != 0 ? Sceneries
            : new[] { TwinSceneryRoot.CreateEmpty(HasLighting ? AmbientLights.Count + DirectionalLights.Count + PointLights.Count + NegativeLights.Count : 0, EmptyRootHalf) };

        public override String GetName()
        {
            return $"Scenery {id:X}";
        }

        private enum LightIdentifier
        {
            Ambient,
            Directional,
            Point,
            Negative
        }
    }
}
