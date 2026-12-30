using System.Drawing.Drawing2D;

namespace TrayTransfer.WinForms;

internal static class DrawingPaths
{
    public static void DrawInput(Graphics graphics,Size size,bool focused)
    {
        if(size.Width<3 || size.Height<3) return;
        graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=Rounded(new RectangleF(1,1,size.Width-2,size.Height-2),8);
        using var fill=new SolidBrush(Palette.Input);
        using var border=new Pen(focused?Palette.Cyan:Palette.Border);
        graphics.FillPath(fill,path);
        graphics.DrawPath(border,path);
    }

    public static GraphicsPath Rounded(RectangleF box,float radius)
    {
        var path=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(box.Width,box.Height));
        path.AddArc(box.X,box.Y,d,d,180,90); path.AddArc(box.Right-d,box.Y,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90); path.AddArc(box.X,box.Bottom-d,d,d,90,90);
        path.CloseFigure(); return path;
    }
}
