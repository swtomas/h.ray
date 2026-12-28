using System.Drawing;

static class Typography
{
    public static Font Create(float size, bool strong = false)
    {
        return new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size);
    }
}
