namespace Blur.Helpers;

/// <summary>根据可用宽度动态计算槽位网格的列数与行列换算。</summary>
public static class SlotLayoutHelper
{
    /// <summary>
    /// 计算列数：列数 = clamp(floor(可用宽度 / 单元最小宽度), 下限, 上限)。
    /// 对非法边界做归一化，保证结果始终至少为 1。
    /// </summary>
    public static int ComputeColumns(int windowWidth, int minCellSize, int min, int max)
    {
        int safeMin = Math.Max(1, min);
        int safeMax = Math.Max(safeMin, max);
        int safeCell = Math.Max(1, minCellSize);
        int available = Math.Max(0, windowWidth);
        long columns = available / safeCell;
        if (columns < safeMin)
        {
            return safeMin;
        }

        return columns > safeMax ? safeMax : (int)columns;
    }

    /// <summary>计算指定槽位数与列数时需要的行数。</summary>
    public static int ComputeRows(int slotCount, int columns)
    {
        int safeColumns = Math.Max(1, columns);
        int safeSlots = Math.Max(0, slotCount);
        return (safeSlots + safeColumns - 1) / safeColumns;
    }

    /// <summary>返回槽位的零基行号。</summary>
    public static int GetRow(int slotIndex, int columns)
    {
        int safeColumns = Math.Max(1, columns);
        return Math.Max(0, slotIndex) / safeColumns;
    }

    /// <summary>返回槽位的零基列号。</summary>
    public static int GetColumn(int slotIndex, int columns)
    {
        int safeColumns = Math.Max(1, columns);
        return Math.Max(0, slotIndex) % safeColumns;
    }

    /// <summary>把行号和列号还原为零基槽位索引。</summary>
    public static int ToSlotIndex(int row, int column, int columns)
    {
        int safeColumns = Math.Max(1, columns);
        return Math.Max(0, row) * safeColumns + Math.Max(0, column);
    }
}
