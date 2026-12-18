#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace Client.Data.BMD
{
    /// <summary>One slot of the master skill tree of one class, as the game data lists it.</summary>
    /// <param name="Slot">1..108: three trees of 9 rows by 4 columns, counted row by row.</param>
    /// <param name="ClassFlags">One bit per class.</param>
    /// <param name="Tree">0..2, left to right.</param>
    /// <param name="MaxLevel">Highest level of the skill.</param>
    /// <param name="Arrow">Frame of the slot symbol: the line from this slot to the one that needs it (0 = none).</param>
    /// <param name="Required1">Skill that must be learned first, 0 when there is none.</param>
    /// <param name="Required2">Second skill that must be learned first, 0 when there is none.</param>
    /// <param name="Skill">Skill number.</param>
    public readonly record struct MasterSkillTreeSlot(
        int Slot, ushort ClassFlags, byte Tree, byte MaxLevel, byte Arrow, ushort Required1, ushort Required2, ushort Skill);

    /// <summary>
    /// Reads <c>Data/Local/masterskilltreedata.bmd</c>: where every master skill of every class sits in the
    /// tree window. Records of 24 bytes, the whole file XOR-ed with the usual three byte key, 4 bytes at the end.
    /// </summary>
    public static class MasterSkillTreeFile
    {
        public const string FileName = "masterskilltreedata.bmd";
        public const int SlotsPerTree = 36;
        public const int Columns = 4;
        public const int SlotCount = 108;

        private const int RecordSize = 24;
        private static readonly byte[] Key = { 0xFC, 0xCF, 0xAB };

        public static List<MasterSkillTreeSlot> Read(string path) => Parse(File.ReadAllBytes(path));

        public static List<MasterSkillTreeSlot> Parse(byte[] data)
        {
            var slots = new List<MasterSkillTreeSlot>();
            var record = new byte[RecordSize];
            for (int offset = 0; offset + RecordSize <= data.Length; offset += RecordSize)
            {
                for (int i = 0; i < RecordSize; i++)
                    record[i] = (byte)(data[offset + i] ^ Key[(offset + i) % Key.Length]);

                ReadOnlySpan<byte> span = record;
                int slot = BinaryPrimitives.ReadUInt16LittleEndian(span);
                ushort classFlags = BinaryPrimitives.ReadUInt16LittleEndian(span[2..]);
                uint skill = BinaryPrimitives.ReadUInt32LittleEndian(span[16..]);
                if (slot < 1 || slot > SlotCount || skill == 0 || skill > ushort.MaxValue)
                    continue;

                slots.Add(new MasterSkillTreeSlot(
                    slot,
                    classFlags,
                    span[4],
                    span[6],
                    span[7],
                    (ushort)BinaryPrimitives.ReadUInt32LittleEndian(span[8..]),
                    (ushort)BinaryPrimitives.ReadUInt32LittleEndian(span[12..]),
                    (ushort)skill));
            }

            return slots;
        }
    }
}
