using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using ComicLayoutEditor.Core.Models;

namespace ComicLayoutEditor.App.Infrastructure;

/// <summary>
/// Construye las geometrías de WPF de las formas de bocadillo (cuerpo y piquito)
/// a partir del tamaño en píxeles y del punto del piquito en coordenadas locales.
/// </summary>
public static class BalloonGeometry
{
    /// <summary>Geometría del cuerpo del bocadillo según su forma.</summary>
    public static Geometry BuildBody(BalloonShape shape, double width, double height)
    {
        var w = Math.Max(1, width);
        var h = Math.Max(1, height);
        var rect = new Rect(0, 0, w, h);

        Geometry geometry = shape switch
        {
            BalloonShape.Rect => new RectangleGeometry(rect),
            BalloonShape.Caption => new RectangleGeometry(rect),
            BalloonShape.Onomatopoeia => new RectangleGeometry(rect),
            BalloonShape.Rounded => new RectangleGeometry(rect, Math.Min(w, h) * 0.22, Math.Min(w, h) * 0.22),
            BalloonShape.Shout => BuildStar(w, h),
            BalloonShape.Thought => BuildThoughtCloud(w, h),
            _ => new EllipseGeometry(rect)
        };
        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// Silueta completa del bocadillo: cuerpo con el piquito fundido en un único
    /// contorno (unión booleana) para las formas de cuerpo sólido. Para las formas
    /// sin piquito de cuerpo sólido, o el bocadillo de pensamiento, devuelve el cuerpo
    /// tal cual (los globos del pensamiento van aparte, ver <see cref="BuildThoughtBubbles"/>).
    /// </summary>
    public static Geometry BuildOutline(BalloonShape shape, double width, double height, Point? tailLocal)
    {
        // La onomatopeya no tiene silueta: la dibuja OnomatopoeiaArt.
        if (shape == BalloonShape.Onomatopoeia)
        {
            return Geometry.Empty;
        }

        var body = BuildBody(shape, width, height);

        // Solo las formas de cuerpo sólido funden el piquito en la silueta.
        if (tailLocal is { } tail && shape is BalloonShape.Oval or BalloonShape.Rounded or BalloonShape.Rect
            && BuildTailTriangle(width, height, tail) is { } triangle)
        {
            var combined = Geometry.Combine(body, triangle, GeometryCombineMode.Union, null);
            combined.Freeze();
            return combined;
        }

        return body;
    }

    /// <summary>
    /// Globos del bocadillo de pensamiento hacia <paramref name="tailLocal"/>, o
    /// <c>null</c> si la forma no es de pensamiento o no hay punto de piquito fuera del cuerpo. Van
    /// como figuras separadas (esa es la convención del bocadillo de pensamiento).
    /// </summary>
    public static Geometry? BuildThoughtBubbles(BalloonShape shape, double width, double height, Point? tailLocal)
    {
        if (shape != BalloonShape.Thought || tailLocal is not { } tail)
        {
            return null;
        }

        return BuildBubbles(tail, Math.Max(1, width), Math.Max(1, height));
    }

    /// <summary>
    /// Triángulo del piquito, con la base anclada dentro del cuerpo para que la unión
    /// con la silueta sea limpia. <c>null</c> si el piquito es degenerado.
    /// </summary>
    private static Geometry? BuildTailTriangle(double width, double height, Point tail)
    {
        var w = Math.Max(1, width);
        var h = Math.Max(1, height);
        var center = new Point(w / 2, h / 2);

        var dx = tail.X - center.X;
        var dy = tail.Y - center.Y;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1)
        {
            return null;
        }

        var ux = dx / len;
        var uy = dy / len;

        // La base se ancla dentro del cuerpo (factor < 1) para que solape con él y la
        // unión no deje una costura; el vértice es la punta del piquito.
        var baseAnchor = new Point(center.X + ux * (w / 2) * 0.7, center.Y + uy * (h / 2) * 0.7);
        var baseHalf = Math.Max(6, Math.Min(w, h) * 0.16);
        var perpX = -uy;
        var perpY = ux;
        var b1 = new Point(baseAnchor.X + perpX * baseHalf, baseAnchor.Y + perpY * baseHalf);
        var b2 = new Point(baseAnchor.X - perpX * baseHalf, baseAnchor.Y - perpY * baseHalf);

        var figure = new PathFigure { StartPoint = b1, IsClosed = true, IsFilled = true };
        figure.Segments.Add(new LineSegment(tail, true));
        figure.Segments.Add(new LineSegment(b2, true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// Letras de una onomatopeya como geometría, estiradas hasta llenar la caja (o la
    /// parte central del fondo). Vacía si no hay texto.
    /// </summary>
    public static Geometry BuildWord(
        string text, string fontFamily, double width, double height,
        OnomatopoeiaBackdrop backdrop, LetterEffect effect)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Geometry.Empty;
        }

        var typeface = new Typeface(new FontFamily(fontFamily), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var glyphs = effect == LetterEffect.None
            ? BuildPlainText(text.Trim(), typeface)
            : BuildLetters(text.Trim(), typeface, effect);
        var ink = glyphs.Bounds;
        if (ink.IsEmpty || ink.Width <= 0 || ink.Height <= 0)
        {
            return Geometry.Empty;
        }

        var w = Math.Max(1, width);
        var h = Math.Max(1, height);
        var (fx, fy) = backdrop switch
        {
            OnomatopoeiaBackdrop.Burst => (0.66, 0.46),
            OnomatopoeiaBackdrop.Cloud => (0.68, 0.50),
            OnomatopoeiaBackdrop.Rays => (0.82, 0.60),
            OnomatopoeiaBackdrop.Spikes => (0.68, 0.48),
            OnomatopoeiaBackdrop.Hearts => (0.72, 0.54),
            _ => (0.94, 0.90)
        };

        var transform = new TransformGroup();
        transform.Children.Add(new TranslateTransform(-ink.X - ink.Width / 2, -ink.Y - ink.Height / 2));
        transform.Children.Add(new ScaleTransform(w * fx / ink.Width, h * fy / ink.Height));
        transform.Children.Add(new TranslateTransform(w / 2, h / 2));

        // La transformación va en la geometría para que no escale el grosor del contorno.
        glyphs.Transform = transform;
        glyphs.Freeze();
        return glyphs;
    }

    private static FormattedText Format(string text, Typeface typeface)
        => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 100, Brushes.Black, 1.0);

    private static Geometry BuildPlainText(string text, Typeface typeface)
    {
        var formatted = Format(text, typeface);
        formatted.MaxTextWidth = Math.Ceiling(formatted.WidthIncludingTrailingWhitespace) + 1;
        formatted.TextAlignment = System.Windows.TextAlignment.Center;
        return formatted.BuildGeometry(new Point(0, 0)).Clone();
    }

    /// <summary>Letra a letra, para poder mover, girar y escalar cada una.</summary>
    private static Geometry BuildLetters(string text, Typeface typeface, LetterEffect effect)
    {
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        var lines = text.Replace("\r", string.Empty).Split('\n');
        for (var line = 0; line < lines.Length; line++)
        {
            var letters = new List<FormattedText>();
            var enumerator = StringInfo.GetTextElementEnumerator(lines[line]);
            while (enumerator.MoveNext())
            {
                letters.Add(Format(enumerator.GetTextElement(), typeface));
            }

            var scales = new double[letters.Count];
            var total = 0.0;
            for (var i = 0; i < letters.Count; i++)
            {
                scales[i] = effect == LetterEffect.Scream
                    ? 0.7 + 0.8 * i / Math.Max(1, letters.Count - 1)
                    : 1;
                total += letters[i].WidthIncludingTrailingWhitespace * scales[i];
            }

            var x = -total / 2;
            for (var i = 0; i < letters.Count; i++)
            {
                var advance = letters[i].WidthIncludingTrailingWhitespace;
                var baseline = letters[i].Baseline;
                var center = x + advance * scales[i] / 2;
                var t = total > 0 ? center / (total / 2) : 0; // -1 (izquierda) a 1 (derecha)

                var (offset, angle) = effect switch
                {
                    LetterEffect.Scream => (i % 2 == 0 ? -7.0 : 7.0, i % 2 == 0 ? -7.0 : 6.0),
                    LetterEffect.Arc => (t * t * 55, t * 28),
                    LetterEffect.Shake => (i % 2 == 0 ? -9.0 : 8.0, i % 3 == 0 ? -9.0 : i % 3 == 1 ? 8.0 : -3.0),
                    LetterEffect.Wave => (Math.Sin(i * 1.3) * 18, Math.Cos(i * 1.3) * 11),
                    _ => (0.0, 0.0)
                };

                var transform = new TransformGroup();
                transform.Children.Add(new TranslateTransform(-advance / 2, -baseline));
                transform.Children.Add(new ScaleTransform(scales[i], scales[i]));
                transform.Children.Add(new RotateTransform(angle, 0, -baseline * scales[i] / 3));
                transform.Children.Add(new TranslateTransform(center, line * 120 + offset));

                var glyph = letters[i].BuildGeometry(new Point(0, 0)).Clone();
                glyph.Transform = transform;
                group.Children.Add(glyph);
                x += advance * scales[i];
            }
        }
        return group;
    }

    /// <summary>Copias desplazadas de las letras que forman el relieve 3D.</summary>
    public static Geometry BuildShadow(Geometry word, double width, double height)
    {
        if (word.IsEmpty())
        {
            return Geometry.Empty;
        }

        var depth = Math.Max(4, Math.Min(width, height) * 0.07);
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        var steps = (int)Math.Ceiling(depth / 1.5);
        for (var i = 1; i <= steps; i++)
        {
            var offset = depth * i / steps;
            var copy = word.Clone();
            var transform = new TransformGroup();
            transform.Children.Add(copy.Transform);
            transform.Children.Add(new TranslateTransform(offset, offset));
            copy.Transform = transform;
            group.Children.Add(copy);
        }
        group.Freeze();
        return group;
    }

    public static Geometry BuildBackdrop(OnomatopoeiaBackdrop backdrop, double width, double height)
        => backdrop switch
        {
            OnomatopoeiaBackdrop.Burst => BuildBurst(width, height),
            OnomatopoeiaBackdrop.Cloud => BuildCloud(width, height),
            OnomatopoeiaBackdrop.Rays => BuildRays(width, height),
            OnomatopoeiaBackdrop.Spikes => BuildSpikes(width, height),
            OnomatopoeiaBackdrop.Hearts => BuildHearts(width, height),
            _ => Geometry.Empty
        };

    /// <summary>Nube: un óvalo central rodeado de bultos, fundidos en un solo contorno.</summary>
    private static Geometry BuildCloud(double width, double height)
    {
        var rx = Math.Max(1, width) / 2;
        var ry = Math.Max(1, height) / 2;
        var center = new Point(rx, ry);
        Geometry cloud = new EllipseGeometry(center, rx * 0.74, ry * 0.72);
        const int puffs = 11;
        for (var i = 0; i < puffs; i++)
        {
            var angle = 2 * Math.PI * i / puffs;
            var puff = new EllipseGeometry(
                new Point(rx + Math.Cos(angle) * rx * 0.73, ry + Math.Sin(angle) * ry * 0.70),
                rx * 0.27, ry * 0.30);
            cloud = Geometry.Combine(cloud, puff, GeometryCombineMode.Union, null);
        }
        cloud.Freeze();
        return cloud;
    }

    /// <summary>Muchos pinchos cortos y desiguales.</summary>
    private static Geometry BuildSpikes(double width, double height)
    {
        var rx = Math.Max(1, width) / 2;
        var ry = Math.Max(1, height) / 2;
        double[] tips = { 1.0, 0.88, 0.96, 0.83, 0.93 };
        const int spikes = 34;
        var points = new Point[spikes * 2];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = Math.PI * i / spikes;
            var radius = i % 2 == 0 ? tips[i / 2 % tips.Length] : 0.74;
            points[i] = new Point(rx + Math.Cos(angle) * rx * radius, ry + Math.Sin(angle) * ry * radius);
        }
        var figure = new PathFigure { StartPoint = points[0], IsClosed = true, IsFilled = true };
        figure.Segments.Add(new PolyLineSegment(points[1..], true));
        var geometry = new PathGeometry(new[] { figure });
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Corazones de varios tamaños repartidos alrededor de las letras.</summary>
    private static Geometry BuildHearts(double width, double height)
    {
        var w = Math.Max(1, width);
        var h = Math.Max(1, height);
        var unit = Math.Min(w, h);
        // Centro (fracción de la caja), tamaño (fracción del lado menor) e inclinación.
        (double X, double Y, double Size, double Angle)[] hearts =
        {
            (0.08, 0.22, 0.30, -20), (0.30, 0.08, 0.17, 10), (0.74, 0.07, 0.22, -8),
            (0.94, 0.30, 0.34, 18), (0.90, 0.84, 0.20, -15), (0.62, 0.93, 0.15, 12),
            (0.13, 0.82, 0.25, 15)
        };

        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var (x, y, size, angle) in hearts)
        {
            // Corazón de lado 1 centrado en el origen.
            var figure = new PathFigure { StartPoint = new Point(0, -0.22), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new BezierSegment(new Point(0.18, -0.62), new Point(0.72, -0.30), new Point(0.42, 0.10), true));
            figure.Segments.Add(new LineSegment(new Point(0, 0.48), true));
            figure.Segments.Add(new LineSegment(new Point(-0.42, 0.10), true));
            figure.Segments.Add(new BezierSegment(new Point(-0.72, -0.30), new Point(-0.18, -0.62), new Point(0, -0.22), true));

            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(size * unit, size * unit));
            transform.Children.Add(new RotateTransform(angle));
            transform.Children.Add(new TranslateTransform(x * w, y * h));
            group.Children.Add(new PathGeometry(new[] { figure }) { Transform = transform });
        }
        group.Freeze();
        return group;
    }

    /// <summary>Rayos que salen del centro hacia el borde de la caja.</summary>
    private static Geometry BuildRays(double width, double height)
    {
        var rx = Math.Max(1, width) / 2;
        var ry = Math.Max(1, height) / 2;
        const int rays = 18;
        var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
        for (var i = 0; i < rays; i++)
        {
            var angle = 2 * Math.PI * i / rays;
            var length = i % 2 == 0 ? 1.0 : 0.82;
            Point At(double a, double r) => new(rx + Math.Cos(a) * rx * r, ry + Math.Sin(a) * ry * r);
            var figure = new PathFigure { StartPoint = At(angle - 0.13, length), IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment(At(angle + 0.13, length), true));
            figure.Segments.Add(new LineSegment(new Point(rx, ry), true));
            geometry.Figures.Add(figure);
        }
        geometry.Freeze();
        return geometry;
    }

    /// <summary>Estallido de puntas irregulares que ocupa la caja.</summary>
    private static Geometry BuildBurst(double width, double height)
    {
        var rx = Math.Max(1, width) / 2;
        var ry = Math.Max(1, height) / 2;
        // Longitudes fijas (no aleatorias): el dibujo no cambia al redibujar o exportar.
        double[] tips = { 1.0, 0.86, 0.97, 0.82, 1.0, 0.9, 0.95, 0.84, 1.0, 0.88, 0.98, 0.8, 0.94, 0.9 };

        var points = new Point[tips.Length * 2];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = Math.PI * i / tips.Length - Math.PI / 2;
            var radius = i % 2 == 0 ? tips[i / 2] : 0.68;
            points[i] = new Point(rx + Math.Cos(angle) * rx * radius, ry + Math.Sin(angle) * ry * radius);
        }

        var figure = new PathFigure { StartPoint = points[0], IsClosed = true, IsFilled = true };
        figure.Segments.Add(new PolyLineSegment(points[1..], true));
        var geometry = new PathGeometry(new[] { figure });
        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// Contorno de nube del bocadillo de pensamiento: arcos abombados alrededor de un
    /// óvalo interior, de modo que los bultos no se salen de la caja.
    /// </summary>
    private static Geometry BuildThoughtCloud(double w, double h)
    {
        const double arcRadius = 0.6;  // Radio de cada arco respecto a su cuerda.
        const double arcDepth = 0.27;  // Lo que sobresale un arco con ese radio.

        var rx = w / 2;
        var ry = h / 2;
        var perimeter = Math.PI * (3 * (rx + ry) - Math.Sqrt((3 * rx + ry) * (rx + 3 * ry)));
        var count = Math.Clamp((int)Math.Round(perimeter / (Math.Min(w, h) * 0.32)), 9, 24);
        var depth = arcDepth * perimeter / count * 0.9;
        var innerX = Math.Max(1, rx - depth);
        var innerY = Math.Max(1, ry - depth);

        // Puntos a igual distancia sobre el óvalo (no a igual ángulo), para que los
        // bultos midan lo mismo aunque el bocadillo sea muy alargado.
        const int samples = 360;
        var outline = new Point[samples + 1];
        var lengths = new double[samples + 1];
        for (var i = 0; i <= samples; i++)
        {
            var angle = 2 * Math.PI * i / samples;
            outline[i] = new Point(rx + Math.Cos(angle) * innerX, ry + Math.Sin(angle) * innerY);
            lengths[i] = i == 0 ? 0 : lengths[i - 1] + (outline[i] - outline[i - 1]).Length;
        }

        var figure = new PathFigure { StartPoint = outline[0], IsClosed = true, IsFilled = true };
        var previous = outline[0];
        var sample = 0;
        for (var i = 1; i <= count; i++)
        {
            while (sample < samples && lengths[sample] < lengths[samples] * i / count)
            {
                sample++;
            }

            var next = outline[sample];
            var radius = (next - previous).Length * arcRadius;
            figure.Segments.Add(new ArcSegment(next, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true));
            previous = next;
        }

        return new PathGeometry(new[] { figure });
    }

    private static Geometry BuildStar(double w, double h)
    {
        var cx = w / 2;
        var cy = h / 2;
        var rx = w / 2;
        var ry = h / 2;
        const int spikes = 12;

        var figure = new PathFigure { IsClosed = true, IsFilled = true };
        for (var i = 0; i < spikes * 2; i++)
        {
            var angle = Math.PI * i / spikes - Math.PI / 2;
            var outer = i % 2 == 0;
            var scaleX = outer ? rx : rx * 0.72;
            var scaleY = outer ? ry : ry * 0.72;
            var point = new Point(cx + Math.Cos(angle) * scaleX, cy + Math.Sin(angle) * scaleY);
            if (i == 0)
            {
                figure.StartPoint = point;
            }
            else
            {
                figure.Segments.Add(new LineSegment(point, true));
            }
        }

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }

    /// <summary>
    /// Cadena de globos desde el borde del óvalo hasta la punta: juntos, cada vez más
    /// pequeños y tantos como quepan, para que no se separen al alargar el piquito.
    /// </summary>
    private static Geometry? BuildBubbles(Point tail, double w, double h)
    {
        var center = new Point(w / 2, h / 2);
        var toTail = tail - center;

        // Fracción del recorrido centro-punta en la que se cruza el borde del óvalo.
        var inside = Math.Sqrt(Math.Pow(toTail.X / (w / 2), 2) + Math.Pow(toTail.Y / (h / 2), 2));
        if (inside <= 1)
        {
            return null;
        }

        var edge = center + toTail / inside;
        var direction = tail - edge;
        var distance = direction.Length;
        direction.Normalize();

        var big = Math.Max(3, Math.Min(w, h) * 0.12);
        var small = big * 0.4;
        const double spacing = 1.2; // Paso entre globos respecto a su diámetro medio.

        // El recorrido acaba en el borde exterior del último globo, centrado en la punta.
        var length = distance + small;
        var count = Math.Clamp((int)Math.Round(length / ((big + small) * spacing)), 3, 10);
        var scale = length / (count * (big + small) * spacing);
        var gap = (big + small) * scale * (spacing - 1);

        var group = new GeometryGroup();
        var along = 0.0;
        for (var i = 0; i < count; i++)
        {
            var r = (big + (small - big) * i / (count - 1)) * scale;
            along += gap + r;
            var p = edge + direction * along;
            group.Children.Add(new EllipseGeometry(p, r, r));
            along += r;
        }
        group.Freeze();
        return group;
    }
}
