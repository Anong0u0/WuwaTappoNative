using System;
using System.Collections.Generic;
using System.Drawing;

namespace WuwatappoNative.Pet;

/// <summary>
/// 横向/纵向排列的纯几何逻辑。重置排序、新角色默认落点和拖动后的重叠检查共用同一套
/// 间距、可见下沿和行列推进规则，避免布局入口各算一套导致角色下沉或跳到上一行。
/// </summary>
internal static class PetLayoutLogic
{
    public const double OccupiedTolerance = 0.30;
    public const int GapLogical = 10;
    public const int MinGap = 6;

    /// <summary>横纵排列使用的间距（像素）；与缩放过后的窗口尺寸一起计算。</summary>
    public static int Gap(float scale)
        => Math.Max(MinGap, (int)Math.Round(GapLogical * scale));

    /// <summary>角色可见区域高度：从角色本体顶边到可见下沿（底栏/昵称条或身体 alpha 下沿）。</summary>
    public static int VisibleHeight(int catSize, double visibleBottomFraction, float scale)
        => Math.Max(1, (int)Math.Round(catSize * visibleBottomFraction * scale));

    /// <summary>
    /// 横向排列：从右往左排，排满换到上一行。每个角色的可见下沿先对齐 firstRowBottom，
    /// 换行时按上一行最高的可见高度留出 gap，保证不同底栏高度混排也不会重叠。
    /// </summary>
    public static List<Point> ArrangeHorizontal(
        Rectangle workingArea,
        IReadOnlyList<Size> visibleSizes,
        int headroom,
        int gap,
        int startRight,
        int firstRowBottom)
    {
        var result = new List<Point>();
        if (visibleSizes == null || visibleSizes.Count == 0) return result;
        int rowBottom = firstRowBottom;
        int rowHeight = 0;
        int cursorRight = startRight;
        bool firstInRow = true;
        foreach (var size in visibleSizes)
        {
            int width = Math.Max(1, size.Width);
            int visibleHeight = Math.Max(1, size.Height);
            int x = cursorRight - width;
            if (x < workingArea.Left && !firstInRow)
            {
                rowBottom -= rowHeight + gap;
                rowHeight = 0;
                cursorRight = startRight;
                firstInRow = true;
                x = cursorRight - width;
            }
            x = Math.Max(workingArea.Left, x);
            int y = Math.Max(workingArea.Top, rowBottom - headroom - visibleHeight);
            result.Add(new Point(x, y));
            rowHeight = Math.Max(rowHeight, visibleHeight);
            cursorRight = x - gap;
            firstInRow = false;
        }
        return result;
    }

    /// <summary>
    /// 纵向排列：第一列从底部向上排，排满后向左换列并从工作区顶部向下排。
    /// 每个角色的可见下沿/上沿按实际可见高度推进，隐藏底栏的角色不会留下整条底栏的空洞。
    /// </summary>
    public static List<Point> ArrangeVertical(
        Rectangle workingArea,
        IReadOnlyList<Size> visibleSizes,
        int headroom,
        int gap,
        int startColumnRight,
        int firstColumnBottom)
    {
        var result = new List<Point>();
        if (visibleSizes == null || visibleSizes.Count == 0) return result;
        int columnRight = startColumnRight;
        int cursorBottom = firstColumnBottom;
        int topCursor = workingArea.Top;
        bool firstColumn = true;
        foreach (var size in visibleSizes)
        {
            int width = Math.Max(1, size.Width);
            int visibleHeight = Math.Max(1, size.Height);
            int visibleTop;
            if (firstColumn)
            {
                if (cursorBottom - visibleHeight >= workingArea.Top)
                {
                    visibleTop = cursorBottom - visibleHeight;
                    cursorBottom -= visibleHeight + gap;
                }
                else
                {
                    firstColumn = false;
                    columnRight -= width + gap;
                    if (columnRight - width < workingArea.Left) break;
                    visibleTop = workingArea.Top;
                    topCursor = workingArea.Top + visibleHeight + gap;
                }
            }
            else
            {
                if (topCursor + visibleHeight > workingArea.Bottom)
                {
                    columnRight -= width + gap;
                    if (columnRight - width < workingArea.Left) break;
                    topCursor = workingArea.Top;
                }
                visibleTop = topCursor;
                topCursor += visibleHeight + gap;
            }
            int x = Math.Max(workingArea.Left, columnRight - width);
            result.Add(new Point(x, visibleTop - headroom));
        }
        return result;
    }

