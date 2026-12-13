namespace CrashEngine.Runtime.Audio;

// Amedo 2026-12-11
public sealed class SoundPool<T> where T : class, new()
{
    public const short SlotUsed = -1, FreeListEnd = -2;

    public short Capacity_00, Growth_02, Used_04, FreeHead_06;
    public short[] Links_08 = [];
    public T[] Items_0C = [];

    // Amedo 2026-12-11
    public SoundPool(int capacity)
    {
        Capacity_00 = (short)capacity;
        Growth_02 = (short)((capacity >> 2) + 10);
        Used_04 = 0;
        FreeHead_06 = 0;
        if ((Capacity_00 & 1) != 0) Capacity_00++;
        if ((Growth_02 & 1) != 0) Growth_02++;
        Links_08 = new short[Capacity_00];
        Items_0C = new T[Capacity_00];
        for (int i = 0; i < Capacity_00; i++) Items_0C[i] = new T();
        int index = 0;
        while (index < Capacity_00)
        {
            Links_08[index] = (short)(index + 1);
            index++;
        }
        Links_08[Capacity_00 - 1] = FreeListEnd;
    }

    // Amedo 2026-12-11
    private void Grow_1E45C0()
    {
        if ((Capacity_00 & 1) != 0) Capacity_00++;
        if ((Growth_02 & 1) != 0) Growth_02++;
        int count = Capacity_00 + Growth_02;
        var items = new T[count];
        for (int i = 0; i < count; i++) items[i] = new T();
        var links = new short[count];
        if (Capacity_00 != 0)
        {
            for (int i = 0; i < Capacity_00; i++)
                if (Links_08[i] == SlotUsed) items[i] = Items_0C[i];
            Array.Fill(links, SlotUsed, 0, Capacity_00);
        }
        int index = Capacity_00;
        int end = Capacity_00 + Growth_02;
        while (index < end)
        {
            links[index] = (short)(index + 1);
            index++;
        }
        short capacity = Capacity_00;
        Links_08 = links;
        links[index - 1] = FreeListEnd;
        Items_0C = items;
        Capacity_00 = (short)(capacity + Growth_02);
        FreeHead_06 = capacity;
    }

    // Amedo 2026-12-11
    public int Allocate_1E8468()
    {
        if (!(Used_04 < Capacity_00))
        {
            Grow_1E45C0();
            return Allocate_1E8468();
        }
        short index = FreeHead_06;
        FreeHead_06 = Links_08[index];
        Links_08[index] = SlotUsed;
        Used_04++;
        return index;
    }

    // Amedo 2026-12-11
    public void Free_1E8328(int index)
    {
        Links_08[index] = FreeHead_06;
        FreeHead_06 = (short)index;
        Used_04--;
    }

    // Amedo 2026-12-11
    public void Clear_1E84E0()
    {
        if (Capacity_00 <= 0 || Used_04 == 0) return;
        int index = 0;
        while (index < Capacity_00 - 1)
        {
            Links_08[index] = (short)(index + 1);
            index++;
        }
        Links_08[index] = FreeListEnd;
        FreeHead_06 = 0;
        Used_04 = 0;
    }

    // Amedo 2026-12-11
    public struct Iterator
    {
        public short Index_04, Position_06;
    }

    // Amedo 2026-12-11
    public void First_1E4FB0(ref Iterator it)
    {
        it.Index_04 = 0;
        it.Position_06 = 0;
        short index = 0;
        while (index < Capacity_00 - 1 && Links_08[index] != SlotUsed)
        {
            index++;
            it.Index_04 = index;
        }
    }

    // Amedo 2026-12-11
    public bool Done_1E85A8(in Iterator it) => it.Position_06 == Used_04;

    // Amedo 2026-12-11
    public T Current_1E5028(in Iterator it) => Items_0C[it.Index_04];

    // Amedo 2026-12-11
    public void Next_1E5048(ref Iterator it)
    {
        if (!(it.Position_06 < Used_04 - 1))
        {
            it.Position_06 = Used_04;
            return;
        }
        while (it.Position_06 < Used_04)
        {
            short position = it.Position_06;
            it.Index_04++;
            if (Links_08[it.Index_04] == SlotUsed)
            {
                it.Position_06 = (short)(position + 1);
                return;
            }
        }
    }
}
