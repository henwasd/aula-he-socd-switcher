using System;
using System.Collections.Generic;

namespace AulaSocdSwitcher
{
    public class KeyCoord
    {
        public int Slot;
        public string Label;
        public float X;
        public float Y;
        public float W;
        public byte DefaultHidUsage;
        public float CenterX { get { return X + W * 0.5f; } }
        public float CenterY { get { return Y + 0.5f; } }
    }

    public class KeyboardLayout
    {
        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public KeyCoord[] Keys { get; private set; }
        public int[] SortedSlots { get; private set; }

        public KeyboardLayout(string id, string displayName, KeyCoord[] keys)
        {
            Id = id;
            DisplayName = displayName;
            Keys = keys;
            SortedSlots = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                SortedSlots[i] = keys[i].Slot;
            Array.Sort(SortedSlots);
        }

        public KeyCoord FindBySlot(int slot)
        {
            for (int i = 0; i < Keys.Length; i++)
                if (Keys[i].Slot == slot) return Keys[i];
            return null;
        }

        public static readonly KeyboardLayout Mini60HeMax = BuildMini60HeMax();

        private static KeyboardLayout BuildMini60HeMax()
        {
            var list = new List<KeyCoord>();
            AddRow(list, 0, new object[][]
            {
                new object[]{0, "Esc", 1f, (byte)0x29}, new object[]{17, "1", 1f, (byte)0x1E}, new object[]{18, "2", 1f, (byte)0x1F}, new object[]{19, "3", 1f, (byte)0x20},
                new object[]{20, "4", 1f, (byte)0x21}, new object[]{21, "5", 1f, (byte)0x22}, new object[]{22, "6", 1f, (byte)0x23}, new object[]{23, "7", 1f, (byte)0x24},
                new object[]{24, "8", 1f, (byte)0x25}, new object[]{25, "9", 1f, (byte)0x26}, new object[]{26, "0", 1f, (byte)0x27}, new object[]{27, "-", 1f, (byte)0x2D},
                new object[]{28, "=", 1f, (byte)0x2E}, new object[]{92, "Bksp", 2f, (byte)0x2A}
            });
            AddRow(list, 1, new object[][]
            {
                new object[]{32, "Tab", 1.5f, (byte)0x2B}, new object[]{33, "Q", 1f, (byte)0x14}, new object[]{34, "W", 1f, (byte)0x1A}, new object[]{35, "E", 1f, (byte)0x08},
                new object[]{36, "R", 1f, (byte)0x15}, new object[]{37, "T", 1f, (byte)0x17}, new object[]{38, "Y", 1f, (byte)0x1C}, new object[]{39, "U", 1f, (byte)0x18},
                new object[]{40, "I", 1f, (byte)0x0C}, new object[]{41, "O", 1f, (byte)0x12}, new object[]{42, "P", 1f, (byte)0x13}, new object[]{43, "[", 1f, (byte)0x2F},
                new object[]{44, "]", 1f, (byte)0x30}, new object[]{76, "\\", 1.5f, (byte)0x31}
            });
            AddRow(list, 2, new object[][]
            {
                new object[]{48, "Caps", 1.75f, (byte)0x39}, new object[]{49, "A", 1f, (byte)0x04}, new object[]{50, "S", 1f, (byte)0x16}, new object[]{51, "D", 1f, (byte)0x07},
                new object[]{52, "F", 1f, (byte)0x09}, new object[]{53, "G", 1f, (byte)0x0A}, new object[]{54, "H", 1f, (byte)0x0B}, new object[]{55, "J", 1f, (byte)0x0D},
                new object[]{56, "K", 1f, (byte)0x0E}, new object[]{57, "L", 1f, (byte)0x0F}, new object[]{58, ";", 1f, (byte)0x33}, new object[]{59, "'", 1f, (byte)0x34},
                new object[]{60, "Enter", 2.25f, (byte)0x28}
            });
            AddRow(list, 3, new object[][]
            {
                new object[]{64, "Shift", 2.25f, (byte)0xE1}, new object[]{65, "Z", 1f, (byte)0x1D}, new object[]{66, "X", 1f, (byte)0x1B}, new object[]{67, "C", 1f, (byte)0x06},
                new object[]{68, "V", 1f, (byte)0x19}, new object[]{69, "B", 1f, (byte)0x05}, new object[]{70, "N", 1f, (byte)0x11}, new object[]{71, "M", 1f, (byte)0x10},
                new object[]{72, ",", 1f, (byte)0x36}, new object[]{73, ".", 1f, (byte)0x37}, new object[]{74, "/", 1f, (byte)0x38}, new object[]{75, "Shift", 2.75f, (byte)0xE5}
            });
            AddRow(list, 4, new object[][]
            {
                new object[]{80, "Ctrl", 1.25f, (byte)0xE0}, new object[]{81, "Win", 1.25f, (byte)0xE3}, new object[]{82, "Alt", 1.25f, (byte)0xE2},
                new object[]{83, "Space", 6.25f, (byte)0x2C},
                new object[]{84, "Alt", 1.25f, (byte)0xE6}, new object[]{85, "Fn", 1.25f, (byte)0x00}, new object[]{86, "Menu", 1.25f, (byte)0x65}, new object[]{87, "Ctrl", 1.25f, (byte)0xE4}
            });
            return new KeyboardLayout("mini60_he_max", "AULA MINI60HE MAX (61 teclas)", list.ToArray());
        }

        private static void AddRow(List<KeyCoord> list, int row, object[][] defs)
        {
            float x = 0f;
            foreach (var d in defs)
            {
                float w = (float)d[2];
                list.Add(new KeyCoord
                {
                    Slot = (int)d[0],
                    Label = (string)d[1],
                    X = x,
                    Y = row,
                    W = w,
                    DefaultHidUsage = (byte)d[3]
                });
                x += w;
            }
        }
    }
}
