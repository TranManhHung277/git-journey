using System.Threading.Channels;
namespace TrayTransfer.Core;
public interface IMotionController : IAsyncDisposable
{
    Task MoveAsync(Axis axis, decimal position, CancellationToken ct);
    Task HomeAsync(Axis axis, CancellationToken ct);
    Task CylinderAsync(int picker, bool down, CancellationToken ct);
    Task VacuumAsync(int picker, bool on, CancellationToken ct);
    Task StopAsync(CancellationToken ct);
    decimal Position(Axis axis);
}
public sealed class SimulatedController : IMotionController
{
    readonly decimal[] positions = new decimal[6];
    public decimal Position(Axis a) { lock(positions) return positions[(int)a]; }
    public async Task MoveAsync(Axis a, decimal p, CancellationToken ct)
    { if(Math.Abs(p)>10000) throw new ArgumentOutOfRangeException(nameof(p)); await Task.Delay(100,ct); lock(positions) positions[(int)a]=p; }
    public Task HomeAsync(Axis a,CancellationToken ct) => MoveAsync(a,0,ct);
    public Task CylinderAsync(int p,bool down,CancellationToken ct) => Task.Delay(80,ct);
    public Task VacuumAsync(int p,bool on,CancellationToken ct) => Task.Delay(50,ct);
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
public sealed class FileLogger : IAsyncDisposable
{
    readonly Channel<string> queue = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader=true });
    readonly Task writer;
    public string? WriteError { get; private set; }
    public FileLogger(string directory)
    {
        writer = Task.Run(async () => {
            try { Directory.CreateDirectory(directory);
                await foreach(var line in queue.Reader.ReadAllAsync())
                    await File.AppendAllTextAsync(Path.Combine(directory,$"{DateTime.Now:yyyy-MM-dd}.log"),line+Environment.NewLine);
            } catch(Exception ex) { WriteError=ex.Message; }
        });
    }
    public void Write(string text,Exception? error=null) => queue.Writer.TryWrite($"{DateTimeOffset.Now:O} {text} {error}");
    public async ValueTask DisposeAsync() { queue.Writer.TryComplete(); await writer; }
}
public sealed record CycleUpdate(int Source, int Destination, int Picker, bool Transferred, string Step);
public sealed class Machine(IMotionController controller, FileLogger logger)
{
    readonly SemaphoreSlim gate = new(1,1);
    CancellationTokenSource? runCancellation;
    public MachineState State { get; private set; } = MachineState.Idle;
    public bool IsBusy => gate.CurrentCount == 0;
    public decimal Position(Axis axis) => controller.Position(axis);
    public async Task ManualAsync(Func<IMotionController,CancellationToken,Task> action,CancellationToken ct=default)
    {
        if (!await gate.WaitAsync(0,ct)) throw new InvalidOperationException("Máy đang bận.");
        try { if(State!=MachineState.Idle) throw new InvalidOperationException("Cần reset lỗi trước khi điều khiển."); await action(controller,ct); }
        catch(Exception ex) when(ex is not OperationCanceledException) { State=MachineState.Fault; logger.Write("MANUAL ERROR",ex); throw; }
        finally { gate.Release(); }
    }
    public async Task RunAsync(Recipe input,IProgress<CycleUpdate> progress,CancellationToken ct=default)
    {
        var r=input.Copy(); r.Validate();
        if(!await gate.WaitAsync(0,ct)) throw new InvalidOperationException("Máy đang bận.");
        try {
            if(State!=MachineState.Idle) throw new InvalidOperationException("Cần reset lỗi.");
            using var cts=CancellationTokenSource.CreateLinkedTokenSource(ct); runCancellation=cts; var token=cts.Token;
            State=MachineState.Running; logger.Write($"START {r.Name}");
            int count=Math.Min(r.ARows*r.ACols,r.BRows*r.BCols);
            // Sequential picker simulation; physical spacing and collision planning belong to hardware adapter/planner.
            for(int i=0;i<count;i++) {
                int p=i%r.Pickers;
                progress.Report(new(i,i,p,false,"Nâng cylinder, về Z an toàn"));
                for(int k=0;k<3;k++) await controller.CylinderAsync(k,false,token);
                await controller.MoveAsync(Axis.Z,r.Points[Axis.Z][0],token);
                await controller.MoveAsync(Axis.X,r.Points[Axis.X][1]+i%r.ACols*r.PitchAX,token);
                await controller.MoveAsync(Axis.Y,r.Points[Axis.Y][1]+i/r.ACols*r.PitchAY,token);
                await controller.MoveAsync((Axis)(3+p),r.Points[(Axis)(3+p)][1],token);
                await controller.MoveAsync(Axis.Z,r.Points[Axis.Z][1],token);
                progress.Report(new(i,i,p,false,"Hút sản phẩm tại A"));
                await controller.CylinderAsync(p,true,token); await controller.VacuumAsync(p,true,token);
                await controller.CylinderAsync(p,false,token); await controller.MoveAsync(Axis.Z,r.Points[Axis.Z][0],token);
                progress.Report(new(i,i,p,false,"Xoay góc và di chuyển tới B"));
                await controller.MoveAsync((Axis)(3+p),r.Points[(Axis)(3+p)][2],token);
                await controller.MoveAsync(Axis.X,r.Points[Axis.X][2]+i%r.BCols*r.PitchBX,token);
                await controller.MoveAsync(Axis.Y,r.Points[Axis.Y][2]+i/r.BCols*r.PitchBY,token);
                await controller.MoveAsync(Axis.Z,r.Points[Axis.Z][2],token);
                await controller.CylinderAsync(p,true,token); await controller.VacuumAsync(p,false,token);
                await controller.CylinderAsync(p,false,token); await controller.MoveAsync(Axis.Z,r.Points[Axis.Z][0],token);
                progress.Report(new(i,i,p,true,"Đã đặt sản phẩm"));
            }
            State=MachineState.Idle; logger.Write("COMPLETE");
        } catch(OperationCanceledException) { State=MachineState.Fault; logger.Write("STOP: cần kiểm tra vị trí và sản phẩm trước reset"); }
        catch(Exception ex) { State=MachineState.Fault; logger.Write("AUTO ERROR",ex); throw; }
        finally { runCancellation=null; gate.Release(); }
    }
    public async Task StopAsync()
    {
        runCancellation?.Cancel();
        try { await controller.StopAsync(CancellationToken.None); }
        catch(Exception ex) { State=MachineState.Fault; logger.Write("STOP ERROR",ex); throw; }
    }
    public void ResetFault() { if(!gate.Wait(0)) throw new InvalidOperationException("Máy đang bận."); try { State=MachineState.Idle; logger.Write("RESET confirmed by operator"); } finally { gate.Release(); } }
}
