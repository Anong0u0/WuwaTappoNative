using System.Drawing;
using System.Windows.Forms;
using WuwatappoNative.Core;

namespace WuwatappoNative.Pet;

// 仅主桌宠持有。后台只下载和解码，帧交换、绘制和释放都在窗口线程完成。
internal sealed class WidgetLayer : IDisposable
{
    sealed class Slot(WidgetConfig config) : IDisposable
    {
        internal readonly WidgetConfig Config = config;
        internal Rectangle Bounds;
        internal WidgetManifest Manifest;
        internal WidgetImage Frame;
        internal CancellationTokenSource Poll;
        internal bool HasDetail => Frame != null && Manifest?.Views.Detail != null && Config.Trigger != "off";

        internal void Stop()
        {
            Poll?.Cancel();
            Poll?.Dispose();
        }

        public void Dispose()
        {
            Stop();
            Frame?.Dispose();
        }
    }

    readonly PetWindow _owner;
    readonly Action _changed;
    WidgetConfig[] _configs;
    WidgetTheme _theme;
    bool _showBar;
    float _scale;
    List<Slot> _slots = new();
    Slot _active, _hovered;
    string _trigger;
    CancellationTokenSource _detail;
    Size _detailSize;
    WidgetPopup _popup;
    internal Bitmap Bar { get; private set; }
    internal PetComposer.Overlay[] Overlays { get; private set; }

    internal WidgetLayer(PetWindow owner, Action changed)
    {
        _owner = owner;
        _changed = changed;
    }

    internal void Sync(WidgetConfig[] configs, WidgetTheme theme, bool showBar, bool clickThrough)
    {
        if (clickThrough)
        {
            _hovered = null;
            if (_trigger is "hover" or "click") CloseDetail();
        }

        float scale = _owner.Width / (float)PetComposer.WindowW;
        bool recolor = theme != _theme;
        bool reload = configs != _configs;
        if (reload || showBar != _showBar)
        {
            var next = new List<Slot>(configs.Length);
            foreach (var config in configs)
            {
                if (config is not { Enabled: true, Valid: true } || config.Anchor == "bar" && !showBar) continue;
                var slot = _slots.Find(s => s.Config.Matches(config));
                if (slot != null) _slots.Remove(slot);
                next.Add(slot ?? new Slot(config));
            }
            foreach (var removed in _slots)
            {
                if (_active == removed) CloseDetail();
                if (_hovered == removed) _hovered = null;
                removed.Dispose();
            }
            _slots = next;
            _configs = configs;
            _showBar = showBar;
        }
        else if (!recolor && scale == _scale)
        {
            _popup?.Place();
            return;
        }

        _theme = theme;
        _scale = scale;
        foreach (var slot in _slots)
        {
            var bounds = slot.Config.Bounds(scale);
            bool resize = slot.Poll != null && bounds.Size != slot.Bounds.Size;
            slot.Bounds = bounds;
            if (slot.Poll != null && !resize && !recolor && !reload) continue;
            slot.Stop();
            slot.Poll = new CancellationTokenSource();
            _ = WatchAsync(slot, slot.Poll.Token, resize: resize, reload: reload);
        }
        if (_active != null)
        {
            if (recolor) OpenDetail(_active, _trigger);
            else if (_detailSize != WidgetPopup.Fit(_active.Manifest.Views.Detail, _owner)) LoadDetail(resize: true);
            else _popup?.Place();
        }
        RefreshFrames();
    }

