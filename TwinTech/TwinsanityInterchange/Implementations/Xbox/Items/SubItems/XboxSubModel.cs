using System;
using System.Collections.Generic;
using System.IO;
using Twinsanity.TwinsanityInterchange.Common;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SubItems;

namespace Twinsanity.TwinsanityInterchange.Implementations.Xbox.Items.SubItems
{
    public class XboxSubModel : ITwinSubModel
    {
        List<UInt32> groupList = new();

        public List<Vector4> Vertexes { get; set; }
        public List<Vector4> UVW { get; set; }
        public List<Vector4> Colors { get; set; }
        public List<Vector4> EmitColor { get; set; }
        public List<Vector4> Normals { get; set; }
        public List<Boolean> Connection { get; set; }
        public List<Int32> GroupSizes { get; set; }

        public void CalculateData()
        {
            // Data needs no decompression as it is already presented decompressed on read
            // TODO: Figure out the indexing
        }

        public UInt32 GetMinSkinCoord()
        {
            return 0;
        }

        public Int32 GetLength()
        {
            return 16 + groupList.Count * 4 + Vertexes.Count * 0x1C;
        }

        public void Read(BinaryReader reader, Int32 length)
        {
            var vertexAmount = reader.ReadInt32();
            reader.ReadUInt32(); // Vertex amount * 0x1C
            var groupAmount = reader.ReadUInt32();
            GroupSizes = new();
            for (Int32 i = 0; i < groupAmount; i++)
            {
                groupList.Add(reader.ReadUInt32());
                GroupSizes.Add((Int32)groupList[^1]);
            }

            Vertexes = new();
            UVW = new();
            Colors = new();
            EmitColor = new();
            Normals = new();
            Connection = new();
            for (Int32 i = 0; i < vertexAmount; i++)
            {
                Vertexes.Add(new Vector4
                {
                    X = reader.ReadSingle(),
                    Y = reader.ReadSingle(),
                    Z = reader.ReadSingle(),
                    W = 1.0f
                });
                Normals.Add(UnpackNormal(reader.ReadUInt32()));
                var color = new Color();
                color.Read(reader, 4);
                Colors.Add(Vector4.FromColor(color));
                EmitColor.Add(new Vector4());
                UVW.Add(new Vector4
                {
                    X = reader.ReadSingle(),
                    Y = reader.ReadSingle(),
                    Z = 0f,
                    W = 1.0f
                });
            }
            Connection = GetConnections(GroupSizes, Vertexes);
            reader.ReadUInt32(); // Zero
        }

        /// <summary>
        /// Normals are packed as signed 11, 11 and 10 bit fractions
        /// </summary>
        public static Vector4 UnpackNormal(UInt32 packed)
        {
            return new Vector4
            {
                X = ToSigned(packed & 0x7FF, 11) / 1023f,
                Y = ToSigned(packed >> 11 & 0x7FF, 11) / 1023f,
                Z = ToSigned(packed >> 22 & 0x3FF, 10) / 511f,
                W = 1.0f
            };
        }

        private static Int32 ToSigned(UInt32 value, Int32 bits)
        {
            return value >= 1U << (bits - 1) ? (Int32)value - (1 << bits) : (Int32)value;
        }

        /// <summary>
        /// Whether every strip vertex ends a triangle, which every one but the strip's first two does. Strips are joined with
        /// repeated vertexes, the triangles they end have no area
        /// </summary>
        public static List<Boolean> GetConnections(List<Int32> groupSizes, List<Vector4> positions)
        {
            var connections = new List<Boolean>(positions.Count);
            var start = 0;
            foreach (var size in groupSizes)
            {
                for (var i = 0; i < size; i++)
                {
                    var position = start + i;
                    connections.Add(i >= 2 && position < positions.Count && !IsSame(positions[position], positions[position - 1]) &&
                                    !IsSame(positions[position], positions[position - 2]) && !IsSame(positions[position - 1], positions[position - 2]));
                }

                start += size;
            }

            return connections;
        }

        private static Boolean IsSame(Vector4 first, Vector4 second)
        {
            return first.X == second.X && first.Y == second.Y && first.Z == second.Z;
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write(Vertexes.Count);
            writer.Write(Vertexes.Count * 0x1C);
            writer.Write(groupList.Count);
            for (Int32 i = 0; i < groupList.Count; i++)
            {
                writer.Write(groupList[i]);
            }
            for (Int32 i = 0; i < Vertexes.Count; i++)
            {
                writer.Write(Vertexes[i].X);
                writer.Write(Vertexes[i].Y);
                writer.Write(Vertexes[i].Z);
                var nx = FloatToPackedInt(Normals[i].X, 1023, 1024);
                var ny = FloatToPackedInt(Normals[i].Y, 1023, 1024);
                var nz = FloatToPackedInt(Normals[i].Z, 511, 512);
                var packedNormal = (UInt32)(((UInt32)nz & 0x3FF << 22) | ((UInt32)ny & 0x7FF << 11) | ((UInt32)nx & 0x7FF));
                writer.Write(packedNormal);
                Colors[i].Write(writer);
                writer.Write(UVW[i].X);
                writer.Write(UVW[i].Y);
            }
            writer.Write(0U);
        }

        private Int32 FloatToPackedInt(Single value, Int32 posFactor, Int32 negFactor)
        {
            if (value >= 0)
            {
                return (Int32)(value * posFactor);
            }

            return (Int32)(value * negFactor);
        }

        public void Compile()
        {
            return;
        }
    }
}
