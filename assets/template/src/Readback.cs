using System.IO;
namespace PlantApp;

// 离线回放适配器。只接受已核对的 01/03 读取响应，不打开串口。
public static class Readback
{
    public static ushort Crc(ReadOnlySpan<byte> bytes)
    {
        ushort v=65535;
        foreach(byte b in bytes) {
            v^=b;
            for(int i=0;i<8;i++) v=(ushort)((v>>1)^((v&1)==1?0xA001:0));
        }
        return v;
    }
    public static int[] Decode(byte[] frame,int station,int function,int count,bool signed=false)
    {
        int length=function==1?(count+7)/8:count*2;
        if(station is <1 or >247 || function is not (1 or 3) || count<1 ||
           count>(function==1?2000:125) || frame.Length!=length+5 ||
           frame[0]!=station || frame[1]!=function || frame[2]!=length || Crc(frame)!=0)
            throw new InvalidDataException("读取响应校验失败");
        return Enumerable.Range(0,count).Select(i=>{
            if(function==1) return (frame[3+i/8]>>(i%8))&1;
            int word=frame[3+2*i]*256+frame[4+2*i];
            return signed?(short)word:word;
        }).ToArray();
    }
}
// 每次重连、站号或工程版本变化后 Reset。时间使用单调毫秒计数。
public sealed class Heartbeat(long timeout)
{
    int? previous;
    long? changed;
    public void Reset(){ previous=null; changed=null; }
    public void Observe(bool matched,int word,long now)
    {
        if(!matched){Reset();return;}
        if(previous.HasValue && previous!=word) changed=now;
        previous=word;
    }
    public bool Valid(long now)=>changed is long t && now>=t && now-t<timeout;
}
public sealed class StepTrace(IReadOnlyDictionary<string,string[]> next)
{
    public string? Active {get;private set;}
    public string? Previous {get;private set;}
    public void Observe(string? step)
    {
        if(step==null || !next.ContainsKey(step)){ Previous=Active=null; return; }
        if(step==Active)return;
        Previous=Active!=null && next[Active].Contains(step)?Active:null;
        Active=step;
    }
}
