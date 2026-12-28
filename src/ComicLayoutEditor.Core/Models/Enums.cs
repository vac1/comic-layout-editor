namespace ComicLayoutEditor.Core.Models;

/// <summary>
/// Modo de ajuste de una imagen dentro del marco de su viñeta.
/// </summary>
public enum ImageFit
{
    /// <summary>Cubre todo el marco recortando lo que sobre (mantiene proporción).</summary>
    Cover,

    /// <summary>Encaja completa dentro del marco dejando márgenes (mantiene proporción).</summary>
    Contain,

    /// <summary>Estira para llenar el marco sin mantener proporción.</summary>
    Stretch
}

/// <summary>
/// Forma de un bocadillo de texto.
/// </summary>
public enum BalloonShape
{
    Oval,
    Rounded,
    Rect,

    /// <summary>Cartela/banner de narración: rectángulo sin piquito.</summary>
    Caption,

    Thought,
    Shout,

    /// <summary>Onomatopeya ("KABOOM!"): el texto es el dibujo y llena la caja.</summary>
    Onomatopoeia
}

/// <summary>
/// Fondo que se dibuja detrás de las letras de una onomatopeya.
/// </summary>
public enum OnomatopoeiaBackdrop
{
    None,
    Burst,
    Cloud,
    Rays,

    /// <summary>Maraña erizada de pinchos, para el enfado.</summary>
    Spikes,

    Hearts
}

/// <summary>
/// Colocación de las letras de una onomatopeya.
/// </summary>
public enum LetterEffect
{
    None,

    /// <summary>Letras que van creciendo y tiemblan.</summary>
    Scream,

    Arc,
    Wave,

    /// <summary>Letras del mismo tamaño que tiemblan.</summary>
    Shake
}

/// <summary>
/// Alineación horizontal del texto de un bocadillo.
/// </summary>
public enum TextAlign
{
    Left,
    Center,
    Right,
    Justify
}
