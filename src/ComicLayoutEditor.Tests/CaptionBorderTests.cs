using System.Text.Json;
using ComicLayoutEditor.Core.Models;
using Xunit;

namespace ComicLayoutEditor.Tests;

public class CaptionBorderTests
{
    [Fact]
    public void BorderWidth_DefaultsWhenMissingFromFile()
    {
        var balloon = JsonSerializer.Deserialize<Balloon>("{}")!;

        Assert.Equal(Balloon.DefaultBorderWidth, balloon.BorderWidth);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void BorderWidth_SurvivesSerializationAndClone(double width)
    {
        var balloon = new Balloon { Shape = BalloonShape.Caption, BorderWidth = width };

        var loaded = JsonSerializer.Deserialize<Balloon>(JsonSerializer.Serialize(balloon))!;

        Assert.Equal(width, loaded.BorderWidth);
        Assert.Equal(width, balloon.Clone().BorderWidth);
    }
}