    async Task WatchAsync(Slot slot, CancellationToken ct, bool detail = false, bool resize = false, bool reload = false)
    {
        var cfg = slot.Config;
        var current = detail ? null : slot.Frame;
        var manifest = reload ? null : slot.Manifest; // 保存后重新读取清单，旧图留到新图返回。
        Uri uri = null;
        int retry = 1;
        try
        {
            // 滑块连续变化时保留旧图，只为最终尺寸发起请求。
            if (resize) await Task.Delay(160, ct);
            while (!ct.IsCancellationRequested)
            {
                int seconds = Math.Min(cfg.Refresh, 4_294_967); // Task.Delay 最长约 49 天
                try
                {
                    manifest ??= await WidgetClient.Shared.ManifestAsync(cfg.Url, ct);
                    ct.ThrowIfCancellationRequested();
                    var view = detail ? manifest.Views.Detail : manifest.Views.Compact;
                    var size = detail ? WidgetPopup.Fit(view, _owner) : slot.Bounds.Size;
                    var previous = uri != null && current?.Bitmap.Size == size ? current : null;
                    if (previous == null) uri = WidgetClient.ImageUri(cfg, manifest, view, size, _theme);
                    var next = await WidgetClient.Shared.ImageAsync(uri, size, cfg.Opacity, previous, ct);
                    if (ct.IsCancellationRequested)
                    {
                        next?.Dispose();
                        break;
                    }
                    if (next != null)
                    {
                        current?.Dispose();
                        current = next;
                        if (detail)
                        {
                            _popup ??= new WidgetPopup(_owner, cfg);
                            _popup.Display(next.Bitmap);
                        }
                        else
                        {
                            bool reopen = _active == slot && slot.Manifest?.Views.Detail != manifest.Views.Detail;
                            slot.Manifest = manifest;
                            SetFrame(slot, next);
                            if (reopen && _active == slot) OpenDetail(slot, _trigger);
                        }
                    }
                    retry = 1;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested && WidgetClient.IsSourceError(ex))
                {
                    if (detail) _popup?.Hide();
                    else
                    {
                        slot.Manifest = manifest = null;
                        if (current != null) SetFrame(slot, null);
                    }
                    current?.Dispose();
                    current = null;
                    // 本机服务可能比桌宠晚启动，重试不等待刷新间隔。
                    seconds = retry;
                    retry = Math.Min(retry * 2, 30);
                }
                await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
            }
        }
        catch (Exception ex) when (ct.IsCancellationRequested && (WidgetClient.IsSourceError(ex) || ex is ObjectDisposedException)) { }
        finally
        {
            if (detail) current?.Dispose();
        }
    }

    void SetFrame(Slot slot, WidgetImage frame)
    {
        slot.Frame = frame;
        if (_active == slot && !slot.HasDetail) CloseDetail();
        if (_hovered == slot && frame == null) _hovered = null;
        RefreshFrames(slot);
    }

    void RefreshFrames(Slot updated = null)
    {
        if (updated?.Config.Anchor != "overlay")
            Bar = _slots.Find(s => s.Config.Anchor == "bar")?.Frame?.Bitmap;
        if (updated?.Config.Anchor != "bar")
            Overlays = _slots.Where(s => s.Config.Anchor == "overlay" && s.Frame != null)
                .Select(s => new PetComposer.Overlay(s.Frame.Bitmap, s.Bounds)).ToArray();
        _changed();
    }

    Slot Hit(Point point)
    {
        for (int i = _slots.Count - 1; i >= 0; i--)
        {
            var slot = _slots[i];
            var bounds = slot.Bounds;
            if (slot.Frame == null || !bounds.Contains(point)) continue;
            if (slot.Config.Anchor == "bar")
            {
                if (!PetComposer.HitCounter(point, _scale)) continue;
            }
            else
            {
                var image = slot.Frame.Bitmap;
                int x = (point.X - bounds.X) * image.Width / bounds.Width;
                int y = (point.Y - bounds.Y) * image.Height / bounds.Height;
                if (image.GetPixel(x, y).A <= 8) continue;
            }
            return slot.HasDetail ? slot : null;
        }
        return null;
    }

    internal bool Hover(Point point)
    {
        var hit = Hit(point);
        if (hit == _hovered) return hit != null;
        _hovered = hit;
        if (_trigger == "hover") CloseDetail();
        if (_active == null && hit?.Config.Trigger == "hover") OpenDetail(hit);
        return hit != null;
    }

    internal bool Press(Point point)
    {
        if (Hit(point)?.Config.Trigger == "click") return true;
        DismissDetail();
        return false;
    }

    internal void Click(Point point)
    {
        var hit = Hit(point);
        if (hit != _active && hit?.Config.Trigger == "click") OpenDetail(hit);
        else DismissDetail();
    }

