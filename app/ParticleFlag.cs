using System.Drawing.Drawing2D;
using System.Numerics;
using static System.Math;

static class Flags
{
    const int First = 0x1f1e6;
    public static Bitmap Load(string code)
    {
        if (code?.Length != 2 || !code.All(char.IsAsciiLetterUpper)) return null;
        string name = $"{First + code[0] - 'A':x}-{First + code[1] - 'A':x}.png";
        string path = Path.Combine(AppContext.BaseDirectory, "flags", name);
        return File.Exists(path) ? new Bitmap(path) : null;
    }

    public static (string Code, string Title) Split(string title)
    {
        int i = 0;
        foreach (var rune in title.EnumerateRunes())
        {
            if (rune.Value is >= First and < First + 26 && i + 4 <= title.Length && char.IsSurrogatePair(title, i + 2))
            {
                int second = char.ConvertToUtf32(title, i + 2) - First;
                if (second is >= 0 and < 26)
                    return (new string([(char)('A' + rune.Value - First), (char)('A' + second)]), title.Remove(i, 4).Trim());
            }
            i += rune.Utf16SequenceLength;
        }
        return (null, title);
    }
}

sealed class ParticleFlag
{
    struct Dot
    {
        public Vector2 Home, Offset, Velocity;
        public float Delay;
        public Color Color, Previous;
    }

    Dot[] dots = [];
    string country;
    Size area;
    float pitch;
    readonly Stopwatch animation = new();
    long lastFrame;
    public bool Moving { get; private set; }
    bool collapsing;

    public void Prepare(Size size, string code)
    {
        if (area == size && country == code) return;
        if (code == null)
        {
            if (country != null) { collapsing = true; animation.Restart(); }
            country = null;
            area = size;
            return;
        }
        bool animate = country != code;
        bool replace = country != null && animate && area == size;
        collapsing = false;
        area = size;
        country = code;
        using var flag = Flags.Load(code);
        float width = Max(1, Min(size.Width - 24, size.Height * 1.36f));
        int columns = Clamp((int)(width / 5), 22, 84);
        int rows = (int)Round(columns * 2 / 3f);
        pitch = width / columns;
        var grid = new List<Dot>(columns * rows);
        for (int j = 0; j < rows; j++)
        for (int i = 0; i < columns; i++)
        {
            float u = (i + .5f) / columns, v = (j + .5f) / rows;
            // The supplied square flag images have transparent horizontal margins.
            var color = flag?.GetPixel((int)(flag.Width * u), (int)(flag.Height * (.125f + .75f * v))) ?? Color.DimGray;

            grid.Add(new Dot
            {
                Home = new(size.Width * .5f + width * (u - .5f), InputField.TopMargin + 1 + (j + .405f) * pitch),
                Delay = (u * .72f + v * .28f) * 780 + 35 * MathF.Sin(8 * v + u * 4),
                Color = color.A < 100 ? Color.Transparent : Color.FromArgb(Max(36, (int)color.R), Max(36, (int)color.G), Max(36, (int)color.B))
            });
        }
        var next = grid.ToArray();
        // Twemoji leaves transparent rows above some flags. Align the first visible row.
        int first = Array.FindIndex(next, d => d.Color.A != 0);
        if (first >= columns)
            foreach (ref var dot in next.AsSpan()) dot.Home.Y -= first / columns * pitch;
        if (replace && dots.Length == next.Length)
            for (int i = 0; i < next.Length; i++)
            {
                next[i].Previous = dots[i].Color;
                next[i].Offset = dots[i].Offset;
                next[i].Velocity = dots[i].Velocity;
            }
        dots = next;
        if (animate) animation.Restart();
        lastFrame = animation.ElapsedMilliseconds;
        Moving = true;
    }

    public void Draw(Graphics g, Point? pointer)
    {
        long now = animation.ElapsedMilliseconds;
        if (collapsing && now >= 700) { dots = []; collapsing = false; }
        if (dots.Length == 0) { Moving = false; return; }
        float dt = Clamp((now - lastFrame) / 1000f, 0, .034f);
        lastFrame = now;
        float range = Clamp(pitch * 10, 23, 72);
        Moving = false;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Color.White);
        foreach (ref var dot in dots.AsSpan())
        {
            if (dot.Color.A == 0 && dot.Previous.A == 0) continue;
            float t = Clamp((now - dot.Delay) / 460f, 0, 1);
            if (t < 1) Moving = true;
            if (collapsing)
            {
                var center = new Vector2(area.Width, area.Height) * .5f;
                var delta = dot.Home - center;
                float depth = Clamp((now - delta.Length() / (pitch * 42) * 200) / 480f, 0, 1);
                float scale = 1 - depth * depth * (3 - 2 * depth);
                float r = pitch * .405f * scale;
                var pos = center + (delta + dot.Offset) * (.28f + scale * .72f);
                brush.Color = dot.Color;
                if (r > .05f) g.FillEllipse(brush, pos.X - r, pos.Y - r, 2 * r, 2 * r);
                continue;
            }
            if (t == 0 && dot.Previous.IsEmpty) continue;
            Vector2 force = default;
            if (pointer is { } p)
            {
                var delta = dot.Home + dot.Offset - new Vector2(p.X, p.Y);
                float distance = delta.Length();
                if (distance < range)
                {
                    float repulsion = 1 - distance / range;
                    force = (distance < .01f ? Vector2.UnitX : delta / distance) * (range * 2.2f * repulsion * repulsion);
                }
            }
            // Damped spring. Small steps keep the response stable on slow frames.
            if (force != default || dot.Offset != default)
            {
                for (int step = 0; step < 3; step++)
                {
                    dot.Velocity += ((force - dot.Offset) * 245 - dot.Velocity * 22) * (dt / 3);
                    dot.Offset += dot.Velocity * (dt / 3);
                }
                if (dot.Velocity.LengthSquared() > .04f || (force - dot.Offset).LengthSquared() > .001f)
                    Moving = true;
                else if (force == default) dot.Velocity = dot.Offset = default;
            }
            float wave = t == 1 ? 0 : MathF.Sin(t * MathF.PI);
            float radius = pitch * .405f * (1 - MathF.Pow(1 - t, 3) + .4f * wave);
            var position = dot.Home + dot.Offset;
            if (!dot.Previous.IsEmpty && t < 1)
            {
                radius = pitch * .405f * (1 - wave * .42f);
                int Blend(int a, int b) => (int)(a + (b - a) * t);
                var a = dot.Previous; var b = dot.Color;
                brush.Color = Color.FromArgb(Blend(a.A, b.A), Blend(a.R, b.R), Blend(a.G, b.G), Blend(a.B, b.B));
            }
            else brush.Color = dot.Color;
            g.FillEllipse(brush, position.X - radius, position.Y - radius - wave * pitch * 2, radius * 2, radius * 2);
        }
    }
}
