using System.Net;
using System.Net.Sockets;
using System.Buffers.Binary;
namespace PlantApp;

// 一个连接按顺序访问同一网关的多个站，读取范围来自启动时审核的点表。
public sealed class TcpReader(IPAddress host,int port,StationDef[] stations)
{
    static void Check(StationDef s)
    {
        if(s.Address is <1 or >247 || string.IsNullOrWhiteSpace(s.Id) ||
           s.Ranges.Length==0 || s.Tags.Length==0 ||
           s.Tags.Select(t=>t.Id).Distinct().Count()!=s.Tags.Length ||
           s.Tags.Select(t=>(t.Function,t.Offset)).Distinct().Count()!=s.Tags.Length)
            throw new InvalidDataException("站点或点位重复、缺失");
        foreach(var r in s.Ranges)
            if(r.Function is not (1 or 3) || r.Start is <0 or >65535 ||
               r.Count<1 || r.Count>(r.Function==1?2000:125) || r.Start+r.Count>65536)
                throw new InvalidDataException("非法读取范围");
        foreach(var t in s.Tags)
            if(string.IsNullOrWhiteSpace(t.Id)||!double.IsFinite(t.Scale)||t.Scale==0||
               (t.Function==1?t.Type!="Bit":t.Type is not ("Int16" or "UInt16"))||
               s.Ranges.Count(r=>r.Function==t.Function&&t.Offset>=r.Start&&t.Offset<r.Start+r.Count)!=1)
                throw new InvalidDataException("点位类型、比例或覆盖异常");
    }
    // 每个读取块校验事务号、协议号、单元号、功能码、长度。TCP 不使用 RTU 的 CRC。
    static async Task<Scan> Read(NetworkStream io, StationDef s,CancellationToken ct)
    {
        var data=new Dictionary<string,double>();
        ushort tx=0;
        foreach(var r in s.Ranges){
            byte[] q=[0,0,0,0,0,6,(byte)s.Address,(byte)r.Function,0,0,0,0];
            BinaryPrimitives.WriteUInt16BigEndian(q,++tx);
            BinaryPrimitives.WriteUInt16BigEndian(q.AsSpan(8),(ushort)r.Start);
            BinaryPrimitives.WriteUInt16BigEndian(q.AsSpan(10),(ushort)r.Count);
            await io.WriteAsync(q,ct);
            var h=new byte[9];
            await io.ReadExactlyAsync(h,ct);
            int size=r.Function==1?(r.Count+7)/8:r.Count*2;
            if(!h.AsSpan(0,4).SequenceEqual(q.AsSpan(0,4)) || h[4]!=0 || h[5]!=size+3 ||
                h[6]!=q[6] || h[7]!=q[7] || h[8]!=size)
                throw new InvalidDataException("响应头不匹配或设备返回异常码 "+h[8]);
            var payload=new byte[size];
            await io.ReadExactlyAsync(payload,ct);
            foreach(var t in s.Tags.Where(t=>t.Function==r.Function && t.Offset>=r.Start && t.Offset<r.Start+r.Count)){
                int i=t.Offset-r.Start;
                int value=r.Function==1?(payload[i/8]>>(i%8))&1:BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(2*i));
                data.Add(t.Id,(t.Type=="Int16"?(short)value:value)*t.Scale);
            }
        }
        return new(s.Id,"TCP read-only",Environment.TickCount64,data);
    }
    public async Task Poll(Action<Scan[],string> publish,CancellationToken stop,int timeoutMs=2000,int intervalMs=1000)
    {
        if(stations.Length==0 || stations.Select(s=>s.Address).Distinct().Count()!=stations.Length ||
           stations.Select(s=>s.Id).Distinct().Count()!=stations.Length ||
           port is <1 or >65535 || timeoutMs<100 || intervalMs<100)
            throw new InvalidDataException("站点或连接参数错误");
        foreach(var s in stations) Check(s);
        int delay=500;
        while(!stop.IsCancellationRequested){
            try{
                using var client=new TcpClient(host.AddressFamily);
                using(var c=CancellationTokenSource.CreateLinkedTokenSource(stop)){
                    c.CancelAfter(timeoutMs);
                    await client.ConnectAsync(host,port,c.Token);
                }
                using var io=client.GetStream();
                while(!stop.IsCancellationRequested){
                    using var c=CancellationTokenSource.CreateLinkedTokenSource(stop);
                    c.CancelAfter(timeoutMs);
                    List<Scan> batch=[];
                    foreach(var s in stations) batch.Add(await Read(io,s,c.Token));
                    c.Token.ThrowIfCancellationRequested();
                    publish(batch.ToArray(),"");
                    delay=500;
                    await Task.Delay(intervalMs,stop);
                }
            }catch(Exception ex) when(!stop.IsCancellationRequested &&
                ex is IOException or SocketException or OperationCanceledException or InvalidDataException){
                publish([],ex is OperationCanceledException?"整轮或连接超时":ex.Message);
                await Task.Delay(delay,stop);
                delay=Math.Min(8000,delay*2);
            }
        }
    }
}