using PlantApp;
using System.Net;
using System.Text.Json;

// 明确指定站点、IP 和端口才会读取。禁止把测试样例直接当现场点表。
if(args.Length!=4 || args[0]!="--read-only"){
    Console.Error.WriteLine("Reader --read-only IP PORT FIELD_MAP.json");
    return 2;
}
var map=JsonSerializer.Deserialize<PointMap>(File.ReadAllText(args[3]));
if(map?.Source!="Field")throw new InvalidDataException("仅接受已核对的 Field 点表");
using var stop=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;stop.Cancel();};
var reader=new TcpReader(IPAddress.Parse(args[1]),int.Parse(args[2]),map.Stations);
try{
    await reader.Poll((frames,error)=>Console.WriteLine(JsonSerializer.Serialize(new{
        At=DateTimeOffset.Now,Valid=frames.Length>0,Frames=frames,Error=error
    })),stop.Token);
}catch(OperationCanceledException) when(stop.IsCancellationRequested){}
return 0;