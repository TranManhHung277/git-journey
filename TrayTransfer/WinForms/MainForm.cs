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
    readonly FlowLayoutPanel navigation=new(){Dock=DockStyle.Top,Height=54,Padding=new Padding(12,6,12,6),WrapContents=false,BackColor=Color.FromArgb(26,26,26)};
    readonly Dictionary<Button,Panel> pages=[];
    readonly Label status=new(){Dock=DockStyle.Top,Height=48,TextAlign=ContentAlignment.MiddleLeft};
    readonly Label modelLabel=new(){AutoSize=true};
    readonly Label positions=new(){AutoSize=true};
    readonly RichTextBox terminal=new() {
        ReadOnly=true, Dock=DockStyle.Fill, BorderStyle=BorderStyle.None,
        ScrollBars=RichTextBoxScrollBars.Vertical, DetectUrls=false,
        BackColor=Color.FromArgb(30,33,34), ForeColor=Color.WhiteSmoke, AccessibleName="Event log"
    };
    readonly TextBox alarms=new(){Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
    readonly TrayView trayA=new(),trayB=new();
    readonly ListBox models=new(){Width=330,Height=300};
    readonly TextBox name=new(){Width=220,Text="MODEL-01"};
    readonly Dictionary<string,NumericUpDown> fields=[];
    readonly NumericUpDown[,] points=new NumericUpDown[6,6];
    readonly List<Control> idleControls=[];
    readonly System.Windows.Forms.Timer refresh=new(){Interval=150};
    Task? running;
    bool closing;
    public MainForm()
    {
        logger=new(data+"/logs"); store=new(data); machine=new(controller,logger);
        Text="TRAY TRANSFER • SIMULATION"; Size=new Size(1450,900); MinimumSize=new Size(1100,720);
        BackColor=Color.FromArgb(31,31,31); ForeColor=Color.WhiteSmoke; Font=new Font("Segoe UI",10);
        status.BackColor=Color.FromArgb(39,39,39); status.ForeColor=Color.FromArgb(103,205,239); status.Font=new Font("Segoe UI",10,FontStyle.Bold);
        Controls.Add(pageHost); Controls.Add(navigation); Controls.Add(status);
        BuildMain(); BuildManual(); BuildSettings(); BuildModels(); BuildLogs(); StyleControls(this); Apply(recipe);
        refresh.Tick+=(_,_)=> { status.Text=$"   SIMULATION   |   {machine.State}   |   Model: {recipe.Name}   |   {DateTime.Now:HH:mm:ss}";
            positions.Text=string.Join("    ",Enum.GetValues<Axis>().Select(a=>$"{a}: {machine.Position(a):0.00} {(a<=Axis.Z?"mm":"°")}"));
            foreach(var c in idleControls) c.Enabled=running is null && !machine.IsBusy && machine.State==MachineState.Idle;
            if(logger.WriteError is {} error) status.Text+="   |   LOG ERROR: "+error;
        }; refresh.Start();
        Shown+=async (_,_)=>await Guard(RefreshModels);
        FormClosing+=OnClosing;
    }
    FlowLayoutPanel Flow() => new(){Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(12),WrapContents=true};
    Panel Page(string title)
    {
        var page=new Panel { Dock=DockStyle.Fill, BackColor=BackColor, ForeColor=ForeColor, Visible=false };
        var button=new Button {
            Text=title, AutoSize=true, MinimumSize=new Size(100,38), Margin=new Padding(3,1,3,1),
            FlatStyle=FlatStyle.Flat, Font=new Font("Segoe UI",9,FontStyle.Bold),
            BackColor=Color.FromArgb(38,38,38), ForeColor=Color.Silver, UseVisualStyleBackColor=false
        };
        button.FlatAppearance.BorderColor=Color.FromArgb(65,65,65);
        button.FlatAppearance.MouseOverBackColor=Color.FromArgb(44,75,78);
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
            button.BackColor=active?Color.FromArgb(35,90,94):Color.FromArgb(38,38,38);
            button.ForeColor=active?Color.White:Color.Silver;
            button.FlatAppearance.BorderColor=active?Color.FromArgb(37,195,232):Color.FromArgb(65,65,65);
            button.AccessibleDescription=active?"Current page":"Switch to " + button.Text;
        }
        selected.BringToFront();
    }
    Button Button(string title,Func<Task> action,bool idle=true)
    {
        var b=new Button(){Text=title,AutoSize=true,MinimumSize=new Size(100,40),BackColor=Color.FromArgb(43,103,106),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(6)};
        b.FlatAppearance.BorderColor=Color.FromArgb(58,151,162); b.FlatAppearance.MouseOverBackColor=Color.FromArgb(53,125,128);
        b.Click+=async (_,_)=> { b.Enabled=false; await Guard(action); if(!IsDisposed) b.Enabled=true; };
        if(idle) idleControls.Add(b); return b;
    }
    void StyleControls(Control parent)
    {
        foreach(Control control in parent.Controls) {
            if(control is TextBox or NumericUpDown or ListBox or ComboBox) {
                control.BackColor=Color.FromArgb(24,24,24); control.ForeColor=Color.WhiteSmoke;
                if(control is TextBox textBox) textBox.BorderStyle=BorderStyle.FixedSingle;
                if(control is ListBox listBox) listBox.BorderStyle=BorderStyle.FixedSingle;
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
        terminal.SelectionColor=Color.FromArgb(110,189,220);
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
            using var outline=new Pen(Color.FromArgb(55,78,81));
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.FillPath(fill,path);
            e.Graphics.DrawPath(outline,path);
        };
        return Section("EVENT LOG",Cyan,inset);
    }
    static readonly Color PanelColor=Color.FromArgb(42,42,42);
    static readonly Color Cyan=Color.FromArgb(37,195,232);
    static readonly Color Amber=Color.FromArgb(255,157,32);
    Panel Section(string title,Color accent,Control content)
    {
        var panel=new Panel { Dock=DockStyle.Fill, BackColor=PanelColor, Padding=new Padding(10), Margin=new Padding(5) };
        var heading=new Panel { Dock=DockStyle.Top, Height=42, BackColor=Color.FromArgb(32,32,32), Padding=new Padding(10,0,0,0) };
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
        source.Controls.Add(new Label { Dock=DockStyle.Bottom, Height=35, Text="SOURCE  /  Green: occupied   •   Amber: active", ForeColor=Color.FromArgb(110,189,220), TextAlign=ContentAlignment.MiddleCenter });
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
        destination.Controls.Add(new Label { Dock=DockStyle.Bottom, Height=35, Text="DESTINATION  /  Empty slots reset when a run starts", ForeColor=Color.FromArgb(110,189,220), TextAlign=ContentAlignment.MiddleCenter });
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
    void BuildManual()
    {
        var f=Flow(); f.FlowDirection=FlowDirection.TopDown; f.WrapContents=false; Page("MANUAL").Controls.Add(f); f.Controls.Add(positions);
        var step=new NumericUpDown(){DecimalPlaces=2,Minimum=0.01m,Maximum=100,Value=1,Width=110};
        f.Controls.Add(new Label(){Text="Jog theo bước: mm cho XYZ, độ cho R1–R3",AutoSize=true}); f.Controls.Add(step); idleControls.Add(step);
        foreach(var axis in Enum.GetValues<Axis>()) {
            var row=new FlowLayoutPanel(){AutoSize=true}; row.Controls.Add(new Label(){Text=axis.ToString(),Width=50});
            row.Controls.Add(Button("JOG −",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis,c.Position(axis)-step.Value,t))));
            row.Controls.Add(Button("JOG +",()=>machine.ManualAsync((c,t)=>c.MoveAsync(axis,c.Position(axis)+step.Value,t))));
            row.Controls.Add(Button("HOME",()=>machine.ManualAsync((c,t)=>c.HomeAsync(axis,t)))); f.Controls.Add(row);
        }
        for(int i=0;i<3;i++) { int picker=i; var row=new FlowLayoutPanel(){AutoSize=true};
            row.Controls.Add(new Label(){Text=$"Picker {i+1}",Width=80});
            row.Controls.Add(Button("CYL UP",()=>machine.ManualAsync((c,t)=>c.CylinderAsync(picker,false,t))));
            row.Controls.Add(Button("CYL DOWN",()=>machine.ManualAsync((c,t)=>c.CylinderAsync(picker,true,t))));
            row.Controls.Add(Button("VAC ON",()=>machine.ManualAsync((c,t)=>c.VacuumAsync(picker,true,t))));
            row.Controls.Add(Button("VAC OFF",()=>machine.ManualAsync((c,t)=>c.VacuumAsync(picker,false,t)))); f.Controls.Add(row);
        }
    }
    NumericUpDown Field(FlowLayoutPanel f,string key,string label,decimal value,decimal max=30)
    { f.Controls.Add(new Label(){Text=label,AutoSize=true,Margin=new Padding(6,12,0,0)}); var n=new NumericUpDown(){Minimum=1,Maximum=max,Value=value,Width=80}; fields[key]=n; f.Controls.Add(n); idleControls.Add(n); return n; }
    void BuildSettings()
    {
        var p=Page("SETTING"); var root=new FlowLayoutPanel(){Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(10)}; p.Controls.Add(root);
        var dims=new FlowLayoutPanel(){AutoSize=true,MaximumSize=new Size(1300,0)};
        Field(dims,"ar","A hàng",4); Field(dims,"ac","A cột",6); Field(dims,"br","B hàng",4); Field(dims,"bc","B cột",6); Field(dims,"pickers","Picker",3,3); root.Controls.Add(dims);
        var pitch=new FlowLayoutPanel(){AutoSize=true};
        foreach(var k in new[]{"ax","ay","bx","by"}) { var n=Field(pitch,k,"Pitch "+k.ToUpper()+" mm",20,1000); n.DecimalPlaces=2; n.Minimum=0.01m; } root.Controls.Add(pitch);
        root.Controls.Add(new Label(){AutoSize=true,Text="P1: Z an toàn | P2: gốc lấy A | P3: gốc đặt B | P4–P6: dự phòng. R1–R3 dùng độ."});
        var table=new TableLayoutPanel(){AutoSize=true,ColumnCount=7,RowCount=7}; table.Controls.Add(new Label(){Text="Trục / điểm",AutoSize=true},0,0);
        for(int j=0;j<6;j++) table.Controls.Add(new Label(){Text=$"P{j+1}",AutoSize=true},j+1,0);
        foreach(var a in Enum.GetValues<Axis>()) { int i=(int)a; table.Controls.Add(new Label(){Text=a+ (i<3?" (mm)":" (°)"),AutoSize=true},0,i+1);
            for(int j=0;j<6;j++) { var n=new NumericUpDown(){Minimum=-10000,Maximum=10000,DecimalPlaces=2,Width=120}; points[i,j]=n; table.Controls.Add(n,j+1,i+1); idleControls.Add(n); }
        } root.Controls.Add(table);
        var actions=new FlowLayoutPanel(){AutoSize=true}; var axis=new ComboBox(){DropDownStyle=ComboBoxStyle.DropDownList,Width=70,DataSource=Enum.GetValues<Axis>()}; var point=new NumericUpDown(){Minimum=1,Maximum=6,Width=60};
        var jog=new NumericUpDown(){Minimum=0.01m,Maximum=100,DecimalPlaces=2,Value=1,Width=80}; actions.Controls.Add(axis); actions.Controls.Add(point); actions.Controls.Add(jog);
        actions.Controls.Add(Button("JOG −",()=>machine.ManualAsync((c,t)=>c.MoveAsync((Axis)axis.SelectedItem!,c.Position((Axis)axis.SelectedItem!)-jog.Value,t))));
        actions.Controls.Add(Button("JOG +",()=>machine.ManualAsync((c,t)=>c.MoveAsync((Axis)axis.SelectedItem!,c.Position((Axis)axis.SelectedItem!)+jog.Value,t))));
        actions.Controls.Add(Button("TEACH",()=> { points[(int)(Axis)axis.SelectedItem!,(int)point.Value-1].Value=machine.Position((Axis)axis.SelectedItem!); return Task.CompletedTask; }));
        actions.Controls.Add(Button("GO TO",async ()=> { if(MessageBox.Show(this,"Di chuyển trục tới điểm đã chọn?","Go to",MessageBoxButtons.YesNo)==DialogResult.Yes) await machine.ManualAsync((c,t)=>c.MoveAsync((Axis)axis.SelectedItem!,points[(int)(Axis)axis.SelectedItem!,(int)point.Value-1].Value,t)); }));
        actions.Controls.Add(Button("Áp dụng",()=> { Apply(ReadEditor()); Note("Đã áp dụng thông số; chưa lưu model."); return Task.CompletedTask; })); root.Controls.Add(actions);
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
    void BuildModels()
    {
        var f=Flow(); f.FlowDirection=FlowDirection.TopDown; f.WrapContents=false; Page("MODEL").Controls.Add(f);
        f.Controls.Add(new Label(){Text="Tối đa 10 model • Dữ liệu JSON trong LocalAppData",AutoSize=true}); f.Controls.Add(models); f.Controls.Add(name); idleControls.Add(name); idleControls.Add(models);
        f.Controls.Add(Button("SAVE MODEL",async ()=> { var r=ReadEditor(); await store.SaveAsync(r,loadedName); loadedName=r.Name; Apply(r); await RefreshModels(); Note("Đã lưu model "+r.Name); }));
        f.Controls.Add(Button("LOAD MODEL",async ()=> { if(models.SelectedItem is not string selected) throw new InvalidOperationException("Hãy chọn model."); var list=await store.ListAsync(); var r=list.Single(x=>x.Name==selected); Apply(r); loadedName=r.Name; Note("Đã load model "+r.Name); }));
        f.Controls.Add(Button("MODEL MỚI",()=> { loadedName=null; Apply(new Recipe(){Name="MODEL-NEW"}); return Task.CompletedTask; }));
        f.Controls.Add(new Label(){Text="Sửa tên rồi Save để đổi tên model đã load. Model mới không ghi đè tên trùng.",AutoSize=true});
    }
    async Task RefreshModels() { var list=await store.ListAsync(); models.Items.Clear(); foreach(var r in list) models.Items.Add(r.Name); }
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
