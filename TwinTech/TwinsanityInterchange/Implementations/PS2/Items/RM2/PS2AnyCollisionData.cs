using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Twinsanity.TwinsanityInterchange.Common;
using Twinsanity.TwinsanityInterchange.Common.Collision;
using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.RM;

namespace Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2
{
    public class PS2AnyCollisionData : BaseTwinItem, ITwinCollision
    {
        public UInt32 UnkInt { get; set; }
        public List<TwinCollisionTrigger> Triggers { get; set; }
        public List<TwinGroupInformation> Groups { get; set; }
        public List<TwinCollisionTriangle> Triangles { get; set; }
        public List<Vector4> Vectors { get; set; }

        public PS2AnyCollisionData()
        {
            Triggers = new List<TwinCollisionTrigger>();
            Groups = new List<TwinGroupInformation>();
            Triangles = new List<TwinCollisionTriangle>();
            Vectors = new List<Vector4>();
        }

        public override Int32 GetLength()
        {
            return 20 + WrittenTriggers.Sum(t => t.GetLength()) + WrittenGroups.Sum(g => g.GetLength()) // Amedo 2026-12-20
                + Triangles.Sum(t => t.GetLength()) + Vectors.Sum(v => v.GetLength());
        }

        // Amedo 2026-12-20
        private List<TwinCollisionTrigger> WrittenTriggers => Triggers.Count != 0 ? Triggers
            : new List<TwinCollisionTrigger> { new TwinCollisionTrigger { MinTriggerIndex = -1, MaxTriggerIndex = -1 } };

        private List<TwinGroupInformation> WrittenGroups => Triggers.Count != 0 || Groups.Count != 0 ? Groups
            : new List<TwinGroupInformation> { new TwinGroupInformation() };

        public override void Read(BinaryReader reader, Int32 length)
        {
            UnkInt = reader.ReadUInt32();
            var trgAmt = reader.ReadUInt32();
            var grpAmt = reader.ReadUInt32();
            var triAmt = reader.ReadUInt32();
            var vecAmt = reader.ReadUInt32();
            Triggers.Clear();
            Groups.Clear();
            Triangles.Clear();
            Vectors.Clear();
            for (var i = 0; i < trgAmt; ++i)
            {
                var trg = new TwinCollisionTrigger();
                trg.Read(reader, trg.GetLength());
                Triggers.Add(trg);
            }
            for (var i = 0; i < grpAmt; ++i)
            {
                var grp = new TwinGroupInformation();
                grp.Read(reader, grp.GetLength());
                Groups.Add(grp);
            }
            for (var i = 0; i < triAmt; ++i)
            {
                var tri = new TwinCollisionTriangle();
                tri.Read(reader, tri.GetLength());
                Triangles.Add(tri);
            }
            for (var i = 0; i < vecAmt; ++i)
            {
                var vec = new Vector4();
                vec.Read(reader, Constants.SIZE_VECTOR4);
                Vectors.Add(vec);
            }
        }

        public override void Write(BinaryWriter writer)
        {
            var triggers = WrittenTriggers; // Amedo 2026-12-20
            var groups = WrittenGroups;
            writer.Write(UnkInt);
            writer.Write(triggers.Count);
            writer.Write(groups.Count);
            writer.Write(Triangles.Count);
            writer.Write(Vectors.Count);
            foreach (var t in triggers)
            {
                t.Write(writer);
            }
            foreach (var g in groups)
            {
                g.Write(writer);
            }
            foreach (var t in Triangles)
            {
                t.Write(writer);
            }
            foreach (var v in Vectors)
            {
                v.Write(writer);
            }
        }

        public override String GetName()
        {
            return $"Collision data {id:X}";
        }
    }
}