    /// <summary>
    /// 新角色横向默认落点：优先补到底部横排最左侧（对齐点方向的另一端），
    /// 与已有角色保持 gap；底部排满再向上换行。用碰撞跳跃而不是固定步长扫描，
    /// 这样手动拖过或缩放过的角色也不会让新角色误判成“这一排满了”。
    /// </summary>
    public static Point NextHorizontal(
        Rectangle workingArea,
        int windowWidth,
        int headroom,
        int visibleHeight,
        int rowHeight,
        IReadOnlyList<Rectangle> obstacles,
        int gap)
    {
        int width = Math.Max(1, windowWidth);
        int visibleH = Math.Max(1, visibleHeight);
        int head = Math.Max(0, headroom);
        int step = Math.Max(visibleH, Math.Max(1, rowHeight)) + Math.Max(0, gap);
        int rowBottom = workingArea.Bottom;
        for (int row = 0; row < 64; row++)
        {
            int y = rowBottom - head - visibleH;
            if (y < workingArea.Top) break;
            int x = Math.Max(workingArea.Left, workingArea.Right - width);
            for (int guard = 0; guard < 256; guard++)
            {
                var candidate = new Rectangle(x, y + head, width, visibleH);
                int blockLeft = int.MaxValue;
                if (obstacles != null)
                {
                    foreach (var obstacle in obstacles)
                    {
                        if (!SignificantOverlap(candidate, obstacle)) continue;
                        if (obstacle.Left < blockLeft) blockLeft = obstacle.Left;
                    }
                }
                if (blockLeft == int.MaxValue) return new Point(x, y);
                int next = blockLeft - gap - width;
                if (next >= x) next = x - (width + gap);
                if (next < workingArea.Left) break;
                x = next;
            }
            rowBottom -= step;
        }
        return new Point(workingArea.Left, workingArea.Top);
    }

    /// <summary>
    /// 新角色纵向默认落点：第一列从底部向上补位，排满后向左换列并从顶部向下补位。
    /// </summary>
    public static Point NextVertical(
        Rectangle workingArea,
        int windowWidth,
        int headroom,
        int visibleHeight,
        IReadOnlyList<Rectangle> obstacles,
        int gap)
    {
        int width = Math.Max(1, windowWidth);
        int visibleH = Math.Max(1, visibleHeight);
        int head = Math.Max(0, headroom);
        for (int col = 0; col < 64; col++)
        {
            int x = workingArea.Right - width - col * (width + gap);
            if (x < workingArea.Left) break;
            if (col == 0)
            {
                int y = workingArea.Bottom - head - visibleH;
                for (int guard = 0; guard < 256; guard++)
                {
                    if (y + head < workingArea.Top) break;
                    var candidate = new Rectangle(x, y + head, width, visibleH);
                    int blockTop = int.MaxValue;
                    if (obstacles != null)
                    {
                        foreach (var obstacle in obstacles)
                        {
                            if (!SignificantOverlap(candidate, obstacle)) continue;
                            if (obstacle.Top < blockTop) blockTop = obstacle.Top;
                        }
                    }
                    if (blockTop == int.MaxValue) return new Point(x, y);
                    int next = blockTop - gap - visibleH - head;
                    if (next >= y) next = y - (visibleH + gap);
                    if (next + head < workingArea.Top) break;
                    y = next;
                }
            }
            else
            {
                int y = workingArea.Top - head;
                for (int guard = 0; guard < 256; guard++)
                {
                    if (y + head + visibleH > workingArea.Bottom) break;
                    var candidate = new Rectangle(x, y + head, width, visibleH);
                    int blockBottom = int.MinValue;
                    if (obstacles != null)
                    {
                        foreach (var obstacle in obstacles)
                        {
                            if (!SignificantOverlap(candidate, obstacle)) continue;
                            if (obstacle.Bottom > blockBottom) blockBottom = obstacle.Bottom;
                        }
                    }
                    if (blockBottom == int.MinValue) return new Point(x, y);
                    int next = blockBottom + gap - head;
                    if (next <= y) next = y + visibleH + gap;
                    if (next + head + visibleH > workingArea.Bottom) break;
                    y = next;
                }
            }
        }
        return new Point(workingArea.Left, workingArea.Top);
    }

    static bool SignificantOverlap(Rectangle candidate, Rectangle obstacle)
    {
        var inter = Rectangle.Intersect(candidate, obstacle);
        if (inter.IsEmpty) return false;
        double ratio = (double)inter.Width * inter.Height / ((double)candidate.Width * candidate.Height);
        return ratio > OccupiedTolerance;
    }
}
