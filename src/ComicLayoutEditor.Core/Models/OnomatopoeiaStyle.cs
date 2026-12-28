namespace ComicLayoutEditor.Core.Models;

/// <summary>Estilo preparado de onomatopeya: un aspecto completo y una palabra de ejemplo.</summary>
public sealed record OnomatopoeiaStyle(
    string Name,
    string SampleText,
    string FontFamily,
    string FillColor,
    string OutlineColor,
    double OutlineWidth,
    OnomatopoeiaBackdrop Backdrop,
    string BurstColor,
    LetterEffect Effect,
    bool HasShadow,
    double Rotation)
{
    public static IReadOnlyList<OnomatopoeiaStyle> All { get; } = new[]
    {
        new OnomatopoeiaStyle("Kaboom", "KABOOM!", "Impact", "#FFD600", "#000000", 4,
            OnomatopoeiaBackdrop.Burst, "#E53935", LetterEffect.None, false, -8),
        new OnomatopoeiaStyle("Scream", "AAAAH!", "Impact", "#E53935", "#000000", 4,
            OnomatopoeiaBackdrop.None, "#FFD600", LetterEffect.Scream, false, -6),
        new OnomatopoeiaStyle("Whisper", "Zzzz...", "Segoe Print", "#1E88E5", "#FFFFFF", 2,
            OnomatopoeiaBackdrop.None, "#FFFFFF", LetterEffect.Arc, false, -12),
        new OnomatopoeiaStyle("Crash", "CRASH!", "Impact", "#FFFFFF", "#000000", 4,
            OnomatopoeiaBackdrop.Rays, "#FB8C00", LetterEffect.None, true, -5),
        new OnomatopoeiaStyle("Puff", "PUFF!", "Comic Sans MS", "#8E24AA", "#000000", 3,
            OnomatopoeiaBackdrop.Cloud, "#FFFFFF", LetterEffect.Wave, false, 0),
        new OnomatopoeiaStyle("Rage", "GRRRR!", "Impact", "#E53935", "#FFFFFF", 4,
            OnomatopoeiaBackdrop.Spikes, "#000000", LetterEffect.Shake, false, -4),
        new OnomatopoeiaStyle("Delight", "Mmmm...", "Comic Sans MS", "#EC407A", "#000000", 3,
            OnomatopoeiaBackdrop.Hearts, "#EC407A", LetterEffect.Wave, false, -6),
        new OnomatopoeiaStyle("Passion", "OH, YES!", "Impact", "#EC407A", "#000000", 4,
            OnomatopoeiaBackdrop.Hearts, "#E53935", LetterEffect.Scream, true, -8),
    };

    /// <summary>Aplica el aspecto (no el texto ni la posición).</summary>
    public void ApplyTo(Balloon balloon)
    {
        balloon.FontFamily = FontFamily;
        balloon.FillColor = FillColor;
        balloon.OutlineColor = OutlineColor;
        balloon.OutlineWidth = OutlineWidth;
        balloon.Backdrop = Backdrop;
        balloon.BurstColor = BurstColor;
        balloon.Effect = Effect;
        balloon.HasShadow = HasShadow;
        balloon.Rotation = Rotation;
    }
}
