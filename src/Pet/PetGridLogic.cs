using System;
using System.Collections.Generic;
using System.Drawing;

namespace WuwatappoNative.Pet;

/// <summary>
/// 桌宠网格对齐的纯几何逻辑。网格从工作区角落开始，按统一占位框 + 间距分格；
/// 主角色不参与计算。
/// </summary>
internal static class PetGridLogic
{
    const double OccupiedTolerance = 0.30;

    /// <summary>网格单元比占位框略大，避免相邻格子的桌宠互相压住。</summary>
    public static Size CellSize(Size visibleSize, int gap)
    {
        int extra = Math.Max(0, gap);
        return new Size(
            Math.Max(1, visibleSize.Width + extra),
            Math.Max(1, visibleSize.Height + extra));
    }

    /// <summary>指定列在屏幕上的左边界；alignRight 时从工作区右侧向左数。</summary>
    public static int ColumnLeft(Rectangle workingArea, int visibleWidth, int stepX, int col, bool alignRight)
    {
        int step = Math.Max(1, stepX);
        int maxCol = Math.Max(0, (workingArea.Width - visibleWidth) / step);
        int clamped = Math.Clamp(col, 0, maxCol);
        return alignRight
            ? workingArea.Right - visibleWidth - clamped * step
            : workingArea.Left + clamped * step;
    }

    /// <summary>
    /// 当前可见矩形落在第几列（0 = 对齐点最外侧的一列）。自动补位按这个距离排序，
    /// 保证同一排的桌宠只向对齐点方向收拢，不会互相换位。
    /// </summary>
    public static int ColumnIndex(Rectangle visible, Rectangle workingArea, int stepX, bool alignRight)
    {
        int step = Math.Max(1, stepX);
        int maxCol = Math.Max(0, (workingArea.Width - visible.Width) / step);
        int col = alignRight
            ? (int)Math.Round((workingArea.Right - visible.Right) / (double)step)
            : (int)Math.Round((visible.Left - workingArea.Left) / (double)step);
        return Math.Clamp(col, 0, maxCol);
    }

    /// <summary>
    /// 把桌宠可见矩形吸附到离它最近的空闲网格单元；传入 obstacles 时会跳过被
    /// 其他桌宠/主角明显占用的格子。返回窗口左上角坐标（需要减去 headroom）。
    /// </summary>
    public static Point SnapVisibleRect(
        Rectangle visible,
        Rectangle workingArea,
        Size cellSize,
        int headroom,
        IReadOnlyList<Rectangle> obstacles = null,
        bool alignRight = false)
    {
        int stepX = Math.Max(1, cellSize.Width);
        int stepY = Math.Max(1, cellSize.Height);
        int maxCol = Math.Max(0, (workingArea.Width - visible.Width) / stepX);
        int maxRow = Math.Max(0, (workingArea.Height - visible.Height) / stepY);
        int preferredCol = ColumnIndex(visible, workingArea, stepX, alignRight);
        int preferredRow = Math.Clamp(
            (int)Math.Round((visible.Top - workingArea.Top) / (double)stepY),
            0, maxRow);

        int CellLeft(int col) => ColumnLeft(workingArea, visible.Width, stepX, col, alignRight);

        Point WindowPoint(int col, int row) => new(
            CellLeft(col),
            workingArea.Top + row * stepY - Math.Max(0, headroom));

        if (obstacles == null || obstacles.Count == 0)
            return WindowPoint(preferredCol, preferredRow);

        var fallback = WindowPoint(preferredCol, preferredRow);
        long bestDistance = long.MaxValue;
        for (int row = 0; row <= maxRow; row++)
        {
            for (int col = 0; col <= maxCol; col++)
            {
                long dx = col - preferredCol;
                long dy = row - preferredRow;
                long distance = dx * dx + dy * dy;
                if (distance >= bestDistance) continue;

                var candidate = new Rectangle(
                    CellLeft(col),
                    workingArea.Top + row * stepY,
                    visible.Width,
                    visible.Height);
                if (HasSignificantOverlap(candidate, obstacles)) continue;
                bestDistance = distance;
                fallback = WindowPoint(col, row);
            }
        }
        return fallback;
    }

    /// <summary>
    /// Windows 桌面自动排列：从对齐点开始逐列向下填满，再换下一列。
    /// 桌宠按当前位置排序（列优先、列内从上到下），拖动落点会决定它在新队列里的位置，
    /// 不会留下空列或空位。返回每个输入下标对应的新可见矩形左上角；blockers 占用的格子会跳过。
    /// </summary>
    public static List<(int Index, Point VisibleTopLeft)> PackColumns(
        IReadOnlyList<Rectangle> boxes,
        Rectangle workingArea,
        Size cellSize,
        bool alignRight,
        IReadOnlyList<Rectangle> blockers = null)
    {
        var result = new List<(int, Point)>();
        if (boxes == null || boxes.Count == 0) return result;
        int stepX = Math.Max(1, cellSize.Width);
        int stepY = Math.Max(1, cellSize.Height);
        int side = Math.Max(1, boxes[0].Width);
        int maxCol = Math.Max(0, (workingArea.Width - side) / stepX);
        int maxVisibleRow = Math.Max(0, (workingArea.Height - side) / stepY);

        int RowOf(Rectangle box) => Math.Max(0, Math.Min(
            (int)Math.Round((box.Top - workingArea.Top) / (double)stepY), maxVisibleRow));
        int ColOf(Rectangle box) => Math.Clamp(
            ColumnIndex(box, workingArea, stepX, alignRight), 0, maxCol);

        var order = new List<int>(boxes.Count);
        for (int i = 0; i < boxes.Count; i++) order.Add(i);
        order.Sort((a, b) =>
        {
            int col = ColOf(boxes[a]).CompareTo(ColOf(boxes[b]));
            if (col != 0) return col;
            int row = RowOf(boxes[a]).CompareTo(RowOf(boxes[b]));
            return row != 0 ? row : a.CompareTo(b);
        });

        int next = 0;
        for (int col = 0; col <= maxCol && next < order.Count; col++)
        {
            int left = ColumnLeft(workingArea, side, stepX, col, alignRight);
            for (int row = 0; row <= maxVisibleRow && next < order.Count; row++)
            {
                int top = workingArea.Top + row * stepY;
                var slot = new Rectangle(left, top, side, side);
                if (blockers != null && HasSignificantOverlap(slot, blockers)) continue;
                result.Add((order[next++], new Point(left, top)));
            }
        }
        return result;
    }

    static bool HasSignificantOverlap(Rectangle candidate, IReadOnlyList<Rectangle> obstacles)
    {
        foreach (var obstacle in obstacles)
        {
            var inter = Rectangle.Intersect(candidate, obstacle);
            if (inter.IsEmpty) continue;
            double ratio = (double)inter.Width * inter.Height / ((double)candidate.Width * candidate.Height);
            if (ratio > OccupiedTolerance) return true;
        }
        return false;
    }
}
