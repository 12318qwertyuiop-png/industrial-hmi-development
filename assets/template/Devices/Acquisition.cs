using System.IO;
using System.Text.Json;
namespace PlantApp;

public record RangeDef(int Function,int Start,int Count);
public record TagDef(string Id,int Function,int Offset,string Type,double Scale,string Unit,string Role);
public record StationDef(string Id,int Address,RangeDef[] Ranges,TagDef[] Tags);
public record PointMap(string Source, StationDef[] Stations);
public record Scan(string Station,string Source,long Tick,IReadOnlyDictionary<string,double> Values);
public interface IReadChannel
{
    // 通道自己负责读超时及取消。一次请求只返回对应的完整 RTU 帧。
    Task<byte[]> ReadAsync(int address,RangeDef block,CancellationToken token);
}
public sealed class Replay(Queue<byte[]> frames):IReadChannel
{
    public Task<byte[]> ReadAsync(int address,RangeDef block,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(frames.Dequeue());
    }
}
public sealed class Acquisition
{
    readonly SemaphoreSlim gate=new(1,1);
    public int Success {get; private set;}
    public int Failed {get; private set;}
    public Scan? Latest {get; private set;}
    // 每连接独立实例。获取一轮前清除旧值，全部块验证通过才发布。
    public async Task<Scan> Once(IReadChannel channel, StationDef station,int maxMs,CancellationToken token)
    {
        await gate.WaitAsync(token);
        try {
            Latest=null;
            if(maxMs<=0||station.Ranges.Length==0||station.Tags.Length==0||station.Address is <1 or >247)
                throw new InvalidDataException("站点资料不完整");
            foreach(var r in station.Ranges)
                if(r.Function is not (1 or 3)||r.Start is <0 or >65535||r.Count<1||
                    r.Count>(r.Function==1?2000:125)||r.Start+r.Count>65536)
                    throw new InvalidDataException("读取范围错误");
            var data=new Dictionary<string,double>();
            long began=Environment.TickCount64;
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(maxMs);
            foreach(var r in station.Ranges){
                var bytes=await channel.ReadAsync(station.Address,r,timeout.Token).ConfigureAwait(false);
                var values=Readback.Decode(bytes,station.Address,r.Function,r.Count);
                foreach(var tag in station.Tags.Where(t=>t.Function==r.Function && t.Offset>=r.Start && t.Offset<r.Start+r.Count)){
                    if((r.Function==1?tag.Type!="Bit":tag.Type is not ("UInt16" or "Int16")) ||
                        tag.Scale==0||!double.IsFinite(tag.Scale))throw new InvalidDataException("类型或比例无效");
                    int value=values[tag.Offset-r.Start];
                    data.Add(tag.Id,(tag.Type=="Int16"?(short)value:value)*tag.Scale);
                }
            }
            timeout.Token.ThrowIfCancellationRequested();
            if(data.Count!=station.Tags.Length||Environment.TickCount64-began>=maxMs)
                throw new InvalidDataException("整轮过期或点位缺失");
            Success++;
            return Latest=new Scan(station.Id,channel is Replay?"Replay":"Unverified",Environment.TickCount64,data);
        } catch { Failed++; throw; } finally {gate.Release();}
    }
}