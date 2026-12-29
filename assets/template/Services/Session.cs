using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Net;
using QRCoder;
namespace PlantApp;

// 桌面与网页只交换不可变的序列化快照。共享仿真不提供任何控制路由。
public sealed class Session : IDisposable
{
    public Simulator Sim {get;}
    public Journal Db {get;}
    public string FaultName=>Sim.C.Pump?"低液位":"缺料";
    public string Unit=>Sim.C.Pump?"MPa":"瓶/min";
    public Session(Config config,Journal db){
        Db=db;Sim=new(config);
        if(db.Last() is double v && v>0 && v<=config.Limit)Sim.Set(v);
        Publish();
    }
    public void Record(string message){
        Db.Alarm(FaultName,Sim.Alarm,Sim.Ack);
        Db.Add(message,Sim.Target);
        Publish();
    }
    public void Advance(){Sim.Tick();Publish();}
    sealed record View(long Tick,string Json);
    volatile View current=new(0,"{}");
    void Publish(){
        current=new(Environment.TickCount64,JsonSerializer.Serialize(new{
            Sim.C.Title,Sim.C.Units,Sim.Target,Unit,Sim.Alarm,Sim.Ack,Data=Sim.Read()
        }));
    }
    WebApplication? app;
    public string? Link {get;private set;}
    public async Task Share(IPAddress address,int port=0){
        if(app!=null)throw new InvalidOperationException();
        var b=WebApplication.CreateSlimBuilder(new WebApplicationOptions{Args=[],ContentRootPath=AppContext.BaseDirectory});
        b.Logging.ClearProviders();
        b.WebHost.ConfigureKestrel(k=>k.Listen(address,port));
        var web=b.Build();
        using var page=new StreamReader(typeof(Session).Assembly.GetManifestResourceStream("Overview.html")!);
        var html=page.ReadToEnd();
        var token=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        web.MapGet("/",()=>Results.Content(html,"text/html; charset=utf-8"));
        web.MapGet("/snapshot",(HttpContext ctx)=>{
            ctx.Response.Headers.CacheControl="no-store";
            if(ctx.Request.Headers.Authorization.ToString()!="Bearer "+token)return Results.Unauthorized();
            var snap=current;
            return Environment.TickCount64-snap.Tick>=3500?Results.StatusCode(503):Results.Text(snap.Json,"application/json");
        });
        await web.StartAsync().ConfigureAwait(false);
        app=web;Link=web.Urls.Single().TrimEnd('/')+"/#"+token;
    }
    public byte[] Qr(){
        using var generator=new QRCodeGenerator();
        using var data=generator.CreateQrCode(Link??throw new InvalidOperationException(),QRCodeGenerator.ECCLevel.M);
        using var png=new PngByteQRCode(data);
        return png.GetGraphic(5);
    }
    public void Dispose(){
        var web=app;app=null;Link=null;
        if(web!=null)Task.Run(async()=>{await web.StopAsync();await web.DisposeAsync();}).GetAwaiter().GetResult();
    }
    // 仅通过明确的启动参数开启，支持本机或用户指定的私网地址。
    public void Enable(string[] args){
        if(args.Length==0 || args[0]=="--audit")return;
        if(args.Length!=2 || args[0]!="--preview")throw new ArgumentException("--preview 127.0.0.1");
        var ip=IPAddress.Parse(args[1]);var bytes=ip.GetAddressBytes();
        if(bytes.Length!=4 || !(IPAddress.IsLoopback(ip)||bytes[0]==10||
           bytes[0]==192 && bytes[1]==168 || bytes[0]==172 && bytes[1] is >=16 and <=31))
            throw new ArgumentException("仅允许本机或私网 IPv4");
        Task.Run(()=>Share(ip)).GetAwaiter().GetResult();
    }
}