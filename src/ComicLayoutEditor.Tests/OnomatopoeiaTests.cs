using System.Text.Json;
using ComicLayoutEditor.Core.Models;
using Xunit;

namespace ComicLayoutEditor.Tests;

public class OnomatopoeiaTests
{
    [Fact]
    public void Style_SurvivesSerializationAndClone()
    {
        var balloon = new Balloon
        {
            Shape = BalloonShape.Onomatopoeia,
            Rotation = -12,
            FillColor = "#FFFFFF",
            OutlineColor = "#1E88E5",
            OutlineWidth = 6,
            Backdrop = OnomatopoeiaBackdrop.Cloud,
            Effect = LetterEffect.Arc,
            HasShadow = true,
            BurstColor = "#8E24AA"
        };

        var loaded = JsonSerializer.Deserialize<Balloon>(JsonSerializer.Serialize(balloon))!;

        foreach (var copy in new[] { loaded, balloon.Clone() })
        {
            Assert.Equal(BalloonShape.Onomatopoeia, copy.Shape);
            Assert.Equal(-12, copy.Rotation);
            Assert.Equal("#FFFFFF", copy.FillColor);
            Assert.Equal("#1E88E5", copy.OutlineColor);
            Assert.Equal(6, copy.OutlineWidth);
            Assert.Equal(OnomatopoeiaBackdrop.Cloud, copy.Backdrop);
            Assert.Equal(LetterEffect.Arc, copy.Effect);
            Assert.True(copy.HasShadow);
            Assert.Equal("#8E24AA", copy.BurstColor);
        }
    }

    [Fact]
    public void OldFileWithoutBurst_HasNoBackdrop()
    {
        var balloon = JsonSerializer.Deserialize<Balloon>("""{"HasBurst":false}""")!;

        Assert.Equal(OnomatopoeiaBackdrop.None, balloon.Backdrop);
        Assert.DoesNotContain("HasBurst", JsonSerializer.Serialize(balloon));
    }
}
