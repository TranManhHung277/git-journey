using TrayTransfer.Core;
var dir=Path.Combine(Path.GetTempPath(),"tray-tests-"+Guid.NewGuid());
int passed=0;
void Check(bool ok,string label) { if(!ok) throw new Exception(label); Console.WriteLine("PASS "+label); passed++; }
async Task Throws(Func<Task> action,string label) { try { await action(); } catch { Check(true,label); return; } throw new Exception("Expected exception: "+label); }
try {
    var store=new ModelStore(dir);
    var r=new Recipe(); r.Points[Axis.X][1]=12.34m;
    await store.SaveAsync(r);
    var saved=(await store.ListAsync()).Single();
    Check(saved.Points[Axis.X][1]==12.34m && saved.Pickers==3,"Model roundtrip coordinates and dimensions");
    await Throws(()=>store.SaveAsync(r),"Duplicate names rejected");
    r.Name="Renamed"; await store.SaveAsync(r,"MODEL-01");
    Check((await store.ListAsync()).Single().Name=="Renamed","Rename existing model");
    for(int i=0;i<9;i++) await store.SaveAsync(new Recipe { Name="M"+i });
    await Throws(()=>store.SaveAsync(new Recipe {Name="Eleventh"}),"10-model limit");
    await store.CopyAsync("Renamed","m0");
    var afterCopy=await store.ListAsync();
    Check(afterCopy.Count==10 && afterCopy.Single(x=>x.Name=="M0").Points[Axis.X][1]==12.34m &&
          afterCopy.Single(x=>x.Name=="Renamed").Points[Axis.X][1]==12.34m,"Copy preserves names and source at capacity");
    await Throws(()=>store.CopyAsync("M0","m0"),"Self-copy rejected");
    await Throws(()=>store.CopyAsync("missing","M0"),"Missing source rejected");
    await Throws(()=>store.CopyAsync("M0","missing"),"Missing destination rejected");
    var bad=new Recipe { ARows=0 }; await Throws(()=>store.SaveAsync(bad),"Invalid tray dimensions");
    var copy=r.Copy(); copy.Points[Axis.X][1]=99; Check(r.Points[Axis.X][1]==12.34m,"Recipe snapshot independent");
    await using(var log=new FileLogger(dir+"/logs")) {
        var driver=new FakeController(); var machine=new Machine(driver,log); var updates=new Updates();
        await machine.RunAsync(new Recipe { ARows=1,ACols=5,BRows=1,BCols=4 },updates);
        Check(updates.Items.Count(x=>x.Transferred)==4,"Cycle limited to destination capacity");
        Check(updates.Items.Where(x=>x.Transferred).Select(x=>x.Picker).SequenceEqual(new[]{0,1,2,0}),"Picker scheduling");
        Check(machine.State==MachineState.Idle,"Successful cycle idle");
        driver.Fail=true; await Throws(()=>machine.RunAsync(new Recipe(),updates),"Hardware error propagated");
        Check(machine.State==MachineState.Fault,"Hardware error latched");
        await Throws(()=>machine.ManualAsync((c,t)=>c.HomeAsync(Axis.X,t)),"Fault blocks manual"); machine.ResetFault(); driver.Fail=false;
        driver.Block=true; var task=machine.RunAsync(new Recipe(),updates); await driver.Entered.Task;
        await Throws(()=>machine.ManualAsync((c,t)=>c.HomeAsync(Axis.X,t)),"Concurrent manual rejected");
        await machine.StopAsync(); await task; Check(machine.State==MachineState.Fault,"Cancelled cycle requires recovery");
    }
    Check(Directory.GetFiles(dir+"/logs","*.log").Any(f=>File.ReadAllText(f).Contains("AUTO ERROR")),"Error persisted to log");
    await File.WriteAllTextAsync(Path.Combine(dir,"models.json"),"broken"); await Throws(()=>store.ListAsync(),"Corrupt model file reported");
    Console.WriteLine($"{passed} checks passed");
} finally { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
sealed class Updates : IProgress<CycleUpdate> { public List<CycleUpdate> Items {get;}=[]; public void Report(CycleUpdate u)=>Items.Add(u); }
sealed class FakeController : IMotionController
{
    public bool Fail,Block; public TaskCompletionSource Entered {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public decimal Position(Axis a)=>0;
    public async Task MoveAsync(Axis a,decimal p,CancellationToken ct) { if(Fail) throw new IOException("Motion failed"); if(Block) { Entered.TrySetResult(); await Task.Delay(Timeout.Infinite,ct); } }
    public Task HomeAsync(Axis a,CancellationToken ct)=>MoveAsync(a,0,ct);
    public Task CylinderAsync(int p,bool d,CancellationToken ct)=>Task.CompletedTask;
    public Task VacuumAsync(int p,bool on,CancellationToken ct)=>Task.CompletedTask;
    public Task StopAsync(CancellationToken ct)=>Task.CompletedTask;
    public ValueTask DisposeAsync()=>ValueTask.CompletedTask;
}