    // 悬停打开的详情只在鼠标离开时关闭。
    void DismissDetail()
    {
        if (_trigger != "hover") CloseDetail();
    }

    internal void CycleDetail()
    {
        int start = _active == null ? 0 : _slots.IndexOf(_active) + 1;
        for (int i = start; i < _slots.Count; i++)
        {
            if (!_slots[i].HasDetail) continue;
            OpenDetail(_slots[i], "hotkey");
            return;
        }
        CloseDetail();
    }

    void OpenDetail(Slot slot, string trigger = null)
    {
        CloseDetail();
        _active = slot;
        _trigger = trigger ?? slot.Config.Trigger;
        LoadDetail();
    }

    void LoadDetail(bool resize = false)
    {
        _detail?.Cancel();
        _detail?.Dispose();
        _detail = new CancellationTokenSource();
        _detailSize = WidgetPopup.Fit(_active.Manifest.Views.Detail, _owner);
        _ = WatchAsync(_active, _detail.Token, detail: true, resize: resize);
    }

    internal void CloseDetail()
    {
        _active = null;
        _trigger = null;
        _detail?.Cancel();
        _detail?.Dispose();
        _detail = null;
        _popup?.Dispose();
        _popup = null;
    }

    public void Dispose()
    {
        CloseDetail();
        foreach (var slot in _slots) slot.Dispose();
    }
}

// 独立的只读详情使用 owned window，随主角移动，不激活也不拦截桌面点击。
internal sealed class WidgetPopup : Form
{
    readonly PetWindow _pet;
    readonly WidgetConfig _config;

    internal WidgetPopup(PetWindow pet, WidgetConfig config)
    {
        _pet = pet;
        _config = config;
        _pet.GeometryChanged += Place;
        Owner = pet;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x080800A0; // WS_EX_NOACTIVATE | LAYERED | TOOLWINDOW | TRANSPARENT
            // owned window 只保证在主角上方，不会自动进入置顶层。基类构造时也会读取，此时还没有 Owner。
            if (Owner != null && PetWindow.HasTopMostStyle(Owner.Handle)) cp.ExStyle |= 0x00000008;
            return cp;
        }
    }

    // 与键盘窗口一样随主角缩放。
    internal static Size Fit(WidgetView view, PetWindow pet)
    {
        var area = Screen.FromControl(pet).WorkingArea;
        float scale = Math.Min(pet.Width / (float)PetComposer.WindowW, Math.Min(area.Width / (float)view.Width, area.Height / (float)view.Height));
        return new Size(Math.Max(1, (int)Math.Round(view.Width * scale)), Math.Max(1, (int)Math.Round(view.Height * scale)));
    }

    // 与所属模块居中对齐，放在桌宠上方或下方较近的一侧；放不下时换到空间较大的一侧。
    internal static Point Position(Rectangle area, Rectangle anchor, Rectangle occupied, Size size, int gap)
    {
        occupied = Rectangle.Union(occupied, anchor);
        int above = occupied.Top - area.Top, below = area.Bottom - occupied.Bottom;
        bool down = occupied.Bottom - anchor.Bottom <= anchor.Top - occupied.Top;
        if ((down ? below : above) < size.Height + gap) down = below >= above;
        int x = anchor.Left + (anchor.Width - size.Width) / 2;
        int y = down ? occupied.Bottom + gap : occupied.Top - gap - size.Height;
        return new Point(Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - size.Width)),
            Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - size.Height)));
    }

    internal void Place()
    {
        float scale = _pet.Width / (float)PetComposer.WindowW;
        var anchor = _config.DetailAnchor(scale);
        anchor.Offset(_pet.Location);
        Location = Position(Screen.FromControl(_pet).WorkingArea, anchor, _pet.OccupiedBounds(), Size, (int)(4 * scale));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _pet.GeometryChanged -= Place;
        base.Dispose(disposing);
    }

    internal void Display(Bitmap image)
    {
        Size = image.Size;
        Place();
        Layered.Apply(this, image);
        if (!Visible) Show();
    }
}
