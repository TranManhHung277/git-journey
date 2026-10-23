using System.Drawing.Drawing2D;
namespace TrayTransfer.WinForms;
public sealed class TrayView : Control
{
    public int Rows { get; set; } = 4;
    public int Columns { get; set; } = 6;
    public HashSet<int> Occupied { get; } = [];
    public int Active { get; set; } = -1;
    public TrayView() { DoubleBuffered=true; Dock=DockStyle.Fill; MinimumSize=new Size(180,180); }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        float w=(float)ClientSize.Width/Columns, h=(float)ClientSize.Height/Rows;
        for(int i=0;i<Rows*Columns;i++) {
            var box=new RectangleF(i%Columns*w+2,i/Columns*h+2,Math.Max(1,w-4),Math.Max(1,h-4));
            using var brush=new SolidBrush(Occupied.Contains(i)?Color.FromArgb(25,140,110):Color.FromArgb(60,70,85));
            e.Graphics.FillRectangle(brush,box);
            if(i==Active) { using var pen=new Pen(Color.Gold,3); e.Graphics.DrawRectangle(pen,box.X,box.Y,box.Width,box.Height); }
            if(w>25 && h>18) e.Graphics.DrawString((i+1).ToString(),Font,Brushes.White,box.Location);
        }
    }
}
