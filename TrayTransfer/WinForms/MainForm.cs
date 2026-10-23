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
    readonly TabControl tabs=new(){Dock=DockStyle.Fill};
    readonly Label status=new(){Dock=DockStyle.Top,Height=48,TextAlign=ContentAlignment.MiddleLeft};
    readonly Label modelLabel=new(){AutoSize=true};
    readonly Label positions=new(){AutoSize=true};
    readonly TextBox terminal=new(){Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Vertical};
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
        BackColor=Color.FromArgb(24,31,42); ForeColor=Color.WhiteSmoke; Font=new Font("Segoe UI",10);
        Controls.Add(tabs); Controls.Add(status);
        BuildMain(); BuildManual(); BuildSettings(); BuildModels(); BuildLogs(); Apply(recipe);
        refresh.Tick+=(_,_)=> { status.Text=$"   SIMULATION   |   {machine.State}   |   Model: {recipe.Name}   |   {DateTime.Now:HH:mm:ss}";
            positions.Text=string.Join("    ",Enum.GetValues<Axis>().Select(a=>$"{a}: {machine.Position(a):0.00} {(a<=Axis.Z?"mm":"°")}"));
            foreach(var c in idleControls) c.Enabled=running is null && !machine.IsBusy && machine.State==MachineState.Idle;
            if(logger.WriteError is {} error) status.Text+="   |   LOG ERROR: "+error;
        }; refresh.Start();
        Shown+=async (_,_)=>await Guard(RefreshModels);
        FormClosing+=OnClosing;
    }
    FlowLayoutPanel Flow() => new(){Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(12),WrapContents=true};
    TabPage Page(string title) { var p=new TabPage(title){BackColor=BackColor,ForeColor=ForeColor}; tabs.TabPages.Add(p); return p; }
    Button Button(string title,Func<Task> action,bool idle=true)
    {
        var b=new Button(){Text=title,AutoSize=true,MinimumSize=new Size(100,40),BackColor=Color.FromArgb(45,65,85),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Margin=new Padding(6)};
        b.Click+=async (_,_)=> { b.Enabled=false; await Guard(action); if(!IsDisposed) b.Enabled=true; };
        if(idle) idleControls.Add(b); return b;
    }
    async Task Guard(Func<Task> action)
    { try { await action(); } catch(Exception ex) { logger.Write("UI/COMMAND ERROR",ex); Note("LỖI: "+ex.Message); alarms.AppendText($"{DateTime.Now:O} {ex}\r\n"); MessageBox.Show(this,ex.Message,"Lỗi",MessageBoxButtons.OK,MessageBoxIcon.Error); } }
    void Note(string message) { if(terminal.TextLength>60000) terminal.Text=terminal.Text[^30000..]; terminal.AppendText($"{DateTime.Now:HH:mm:ss.fff}  {message}\r\n"); }
    void BuildMain()
    {
        var p=Page("MAIN"); var layout=new TableLayoutPanel(){Dock=DockStyle.Fill,ColumnCount=2,RowCount=4};
        layout.ColumnStyles.Add(new(SizeType.Percent,50)); layout.ColumnStyles.Add(new(SizeType.Percent,50));
        layout.RowStyles.Add(new(SizeType.Absolute,80)); layout.RowStyles.Add(new(SizeType.Percent,65)); layout.RowStyles.Add(new(SizeType.Absolute,40)); layout.RowStyles.Add(new(SizeType.Percent,35));
        var top=Flow(); top.Controls.Add(modelLabel);
        top.Controls.Add(Button("▶ START AUTO",Start));
        var stop=Button("■ STOP",()=>machine.StopAsync(),false); stop.BackColor=Color.Firebrick; top.Controls.Add(stop);
        top.Controls.Add(Button("RESET lỗi",()=> { if(MessageBox.Show(this,"Đã kiểm tra vị trí và sản phẩm? Reset không tự phục hồi chu trình.","Reset",MessageBoxButtons.YesNo)==DialogResult.Yes) machine.ResetFault(); return Task.CompletedTask; },false));
        layout.Controls.Add(top,0,0); layout.SetColumnSpan(top,2);
        layout.Controls.Add(trayA,0,1); layout.Controls.Add(trayB,1,1);
        layout.Controls.Add(new Label(){Text="TRAY A • Xanh: có sản phẩm • Vàng: đang làm việc",AutoSize=true},0,2);
        layout.Controls.Add(new Label(){Text="KHAY B • Xám: trống • Chạy mới sẽ reset mô phỏng",AutoSize=true},1,2);
        layout.Controls.Add(terminal,0,3); layout.SetColumnSpan(terminal,2); p.Controls.Add(layout);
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
