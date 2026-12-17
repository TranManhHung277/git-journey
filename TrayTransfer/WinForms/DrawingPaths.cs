using System.Drawing.Drawing2D;

namespace TrayTransfer.WinForms;

internal static class DrawingPaths
{
    public static GraphicsPath Rounded(RectangleF box,float radius)
    {
        var path=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(box.Width,box.Height));
        path.AddArc(box.X,box.Y,d,d,180,90); path.AddArc(box.Right-d,box.Y,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90); path.AddArc(box.X,box.Bottom-d,d,d,90,90);
        path.CloseFigure(); return path;
    }
}
