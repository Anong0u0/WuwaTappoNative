using System.Drawing.Imaging;
using System.Net;
using System.Text;
using System.Text.Json;
using WuwatappoNative.Core;
using WuwatappoNative.Pet;

internal static partial class Program
{
    sealed class WidgetSource : HttpMessageHandler
    {
        internal string Manifest = """
            {"version":1,"name":"Test","refresh":30,
             "views":{"compact":{"anchor":"bar","src":"/bar","width":136,"height":32}},
             "settings":[{"key":"color","label":"Color","type":"color","default":"#112233"}]}
            """;
        internal string Query;
        internal byte[] Png;
        internal bool Conditional;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri.AbsolutePath == "/widget")
                return Task.FromResult(new HttpResponseMessage
                {
                    Content = new ByteArrayContent(Encoding.UTF8.GetBytes(Manifest))
                });
            Query = request.RequestUri.Query;
            Conditional = request.Headers.IfNoneMatch.ToString() == "\"v1\"";
            if (Conditional) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            return Task.FromResult(new HttpResponseMessage
            {
                Content = new ByteArrayContent(Png), Headers = { ETag = new("\"v1\"") }
            });
        }
    }

    static void CheckWidgets()
    {
        const string url = "http://127.0.0.1:8765/widget";
        var cfg = new WidgetConfig { Name = "Test", Url = url, Values = new() { ["color"] = "#445566" } };
        var options = new Settings { Widgets = new[] { cfg } };
        var saved = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(options));
        Assert(saved.Widgets.Single().Values["color"] == "#445566", "Widget config must round-trip.");
        Assert(WidgetClient.Local("file:///C:/tmp/widget") == null && WidgetClient.Local("http://example.org/") == null,
            "Only HTTP loopback sources are allowed.");

        using var png = new MemoryStream();
        using var swatch = new Bitmap(136, 32);
        using (var g = Graphics.FromImage(swatch)) g.Clear(Color.Magenta);
        swatch.Save(png, ImageFormat.Png);
        var handler = new WidgetSource { Png = png.ToArray() };
        using var client = new WidgetClient(handler);
        WidgetManifest Manifest(string source = url) => client.ManifestAsync(source, default).GetAwaiter().GetResult();
        var manifest = Manifest();
        var size = new Size(102, 24);
        var uri = WidgetClient.ImageUri(cfg, manifest, manifest.Views.Compact, size, new WidgetTheme(Color.White, Color.Black, Color.Blue));
        WidgetImage Fetch(WidgetImage old = null) => client.ImageAsync(uri, size, cfg.Opacity, old, default).GetAwaiter().GetResult();
        using var image = Fetch();
        Assert(image.Bitmap.Size == new Size(102, 24) && handler.Query.Contains("setting.color=%23445566")
            && handler.Query.Contains("accent=0000ff"), "Render request must carry the selected settings, size and theme.");
        Assert(Fetch(image) == null && handler.Conditional, "304 must reuse the frame without invalidation.");
        image.ETag = null;
        Assert(Fetch(image) == null && !handler.Conditional, "Identical PNGs without an ETag must reuse the frame.");
        using var translucent = client.ImageAsync(uri, size, 50, null, default).GetAwaiter().GetResult();
        Assert(translucent.Bitmap.GetPixel(50, 12).A is 127 or 128, "Custom opacity must affect the decoded image.");
        var draft = cfg with { Anchor = "overlay", Width = 100, Height = 28 };
        var preview = JsonSerializer.SerializeToNode(client.PreviewAsync(url, draft,
            new WidgetTheme(Color.FromArgb(32, 33, 36), Color.White, Color.Blue)).GetAwaiter().GetResult());
        Assert(preview["background"].GetValue<string>() == "#202124", "Preview must show the image on the bar color it was drawn for.");
        Assert(preview["manifest"]["settings"][0]["type"].GetValue<string>() == "color" &&
            handler.Query.Contains("width=100&height=28") &&
            handler.Query.Contains("setting.color=%23445566") && preview["png"].GetValue<string>().Length > 0,
            "Preview must render the same selected options as the pet.");
        var capped = WidgetClient.ImageUri(cfg, manifest, manifest.Views.Compact, new Size(2160, 1080), default);
        Assert(capped.Query.Contains("width=2048&height=1024"), "High-DPI requests must fit the PNG limit without stretching.");
        var stale = draft with { Values = new() { ["color"] = "old" } };
        var updated = JsonSerializer.SerializeToNode(client.PreviewAsync(url, stale, default).GetAwaiter().GetResult());
        Assert(updated["config"]["values"]["color"].GetValue<string>() == "#112233" && handler.Query.Contains("setting.color=%23112233"),
            "Changed settings must use the same default in the editor and the image request.");
        var moved = JsonSerializer.SerializeToNode(client.PreviewAsync(url,
            draft with { Url = "http://127.0.0.1:8766/widget", Enabled = false }, default).GetAwaiter().GetResult());
        Assert(moved["config"].Deserialize<WidgetConfig>(WidgetClient.Json) is
            { Valid: true, Url: url, Name: "Test", Enabled: false, Anchor: "bar", X: 57, Y: 128, Width: 136, Refresh: 30, Trigger: "off" },
            "A new address must start from its manifest and stay disabled.");
        Assert(Hotkeys.ActiveFromSettings(null, false)["widgetDetail"] == ""
            && Hotkeys.ActiveFromSettings(new() { ["widgetDetail"] = "Ctrl+Alt+W" }, true)["widgetDetail"] == "Ctrl+Alt+W",
            "Widget shortcut must be opt-in and independent of bar shortcut mode.");
        static void Reject(Action read, string message)
        {
            bool rejected = false;
            try { read(); } catch (InvalidDataException) { rejected = true; }
            Assert(rejected, message);
        }

        string original = handler.Manifest;
        foreach (string invalid in new[]
        {
            """ "type":"range","max":10,"default":5 """,
            """ "type":"range","min":1,"max":10,"default":"05" """,
            """ "type":"boolean","default":"true" """,
            """ "type":"select","options":["null"],"default":null """
        })
        {
            handler.Manifest = original.Replace("\"type\":\"color\",\"default\":\"#112233\"", invalid);
            Reject(() => Manifest(), "Invalid setting declaration: " + invalid);
        }
        handler.Manifest = "\uFEFF" + original.Replace("/bar", "/bar?city=1").Replace(",\"width\":136,\"height\":32", "");
        var local = cfg with { Url = "http://localhost:8765/widget" };
        var simple = Manifest(local.Url);
        Assert(simple.Views.Compact is { Width: 136, Height: 32 }
            && WidgetClient.ImageUri(local, simple, simple.Views.Compact, size, default).Query.StartsWith("?city=1&width=102&"),
            "A bar image may omit its size and keep its own query, and the manifest may start with a BOM.");
        handler.Manifest = original.Replace("\"anchor\":\"bar\"", "\"anchor\":\"overlay\"");
        Assert(Manifest().Views.Compact is { X: 57, Y: 128 }, "An overlay without a position must sit above the head, centered on the bar.");
        handler.Manifest = original.Replace("/bar", "http://127.0.0.1:9999/bar");
        Reject(() => Manifest(), "Manifest must not redirect images to another local port.");
        handler.Png[16] = 1;
        Reject(() => Fetch(), "Oversized images must fail before bitmap allocation.");
        handler.Manifest = original;
        var failed = JsonSerializer.SerializeToNode(client.PreviewAsync(url, draft, default).GetAwaiter().GetResult());
        Assert(failed["png"] == null && failed["error"] != null && failed["config"]["values"]["color"].GetValue<string>() == "#445566",
            "An image failure must keep the settings editable.");

        Assert(!PetComposer.HitCounter(new Point(24, 299), 1) && PetComposer.HitCounter(new Point(319, 630), 2),
            "Counter clicks must exclude the rounded corner and include the last painted column.");
        var edge = cfg with { Anchor = "overlay", X = 271, Y = 298, Width = 1, Height = 1 };
        Assert(Enumerable.Range(25, 176).All(percent =>
        {
            int width = (int)Math.Round(PetComposer.WindowW * percent / 100.0);
            float scale = width / (float)PetComposer.WindowW;
            var bar = cfg.Bounds(scale);
            return bar.Bottom == Math.Round(PetComposer.CounterRect.Bottom * scale)
                && new Rectangle(0, 0, width, bar.Top).Contains(edge.Bounds(scale));
        }), "At every pet size, overlays must fit above the bar and the bar must end at the strip edge.");

        using var frame = new Bitmap(204, 256, PixelFormat.Format32bppPArgb);
        using var normal = new Bitmap(204, 256, PixelFormat.Format32bppPArgb);
        var frames = new PetFrames();
        var info = new PetComposer.Info { Clicks = 731 };
        using var cache = new PetComposer.FrameCache();
        PetComposer.ComposeInto(normal, frames, 1, 1, info);
        info.BarImage = image.Bitmap;
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        Assert(frame.GetPixel(70, 235).ToArgb() == Color.Magenta.ToArgb(), "Bar must paint the widget.");
        Assert(frame.GetPixel(18, 224).ToArgb() != Color.Magenta.ToArgb(), "Opaque widgets must respect rounded corners.");
        info.BarImage = null;
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        SamePixels(normal, frame, "Removing the widget must restore the native bar", 2);
        // 图片、底栏和文字同色时，两种画法只剩边缘可比。
        info.BarColor = info.BarTextColor = Color.Magenta;
        using var native = new Bitmap(204, 256, PixelFormat.Format32bppPArgb);
        PetComposer.ComposeInto(native, frames, 1, 1, info);
        info.BarImage = image.Bitmap;
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        SamePixels(native, frame, "Opaque widgets must keep the smooth edge of the native bar", 2);
        info.BarImage = null;
        info.BarColor = info.BarTextColor = default;

        info.Overlays = [new(image.Bitmap, new Rectangle(43, 20, 102, 24))];
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        Assert(frame.GetPixel(50, 23).ToArgb() == Color.Magenta.ToArgb(), "Overlay must invalidate a static frame.");
        info.Overlays = [new(image.Bitmap, new Rectangle(43, 60, 102, 24))];
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        Assert(frame.GetPixel(50, 23).A == 0 && frame.GetPixel(50, 63).ToArgb() == Color.Magenta.ToArgb(),
            "Moving an overlay must clear its old pixels.");
        info.Overlays = null;
        PetComposer.ComposeInto(frame, frames, 1, 1, info, cache);
        SamePixels(normal, frame, "Removing an overlay must restore the character layer", 2);

        var area = new Rectangle(-1920, 0, 1920, 1040);
        var body = new Rectangle(24, 120, 202, 211);
        var overlay = cfg with { Anchor = "overlay", X = 57, Y = 128, Width = 136, Height = 32 };
        Rectangle Detail(WidgetConfig config, int x, int y, Size size)
        {
            var anchor = config.DetailAnchor(1);
            anchor.Offset(x, y);
            var pet = body;
            pet.Offset(x, y);
            return new Rectangle(WidgetPopup.Position(area, anchor, pet, size, 4), size);
        }
        var covered =
            from config in new[] { cfg, overlay, overlay with { Y = 40 } }
            from detail in new[] { new Size(202, 80), new Size(272, 280) }
            from x in Enumerable.Range(area.Left - 24, area.Width - 201)
            from y in Enumerable.Range(0, 40).Select(i => area.Top - 120 + i * 21)
            let placed = Detail(config, x, y, detail)
            where !area.Contains(placed) || placed.IntersectsWith(new Rectangle(x + 24, y + 120, 202, 211))
            select $"{config.Anchor} {placed} for pet at {x},{y}";
        Assert(covered.FirstOrDefault() is null, "Details must stay on screen without covering the pet: " + covered.FirstOrDefault());
        Assert(Detail(cfg, -900, 300, new Size(202, 80)).Location == new Point(-876, 635)
            && Detail(cfg, -900, 709, new Size(202, 80)).Location == new Point(-876, 745)
            && Detail(overlay, -900, 300, new Size(202, 80)).Location == new Point(-876, 336),
            "Details must line up with the bar and open on the nearest side that has room.");
        Console.WriteLine("PASS: local widget protocol, settings, conditional requests, bar cache and popup placement.");
    }
}
