using System.IO;
namespace PlantApp;

public record Config(string Title, string Profile, string[] Units, double Target, double Limit)
{
    public bool Pump => Profile == "Pump";
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Title) || Profile is not ("Pump" or "Fill") ||
            Units is not {Length: >=1 and <=6} || Units.Any(string.IsNullOrWhiteSpace) ||
            Units.Distinct().Count()!=Units.Length || !(Target>0 && Target<=Limit) || !double.IsFinite(Limit) || Limit>1000000)
            throw new InvalidDataException("检查设备名、工艺、工位和设定范围");
    }
}
public record Snapshot(double Value, string Stage, int Products, string[] States);
public interface ISource { Snapshot Read(); }

// 只用于演示动态响应，不是设备控制算法。每秒推进一次。
public sealed class Simulator
    : ISource
{
    public Config C { get; }
    public bool[] Running { get; }
    public bool Auto { get; private set; } = true;
    public bool Alarm { get; private set; }
    public bool Ack { get; private set; }
    public double Target { get; private set; }
    public int Products { get; private set; }
    public double Value { get; private set; }
    int step; decimal progress;
    public Simulator(Config config)
    {
        config.Validate(); C=config; Target=C.Target; Running=new bool[C.Units.Length];
    }
    public void Set(double value)
    {
        if (!(value>0 && value<=C.Limit)) throw new ArgumentOutOfRangeException(nameof(value));
        Target=value;
    }
    public void Mode() { All(false); Auto=!Auto; }
    public void All(bool on)
    {
        Array.Fill(Running,on && !Alarm);
        if (!on) {step=0;progress=0;}
    }
    public void Toggle(int i) { if(!Auto && !Alarm) Running[i]=!Running[i]; }
    public void Fault() { All(false); Alarm=!Alarm; Ack=false; }
    public void Confirm() => Ack=Alarm;
    public void Tick()
    {
        int count=Running.Count(x=>x);
        if(C.Pump) Value+=((count==0 ? 0 : Math.Min(Target,C.Limit*count/Running.Length))-Value)*.32;
        else if(count==0) Value=0;
        else if(!Auto) Value=0;
        else
        {
            // 自动循环逐工位加工，完整走完一轮才计数。
            Value=Target;
            progress+=(decimal)Target; Products+=(int)(progress/60); progress%=60; step=(int)(progress*Running.Length/60);
        }
    }
    public Snapshot Read()
    {
        bool run=Running.Any(x=>x);
        string stage=Alarm ? "联锁停机" : !run ? "待机" : C.Pump ? "供水中" : Auto ? C.Units[step] : "单机调试";
        return new(Value,stage,Products, Running.Select((x,i)=> !x ? "停止" :
            C.Pump || !Auto || i==step ? "运行" : "等待").ToArray());
    }
}


