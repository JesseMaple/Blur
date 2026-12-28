using Blur.Helpers;

namespace Blur.Tests.Tests;

/// <summary>验证动态列数、行数和槽位坐标换算。</summary>
public static class SlotLayoutTests
{
    public static void Register(TestRegistry registry)
    {
        registry.Add("列数：正常宽度按最小单元向下取整", () =>
            Assert.Equal(12, SlotLayoutHelper.ComputeColumns(1204, 96, 3, 20)));

        registry.Add("列数：可用宽度不足时取下限", () =>
            Assert.Equal(3, SlotLayoutHelper.ComputeColumns(200, 96, 3, 20)));

        registry.Add("列数：宽屏时取上限", () =>
            Assert.Equal(20, SlotLayoutHelper.ComputeColumns(3000, 96, 3, 20)));

        registry.Add("列数：非法宽度、单元尺寸和边界仍返回安全值", () =>
        {
            Assert.Equal(3, SlotLayoutHelper.ComputeColumns(-10, 96, 3, 20));
            Assert.Equal(20, SlotLayoutHelper.ComputeColumns(200, 0, 3, 20));
            Assert.Equal(1, SlotLayoutHelper.ComputeColumns(100, 96, 0, -1));
            Assert.Equal(9, SlotLayoutHelper.ComputeColumns(600, 96, 9, 4));
            Assert.Equal(1, SlotLayoutHelper.ComputeColumns(0, -5, -3, -2));
        });

        registry.Add("行数：100 槽位在 12 列时为 9 行", () =>
        {
            Assert.Equal(9, SlotLayoutHelper.ComputeRows(100, 12));
            Assert.Equal(0, SlotLayoutHelper.ComputeRows(0, 4));
            Assert.Equal(25, SlotLayoutHelper.ComputeRows(100, 4));
            Assert.Equal(1, SlotLayoutHelper.ComputeRows(1, 0));
        });

        registry.Add("坐标：行列与槽位索引可以双向换算", () =>
        {
            Assert.Equal(1, SlotLayoutHelper.GetRow(15, 12));
            Assert.Equal(3, SlotLayoutHelper.GetColumn(15, 12));
            Assert.Equal(15, SlotLayoutHelper.ToSlotIndex(1, 3, 12));
            Assert.Equal(0, SlotLayoutHelper.GetRow(-1, 12));
            Assert.Equal(0, SlotLayoutHelper.GetColumn(-1, 0));
        });
    }
}
