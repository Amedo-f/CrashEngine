using System;
using System.Collections.Generic;
using System.IO;
using Twinsanity.TwinsanityInterchange.Common;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SubItems;

namespace Twinsanity.TwinsanityInterchange.Implementations.Xbox.Items.SubItems
{
    public class XboxSubSkin : ITwinSubSkin
    {
        List<UInt32> groupList = new();
        List<List<UInt32>> groupJoints = new();
        XboxSkinVertexes skinVertexes = new();

        public UInt32 Material { get; set; }
        public List<Vector4> Vertexes { get; set; }
        public List<Vector4> UVW { get; set; }
        public List<Vector4> Colors { get; set; }
        public List<VertexJointInfo> SkinJoints { get; set; }
        public List<Int32> GroupSizes { get; set; }
        public List<Vector4> Normals { get; set; }

        public void CalculateData()
        {
            // Data needs no decompression as it is already presented decompressed on read
        }

        public void Compile()
        {
            return;
        }

        public Int32 GetLength()
        {
            var length = 20;
            length += groupList.Count * 8;
            for (Int32 i = 0; i < groupList.Count; i++)
            {
                length += groupJoints[i].Count * 4;
            }
            length += Vertexes.Count * 0x30;

            return length;
        }

        public UInt32 GetMinSkinCoord()
        {
            return 0;
        }

        public void Read(BinaryReader reader, Int32 length)
        {
            Material = reader.ReadUInt32();
            reader.ReadUInt32(); // Vertex amount * 0x30
            var vertexAmount = reader.ReadInt32();
            reader.ReadUInt32(); // Total amount of group joints
            var groupAmount = reader.ReadUInt32();

            GroupSizes = new();
            for (Int32 i = 0; i < groupAmount; i++)
            {
                groupList.Add(reader.ReadUInt32());
                GroupSizes.Add((Int32)groupList[^1]);
            }
            var jointAmountList = new List<UInt32>((Int32)groupAmount);
            for (Int32 i = 0; i < groupAmount; i++)
            {
                jointAmountList.Add(reader.ReadUInt32());
            }
            for (Int32 i = 0; i < groupAmount; i++)
            {
                var groupJointsList = new List<UInt32>();
                for (Int32 j = 0; j < jointAmountList[i]; j++)
                {
                    groupJointsList.Add(reader.ReadUInt32());
                }
                groupJoints.Add(groupJointsList);
            }

            skinVertexes = new();
            skinVertexes.Read(reader, vertexAmount, GroupSizes, groupJoints);
            Vertexes = skinVertexes.Vertexes;
            Colors = skinVertexes.Colors;
            UVW = skinVertexes.UVW;
            SkinJoints = skinVertexes.SkinJoints;
            Normals = skinVertexes.Normals;
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write(Material);
            writer.Write(Vertexes.Count * 0x30);
            writer.Write(Vertexes.Count);

            var groupJointCount = 0;
            for (Int32 i = 0; i < groupJoints.Count; i++)
            {
                groupJointCount += groupJoints[i].Count;
            }
            writer.Write(groupJointCount);

            writer.Write(groupList.Count);
            foreach (var group in groupList)
            {
                writer.Write(group);
            }
            for (Int32 i = 0; i < groupList.Count; i++)
            {
                writer.Write(groupJoints[i].Count);
            }
            for (Int32 i = 0; i < groupList.Count; i++)
            {
                for (Int32 j = 0; j < groupJoints[i].Count; j++)
                {
                    writer.Write(groupJoints[i][j]);
                }
            }

            for (Int32 i = 0; i < Vertexes.Count; i++)
            {
                skinVertexes.WriteVertex(writer, i, Vertexes[i], Colors[i], UVW[i]);
            }
        }
    }
}
