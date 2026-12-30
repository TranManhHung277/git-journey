namespace TrayTransfer.WinForms;

internal sealed class RoundedInput : Panel
{
    public RoundedInput(Control editor,int width,int height)
    {
        DoubleBuffered=true;
        ResizeRedraw=true;
        Size=new Size(width,height);
        Padding=new Padding(10,8,10,8);
        editor.Dock=DockStyle.Fill;
        Controls.Add(editor);
        editor.GotFocus+=(_,_)=>Invalidate();
        editor.LostFocus+=(_,_)=>Invalidate();
        Click+=(_,_)=>editor.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        DrawingPaths.DrawInput(e.Graphics,ClientSize,ContainsFocus);
    }
}
