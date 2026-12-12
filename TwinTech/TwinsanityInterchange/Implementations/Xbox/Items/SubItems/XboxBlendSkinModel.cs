using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Twinsanity.TwinsanityInterchange.Common;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.SubItems;

namespace Twinsanity.TwinsanityInterchange.Implementations.Xbox.Items.SubItems
{
    public class XboxBlendSkinModel : ITwinBlendSkinModel
    {
        List<UInt32> groupList = new();
        List<List<UInt32>> groupJoints = new();
        XboxSkinVertexes skinVertexes = new();
        Int32 blendsAmount;

        public UInt32 CompileScale { get; set; }
        public Int32 VertexesAmount { get; set; }
        public Vector3 BlendShape { get; set; }
        public List<ITwinBlendSkinFace> Faces { get; set; }
        public List<Vector4> Vertexes { get; set; }
        public List<Vector4> UVW { get; set; }
        public List<Vector4> Colors { get; set; }
        public List<VertexJointInfo> SkinJoints { get; set; }
        public List<Int32> GroupSizes { get; set; }
        public List<Vector4> Normals { get; set; }

        public XboxBlendSkinModel(Int32 blendsAmount)
        {
            this.blendsAmount = blendsAmount;
        }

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
            var length = 16;
            length += groupList.Count * 8;
            for (Int32 i = 0; i < groupList.Count; i++)
            {
                length += groupJoints[i].Count * 4;
            }
            length += VertexesAmount * 0x30;
            length += Faces.Sum(f => f.GetLength());

            return length;
        }

        public void Read(BinaryReader reader, Int32 length)
        {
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

            Faces = new();
            for (Int32 i = 0; i < blendsAmount; i++)
            {
                var face = new XboxBlendSkinFace((UInt32)vertexAmount);
                face.Read(reader, length);
                Faces.Add(face);
            }
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write(Vertexes.Count * 0x30);
            writer.Write(VertexesAmount);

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

            for (Int32 i = 0; i < VertexesAmount; i++)
            {
                skinVertexes.WriteVertex(writer, i, Vertexes[i], Colors[i], UVW[i]);
            }

            foreach (var face in Faces)
            {
                face.Write(writer);
            }
        }
    }
}
