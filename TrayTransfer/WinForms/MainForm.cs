using TrayTransfer.Core;
namespace TrayTransfer.WinForms;
public sealed class MainForm : Form
{
    readonly string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrayTransfer");
    readonly IMotionController controller=new SimulatedController();
    readonly FileLogger logger;
    readonly ModelStore store;
    readonly Machine machine;
    Recipe recipe=new();
    string? loadedName;
    readonly Panel pageHost=new(){Dock=DockStyle.Fill};
    readonly FlowLayoutPanel navigation=new(){Dock=DockStyle.Top,Height=54,Padding=new Padding(12,6,12,6),WrapContents=false,BackColor=Palette.Input};
    readonly Dictionary<Button,Panel> pages=[];
    readonly Label status=new(){Dock=DockStyle.Top,Height=48,TextAlign=ContentAlignment.MiddleLeft};
    readonly Label modelLabel=new(){AutoSize=true};
    readonly Dictionary<Axis,Label> positions=[];
    readonly RichTextBox terminal=new() {
        ReadOnly=true, Dock=DockStyle.Fill, BorderStyle=BorderStyle.None,
        ScrollBars=RichTextBoxScrollBars.Vertical, DetectUrls=false,
        BackColor=Palette.Input, ForeColor=Color.WhiteSmoke, AccessibleName="Event log"
    };
    readonly TextBox alarms=new(){Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
    readonly TrayView trayA=new(),trayB=new();
    readonly ListBox models=ModelList("Danh sách model"), sourceModels=ModelList("Model A"), targetModels=ModelList("Model B");
    readonly Label copyHint=new(){Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};
    readonly TextBox name=new(){BorderStyle=BorderStyle.None,Text="MODEL-01"};
    readonly Dictionary<string,RoundedNumber> fields=[];
    readonly RoundedNumber[,] points=new RoundedNumber[6,6];
    readonly List<Control> idleControls=[];
    readonly System.Windows.Forms.Timer refresh=new(){Interval=150};
    Task? running;
    bool closing;
    public MainForm()
    {
        logger=new(data+"/logs"); store=new(data); machine=new(controller,logger);
        Text="TRAY TRANSFER • SIMULATION"; Size=new Size(1450,900); MinimumSize=new Size(1100,720);
        BackColor=Palette.Canvas; ForeColor=Color.WhiteSmoke; Font=new Font("Segoe UI",10);
        status.BackColor=Palette.Header; status.ForeColor=Color.FromArgb(103,205,239); status.Font=new Font("Segoe UI",10,FontStyle.Bold);
        Controls.Add(pageHost); Controls.Add(navigation); Controls.Add(status);
        BuildMain(); BuildManual(); BuildSettings(); BuildModels(); BuildLogs(); StyleControls(this); Apply(recipe);
        refresh.Tick+=(_,_)=> { status.Text=$"   SIMULATION   |   {machine.State}   |   Model: {recipe.Name}   |   {DateTime.Now:HH:mm:ss}";
            foreach(var (axis,label) in positions) label.Text=$"{machine.Position(axis):0.00} {(axis<=Axis.Z?"mm":"°")}";
            foreach(var c in idleControls) c.Enabled=running is null && !machine.IsBusy && machine.State==MachineState.Idle;
            if(logger.WriteError is {} error) status.Text+="   |   LOG ERROR: "+error;
        }; refresh.Start();
        Shown+=async (_,_)=>await Guard(RefreshModels);
        FormClosing+=OnClosing;
    }
    Panel Page(string title)
    {
        var page=new Panel { Dock=DockStyle.Fill, BackColor=BackColor, ForeColor=ForeColor, Visible=false };
        var button=new Button {
            Text=title, AutoSize=true, MinimumSize=new Size(100,38), Margin=new Padding(3,1,3,1),
            FlatStyle=FlatStyle.Flat, Font=new Font("Segoe UI",9,FontStyle.Bold),
            BackColor=Palette.Panel, ForeColor=Color.Gainsboro, UseVisualStyleBackColor=false
        };
        button.FlatAppearance.BorderColor=Palette.Border;
        button.FlatAppearance.MouseOverBackColor=Palette.Hover;
        button.Click+=(_,_)=>SelectPage(page);
        pages.Add(button,page); pageHost.Controls.Add(page); navigation.Controls.Add(button);
        if(pages.Count==1) SelectPage(page);
        return page;
    }
    void SelectPage(Panel selected)
    {
        foreach(var (button,page) in pages) {
            bool active=page==selected;
            page.Visible=active;
            button.BackColor=active?Palette.Teal:Palette.Panel;
            button.ForeColor=active?Color.White:Color.Gainsboro;
            button.FlatAppearance.BorderColor=active?Palette.Cyan:Palette.Border;
            button.AccessibleDescription=active?"Current page":"Switch to " + button.Text;
        }
        selected.BringToFront();
    }
    static Button StyledButton(string title)
    {
        var b=new Button(){Text=title,AutoSize=true,MinimumSize=new Size(100,40),BackColor=Palette.Teal,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(6)};
        b.FlatAppearance.BorderColor=Palette.Border; b.FlatAppearance.MouseOverBackColor=Palette.Hover;
        return b;
    }
    Button Button(string title,Func<Task> action,bool idle=true)
    {
        var b=StyledButton(title);
        b.Click+=async (_,_)=> { b.Enabled=false; await Guard(action); if(!IsDisposed) b.Enabled=true; };
        if(idle) idleControls.Add(b); return b;
    }
    void StyleControls(Control parent)
    {
        foreach(Control control in parent.Controls) {
            if(control is RoundedNumber) continue;
            if(control is TextBox or ListBox) {
                control.BackColor=Palette.Input; control.ForeColor=Color.WhiteSmoke;
                if(control is TextBox { BorderStyle: BorderStyle.Fixed3D } textBox) textBox.BorderStyle=BorderStyle.FixedSingle;
            }
            if(control is Button button) {
                void RoundButton() {
                    if(button.Width<2 || button.Height<2) return;
                    using var path=new System.Drawing.Drawing2D.GraphicsPath();
                    int d=8; var r=button.ClientRectangle; r.Width--; r.Height--;
                    path.AddArc(r.X,r.Y,d,d,180,90); path.AddArc(r.Right-d,r.Y,d,d,270,90);
                    path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); path.AddArc(r.X,r.Bottom-d,d,d,90,90); path.CloseFigure();
                    var old=button.Region; button.Region=new Region(path); old?.Dispose();
                }
                button.Resize+=(_,_)=>RoundButton(); RoundButton();
            }
            StyleControls(control);
        }
    }
    async Task Guard(Func<Task> action)
    { try { await action(); } catch(Exception ex) { logger.Write("UI/COMMAND ERROR",ex); Note("LỖI: "+ex.Message); alarms.AppendText($"{DateTime.Now:O} {ex}\r\n"); MessageBox.Show(this,ex.Message,"Lỗi",MessageBoxButtons.OK,MessageBoxIcon.Error); } }
    void Note(string message)
    {
        if(terminal.TextLength>60000) {
            int end=terminal.Text.IndexOf('\n',terminal.TextLength-30000);
            terminal.Select(0,end<0 ? terminal.TextLength-30000 : end+1);
            terminal.SelectedText=string.Empty;
        }
        terminal.Select(terminal.TextLength,0);
        terminal.SelectionColor=Color.FromArgb(154,215,241);
        terminal.SelectedText=$"{DateTime.Now:HH:mm:ss.fff}    ";
        terminal.SelectionColor=terminal.ForeColor;
        terminal.SelectedText=message+"\n";
        terminal.ScrollToCaret();
    }
    Panel EventLog()
    {
        var inset=new Panel { Dock=DockStyle.Fill, Padding=new Padding(16,18,12,10), BackColor=PanelColor };
        inset.Controls.Add(terminal);
        inset.Resize+=(_,_)=>inset.Invalidate();
        inset.Paint+=(_,e)=> {
            if(inset.Width<24 || inset.Height<32) return;
            using var path=DrawingPaths.Rounded(new RectangleF(1,8,inset.Width-2,inset.Height-9),10);
            using var fill=new SolidBrush(terminal.BackColor);
            using var outline=new Pen(Palette.Border);
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(fill,path);
            e.Graphics.DrawPath(outline,path);
        };
        return Section("EVENT LOG",Cyan,inset);
    }
    static readonly Color PanelColor=Palette.Panel;
    static readonly Color Cyan=Palette.Cyan;
    static readonly Color Amber=Color.FromArgb(255,185,76);
    Panel Section(string title,Color accent,Control content)
    {
        var panel=new Panel { Dock=DockStyle.Fill, BackColor=PanelColor, Padding=new Padding(10), Margin=new Padding(5) };
        var heading=new Panel { Dock=DockStyle.Top, Height=42, BackColor=Palette.Header, Padding=new Padding(10,0,0,0) };
        heading.Controls.Add(new Label { Text=title, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft, Font=new Font("Segoe UI",11,FontStyle.Bold), ForeColor=Color.WhiteSmoke });
        heading.Controls.Add(new Panel { Dock=DockStyle.Left, Width=5, BackColor=accent });
        panel.Controls.Add(content); panel.Controls.Add(heading); return panel;
    }
    void BuildMain()
    {
        var p=Page("MAIN");
        var layout=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=3, RowCount=2, Padding=new Padding(5) };
        layout.ColumnStyles.Add(new(SizeType.Percent,36)); layout.ColumnStyles.Add(new(SizeType.Percent,28)); layout.ColumnStyles.Add(new(SizeType.Percent,36));
        layout.RowStyles.Add(new(SizeType.Percent,72)); layout.RowStyles.Add(new(SizeType.Percent,28));
        var source=new Panel { Dock=DockStyle.Fill, Padding=new Padding(8) };
        source.Controls.Add(trayA);
        source.Controls.Add(new Label { Dock=DockStyle.Bottom, Height=35, Text="SOURCE  /  Green: occupied   •   Amber: active", ForeColor=Color.FromArgb(154,215,241), TextAlign=ContentAlignment.MiddleCenter });
        layout.Controls.Add(Section("TRAY A  /  SOURCE",Color.FromArgb(255,90,96),source),0,0);
        var transfer=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=4, Padding=new Padding(8) };
        transfer.RowStyles.Add(new(SizeType.Absolute,65)); transfer.RowStyles.Add(new(SizeType.Absolute,55)); transfer.RowStyles.Add(new(SizeType.Absolute,55)); transfer.RowStyles.Add(new(SizeType.Percent,100));
        modelLabel.Dock=DockStyle.Fill; modelLabel.AutoSize=false; modelLabel.TextAlign=ContentAlignment.MiddleCenter; modelLabel.ForeColor=Amber; modelLabel.Font=new Font("Segoe UI",11,FontStyle.Bold);
        transfer.Controls.Add(modelLabel,0,0);
        var start=Button("START AUTO",Start); start.Dock=DockStyle.Fill; transfer.Controls.Add(start,0,1);
        var stop=Button("STOP",()=>machine.StopAsync(),false); stop.BackColor=Color.FromArgb(145,48,52); stop.FlatAppearance.BorderColor=Color.FromArgb(255,94,98); stop.Dock=DockStyle.Fill; transfer.Controls.Add(stop,0,2);
        var reset=Button("RESET FAULT",()=> { if(MessageBox.Show(this,"Have you checked the position and products? Reset does not resume the cycle.","Reset",MessageBoxButtons.YesNo)==DialogResult.Yes) machine.ResetFault(); return Task.CompletedTask; },false);
        reset.Dock=DockStyle.Top; transfer.Controls.Add(reset,0,3);
        layout.Controls.Add(Section("ROBOT TRANSFER",Cyan,transfer),1,0);
        var destination=new Panel { Dock=DockStyle.Fill, Padding=new Padding(8) };
        destination.Controls.Add(trayB);
        destination.Controls.Add(new Label { Dock=DockStyle.Bottom, Height=35, Text="DESTINATION  /  Empty slots reset when a run starts", ForeColor=Color.FromArgb(154,215,241), TextAlign=ContentAlignment.MiddleCenter });
        layout.Controls.Add(Section("TRAY B  /  TRAY OUT",Amber,destination),2,0);
        var log=EventLog(); layout.Controls.Add(log,0,1); layout.SetColumnSpan(log,3);
        p.Controls.Add(layout);
    }
    async Task Start()
    {
        if(running is not null) return;
        // The loaded recipe is immutable during a cycle; settings edits require explicit Apply/Load.
        Apply(recipe); var progress=new Progress<CycleUpdate>(u=> {
            trayA.Active=u.Source; trayB.Active=u.Destination;
            if(u.Transferred) { trayA.Occupied.Remove(u.Source); trayB.Occupied.Add(u.Destination); }
            trayA.Invalidate(); trayB.Invalidate(); Note($"Picker {u.Picker+1} | A[{u.Source+1}] → B[{u.Destination+1}] | {u.Step}");
        });
        running=machine.RunAsync(recipe,progress);
        try { await running; Note($"Chu trình kết thúc: {machine.State}"); }
        finally { running=null; trayA.Active=trayB.Active=-1; trayA.Invalidate(); trayB.Invalidate(); }
    }
    static TableLayoutPanel Grid(int rows, params int[] widths)
    {
        var grid=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=widths.Length, RowCount=rows };
        foreach(int width in widths) grid.ColumnStyles.Add(new(SizeType.Percent,width));
        for(int i=0;i<rows;i++) grid.RowStyles.Add(new(SizeType.Percent,100));
        return grid;
    }
    static Label Caption(string text) => new() {
        Text=text, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter
    };
    void BuildManual()
    {
        var page=Page("MANUAL");
        page.AutoScroll=true;
        var layout=new TableLayoutPanel {
            Dock=DockStyle.Fill, Padding=new Padding(5), MinimumSize=new Size(990,510),
            ColumnCount=2, RowCount=3
        };
        layout.ColumnStyles.Add(new(SizeType.Percent,58));
        layout.ColumnStyles.Add(new(SizeType.Percent,42));
        layout.RowStyles.Add(new(SizeType.Absolute,130));
        layout.RowStyles.Add(new(SizeType.Percent,50));
        layout.RowStyles.Add(new(SizeType.Percent,50));
        page.Controls.Add(layout);

        Button Command(string title,Func<Task> action)
        {
            var button=Button(title,action);
            button.MinimumSize=Size.Empty;
            button.AutoSize=false;
            button.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            button.Height=40;
            button.Margin=new Padding(5,2,5,2);
            return button;
        }

        var step=new RoundedNumber { DecimalPlaces=2, Minimum=0.01m, Maximum=100, Value=1,
            Width=150, Anchor=AnchorStyles.None, AccessibleName="Jog step" };
        idleControls.Add(step);
        var settings=Grid(1,46,54);
        settings.Controls.Add(step,0,0);
        settings.Controls.Add(Caption("X, Y, Z  (mm)   /   R1–R3  (°)"),1,0);
        layout.Controls.Add(Section("JOG STEP",Cyan,settings),1,0);

        var axes=Grid(7,10,27,21,21,21);
        axes.RowStyles[0]=new RowStyle(SizeType.Absolute,36);
        string[] headings=["Axis","Current position","Negative","Positive","Reference"];
        for(int i=0;i<headings.Length;i++) axes.Controls.Add(Caption(headings[i]),i,0);
        foreach(var axis in Enum.GetValues<Axis>()) {
            int row=(int)axis+1;
            var position=Caption("");
            position.BackColor=Palette.Input;
            position.ForeColor=Cyan;
            position.Margin=new Padding(5,2,5,2);
            position.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            position.Dock=DockStyle.None;
            position.Height=40;
            positions.Add(axis,position);
            axes.Controls.Add(Caption(axis.ToString()),0,row);
            axes.Controls.Add(position,1,row);
            axes.Controls.Add(Command("JOG −",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis,c.Position(axis)-step.Value,t))),2,row);
            axes.Controls.Add(Command("JOG +",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis,c.Position(axis)+step.Value,t))),3,row);
            axes.Controls.Add(Command("HOME",()=>machine.ManualAsync((c,t)=>c.HomeAsync(axis,t))),4,row);
        }
        var motion=Section("AXIS POSITION  /  JOG",Cyan,axes);
        layout.Controls.Add(motion,0,0);
        layout.SetRowSpan(motion,3);

        var cylinders=Grid(3,28,36,36);
        var vacuum=Grid(3,28,36,36);
        for(int i=0;i<3;i++) {
            int picker=i;
            cylinders.Controls.Add(Caption($"Picker {i+1}"),0,i);
            cylinders.Controls.Add(Command("CYL UP",()=>machine.ManualAsync((c,t)=>c.CylinderAsync(picker,false,t))),1,i);
            cylinders.Controls.Add(Command("CYL DOWN",()=>machine.ManualAsync((c,t)=>c.CylinderAsync(picker,true,t))),2,i);
            vacuum.Controls.Add(Caption($"Picker {i+1}"),0,i);
            vacuum.Controls.Add(Command("VAC ON",()=>machine.ManualAsync((c,t)=>c.VacuumAsync(picker,true,t))),1,i);
            vacuum.Controls.Add(Command("VAC OFF",()=>machine.ManualAsync((c,t)=>c.VacuumAsync(picker,false,t))),2,i);
        }
        layout.Controls.Add(Section("PICKER CYLINDERS",Amber,cylinders),1,1);
        layout.Controls.Add(Section("PICKER VACUUM",Amber,vacuum),1,2);
    }
    void BuildSettings()
    {
        var page=Page("SETTING");
        page.AutoScroll=true;
        var layout=new TableLayoutPanel {
            Dock=DockStyle.Fill, Padding=new Padding(5), MinimumSize=new Size(1040,670),
            ColumnCount=2, RowCount=3
        };
        layout.ColumnStyles.Add(new(SizeType.Percent,80));
        layout.ColumnStyles.Add(new(SizeType.Percent,20));
        layout.RowStyles.Add(new(SizeType.Absolute,166));
        layout.RowStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.Absolute,130));
        page.Controls.Add(layout);

        RoundedNumber Field(string key,decimal value,decimal max,bool pitch=false)
        {
            var input=new RoundedNumber {
                Minimum=pitch?0.01m:1, Maximum=max, Value=value, DecimalPlaces=pitch?2:0,
                Anchor=AnchorStyles.Left|AnchorStyles.Right
            };
            fields.Add(key,input);
            idleControls.Add(input);
            return input;
        }

        page.AutoScrollMinSize=layout.MinimumSize;
        var trays=Grid(2,8,7,11,11,11,9,17,9,17);
        void AddTray(int row,string key,string title)
        {
            var label=Caption(title);
            label.ForeColor=Cyan;
            trays.Controls.Add(label,0,row);
            void AddField(int column,string name,RoundedNumber input)
            {
                input.AccessibleName=title+" "+name;
                trays.Controls.Add(Caption(name),column,row);
                trays.Controls.Add(input,column+1,row);
            }
            AddField(1,"Rows",Field(key+"r",4,30));
            AddField(3,"Columns",Field(key+"c",6,30));
            AddField(5,"Pitch X",Field(key+"x",20,1000,true));
            AddField(7,"Pitch Y",Field(key+"y",20,1000,true));
        }
        AddTray(0,"a","Tray A");
        AddTray(1,"b","Tray B");
        layout.Controls.Add(Section("TRAY DIMENSIONS  /  PITCH (mm)",Cyan,trays),0,0);
        var pickers=Grid(2,100);
        pickers.Controls.Add(Caption("Active pickers"),0,0);
        var count=Field("pickers",3,3);
        count.AccessibleName="Active pickers";
        pickers.Controls.Add(count,0,1);
        layout.Controls.Add(Section("PICKERS",Amber,pickers),1,0);

        var table=Grid(7,10,15,15,15,15,15,15);
        table.RowStyles[0]=new RowStyle(SizeType.Absolute,32);
        string[] headers=["Axis","P1 · Safe Z","P2 · Pick A","P3 · Place B","P4 · Spare","P5 · Spare","P6 · Spare"];
        for(int j=0;j<headers.Length;j++) table.Controls.Add(Caption(headers[j]),j,0);
        foreach(var a in Enum.GetValues<Axis>()) {
            int i=(int)a;
            var label=Caption(a+(a<=Axis.Z?" (mm)":" (°)"));
            label.ForeColor=Cyan;
            table.Controls.Add(label,0,i+1);
            for(int j=0;j<6;j++) {
                var input=new RoundedNumber {
                    Minimum=-10000, Maximum=10000, DecimalPlaces=2,
                    Anchor=AnchorStyles.Left|AnchorStyles.Right, AccessibleName=$"{a} P{j+1}"
                };
                points[i,j]=input;
                table.Controls.Add(input,j+1,i+1);
                idleControls.Add(input);
            }
        }
        var coordinates=Section("POINT COORDINATES",Cyan,table);
        layout.Controls.Add(coordinates,0,1);
        layout.SetColumnSpan(coordinates,2);

        var actions=Grid(1,5,7,6,10,9,13,10,10,10,10,10);
        var axis=new AxisSelector();
        var point=new RoundedNumber { Minimum=1, Maximum=6, Anchor=AnchorStyles.Left|AnchorStyles.Right, AccessibleName="Point" };
        var jog=new RoundedNumber { Minimum=0.01m, Maximum=100, DecimalPlaces=2, Value=1,
            Anchor=AnchorStyles.Left|AnchorStyles.Right, AccessibleName="Jog step" };
        actions.Controls.AddRange([Caption("Axis"),axis,Caption("Point"),point,Caption("Jog step"),jog]);
        RoundedNumber SelectedPoint() => points[(int)axis.SelectedAxis,(int)point.Value-1];
        void AddCommand(string title,Func<Task> action)
        {
            var button=Button(title,action);
            button.AutoSize=false;
            button.MinimumSize=Size.Empty;
            button.Height=40;
            button.Anchor=AnchorStyles.Left|AnchorStyles.Right;
            button.Margin=new Padding(4);
            actions.Controls.Add(button);
        }
        AddCommand("JOG −",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis.SelectedAxis,c.Position(axis.SelectedAxis)-jog.Value,t)));
        AddCommand("JOG +",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis.SelectedAxis,c.Position(axis.SelectedAxis)+jog.Value,t)));
        AddCommand("TEACH",()=> {
            SelectedPoint().Value=machine.Position(axis.SelectedAxis);
            return Task.CompletedTask;
        });
        AddCommand("GO TO",async ()=> {
            if(MessageBox.Show(this,"Di chuyển trục tới điểm đã chọn?","Go to",MessageBoxButtons.YesNo)==DialogResult.Yes)
                await machine.ManualAsync((c,t)=>c.MoveAsync(axis.SelectedAxis,SelectedPoint().Value,t));
        });
        AddCommand("APPLY",()=> {
            Apply(ReadEditor());
            Note("Đã áp dụng thông số; chưa lưu model.");
            return Task.CompletedTask;
        });
        var teaching=Section("JOG  /  TEACH POINT",Amber,actions);
        layout.Controls.Add(teaching,0,2);
        layout.SetColumnSpan(teaching,2);
    }
    Recipe ReadEditor()
    {
        var r=new Recipe { Name=name.Text.Trim(),ARows=(int)fields["ar"].Value,ACols=(int)fields["ac"].Value,BRows=(int)fields["br"].Value,BCols=(int)fields["bc"].Value,Pickers=(int)fields["pickers"].Value,
            PitchAX=fields["ax"].Value,PitchAY=fields["ay"].Value,PitchBX=fields["bx"].Value,PitchBY=fields["by"].Value };
        foreach(var a in Enum.GetValues<Axis>()) for(int j=0;j<6;j++) r.Points[a][j]=points[(int)a,j].Value; r.Validate(); return r;
    }
    void Apply(Recipe r)
    {
        recipe=r.Copy(); name.Text=r.Name; modelLabel.Text="Model đang chạy: "+r.Name;
        foreach(var pair in new Dictionary<string,decimal>{{"ar",r.ARows},{"ac",r.ACols},{"br",r.BRows},{"bc",r.BCols},{"pickers",r.Pickers},{"ax",r.PitchAX},{"ay",r.PitchAY},{"bx",r.PitchBX},{"by",r.PitchBY}}) fields[pair.Key].Value=pair.Value;
        foreach(var a in Enum.GetValues<Axis>()) for(int j=0;j<6;j++) points[(int)a,j].Value=r.Points[a][j];
        trayA.Rows=r.ARows; trayA.Columns=r.ACols; trayB.Rows=r.BRows; trayB.Columns=r.BCols;
        trayA.Occupied.Clear(); trayB.Occupied.Clear(); for(int i=0;i<r.ARows*r.ACols;i++) trayA.Occupied.Add(i);
        trayA.Active=trayB.Active=-1; trayA.Invalidate(); trayB.Invalidate();
    }
    static ListBox ModelList(string label) => new() {
        AccessibleName=label, BorderStyle=BorderStyle.None, IntegralHeight=false, HorizontalScrollbar=true
    };

    void BuildModels()
    {
        var layout=new TableLayoutPanel { Dock=DockStyle.Fill, Padding=new Padding(5), ColumnCount=2, RowCount=1 };
        layout.ColumnStyles.Add(new(SizeType.Percent,50));
        layout.ColumnStyles.Add(new(SizeType.Percent,50));
        layout.RowStyles.Add(new(SizeType.Percent,100));
        Page("MODEL").Controls.Add(layout);

        TableLayoutPanel Group(int columns)
        {
            var grid=new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=columns, RowCount=6, Padding=new Padding(4) };
            for(int i=0;i<columns;i++) grid.ColumnStyles.Add(new(SizeType.Percent,100f/columns));
            grid.RowStyles.Add(new(SizeType.Absolute,40));
            grid.RowStyles.Add(new(SizeType.Percent,100));
            foreach(int height in new[]{34,44,56,54}) grid.RowStyles.Add(new(SizeType.Absolute,height));
            return grid;
        }
        Label Caption(string text) => new() { Text=text, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft };
        RoundedInput Field(Control editor) => new(editor,220,38) { Dock=DockStyle.Fill };
        Button ActionButton(string title,Func<Task> action)
        {
            var button=Button(title,action);
            button.AutoSize=false;
            button.Size=new Size(136,42);
            button.Margin=new Padding(3);
            button.Anchor=AnchorStyles.None;
            return button;
        }

        var edit=Group(3);
        layout.Controls.Add(Section("QUẢN LÝ MODEL",Cyan,edit),0,0);
        void EditRow(Control control,int row)
        {
            edit.Controls.Add(control,0,row);
            edit.SetColumnSpan(control,3);
        }
        EditRow(Caption("Danh sách model đã lưu (tối đa 10)"),0);
        EditRow(Field(models),1);
        name.AccessibleName="Tên model";
        EditRow(Caption("Tên model"),2);
        EditRow(Field(name),3);
        EditRow(Caption("Sửa tên rồi Save để đổi tên model đã load. Model mới không ghi đè tên trùng."),4);
        edit.Controls.Add(ActionButton("LOAD MODEL",async ()=> {
            if(models.SelectedItem is not string selected) throw new InvalidOperationException("Hãy chọn model.");
            var list=await store.ListAsync();
            var r=list.Single(x=>x.Name==selected);
            Apply(r); loadedName=r.Name; Note("Đã load model "+r.Name);
        }),0,5);
        edit.Controls.Add(ActionButton("MODEL MỚI",()=> {
            loadedName=null; Apply(new Recipe(){Name="MODEL-NEW"}); return Task.CompletedTask;
        }),1,5);
        edit.Controls.Add(ActionButton("SAVE MODEL",async ()=> {
            var r=ReadEditor();
            await store.SaveAsync(r,loadedName);
            loadedName=r.Name; Apply(r); await RefreshModels(); Note("Đã lưu model "+r.Name);
        }),2,5);

        var copy=Group(2);
        layout.Controls.Add(Section("SAO CHÉP MODEL",Amber,copy),1,0);
        copy.Controls.Add(Caption("Model A (nguồn)"),0,0);
        copy.Controls.Add(Caption("Model B (đích)"),1,0);
        copy.Controls.Add(Field(sourceModels),0,1);
        copy.Controls.Add(Field(targetModels),1,1);
        var warning=Caption("Dữ liệu đã lưu của Model A sẽ ghi đè dữ liệu của Model B. Tên Model B được giữ nguyên.");
        copy.Controls.Add(warning,0,2);
        copy.SetColumnSpan(warning,2);
        copy.SetRowSpan(warning,2);
        copy.Controls.Add(copyHint,0,4);
        copy.SetColumnSpan(copyHint,2);
        var copyButton=ActionButton("COPY MODEL",CopyModel);
        copy.Controls.Add(copyButton,0,5);
        copy.SetColumnSpan(copyButton,2);
        idleControls.AddRange([name,models,sourceModels,targetModels]);
        sourceModels.SelectedIndexChanged+=(_,_)=>UpdateCopyHint();
        targetModels.SelectedIndexChanged+=(_,_)=>UpdateCopyHint();
    }

    void UpdateCopyHint()
    {
        copyHint.Text=models.Items.Count<2 ? "Cần ít nhất hai model đã lưu để sao chép." :
            sourceModels.SelectedItem is string a && targetModels.SelectedItem is string b && a!=b ?
            $"{a} → {b}" :
            "Chọn hai model khác nhau để sao chép.";
    }

    DialogResult ShowCopyDialog(string message,bool confirm)
    {
        using var dialog=new Form {
            Text="Copy Model", FormBorderStyle=FormBorderStyle.None, StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false, Font=Font, ForeColor=ForeColor, BackColor=Palette.Border, Padding=new Padding(1)
        };
        var body=new Panel { Dock=DockStyle.Fill, Padding=new Padding(12,16,12,0) };
        var prompt=new Label { Text=message, UseMnemonic=false, Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleLeft };
        var actions=new FlowLayoutPanel {
            Dock=DockStyle.Bottom, AutoSize=true, FlowDirection=FlowDirection.RightToLeft,
            WrapContents=false, Padding=new Padding(0,12,0,0)
        };
        var dismiss=StyledButton(confirm?"NO":"OK");
        dismiss.DialogResult=confirm?DialogResult.No:DialogResult.OK;
        actions.Controls.Add(dismiss);
        if(confirm) {
            var yes=StyledButton("YES");
            yes.DialogResult=DialogResult.Yes;
            yes.BackColor=Palette.Input;
            actions.Controls.Add(yes);
        }
        body.Controls.Add(prompt);
        body.Controls.Add(actions);
        dialog.Controls.Add(Section("COPY MODEL",confirm?Amber:Cyan,body));
        dialog.AcceptButton=dialog.CancelButton=dismiss;
        dialog.ActiveControl=dismiss;
        StyleControls(dialog);
        dialog.ClientSize=new Size(540,240);
        var required=prompt.GetPreferredSize(new Size(prompt.Width,0));
        dialog.Height+=required.Height-prompt.Height+16;
        return dialog.ShowDialog(this);
    }

    async Task CopyModel()
    {
        if(sourceModels.SelectedItem is not string source || targetModels.SelectedItem is not string target || source==target) {
            ShowCopyDialog(copyHint.Text,confirm:false);
            return;
        }
        var result=ShowCopyDialog("Are you sure you want to copy data from Model A to Model B?"+
            $"\n\nModel A: {source}\nModel B: {target}",confirm:true);
        if(result!=DialogResult.Yes) return;
        await store.CopyAsync(source,target);
        copyHint.Text=$"Đã sao chép {source} sang {target}. Load lại model đích để áp dụng.";
        Note(copyHint.Text);
    }

    async Task RefreshModels()
    {
        var names=(await store.ListAsync()).Select(r=>r.Name).ToArray();
        foreach(var list in new[]{models,sourceModels,targetModels}) {
            var selected=list.SelectedItem;
            list.Items.Clear();
            list.Items.AddRange(names);
            list.SelectedItem=selected;
        }
        UpdateCopyHint();
    }
    void BuildLogs()
    {
        var p=Page("ALARM / LOG"); p.Controls.Add(alarms); p.Controls.Add(new Label(){Dock=DockStyle.Top,Height=55,Text="Nhật ký lỗi và sự kiện: "+data+"\\logs\r\nSTOP trên HMI là dừng phần mềm mô phỏng. Máy thật phải có E-stop và liên động phần cứng."});
    }
    async void OnClosing(object? sender,FormClosingEventArgs e)
    {
        if(closing) return; e.Cancel=true;
        if(machine.IsBusy && running is null) { Note("Đợi lệnh Manual kết thúc trước khi đóng."); return; }
        if(running is not null) { await Guard(()=>machine.StopAsync()); if(running is {} task) await Guard(()=>task); }
        refresh.Stop(); await controller.DisposeAsync(); await logger.DisposeAsync(); closing=true; Close();
    }
}
