using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

// Register for both native controls (GDI) and WinForms (GDI+) in this process only.
static class Typography
{
    [DllImport("gdi32.dll")]
    static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, out uint count);
    static readonly PrivateFontCollection fonts = new PrivateFontCollection();
    static readonly FontFamily regular, bold;
    static Typography()
    {
        foreach (string weight in new[] { "Regular", "Bold" })
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Onest-" + weight + ".ttf"))
            {
                if (stream == null) continue;
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    var bytes = buffer.ToArray();
                    // GDI+ needs the font bytes to stay pinned for the lifetime of the collection.
                    var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                    var address = pinned.AddrOfPinnedObject();
                    uint count;
                    AddFontMemResourceEx(address, (uint)bytes.Length, IntPtr.Zero, out count);
                    fonts.AddMemoryFont(address, bytes.Length);
                }
            }
        }
        foreach (var family in fonts.Families)
        {
            if (family.Name == "Onest") regular = family;
            if (family.Name == "Onest Bold") bold = family;
        }
    }
    public static Font Create(float size, bool strong = false)
    {
        if (strong && bold != null) return new Font(bold, size);
        return new Font(regular ?? SystemFonts.MessageBoxFont.FontFamily, size, strong ? FontStyle.Bold : FontStyle.Regular);
    }
}
