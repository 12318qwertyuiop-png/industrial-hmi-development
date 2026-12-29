using System.Net;
using System.Text.Json;
namespace PlantApp;

// 与仿真窗口互斥。每个站点单独核实可选转发心跳，读取正常不等于机构已动作。
public sealed class StationMonitor : IDisposable
{
    readonly CancellationTokenSource stop=new();
    readonly StationDef[] definitions;
    readonly Dictionary<string,Heartbeat> beats=new();
    readonly Task task;
    sealed record Display(long At,string Text);
    volatile Display current=new(Environment.TickCount64,"正在连接，反馈未知");
    public string Text=>Environment.TickCount64-current.At>=3500?"数据过期 · 已隐藏":current.Text;
    public StationMonitor(string[] args)
    {
        if(args.Length!=4||args[0]!="--read-only")throw new ArgumentException("--read-only IP PORT FIELD_MAP.json");
        var map=JsonSerializer.Deserialize<PointMap>(File.ReadAllText(args[3]));
        if(map?.Source!="Field")throw new InvalidDataException("仅接受已核对的 Field 点表");
        definitions=map.Stations;
        foreach(var s in definitions){
            var beat=s.Tags.SingleOrDefault(t=>t.Role=="Heartbeat");
            if(beat!=null){
                if(beat.Scale!=1||beat.Function!=3)throw new InvalidDataException("心跳需用原始字");
                beats.Add(s.Id,new Heartbeat(3500));
            }
        }
        var reader=new TcpReader(IPAddress.Parse(args[1]),int.Parse(args[2]),definitions);
        task=Task.Run(async()=>{
            try{await reader.Poll(Update,stop.Token);}
            catch(OperationCanceledException) when(stop.IsCancellationRequested){}
            catch(Exception ex){current=new(Environment.TickCount64,"已停止 · "+ex.Message);}
        });
    }
    void Update(Scan[] scans,string error)
    {
        if(error!=""){
            foreach(var beat in beats.Values)beat.Reset();
            current=new(Environment.TickCount64,"本轮失效，重连中 · "+error);
            return;
        }
        List<string> lines=[];
        foreach(var frame in scans){
            var station=definitions.Single(s=>s.Id==frame.Station);
            lines.Add("■ "+station.Id+"   /   地址 "+station.Address);
            if(beats.TryGetValue(station.Id,out var heartbeat)){
                var tag=station.Tags.Single(t=>t.Role=="Heartbeat");
                heartbeat.Observe(true,(int)frame.Values[tag.Id],frame.Tick);
                if(!heartbeat.Valid(frame.Tick)){lines.Add("  等待心跳变化，数值已隐藏");continue;}
            }
            foreach(var tag in station.Tags)
                lines.Add($"  {tag.Id}     {frame.Values[tag.Id]:G8} {tag.Unit}    [{tag.Role}]");
        }
        current=new(scans.Min(s=>s.Tick),DateTime.Now.ToString("HH:mm:ss")+" · TCP 只读响应，设备身份待现场核实\n\n"+string.Join("\n",lines));
    }
    public void Dispose(){
        stop.Cancel();
        if(task.Wait(2500))stop.Dispose();
        else _=task.ContinueWith(_=>stop.Dispose());
    }
}