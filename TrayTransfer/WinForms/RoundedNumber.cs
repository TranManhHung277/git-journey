using System.Drawing.Drawing2D;

namespace TrayTransfer.WinForms;

internal sealed class RoundedNumber : UserControl
{
    readonly NumericUpDown editor=new() {
        BorderStyle=BorderStyle.None, TextAlign=HorizontalAlignment.Center,
        BackColor=Palette.Input, ForeColor=Color.WhiteSmoke
    };
    readonly Panel viewport=new();

    public decimal Minimum { get=>editor.Minimum; set=>editor.Minimum=value; }
    public decimal Maximum { get=>editor.Maximum; set=>editor.Maximum=value; }
    public int DecimalPlaces { get=>editor.DecimalPlaces; set=>editor.DecimalPlaces=value; }
    public decimal Value { get=>editor.Value; set=>editor.Value=value; }

    public RoundedNumber()
    {
        DoubleBuffered=true;
        TabStop=false;
        Height=38;
        viewport.BackColor=editor.BackColor;
        viewport.Controls.Add(editor);
        Controls.Add(viewport);
        Controls.Add(Adjust("−",DockStyle.Left,editor.DownButton));
        Controls.Add(Adjust("+",DockStyle.Right,editor.UpButton));
        Padding=new Padding(4);
        Enter+=(_,_)=>Invalidate();
        Leave+=(_,_)=>Invalidate();
        EnabledChanged+=(_,_)=>Invalidate();
    }

    Button Adjust(string text,DockStyle side,Action change)
    {
        var button=new Button {
            Text=text, Dock=side, Width=26, FlatStyle=FlatStyle.Flat,
            BackColor=Palette.Teal, ForeColor=Color.White,
            AccessibleName=side==DockStyle.Left?"Decrease":"Increase", TabStop=false
        };
        button.FlatAppearance.BorderSize=0;
        button.Click+=(_,_)=> { editor.Focus(); change(); };
        return button;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if(viewport is null) return;
        // Clip the native arrows while retaining localized editing and keyboard stepping.
        int inset=Padding.Left+Controls.OfType<Button>().Sum(b=>b.Width)/2;
        viewport.SetBounds(inset,(Height-editor.Height)/2,Math.Max(1,Width-2*inset),editor.Height);
        editor.Width=viewport.Width+SystemInformation.VerticalScrollBarWidth+2;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(Width<3 || Height<3) return;
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using var path=DrawingPaths.Rounded(new RectangleF(1,1,Width-2,Height-2),8);
        using var fill=new SolidBrush(editor.BackColor);
        using var border=new Pen(ContainsFocus?Palette.Cyan:Palette.Border);
        e.Graphics.FillPath(fill,path);
        e.Graphics.DrawPath(border,path);
    }
}
