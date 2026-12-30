using TrayTransfer.Core;

namespace TrayTransfer.WinForms;

internal sealed class AxisSelector : Button
{
    readonly ContextMenuStrip choices=new() {
        BackColor=Palette.Input, ForeColor=Color.White, ShowImageMargin=false,
        Renderer=new AxisRenderer()
    };
    public Axis SelectedAxis { get; private set; }=Axis.X;

    public AxisSelector()
    {
        Height=38;
        Anchor=AnchorStyles.Left|AnchorStyles.Right;
        FlatStyle=FlatStyle.Flat;
        BackColor=Palette.Input;
        ForeColor=Color.White;

        AccessibleRole=AccessibleRole.ButtonDropDown;
        foreach(var axis in Enum.GetValues<Axis>()) {
            var item=new ToolStripMenuItem(axis.ToString()) { AutoSize=false };
            item.Click+=(_,_)=>SelectAxis(axis);
            choices.Items.Add(item);
        }
        SelectAxis(SelectedAxis);
    }

    void SelectAxis(Axis axis)
    {
        SelectedAxis=axis;
        Text=$"{axis}  ▾";
        AccessibleName=$"Axis {axis}";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if(Width<3 || Height<3) return;
        e.Graphics.Clear(Parent?.BackColor??Palette.Panel);
        e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path=DrawingPaths.Rounded(new RectangleF(1,1,Width-2,Height-2),8);
        using var fill=new SolidBrush(ClientRectangle.Contains(PointToClient(MousePosition))?Palette.Teal:BackColor);
        using var outline=new Pen(Focused?Palette.Cyan:Palette.Border);
        e.Graphics.FillPath(fill,path);
        e.Graphics.DrawPath(outline,path);
        TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ForeColor,
            TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        choices.Font=Font;
        foreach(ToolStripItem item in choices.Items)
            item.Size=new Size(Math.Max(Width,80),Height);
        choices.Show(this,new Point(0,Height),ToolStripDropDownDirection.BelowRight);
        choices.Items[(int)SelectedAxis].Select();
    }

    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData is Keys.Down or (Keys.Alt|Keys.Down)) {
            PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing) choices.Dispose();
        base.Dispose(disposing);
    }

    sealed class AxisRenderer : ToolStripSystemRenderer
    {
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            using var brush=new SolidBrush(e.Item.Selected?Palette.Teal:Palette.Input);
            e.Graphics.FillRectangle(brush,new Rectangle(Point.Empty,e.Item.Size));
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor=Color.White;
            base.OnRenderItemText(e);
        }
    }
}
