using System.Drawing.Drawing2D;
namespace TrayTransfer.WinForms;
public sealed class TrayView : Control
{
    public int Rows { get; set; } = 4;
    public int Columns { get; set; } = 6;
    public HashSet<int> Occupied { get; } = [];
    public int Active { get; set; } = -1;
    public TrayView() { DoubleBuffered=true; Dock=DockStyle.Fill; MinimumSize=new Size(180,180); }
    static GraphicsPath Rounded(RectangleF box,float radius)
    {
        var path=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(box.Width,box.Height));
        path.AddArc(box.X,box.Y,d,d,180,90); path.AddArc(box.Right-d,box.Y,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90); path.AddArc(box.X,box.Bottom-d,d,d,90,90);
        path.CloseFigure(); return path;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(32,32,32));
        float width=Math.Max(1,ClientSize.Width-30), height=Math.Max(1,ClientSize.Height-30);
        var frame=new RectangleF(15,15,width,height);
        using(var path=Rounded(frame,18)) { using var fill=new SolidBrush(Color.FromArgb(0,83,80)); using var border=new Pen(Color.FromArgb(41,171,190),2); g.FillPath(fill,path); g.DrawPath(border,path); }
        var inner=RectangleF.Inflate(frame,-10,-10);
        using(var path=Rounded(inner,12)) { using var pen=new Pen(Color.FromArgb(64,145,172)); g.DrawPath(pen,path); }
        float w=Math.Max(1,(inner.Width-12)/Columns), h=Math.Max(1,(inner.Height-12)/Rows);
        using var text=new SolidBrush(Color.WhiteSmoke);
        for(int i=0;i<Rows*Columns;i++) {
            var box=new RectangleF(inner.X+6+i%Columns*w+2,inner.Y+6+i/Columns*h+2,Math.Max(1,w-4),Math.Max(1,h-4));
            using var path=Rounded(box,6);
            using var brush=new SolidBrush(Occupied.Contains(i)?Color.FromArgb(43,151,105):Color.FromArgb(51,96,145));
            using var pen=new Pen(i==Active?Color.FromArgb(255,184,52):Color.FromArgb(112,197,190),i==Active?3:1);
            g.FillPath(brush,path); g.DrawPath(pen,path);
            if(w>25 && h>18) g.DrawString((i+1).ToString(),Font,text,box.Location);
        }
    }
}
