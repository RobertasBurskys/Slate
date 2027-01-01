using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
class IconBuilder
{
    public static void Main()
    {
        using(var b=new Bitmap(64,64))
        using(var g=Graphics.FromImage(b))
        using(var s=File.Create("Slate.ico"))
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(15,20,29));
            g.TranslateTransform(8,6);g.ScaleTransform(2,2);
            g.FillPolygon(new SolidBrush(Color.FromArgb(104,144,255)),new[]{new Point(0,13),new Point(6,7),new Point(6,20),new Point(0,26)});
            g.FillPolygon(new SolidBrush(Color.FromArgb(132,177,255)),new[]{new Point(9,6),new Point(15,0),new Point(15,16),new Point(9,22)});
            g.FillPolygon(new SolidBrush(Color.FromArgb(176,209,255)),new[]{new Point(18,9),new Point(24,3),new Point(24,11),new Point(18,17)});
            using(Icon i=Icon.FromHandle(b.GetHicon())) i.Save(s);
        }
    }
}
