using System;
using System.Collections.Generic;
using System.IO;
using Twinsanity.TwinsanityInterchange.Common;

namespace Twinsanity.TwinsanityInterchange.Implementations.Xbox.Items.SubItems
{
    /// <remarks>
    /// Every strip has a palette of joints. A vertex refers to up to 3 of them by the vertex shader register of their matrix, the
    /// palette's matrices start at register 16 and take 4 registers each
    /// </remarks>
    public class XboxSkinVertexes
    {
        private const Int32 FirstJointRegister = 16;
        private const Int32 RegistersPerJoint = 4;
        private const UInt16 NoJoint = 0xFFFF;

        private readonly List<Single[]> weights = new();
        private readonly List<UInt16[]> registers = new();
        private readonly List<UInt16> flags = new();
        private readonly List<UInt32> packedNormals = new();

        public List<Vector4> Vertexes { get; } = new();
        public List<VertexJointInfo> SkinJoints { get; } = new();
        public List<Vector4> Normals { get; } = new();
        public List<Vector4> Colors { get; } = new();
        public List<Vector4> UVW { get; } = new();

        public void Read(BinaryReader reader, Int32 vertexAmount, List<Int32> groupSizes, List<List<UInt32>> palettes)
        {
            var group = 0;
            var inGroup = 0;
            for (var i = 0; i < vertexAmount; i++)
            {
                while (group < groupSizes.Count - 1 && inGroup >= groupSizes[group])
                {
                    group++;
                    inGroup = 0;
                }

                var palette = group < palettes.Count ? palettes[group] : new List<UInt32>();
                Vertexes.Add(new Vector4
                {
                    X = reader.ReadSingle(),
                    Y = reader.ReadSingle(),
                    Z = reader.ReadSingle(),
                    W = 1.0f
                });
                var vertexWeights = new[] { reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle() };
                var vertexRegisters = new[] { reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadUInt16() };
                weights.Add(vertexWeights);
                registers.Add(vertexRegisters);
                flags.Add(reader.ReadUInt16());
                // Slots the vertex doesn't use refer to joint 0 with no weight like the PS2 version's, the leftovers are written back
                var amount = CountJoints(vertexRegisters, vertexWeights, palette);
                SkinJoints.Add(new VertexJointInfo
                {
                    Weight1 = vertexWeights[0],
                    Weight2 = amount > 1 ? vertexWeights[1] : 0,
                    Weight3 = amount > 2 ? vertexWeights[2] : 0,
                    JointIndex1 = ToJoint(vertexRegisters[0], palette),
                    JointIndex2 = amount > 1 ? ToJoint(vertexRegisters[1], palette) : 0,
                    JointIndex3 = amount > 2 ? ToJoint(vertexRegisters[2], palette) : 0
                });
                packedNormals.Add(reader.ReadUInt32());
                Normals.Add(XboxSubModel.UnpackNormal(packedNormals[^1]));
                Colors.Add(Vector4.FromColor(new Color
                {
                    R = reader.ReadByte(),
                    G = reader.ReadByte(),
                    B = reader.ReadByte(),
                    A = reader.ReadByte()
                }));
                UVW.Add(new Vector4
                {
                    X = reader.ReadSingle(),
                    Y = reader.ReadSingle(),
                    Z = 0.0f,
                    W = 1.0f,
                });
                inGroup++;
            }

            var connections = XboxSubModel.GetConnections(groupSizes, Vertexes);
            for (var i = 0; i < SkinJoints.Count; i++)
            {
                var joint = SkinJoints[i];
                joint.Connection = i < connections.Count && connections[i];
                SkinJoints[i] = joint;
            }
        }

        public void WriteVertex(BinaryWriter writer, Int32 index, Vector4 position, Vector4 color, Vector4 uv)
        {
            writer.Write(position.X);
            writer.Write(position.Y);
            writer.Write(position.Z);
            writer.Write(weights[index][0]);
            writer.Write(weights[index][1]);
            writer.Write(weights[index][2]);
            writer.Write(registers[index][0]);
            writer.Write(registers[index][1]);
            writer.Write(registers[index][2]);
            writer.Write(flags[index]);
            writer.Write(packedNormals[index]);
            color.GetColor().Write(writer);
            writer.Write(uv.X);
            writer.Write(uv.Y);
        }

        // The game leaves leftovers in the slots it doesn't use, registers past the palette and weights close to 0
        private static Int32 CountJoints(UInt16[] vertexRegisters, Single[] vertexWeights, List<UInt32> palette)
        {
            var amount = 1;
            while (amount < 3 && IsInPalette(vertexRegisters[amount], palette) && vertexWeights[amount] > 1e-4f)
            {
                amount++;
            }

            return amount;
        }

        private static Boolean IsInPalette(UInt16 register, List<UInt32> palette)
        {
            var slot = (register - FirstJointRegister) / RegistersPerJoint;
            return register != NoJoint && register >= FirstJointRegister && slot < palette.Count;
        }

        private static Int32 ToJoint(UInt16 register, List<UInt32> palette)
        {
            var slot = (register - FirstJointRegister) / RegistersPerJoint;
            return register == NoJoint || slot < 0 || slot >= palette.Count ? 0 : (Int32)palette[slot];
        }
    }
}
