using System.Net;
using System.Net.Sockets;
using PlantApp;
static class NetworkTest
{
    public static async Task Run(Action<bool,string> test)
    {
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start();
        int port=((IPEndPoint)server.LocalEndpoint).Port;
        using var stop=new CancellationTokenSource(12000);
        var ct=stop.Token;
        async Task Serve(){
            for(int round=0;round<3;round++){
                using var client=await server.AcceptTcpClientAsync(ct);
                var io=client.GetStream();
                for(byte id=1;id<=2;id++){
                    var request=new byte[12];
                    await io.ReadExactlyAsync(request,ct);
                    if(request[6]!=id||request[7]!=3||request[11]!=1)throw new Exception("只读请求异常");
                    if(round==0){await Task.Delay(600,ct);break;}
                    byte[] data=[0,1,0,0,0,5,id,3,2,0,id];
                    if(round==1 && id==2)data[1]=9;
                    await io.WriteAsync(data.AsMemory(0,4),ct);
                    await io.WriteAsync(data.AsMemory(4),ct);
                }
            }
        }
        var fake=Serve();
        StationDef Station(int id)=>new("S"+id,id,[new(3,0,1)],[new("PV",3,0,"UInt16",1,"V","Measurement")]);
        var reader=new TcpReader(IPAddress.Loopback,port,[Station(1),Station(2)]);
        int failures=0,cycles=0;
        try{
            await reader.Poll((batch,error)=>{
                if(error!=""){test(batch.Length==0,"invalidate "+error);failures++;return;}
                test(batch.Length==2 && batch[1].Values["PV"]==2,"TCP reconnect and multi-station");
                cycles++;stop.Cancel();
            },ct,400,100);
        }catch(OperationCanceledException) when(ct.IsCancellationRequested){}
        await fake;
        test(failures==2 && cycles==1,"no partial TCP snapshot");
        string path=Path.GetTempFileName();
        try{
            File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(new PointMap("Field",[Station(1)])));
            using var monitor=new StationMonitor(["--read-only","127.0.0.1",port.ToString(),path]);
            using var limit=new CancellationTokenSource(5000);
            using var local=await server.AcceptTcpClientAsync(limit.Token);
            var stream=local.GetStream();
            await stream.ReadExactlyAsync(new byte[12],limit.Token);
            await stream.WriteAsync(new byte[]{0,1,0,0,0,5,1,3,2,0,42},limit.Token);
            while(!monitor.Text.Contains("42 V"))await Task.Delay(25,limit.Token);
            test(monitor.Text.Contains("PV"),"monitor readback");
        }finally{File.Delete(path);}
    }
}