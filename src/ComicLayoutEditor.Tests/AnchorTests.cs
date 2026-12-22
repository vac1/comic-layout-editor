using ComicLayoutEditor.Core.Models;
using ComicLayoutEditor.Core.Serialization;

namespace ComicLayoutEditor.Tests;

/// <summary>Anclaje de bocadillos a viñetas.</summary>
public class AnchorTests
{
    private static Panel PanelAt(double x, double y, int z = 0)
        => new() { Bounds = new RectD(x, y, 0.4, 0.4), ZIndex = z };

    [Fact]
    public void FollowFrame_MovesAndScalesBalloonAndTail()
    {
        var balloon = new Balloon { Bounds = new RectD(0.2, 0.2, 0.1, 0.1), TailPoint = new PointD(0.3, 0.4) };

        balloon.FollowFrame(new RectD(0.1, 0.1, 0.4, 0.4), new RectD(0.5, 0.2, 0.2, 0.8));

        Assert.Equal(0.55, balloon.Bounds.X, 10);
        Assert.Equal(0.40, balloon.Bounds.Y, 10);
        Assert.Equal(0.05, balloon.Bounds.Width, 10);
        Assert.Equal(0.20, balloon.Bounds.Height, 10);
        Assert.Equal(0.60, balloon.TailPoint!.Value.X, 10);
        Assert.Equal(0.80, balloon.TailPoint!.Value.Y, 10);
    }

    [Fact]
    public void PanelUnder_PrefersTopPanelAtCenter_ThenOverlap()
    {
        var page = new Page();
        var low = PanelAt(0, 0, z: 1);
        var high = PanelAt(0.2, 0, z: 2);
        page.Panels.Add(low);
        page.Panels.Add(high);

        Assert.Same(high, page.PanelUnder(new RectD(0.25, 0.1, 0.1, 0.1)));
        Assert.Same(low, page.PanelUnder(new RectD(0.05, 0.1, 0.1, 0.1)));
        // El centro cae fuera de ambas, pero solapa con la primera.
        Assert.Same(low, page.PanelUnder(new RectD(0, 0.35, 0.1, 0.2)));
        Assert.Null(page.PanelUnder(new RectD(0.8, 0.8, 0.1, 0.1)));
    }

    [Fact]
    public void PanelToAnchor_FallsBackToNearest()
    {
        var page = new Page();
        var top = PanelAt(0, 0);
        var bottom = PanelAt(0, 0.6);
        page.Panels.Add(top);
        page.Panels.Add(bottom);

        Assert.Same(bottom, page.PanelToAnchor(new RectD(0.8, 0.8, 0.1, 0.1)));
        Assert.Null(new Page().PanelToAnchor(new RectD(0, 0, 0.1, 0.1)));
    }

    [Fact]
    public void ClonePage_PointsAnchorsToClonedPanels()
    {
        var page = new Page();
        var panel = PanelAt(0, 0);
        page.Panels.Add(panel);
        page.Balloons.Add(new Balloon { AnchorPanelId = panel.Id });

        var clone = page.Clone();

        Assert.Equal(clone.Panels[0].Id, clone.Balloons[0].AnchorPanelId);
        Assert.NotEqual(panel.Id, clone.Balloons[0].AnchorPanelId);
    }

    [Fact]
    public void RoundTrip_PreservesAnchor()
    {
        var doc = ComicDocument.CreateNew();
        var id = Guid.NewGuid();
        doc.Pages[0].Balloons.Add(new Balloon { AnchorPanelId = id });

        var restored = ComicJson.Deserialize(ComicJson.Serialize(doc));

        Assert.Equal(id, restored.Pages[0].Balloons[0].AnchorPanelId);
    }
}
